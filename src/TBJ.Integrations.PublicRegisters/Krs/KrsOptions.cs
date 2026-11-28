using TBJ.Integrations.PublicRegisters.Internal;

namespace TBJ.Integrations.PublicRegisters.Krs;

/// <summary>Options for the KRS (National Court Register) open API client.</summary>
public sealed class KrsOptions : RegistrySourceOptions
{
    /// <summary>Creates options defaulting to the production KRS API.</summary>
    public KrsOptions()
        : base(ProductionBaseUrl)
    {
    }

    /// <summary>KRS open API production base URL.</summary>
    public const string ProductionBaseUrl = "https://api-krs.ms.gov.pl/api/";

    /// <summary>
    /// Minimum interval between consecutive HTTP requests to the KRS API.
    /// The API asks callers to be sparing; one request per second is the default.
    /// </summary>
    public TimeSpan MinRequestInterval { get; set; } = TimeSpan.FromSeconds(1);
}
