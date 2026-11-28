namespace TBJ.Integrations.PublicRegisters.Ceidg;

/// <summary>CEIDG API v3 endpoint paths (relative to the options <c>BaseUrl</c>).</summary>
public static class CeidgEndpoints
{
    /// <summary>Company search/list.</summary>
    public const string Companies = "firmy";

    /// <summary>Single-company detail by query (nip/regon/ids).</summary>
    public const string CompanyQuery = "firma";

    /// <summary>Single-company detail by id — {id} placeholder.</summary>
    public const string CompanyById = "firma/{0}";
}
