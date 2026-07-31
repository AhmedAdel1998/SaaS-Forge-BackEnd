using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SaaSForge.Application.Common.Interfaces;
using SaaSForge.Application.Features.Subscriptions.DTOs;
using SaaSForge.Shared.Models;

namespace SaaSForge.Application.Features.Subscriptions.Queries;

public record GetPlansQuery : IRequest<Result<List<PlanDto>>>;

public class GetPlansQueryHandler(IMasterUnitOfWork masterUow)
    : IRequestHandler<GetPlansQuery, Result<List<PlanDto>>>
{
    public async Task<Result<List<PlanDto>>> Handle(GetPlansQuery request, CancellationToken cancellationToken)
    {
        var plans = await masterUow.Plans.Query()
            .Where(p => p.IsActive && !p.IsDeleted)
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
            Features = JsonSerializer.Deserialize<Dictionary<string, bool>>(p.FeatureFlagsJson) ?? []
        }).ToList();

        return Result<List<PlanDto>>.Success(dtos);
    }
}
