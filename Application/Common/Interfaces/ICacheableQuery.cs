#nullable enable
using MediatR;

namespace SaaSForge.Application.Common.Interfaces;

public interface ICacheableQuery
{
    string CacheKey { get; }
    TimeSpan CacheDuration { get; }
    bool BypassCache { get; }
}

public interface ITransactionalCommand { }
