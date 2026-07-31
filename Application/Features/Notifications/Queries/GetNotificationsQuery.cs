#nullable enable
using FluentValidation;
using MediatR;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Notifications.DTOs;
using SaaSForge.Shared.Interfaces;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Notifications.Queries;

public record GetNotificationsQuery(
    int PageNumber = 1,
    int PageSize = 20,
    bool? IsRead = null,
    string? Type = null) : IRequest<Result<PagedResult<NotificationDto>>>;

public class GetNotificationsQueryValidator : AbstractValidator<GetNotificationsQuery>
{
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase) { "info", "success", "warning", "error" };

    public GetNotificationsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 50);
        RuleFor(x => x.Type).Must(t => AllowedTypes.Contains(t!))
            .When(x => !string.IsNullOrEmpty(x.Type))
            .WithMessage("Type must be one of: info, success, warning, error.");
    }
}

public class GetNotificationsQueryHandler(
    ITenantUnitOfWork unitOfWork,
    ICurrentUserService currentUserService) : IRequestHandler<GetNotificationsQuery, Result<PagedResult<NotificationDto>>>
{
    public async Task<Result<PagedResult<NotificationDto>>> Handle(GetNotificationsQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUserService.UserId!.Value;

        var (items, totalCount) = await unitOfWork.Notifications.GetByUserIdAsync(
            userId, request.PageNumber, request.PageSize, request.IsRead, request.Type, cancellationToken);

        var dtos = items.Select(n => new NotificationDto
        {
            Id = n.Id,
            Title = n.Title,
            Message = n.Message,
            Type = n.Type,
            IsRead = n.IsRead,
            ActionUrl = n.ActionUrl,
            ReadAt = n.ReadAt,
            CreatedAt = n.CreatedAt
        }).ToList();

        return Result<PagedResult<NotificationDto>>.Success(new PagedResult<NotificationDto>
        {
            Items = dtos,
            TotalCount = totalCount,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        });
    }
}
