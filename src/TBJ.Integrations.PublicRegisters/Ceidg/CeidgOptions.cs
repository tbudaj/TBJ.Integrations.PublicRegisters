using TBJ.Integrations.PublicRegisters.Internal;

namespace TBJ.Integrations.PublicRegisters.Ceidg;

/// <summary>Options for the CEIDG v3 client (biznes.gov.pl open data API).</summary>
public sealed class CeidgOptions : RegistrySourceOptions
{
    /// <summary>Creates options defaulting to the production CEIDG API.</summary>
    public CeidgOptions()
        : base(ProductionBaseUrl)
    {
    }

    /// <summary>CEIDG API v3 production base URL.</summary>
    public const string ProductionBaseUrl = "https://dane.biznes.gov.pl/api/ceidg/v3/";

    /// <summary>CEIDG API v3 test base URL.</summary>
    public const string TestBaseUrl = "https://test-dane.biznes.gov.pl/api/ceidg/v3/";

    /// <summary>Bearer JWT token — required; empty means the client reports <c>not_configured</c>.</summary>
    public string ApiToken { get; set; } = string.Empty;

    /// <summary>Requests allowed per 3-minute sliding window (API limit: 50; default stays below).</summary>
    public int RequestsPer3Minutes { get; set; } = 45;

    /// <summary>Requests allowed per 1-hour sliding window (API limit: 1000; default stays below).</summary>
    public int RequestsPerHour { get; set; } = 900;
}
