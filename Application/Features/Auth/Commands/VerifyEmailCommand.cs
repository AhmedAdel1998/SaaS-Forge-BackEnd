#nullable enable
using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Shared.Exceptions;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Auth.Commands;

public record VerifyEmailCommand(string Token) : IRequest<Result>;

public class VerifyEmailCommandValidator : AbstractValidator<VerifyEmailCommand>
{
    public VerifyEmailCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty();
    }
}

public class VerifyEmailCommandHandler(
    ITenantUnitOfWork unitOfWork,
    ILogger<VerifyEmailCommandHandler> logger) : IRequestHandler<VerifyEmailCommand, Result>
{
    public async Task<Result> Handle(VerifyEmailCommand request, CancellationToken cancellationToken)
    {
        var tokenHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(request.Token)));
        var verificationToken = await unitOfWork.EmailVerificationTokens.GetByTokenHashAsync(tokenHash, cancellationToken);

        if (verificationToken is null || !verificationToken.IsValid)
            throw new UnauthorizedException("Invalid or expired verification token.");

        var user = await unitOfWork.Users.GetByIdAsync(verificationToken.UserId, cancellationToken);
        if (user is null)
            throw new UnauthorizedException("Invalid verification token.");

        user.EmailConfirmed = true;
        verificationToken.MarkUsed();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Email verified for user {UserId}", user.Id);

        return Result.Success();
    }
}
