using TBJ.Integrations.PublicRegisters.Internal;

namespace TBJ.Integrations.PublicRegisters.VatWhitelist;

/// <summary>Options for the VAT whitelist (biała lista) MF client, incl. WL2 status API.</summary>
public sealed class VatWhitelistOptions : RegistrySourceOptions
{
    /// <summary>Creates options defaulting to the production MF API.</summary>
    public VatWhitelistOptions()
        : base(ProductionBaseUrl)
    {
    }

    /// <summary>MF VAT whitelist production API base URL.</summary>
    public const string ProductionBaseUrl = "https://wykazpodatnikowvat.mf.gov.pl/api/";

    /// <summary>MF VAT whitelist test API base URL.</summary>
    public const string TestBaseUrl = "https://wykazpodatnikowvat-test.mf.gov.pl/api/";

    /// <summary>
    /// Local daily budget of <em>search</em> queries. The production API limits
    /// ~100 search queries per day per IP; check and WL2 status calls do not
    /// consume the budget. The default stays below the limit for headroom.
    /// </summary>
    public int SearchRequestsPerDay { get; set; } = 90;

    /// <summary>Resolves the WL2 base URL from <see cref="RegistrySourceOptions.BaseUrl"/> (api → api2).</summary>
    internal string ResolveWl2BaseUrl()
    {
        var trimmed = BaseUrl.TrimEnd('/');
        return trimmed.EndsWith("/api", StringComparison.OrdinalIgnoreCase)
            ? trimmed[..^4] + "/api2/"
            : trimmed + "/api2/";
    }
}
