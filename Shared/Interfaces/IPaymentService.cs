namespace SaaSForge.Shared.Interfaces;

public interface IPaymentService
{
    Task<CreateCustomerResult> CreateCustomerAsync(string email, string name, Dictionary<string, string>? metadata = null, CancellationToken ct = default);
    Task<CreateSubscriptionResult> CreateSubscriptionAsync(string customerId, string priceId, CancellationToken ct = default);
    Task<bool> CancelSubscriptionAsync(string subscriptionId, bool immediate = false, CancellationToken ct = default);
    Task<SubscriptionInfo?> GetSubscriptionAsync(string subscriptionId, CancellationToken ct = default);
    Task<bool> HandleWebhookAsync(string payload, string signature, CancellationToken ct = default);
}

public class CreateCustomerResult
{
    public bool Success { get; set; }
    public string? CustomerId { get; set; }
    public string? Error { get; set; }
}

public class CreateSubscriptionResult
{
    public bool Success { get; set; }
    public string? SubscriptionId { get; set; }
    public string? ClientSecret { get; set; }
    public string? Error { get; set; }
}

public class SubscriptionInfo
{
    public string SubscriptionId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string PriceId { get; set; } = string.Empty;
    public DateTime? CurrentPeriodEnd { get; set; }
    public DateTime? CancelAt { get; set; }
}
