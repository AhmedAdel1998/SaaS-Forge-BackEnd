#nullable enable
using FluentValidation;
using MediatR;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Users.Commands;

public record LockUserCommand(Guid UserId, bool Locked, string? Reason) : IRequest<Result>;

public class LockUserCommandValidator : AbstractValidator<LockUserCommand>
{
    public LockUserCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
    }
}

public class LockUserCommandHandler(ITenantUnitOfWork unitOfWork)
    : IRequestHandler<LockUserCommand, Result>
{
    public async Task<Result> Handle(LockUserCommand request, CancellationToken cancellationToken)
    {
        var user = await unitOfWork.Users.GetByIdAsync(request.UserId, cancellationToken);
        if (user is null)
            return Result.Failure("User not found.", 404);

        if (request.Locked)
        {
            user.LockoutEnd = DateTime.UtcNow.AddYears(100);
        }
        else
        {
            user.LockoutEnd = null;
            user.FailedLoginAttempts = 0;
        }

        await unitOfWork.Users.UpdateAsync(user, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
