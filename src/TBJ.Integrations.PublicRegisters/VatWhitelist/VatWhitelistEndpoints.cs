namespace TBJ.Integrations.PublicRegisters.VatWhitelist;

/// <summary>VAT whitelist endpoint paths (relative to the options base URL).</summary>
public static class VatWhitelistEndpoints
{
    /// <summary>Single-entity search by NIP.</summary>
    public const string SearchByNip = "search/nip/{0}";

    /// <summary>Single-entity search by REGON.</summary>
    public const string SearchByRegon = "search/regon/{0}";

    /// <summary>Single-entity search by bank account number.</summary>
    public const string SearchByBankAccount = "search/bank-account/{0}";

    /// <summary>Batch search by comma-separated NIPs (max 30).</summary>
    public const string SearchByNips = "search/nips/{0}";

    /// <summary>Batch search by comma-separated REGONs (max 30).</summary>
    public const string SearchByRegons = "search/regons/{0}";

    /// <summary>Batch search by comma-separated bank accounts (max 30).</summary>
    public const string SearchByBankAccounts = "search/bank-accounts/{0}";

    /// <summary>Account-assignment check by NIP.</summary>
    public const string CheckByNip = "check/nip/{0}/bank-account/{1}";

    /// <summary>Account-assignment check by REGON.</summary>
    public const string CheckByRegon = "check/regon/{0}/bank-account/{1}";

    /// <summary>WL2 status by NIP — relative to the api2 base URL.</summary>
    public const string Wl2StatusByNip = "status/nip/{0}";
}
