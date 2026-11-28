using System.Diagnostics;

namespace TBJ.Integrations.PublicRegisters.Diagnostics;

/// <summary>
/// Activity source for the TBJ.Integrations.PublicRegisters library (OpenTelemetry
/// traces). One activity per logical client call, named
/// <c>{source}.{operation}</c>, tagged with the same closed <c>source</c>,
/// <c>operation</c>, <c>outcome</c> and <c>status</c> values as the duration
/// histogram — no identifiers. Consumers subscribe via
/// <c>TracerProviderBuilder.AddPublicRegistersInstrumentation()</c>.
/// </summary>
public static class PublicRegistersTelemetry
{
    /// <summary>Activity source name — identical to the meter name (one telemetry name per library).</summary>
    public const string ActivitySourceName = PublicRegistersMetrics.MeterName;

    /// <summary>Activity source for all library spans.</summary>
    internal static readonly ActivitySource Source = new(ActivitySourceName);
}
