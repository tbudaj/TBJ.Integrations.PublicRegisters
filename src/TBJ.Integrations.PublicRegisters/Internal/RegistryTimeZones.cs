namespace TBJ.Integrations.PublicRegisters.Internal;

/// <summary>
/// Shared Europe/Warsaw timezone resolution. Polish registers interpret
/// calendar days in the local timezone, so "today" must not depend on the
/// machine timezone. Falls back to the Windows id on platforms without IANA
/// names.
/// </summary>
internal static class RegistryTimeZones
{
    private static readonly TimeZoneInfo WarsawZone = ResolveWarsaw();

    /// <summary>Europe/Warsaw (or the Windows equivalent).</summary>
    internal static TimeZoneInfo Warsaw => WarsawZone;

    /// <summary>Current calendar date in Europe/Warsaw.</summary>
    internal static DateOnly Today(TimeProvider time)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), WarsawZone).DateTime);

    private static TimeZoneInfo ResolveWarsaw()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Central European Standard Time");
        }
    }
}
