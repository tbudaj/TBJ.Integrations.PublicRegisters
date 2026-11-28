using System.Diagnostics;
using Microsoft.Extensions.Logging;
using TBJ.Integrations.PublicRegisters.Diagnostics;
using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.Internal;

/// <summary>
/// Wraps one logical client call: opens an Activity
/// (<c>{source}.{operation}</c>), times it, records the duration histogram
/// with closed <c>source</c>/<c>operation</c>/<c>outcome</c>/<c>status</c> tags,
/// and logs the outcome at a level matching its severity. Only closed-set
/// values (source, operation, error kind/code) are logged — never identifiers
/// or response data.
/// </summary>
internal static class RegistryCall
{
    internal static async Task<RegistryResult<T>> RunAsync<T>(
        string source, string operation, ILogger logger,
        Func<Task<RegistryResult<T>>> core)
    {
        var started = Stopwatch.GetTimestamp();
        using var activity = PublicRegistersTelemetry.Source.StartActivity($"{source}.{operation}");
        activity?.SetTag("publicregisters.source", source);
        activity?.SetTag("publicregisters.operation", operation);

        var result = await core().ConfigureAwait(false);

        var elapsed = Stopwatch.GetElapsedTime(started).TotalSeconds;
        var tags = new TagList
        {
            { "source", source },
            { "operation", operation },
            { "outcome", RegistryErrors.OutcomeTag(result) },
            { "status", RegistryErrors.StatusTag(result) },
        };
        PublicRegistersMetrics.RequestDuration.Record(elapsed, tags);
        activity?.SetTag("publicregisters.outcome", RegistryErrors.OutcomeTag(result));
        activity?.SetTag("publicregisters.status", RegistryErrors.StatusTag(result));

        if (result is RegistryResult<T>.Failed { Error: { } error })
        {
            LogFailure(logger, source, operation, error);
        }

        return result;
    }

    /// <summary>
    /// Outcome log levels: rejected credentials and unparseable responses warn
    /// (likely auth or contract problems); upstream throttling is informational.
    /// Local budget exhaustion is logged by the owning client and skipped here.
    /// </summary>
    private static void LogFailure(ILogger logger, string source, string operation, RegistryError error)
    {
        if (error.Kind == RegistryErrorKind.RateLimited && error.Code == "budget")
        {
            return;
        }

        switch (error.Kind)
        {
            case RegistryErrorKind.Unauthorized:
                logger.LogWarning(
                    "Public register {Source}.{Operation} rejected the credentials ({ErrorCode}).",
                    source, operation, error.Code);
                break;
            case RegistryErrorKind.InvalidResponse:
                logger.LogWarning(
                    "Public register {Source}.{Operation} returned an unparseable response ({ErrorCode}); the upstream contract may have changed.",
                    source, operation, error.Code);
                break;
            case RegistryErrorKind.RateLimited:
                logger.LogInformation(
                    "Public register {Source}.{Operation} was throttled upstream ({ErrorCode}).",
                    source, operation, error.Code);
                break;
        }
    }

    /// <summary>Records a cache hit (no request duration is emitted).</summary>
    internal static void RecordCacheHit(string source)
        => PublicRegistersMetrics.CacheHits.Add(1, new KeyValuePair<string, object?>("source", source));
}
