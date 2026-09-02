using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using SaaSForge.Application.Common.Behaviors;
using SaaSForge.Application.Features.Subscriptions.Commands;
using SaaSForge.Application.Features.Tenants.Queries;
using SaaSForge.Shared.Exceptions;
using SaaSForge.Tests.Support;
using Xunit;

namespace SaaSForge.Tests;

/// <summary>
/// Several endpoints take a TenantId straight from the request body or route. The isolation
/// behavior is the only thing stopping a signed-in user of one tenant from naming another
/// tenant's id, so its coverage matters as much as the endpoint guards themselves.
/// </summary>
public class TenantIsolationTests
{
    private static readonly Guid CurrentTenant = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid OtherTenant = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");

    private static Task<TResponse> Run<TRequest, TResponse>(TRequest request, TResponse response)
        where TRequest : notnull
    {
        var behavior = new TenantIsolationBehavior<TRequest, TResponse>(
            new FakeCurrentTenantService(),
            NullLogger<TenantIsolationBehavior<TRequest, TResponse>>.Instance);

        return behavior.Handle(request, () => Task.FromResult(response), CancellationToken.None);
    }

    [Fact]
    public async Task A_request_scoped_to_the_callers_own_tenant_passes_through()
    {
        var query = new GetTenantByIdQuery(CurrentTenant);
        Assert.Equal("ok", await Run(query, "ok"));
    }

    [Fact]
    public async Task Naming_another_tenant_in_a_query_is_forbidden()
    {
        var query = new GetTenantByIdQuery(OtherTenant);
        await Assert.ThrowsAsync<ForbiddenException>(() => Run(query, "ok"));
    }

    [Fact]
    public async Task Naming_another_tenant_when_changing_a_plan_is_forbidden()
    {
        var command = new ChangePlanCommand(OtherTenant, Guid.NewGuid(), "Monthly");
        await Assert.ThrowsAsync<ForbiddenException>(() => Run(command, "ok"));
    }

    [Fact]
    public async Task Naming_another_tenant_when_cancelling_a_subscription_is_forbidden()
    {
        var command = new CancelSubscriptionCommand(Guid.NewGuid(), OtherTenant);
        await Assert.ThrowsAsync<ForbiddenException>(() => Run(command, "ok"));
    }

    [Fact]
    public async Task Requests_without_a_tenant_id_are_untouched()
    {
        Assert.Equal("ok", await Run(new GetPlansPlaceholder(), "ok"));
    }

    private sealed record GetPlansPlaceholder : IRequest<string>;
}
