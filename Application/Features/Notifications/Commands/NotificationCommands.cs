#nullable enable
using MediatR;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Users.DTOs;
using SaaSForge.Shared.Exceptions;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Notifications.Commands;

public record MarkNotificationReadCommand(Guid NotificationId) : IRequest<Result>;

public class MarkNotificationReadCommandHandler(
    ITenantUnitOfWork unitOfWork,
    ICurrentUserService currentUserService) : IRequestHandler<MarkNotificationReadCommand, Result>
{
    public async Task<Result> Handle(MarkNotificationReadCommand request, CancellationToken cancellationToken)
    {
        var notification = await unitOfWork.Notifications.GetByIdAsync(request.NotificationId, cancellationToken);
        if (notification is null)
            return Result.Failure("Notification not found.", 404);

        if (notification.UserId != currentUserService.UserId!.Value)
            throw new ForbiddenException();

        notification.MarkAsRead();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public record MarkAllNotificationsReadCommand : IRequest<Result<MarkNotificationsResultDto>>;

public class MarkAllNotificationsReadCommandHandler(
    ITenantUnitOfWork unitOfWork,
    ICurrentUserService currentUserService) : IRequestHandler<MarkAllNotificationsReadCommand, Result<MarkNotificationsResultDto>>
{
    public async Task<Result<MarkNotificationsResultDto>> Handle(MarkAllNotificationsReadCommand request, CancellationToken cancellationToken)
    {
        var count = await unitOfWork.Notifications.MarkAllAsReadAsync(currentUserService.UserId!.Value, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<MarkNotificationsResultDto>.Success(new MarkNotificationsResultDto { MarkedCount = count });
    }
}

public record DeleteNotificationCommand(Guid NotificationId) : IRequest<Result>;

public class DeleteNotificationCommandHandler(
    ITenantUnitOfWork unitOfWork,
    ICurrentUserService currentUserService) : IRequestHandler<DeleteNotificationCommand, Result>
{
    public async Task<Result> Handle(DeleteNotificationCommand request, CancellationToken cancellationToken)
    {
        var notification = await unitOfWork.Notifications.GetByIdAsync(request.NotificationId, cancellationToken);
        if (notification is null)
            return Result.Failure("Notification not found.", 404);

        if (notification.UserId != currentUserService.UserId!.Value)
            throw new ForbiddenException();

        await unitOfWork.Notifications.DeleteAsync(notification, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public record DeleteAllReadNotificationsCommand : IRequest<Result<DeleteNotificationsResultDto>>;

public class DeleteAllReadNotificationsCommandHandler(
    ITenantUnitOfWork unitOfWork,
    ICurrentUserService currentUserService) : IRequestHandler<DeleteAllReadNotificationsCommand, Result<DeleteNotificationsResultDto>>
{
    public async Task<Result<DeleteNotificationsResultDto>> Handle(DeleteAllReadNotificationsCommand request, CancellationToken cancellationToken)
    {
        var count = await unitOfWork.Notifications.DeleteAllReadAsync(currentUserService.UserId!.Value, 30, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<DeleteNotificationsResultDto>.Success(new DeleteNotificationsResultDto { DeletedCount = count });
    }
}
