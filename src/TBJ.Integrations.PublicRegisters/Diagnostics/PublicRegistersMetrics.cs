using System.Diagnostics.Metrics;

namespace TBJ.Integrations.PublicRegisters.Diagnostics;

/// <summary>
/// Static instrumentation (System.Diagnostics.Metrics) for the
/// TBJ.Integrations.PublicRegisters library. Consumers subscribe the meter via
/// <c>MeterProviderBuilder.AddPublicRegistersInstrumentation()</c>.
///
/// Telemetry rules: timed operations are recorded only as histograms
/// (UCUM unit "s") with <c>outcome</c> (success|error) and <c>status</c>
/// tags; call/error counts derive from the histogram <c>_count</c>.
/// Counters exist only for events without duration. All tag values come from
/// closed sets — no personal data, no identifiers, no URLs.
/// </summary>
public static class PublicRegistersMetrics
{
    /// <summary>Public, constant meter name — used by consumers in <c>.AddMeter(...)</c>.</summary>
    public const string MeterName = "TBJ.Integrations.PublicRegisters";

    private static readonly Meter PublicRegistersMeter = new(MeterName, "1.0.0");

    private static readonly InstrumentAdvice<double> RequestDurationBuckets = new()
    {
        HistogramBucketBoundaries = [0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 20, 30, 60]
    };

    /// <summary>
    /// Duration of registry calls end-to-end. Tags: <c>source</c>
    /// (regon|ceidg|vat_whitelist|krs|vies), <c>operation</c> (closed set per source),
    /// <c>outcome</c> (success|error — not-found counts as success), <c>status</c>
    /// (found|not_found|not_configured|invalid_input|unauthorized|rate_limited|
    /// timeout|network_error|service_error|invalid_response).
    /// </summary>
    public static readonly Histogram<double> RequestDuration = PublicRegistersMeter.CreateHistogram<double>(
        "publicregisters.request.duration",
        unit: "s",
        description: "Duration of public register lookups (seconds)",
        advice: RequestDurationBuckets
    );

    /// <summary>
    /// Requests rejected by a local request budget (before any HTTP call).
    /// Tags: <c>source</c>.
    /// </summary>
    public static readonly Counter<long> BudgetRejected = PublicRegistersMeter.CreateCounter<long>(
        "publicregisters.budget.rejected",
        unit: "{request}",
        description: "Requests rejected by a local request budget"
    );

    /// <summary>
    /// Result-cache hits. Tags: <c>source</c>.
    /// </summary>
    public static readonly Counter<long> CacheHits = PublicRegistersMeter.CreateCounter<long>(
        "publicregisters.cache.hits",
        unit: "{hit}",
        description: "Result cache hits"
    );

    /// <summary>Snapshot of remaining requests in one budget window.</summary>
    internal readonly record struct BudgetSnapshot(int Remaining, string Source, string Window);

    /// <summary>
    /// Provider of budget-window snapshots — set by the DI registration when
    /// budget singletons are created. Window values: <c>3m</c>|<c>1h</c>|<c>1d</c>.
    /// </summary>
    internal static Func<IEnumerable<BudgetSnapshot>>? BudgetRemainingProvider;

    private static IEnumerable<BudgetSnapshot> BudgetSnapshots()
        => BudgetRemainingProvider?.Invoke() ?? [];

    /// <summary>
    /// Remaining requests per budget window. Tags: <c>source</c>, <c>window</c>.
    /// </summary>
    public static readonly ObservableGauge<int> BudgetRemaining = PublicRegistersMeter.CreateObservableGauge(
        "publicregisters.budget.remaining",
        observeValues: () => BudgetSnapshots().Select(s =>
            new Measurement<int>(s.Remaining,
                new KeyValuePair<string, object?>("source", s.Source),
                new KeyValuePair<string, object?>("window", s.Window))),
        unit: "{request}",
        description: "Remaining requests in local request-budget windows"
    );

    /// <summary>Closed set of <c>source</c> tag values.</summary>
    internal static class Sources
    {
        internal const string Regon = "regon";
        internal const string Ceidg = "ceidg";
        internal const string VatWhitelist = "vat_whitelist";
        internal const string Krs = "krs";
        internal const string Vies = "vies";
    }

    /// <summary>Closed set of <c>outcome</c> tag values.</summary>
    internal static class Outcomes
    {
        internal const string Success = "success";
        internal const string Error = "error";
    }

    /// <summary>Closed set of <c>status</c> tag values.</summary>
    internal static class Statuses
    {
        internal const string Found = "found";
        internal const string NotFound = "not_found";
        internal const string NotConfigured = "not_configured";
        internal const string InvalidInput = "invalid_input";
        internal const string Unauthorized = "unauthorized";
        internal const string RateLimited = "rate_limited";
        internal const string Timeout = "timeout";
        internal const string NetworkError = "network_error";
        internal const string ServiceError = "service_error";
        internal const string InvalidResponse = "invalid_response";
    }
}
