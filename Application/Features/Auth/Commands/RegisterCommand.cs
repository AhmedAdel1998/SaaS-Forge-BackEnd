using FluentValidation;
using MediatR;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Auth.DTOs;
using SaaSForge.Domain.Entities.Tenant;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Auth.Commands;

public record RegisterCommand(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string IpAddress) : IRequest<Result<AuthTokensDto>>;

public class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8)
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.")
            .Matches("[^a-zA-Z0-9]").WithMessage("Password must contain at least one special character.");
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
    }
}

public class RegisterCommandHandler(
    ITenantUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    ICurrentTenantService tenantService) : IRequestHandler<RegisterCommand, Result<AuthTokensDto>>
{
    public async Task<Result<AuthTokensDto>> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Users.EmailExistsAsync(request.Email.ToLowerInvariant(), cancellationToken))
            return Result<AuthTokensDto>.Failure("An account with this email already exists.", 409);

        var hashedPassword = passwordHasher.Hash(request.Password);
        var user = User.Create(request.Email, hashedPassword, request.FirstName, request.LastName, tenantService.TenantId!.Value);

        // Assign default User role
        var defaultRole = await unitOfWork.Roles.GetByNameAsync("User", cancellationToken);
        if (defaultRole is not null)
        {
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = defaultRole.Id });
        }

        await unitOfWork.Users.AddAsync(user, cancellationToken);

        var refreshTokenValue = tokenService.GenerateRefreshToken();
        var refreshToken = new RefreshToken
        {
            Token = refreshTokenValue,
            UserId = user.Id,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedByIp = request.IpAddress
        };
        user.RefreshTokens.Add(refreshToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var roles = defaultRole is not null ? new List<string> { defaultRole.Name } : new List<string>();
        var permissions = new List<string>();

        var accessToken = tokenService.GenerateAccessToken(
            user.Id, user.Email, tenantService.TenantId!.Value, tenantService.Subdomain!, roles, permissions);

        return Result<AuthTokensDto>.Success(new AuthTokensDto
        {
            AccessToken = accessToken,
            RefreshToken = refreshTokenValue,
            AccessTokenExpires = DateTime.UtcNow.AddMinutes(15),
            User = new UserInfoDto
            {
                Id = user.Id,
                Email = user.Email,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Roles = roles,
                Permissions = permissions
            }
        });
    }
}
