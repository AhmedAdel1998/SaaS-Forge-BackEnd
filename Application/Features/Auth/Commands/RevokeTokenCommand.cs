#nullable enable
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Auth.Commands;

public record RevokeTokenCommand(string RefreshToken, string IpAddress) : IRequest<Result>;

public class RevokeTokenCommandValidator : AbstractValidator<RevokeTokenCommand>
{
    public RevokeTokenCommandValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}

public class RevokeTokenCommandHandler(
    ITenantUnitOfWork unitOfWork,
    ICurrentUserService currentUserService) : IRequestHandler<RevokeTokenCommand, Result>
{
    public async Task<Result> Handle(RevokeTokenCommand request, CancellationToken cancellationToken)
    {
        var currentUserId = currentUserService.UserId;
        if (currentUserId is null)
            return Result.Failure("Not authenticated.", 401);

        var user = await unitOfWork.Users.Query()
            .Include(u => u.RefreshTokens)
            .FirstOrDefaultAsync(u => u.RefreshTokens.Any(rt => rt.Token == request.RefreshToken), cancellationToken);

        // Same response whether the token is unknown or belongs to someone else, so this
        // endpoint cannot be used to probe which refresh tokens exist.
        if (user is null || user.Id != currentUserId.Value)
            return Result.Failure("Invalid token.", 404);

        var token = user.RefreshTokens.First(rt => rt.Token == request.RefreshToken);

        if (!token.IsActive)
            return Result.Failure("Token is already revoked.", 400);

        token.RevokedAt = DateTime.UtcNow;
        token.RevokedByIp = request.IpAddress;
        token.RevokedReason = "Revoked by user";

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
