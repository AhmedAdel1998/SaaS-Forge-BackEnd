using Microsoft.Extensions.Hosting;
using SaaSForge.Shared.Interfaces;

namespace SaaSForge.Infrastructure.Payment;

/// <summary>
/// No-op payment service. Replace with Stripe, Paddle, LemonSqueezy, etc.
/// All methods return stub results for provider-agnostic architecture.
/// </summary>
public class NoOpPaymentService(IHostEnvironment environment) : IPaymentService
{
    public Task<CreateCustomerResult> CreateCustomerAsync(string email, string name, Dictionary<string, string>? metadata = null, CancellationToken ct = default)
    {
        if (environment.IsProduction())
        {
            return Task.FromResult(new CreateCustomerResult
            {
                Success = false,
                Error = "Payment provider is not configured."
            });
        }

        return Task.FromResult(new CreateCustomerResult
        {
            Success = true,
            CustomerId = $"cus_{Guid.NewGuid():N}"
        });
    }

    public Task<CreateSubscriptionResult> CreateSubscriptionAsync(string customerId, string priceId, CancellationToken ct = default)
    {
        if (environment.IsProduction())
        {
            return Task.FromResult(new CreateSubscriptionResult
            {
                Success = false,
                Error = "Payment provider is not configured."
            });
        }

        return Task.FromResult(new CreateSubscriptionResult
        {
            Success = true,
            SubscriptionId = $"sub_{Guid.NewGuid():N}"
        });
    }

    public Task<bool> CancelSubscriptionAsync(string subscriptionId, bool immediate = false, CancellationToken ct = default)
    {
        if (environment.IsProduction())
        {
            return Task.FromResult(false);
        }

        return Task.FromResult(true);
    }

    public Task<SubscriptionInfo?> GetSubscriptionAsync(string subscriptionId, CancellationToken ct = default)
    {
        if (environment.IsProduction())
        {
            return Task.FromResult<SubscriptionInfo?>(null);
        }

        return Task.FromResult<SubscriptionInfo?>(new SubscriptionInfo
        {
            SubscriptionId = subscriptionId,
            Status = "active",
            CustomerId = "cus_stub",
            PriceId = "price_stub",
            CurrentPeriodEnd = DateTime.UtcNow.AddDays(30)
        });
    }

    public Task<bool> HandleWebhookAsync(string payload, string signature, CancellationToken ct = default)
    {
        return Task.FromResult(!environment.IsProduction());
    }
}
