#nullable enable
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Audit.DTOs;
using SaaSForge.Domain.Enums;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Audit.Queries;

public record GetAuditLogsQuery(
    int PageNumber = 1,
    int PageSize = 20,
    Guid? UserId = null,
    string? EntityType = null,
    AuditAction? Action = null,
    DateTime? From = null,
    DateTime? To = null) : IRequest<Result<PagedResult<AuditLogDto>>>;

public class GetAuditLogsQueryValidator : AbstractValidator<GetAuditLogsQuery>
{
    public GetAuditLogsQueryValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.From).LessThan(x => x.To).When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("'From' date must be before 'To' date.");
        RuleFor(x => x).Must(x => !x.From.HasValue || !x.To.HasValue || (x.To!.Value - x.From!.Value).TotalDays <= 90)
            .WithMessage("Date range must not exceed 90 days.");
    }
}

public class GetAuditLogsQueryHandler(ITenantUnitOfWork unitOfWork)
    : IRequestHandler<GetAuditLogsQuery, Result<PagedResult<AuditLogDto>>>
{
    public async Task<Result<PagedResult<AuditLogDto>>> Handle(GetAuditLogsQuery request, CancellationToken cancellationToken)
    {
        var query = unitOfWork.AuditLogs.Query().AsNoTracking();

        if (request.UserId.HasValue)
            query = query.Where(a => a.UserId == request.UserId.Value);

        if (!string.IsNullOrWhiteSpace(request.EntityType))
            query = query.Where(a => a.EntityType == request.EntityType);

        if (request.Action.HasValue)
            query = query.Where(a => a.Action == request.Action.Value);

        if (request.From.HasValue)
            query = query.Where(a => a.CreatedAt >= request.From.Value);

        if (request.To.HasValue)
            query = query.Where(a => a.CreatedAt <= request.To.Value);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(a => new AuditLogDto
            {
                Id = a.Id,
                UserId = a.UserId,
                UserEmail = a.UserEmail,
                Action = a.Action.ToString(),
                EntityType = a.EntityType,
                EntityId = a.EntityId,
                IpAddress = a.IpAddress,
                CreatedAt = a.CreatedAt
            })
            .ToListAsync(cancellationToken);

        // Parse JSON strings into JsonElement for proper serialization
        // Note: EF Core can't project JsonElement directly, so we handle OldValues/NewValues post-query
        var auditLogIds = items.Select(i => i.Id).ToList();
        var rawData = await unitOfWork.AuditLogs.Query().AsNoTracking()
            .Where(a => auditLogIds.Contains(a.Id))
            .Select(a => new { a.Id, a.OldValues, a.NewValues })
            .ToDictionaryAsync(a => a.Id, cancellationToken);

        foreach (var item in items)
        {
            if (rawData.TryGetValue(item.Id, out var raw))
            {
                item.OldValues = TryParseJson(raw.OldValues);
                item.NewValues = TryParseJson(raw.NewValues);
            }
        }

        return Result<PagedResult<AuditLogDto>>.Success(new PagedResult<AuditLogDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize
        });
    }

    private static JsonElement? TryParseJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.Clone();
        }
        catch
        {
            return null;
        }
    }
}
