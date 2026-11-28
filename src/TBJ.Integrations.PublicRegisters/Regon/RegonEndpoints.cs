namespace TBJ.Integrations.PublicRegisters.Regon;

/// <summary>REGON (GUS BIR) endpoint constants.</summary>
public static class RegonEndpoints
{
    /// <summary>Production BIR service URL.</summary>
    public const string Production = "https://wyszukiwarkaregon.stat.gov.pl/wsBIR/UslugaBIRzewnPubl.svc";

    /// <summary>Test BIR service URL.</summary>
    public const string Test = "https://wyszukiwarkaregontest.stat.gov.pl/wsBIR/UslugaBIRzewnPubl.svc";

    /// <summary>Public API key accepted by the GUS test environment.</summary>
    public const string TestApiKey = "abcde12345abcde12345";
}
