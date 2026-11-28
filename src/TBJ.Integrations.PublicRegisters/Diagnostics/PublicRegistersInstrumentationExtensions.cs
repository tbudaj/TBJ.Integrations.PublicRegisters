using System.Diagnostics;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace TBJ.Integrations.PublicRegisters.Diagnostics;

/// <summary>
/// OpenTelemetry wiring for the TBJ.Integrations.PublicRegisters library:
/// subscribes the library meter and activity source to the consumer's
/// providers. Mirrors the ServiceBroker convention.
/// </summary>
public static class PublicRegistersInstrumentationExtensions
{
    /// <summary>Adds the library meter to the metrics provider.</summary>
    public static MeterProviderBuilder AddPublicRegistersInstrumentation(this MeterProviderBuilder builder)
        => builder.AddMeter(PublicRegistersMetrics.MeterName);

    /// <summary>Adds the library activity source to the tracer provider.</summary>
    public static TracerProviderBuilder AddPublicRegistersInstrumentation(this TracerProviderBuilder builder)
        => builder.AddSource(PublicRegistersTelemetry.ActivitySourceName);

}
