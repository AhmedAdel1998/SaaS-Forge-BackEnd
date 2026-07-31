#nullable enable
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Common.Validators;
using SaaSForge.Domain.Enums;
using SaaSForge.Shared.Exceptions;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Auth.Commands;

public record ChangePasswordCommand(string CurrentPassword, string NewPassword, string ConfirmPassword) : IRequest<Result>;

public class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).MustBeComplexPassword();
        RuleFor(x => x.NewPassword).NotEqual(x => x.CurrentPassword).WithMessage("New password must differ from current password.");
        RuleFor(x => x.ConfirmPassword).Equal(x => x.NewPassword).WithMessage("Passwords do not match.");
    }
}

public class ChangePasswordCommandHandler(
    ITenantUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ICurrentUserService currentUserService,
    IAuditLogService auditLogService,
    ILogger<ChangePasswordCommandHandler> logger) : IRequestHandler<ChangePasswordCommand, Result>
{
    public async Task<Result> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        var user = await unitOfWork.Users.GetByIdAsync(currentUserService.UserId!.Value, cancellationToken);
        if (user is null)
            throw new UnauthorizedException();

        if (!passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
            return Result.Failure("Current password is incorrect.", 400);

        user.PasswordHash = passwordHasher.Hash(request.NewPassword);
        await unitOfWork.Users.UpdateAsync(user, cancellationToken);

        // Revoke other refresh tokens (keep current session)
        // We revoke all and let the current session use the existing access token until it expires
        await unitOfWork.RefreshTokens.RevokeAllByUserAsync(user.Id, "Password changed", ct: cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync(user.Id, user.Email, AuditAction.Update, "User", user.Id.ToString(),
            newValues: "{\"action\":\"PasswordChanged\"}", ct: cancellationToken);

        logger.LogInformation("Password changed for user {UserId}", user.Id);

        return Result.Success();
    }
}
