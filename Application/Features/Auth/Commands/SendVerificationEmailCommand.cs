#nullable enable
using System.Security.Cryptography;
using System.Text;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Shared.Configuration;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Auth.Commands;

public record SendVerificationEmailCommand : IRequest<Result>;

public class SendVerificationEmailCommandHandler(
    ITenantUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IEmailService emailService,
    IOptions<AppSettingsConfig> appSettings,
    ILogger<SendVerificationEmailCommandHandler> logger) : IRequestHandler<SendVerificationEmailCommand, Result>
{
    public async Task<Result> Handle(SendVerificationEmailCommand request, CancellationToken cancellationToken)
    {
        var user = await unitOfWork.Users.GetByIdAsync(currentUserService.UserId!.Value, cancellationToken);
        if (user is null)
            return Result.Failure("User not found.", 404);

        if (user.EmailConfirmed)
            return Result.Failure("Email is already verified.", 400);

        await unitOfWork.EmailVerificationTokens.InvalidateAllForUserAsync(user.Id, cancellationToken);

        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var tokenHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

        var verificationToken = EmailVerificationToken.Create(user.Id, tokenHash);
        await unitOfWork.EmailVerificationTokens.AddAsync(verificationToken, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var verifyUrl = $"{appSettings.Value.FrontendUrl}/verify-email?token={Uri.EscapeDataString(rawToken)}";
        await emailService.SendTemplatedAsync("email-verification",
            new Dictionary<string, string>
            {
                ["firstName"] = user.FirstName,
                ["verifyUrl"] = verifyUrl,
                ["tenantName"] = "SaaS Forge"
            },
            user.Email, user.FullName, cancellationToken);

        logger.LogInformation("Verification email sent to user {UserId}", user.Id);

        return Result.Success();
    }
}
