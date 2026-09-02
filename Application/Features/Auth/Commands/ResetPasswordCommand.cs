#nullable enable
using System.Security.Cryptography;
using System.Text;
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

public record ResetPasswordCommand(string Token, string NewPassword, string ConfirmPassword) : IRequest<Result>;

public class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty();
        RuleFor(x => x.NewPassword).MustBeComplexPassword();
        RuleFor(x => x.ConfirmPassword).Equal(x => x.NewPassword).WithMessage("Passwords do not match.");
    }
}

public class ResetPasswordCommandHandler(
    ITenantUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IAuditLogService auditLogService,
    IEmailService emailService,
    ILogger<ResetPasswordCommandHandler> logger) : IRequestHandler<ResetPasswordCommand, Result>
{
    public async Task<Result> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        var tokenHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(request.Token)));
        var resetToken = await unitOfWork.PasswordResetTokens.GetByTokenHashAsync(tokenHash, cancellationToken);

        if (resetToken is null || !resetToken.IsValid)
            throw new UnauthorizedException("Invalid or expired reset token.");

        var user = await unitOfWork.Users.GetByIdAsync(resetToken.UserId, cancellationToken);
        if (user is null)
            throw new UnauthorizedException("Invalid reset token.");

        if (user.IsLockedOut)
            throw new UnauthorizedException("Account is locked.");

        user.PasswordHash = passwordHasher.Hash(request.NewPassword);
        resetToken.MarkUsed();

        await unitOfWork.RefreshTokens.RevokeAllByUserAsync(user.Id, "Password reset", ct: cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditLogService.LogAsync(user.Id, user.Email, AuditAction.Update, "User", user.Id.ToString(),
            newValues: "{\"action\":\"PasswordReset\"}", ct: cancellationToken);

        // The password is already changed and committed; a notification failure must not turn a
        // successful reset into a 500 that tells the caller to try again with a spent token.
        try
        {
            await emailService.SendTemplatedAsync("password-changed",
                new Dictionary<string, string>
                {
                    ["firstName"] = user.FirstName,
                    ["changedAt"] = DateTime.UtcNow.ToString("u"),
                    ["ipAddress"] = "N/A",
                    ["supportEmail"] = "support@saasforge.com"
                },
                user.Email, user.FullName, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send password-changed notification for user {UserId}", user.Id);
        }

        logger.LogInformation("Password reset completed for user {UserId}", user.Id);

        return Result.Success();
    }
}
