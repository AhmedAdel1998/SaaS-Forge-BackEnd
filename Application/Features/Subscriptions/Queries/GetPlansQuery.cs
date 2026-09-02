using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Subscriptions.DTOs;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Subscriptions.Queries;

public record GetPlansQuery : IRequest<Result<List<PlanDto>>>;

public class GetPlansQueryHandler(IMasterUnitOfWork masterUow, ILogger<GetPlansQueryHandler> logger)
    : IRequestHandler<GetPlansQuery, Result<List<PlanDto>>>
{
    public async Task<Result<List<PlanDto>>> Handle(GetPlansQuery request, CancellationToken cancellationToken)
    {
        var plans = await masterUow.Plans.Query()
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.SortOrder)
            .ToListAsync(cancellationToken);

        var dtos = plans.Select(p => new PlanDto
        {
            Id = p.Id,
            Name = p.Name,
            Description = p.Description,
            Tier = p.Tier.ToString(),
            MonthlyPrice = p.MonthlyPrice,
            YearlyPrice = p.YearlyPrice,
            MaxUsers = p.MaxUsers,
            MaxStorageBytes = p.MaxStorageBytes,
            MaxApiCallsPerMonth = p.MaxApiCallsPerMonth,
            TrialDays = p.TrialDays,
            Features = ParseFeatureFlags(p.Id, p.FeatureFlagsJson)
        }).ToList();

        return Result<List<PlanDto>>.Success(dtos);
    }

    /// <summary>
    /// FeatureFlagsJson is free-form text in the database. A malformed value used to throw out of
    /// the handler and turn the public plans endpoint into a 500 for every caller.
    /// </summary>
    private Dictionary<string, bool> ParseFeatureFlags(Guid planId, string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, bool>>(json) ?? [];
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Plan {PlanId} has malformed FeatureFlagsJson; returning no features", planId);
            return [];
        }
    }
}
