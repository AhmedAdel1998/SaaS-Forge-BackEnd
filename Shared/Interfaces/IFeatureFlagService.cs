namespace SaaSForge.Shared.Interfaces;

public interface IFeatureFlagService
{
    Task<bool> IsEnabledAsync(string featureKey, Guid? tenantId = null, CancellationToken ct = default);
    Task<Dictionary<string, bool>> GetAllFlagsAsync(Guid? tenantId = null, CancellationToken ct = default);
}
