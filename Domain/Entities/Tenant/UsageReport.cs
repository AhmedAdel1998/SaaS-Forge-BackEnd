#nullable enable
using SaaSForge.Domain.Common;

namespace SaaSForge.Domain.Entities.Tenant;

public class UsageReport : BaseEntity
{
    public Guid TenantId { get; private set; }
    public int Year { get; private set; }
    public int Month { get; private set; }
    public long ApiCallCount { get; private set; }
    public int UserCount { get; private set; }
    public long StorageBytes { get; private set; }
    public DateTime RecordedAt { get; private set; }

    private UsageReport() { }

    public static UsageReport Create(Guid tenantId, int year, int month, long apiCallCount, int userCount, long storageBytes)
    {
        return new UsageReport
        {
            TenantId = tenantId,
            Year = year,
            Month = month,
            ApiCallCount = apiCallCount,
            UserCount = userCount,
            StorageBytes = storageBytes,
            RecordedAt = DateTime.UtcNow
        };
    }

    public void Update(long apiCallCount, int userCount, long storageBytes)
    {
        ApiCallCount = apiCallCount;
        UserCount = userCount;
        StorageBytes = storageBytes;
        RecordedAt = DateTime.UtcNow;
    }
}
