namespace TBJ.Integrations.PublicRegisters.Krs;

/// <summary>KRS open API endpoint paths (relative to the options <c>BaseUrl</c>).</summary>
public static class KrsEndpoints
{
    /// <summary>Current extract (odpis aktualny). {krs} = 10-digit number, {register} = P|S.</summary>
    public const string OdpisAktualny = "krs/OdpisAktualny/{0}?rejestr={1}&format=json";

    /// <summary>Full extract with history (odpis pełny).</summary>
    public const string OdpisPelny = "krs/OdpisPelny/{0}?rejestr={1}&format=json";

    /// <summary>Daily bulletin of changed entities: {date} = yyyy-MM-dd.</summary>
    public const string Biuletyn = "Krs/Biuletyn/{0}";

    /// <summary>Hourly bulletin: {date} = yyyy-MM-dd, hours = two-digit HH.</summary>
    public const string BiuletynGodzinowy = "Krs/BiuletynGodzinowy/{0}?godzinaOd={1}&godzinaDo={2}";
}
