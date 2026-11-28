using Microsoft.Extensions.Caching.Memory;
using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.Internal;

/// <summary>
/// Result cache over <see cref="IMemoryCache"/>. Only <c>Found</c> and
/// <c>NotFound</c> outcomes are stored; failures are never cached.
/// Keys: <c>publicregisters:{source}:{operation}:{id}</c>, every entry with
/// <c>Size = 1</c>.
/// </summary>
internal sealed class RegistryResultCache(IMemoryCache cache)
{
    private const string KeyPrefix = "publicregisters";

    /// <summary>Reads a cached result; returns false on miss or when caching is disabled.</summary>
    public bool TryGet<T>(string source, string operation, string id, bool cacheEnabled, out RegistryResult<T>? result)
    {
        result = null;
        if (!cacheEnabled)
        {
            return false;
        }

        if (!cache.TryGetValue(Key(source, operation, id), out CachedEntry? entry) || entry is null)
        {
            return false;
        }

        result = entry.NotFound
            ? RegistryResult<T>.NotFound.Instance
            : new RegistryResult<T>.Found((T)entry.Value!);
        return true;
    }

    /// <summary>Whether either cache duration enables caching.</summary>
    public static bool Enabled(RegistrySourceOptions options)
        => options.CacheDuration > TimeSpan.Zero || options.NotFoundCacheDuration > TimeSpan.Zero;

    /// <summary>Stores Found/NotFound results; failures and disabled durations are skipped.</summary>
    public void Set<T>(
        string source, string operation, string id,
        RegistryResult<T> result, TimeSpan foundDuration, TimeSpan notFoundDuration)
    {
        var duration = result switch
        {
            RegistryResult<T>.Found => foundDuration,
            RegistryResult<T>.NotFound => notFoundDuration,
            _ => TimeSpan.Zero,
        };
        if (duration <= TimeSpan.Zero)
        {
            return;
        }

        var entry = result switch
        {
            RegistryResult<T>.Found f => new CachedEntry(false, f.Value),
            RegistryResult<T>.NotFound => new CachedEntry(true, null),
            _ => null,
        };
        if (entry is null)
        {
            return;
        }

        cache.Set(Key(source, operation, id), entry, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = duration,
            Size = 1,
        });
    }

    private static string Key(string source, string operation, string id)
        => $"{KeyPrefix}:{source}:{operation}:{id}";

    private sealed record CachedEntry(bool NotFound, object? Value);
}
