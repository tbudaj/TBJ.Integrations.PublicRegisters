using Microsoft.Extensions.Logging;

namespace TBJ.Integrations.PublicRegisters.Diagnostics;

/// <summary>
/// Log categories for the library — uniform format
/// <c>TBJ.Integrations.PublicRegisters.{TypeName}</c> (type name without namespace),
/// independent of the package assembly's namespace layout. The library never uses
/// <c>ILogger&lt;T&gt;</c>; loggers are created through
/// <see cref="CreateLogger"/>.
/// </summary>
internal static class PublicRegistersLogCategories
{
    /// <summary>Creates a logger named <c>TBJ.Integrations.PublicRegisters.{type.Name}</c>.</summary>
    internal static ILogger CreateLogger(ILoggerFactory loggerFactory, Type type)
        => loggerFactory.CreateLogger($"{PublicRegistersMetrics.MeterName}.{type.Name}");
}
