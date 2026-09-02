#nullable enable
using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Shared.Configuration;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Auth.Commands;

public record ForgotPasswordCommand(string Email) : IRequest<Result>;

public class ForgotPasswordCommandValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
    }
}

public class ForgotPasswordCommandHandler(
    ITenantUnitOfWork unitOfWork,
    IEmailService emailService,
    IOptions<AppSettingsConfig> appSettings,
    ILogger<ForgotPasswordCommandHandler> logger) : IRequestHandler<ForgotPasswordCommand, Result>
{
    public async Task<Result> Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
    {
        // Always return success to prevent email enumeration
        var user = await unitOfWork.Users.GetByEmailAsync(request.Email.ToLowerInvariant(), cancellationToken);
        if (user is null)
        {
            logger.LogDebug("Password reset requested for non-existent email");
            return Result.Success();
        }

        // Invalidate previous tokens
        await unitOfWork.PasswordResetTokens.InvalidateAllForUserAsync(user.Id, cancellationToken);

        // Generate token
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var tokenHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

        var resetToken = PasswordResetToken.Create(user.Id, tokenHash);
        await unitOfWork.PasswordResetTokens.AddAsync(resetToken, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var resetUrl = $"{appSettings.Value.FrontendUrl}/reset-password?token={Uri.EscapeDataString(rawToken)}";

        // A failed send must not surface as a 500. This endpoint deliberately answers identically
        // for known and unknown addresses; letting an SMTP error escape would make the two cases
        // distinguishable and reintroduce the email enumeration this handler guards against.
        try
        {
            await emailService.SendTemplatedAsync("password-reset",
                new Dictionary<string, string>
                {
                    ["firstName"] = user.FirstName,
                    ["resetUrl"] = resetUrl,
                    ["expiryMinutes"] = "60",
                    ["tenantName"] = "SaaS Forge"
                },
                user.Email, user.FullName, cancellationToken);

            logger.LogInformation("Password reset token generated for user {UserId}", user.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send password reset email for user {UserId}", user.Id);
        }

        return Result.Success();
    }
}
