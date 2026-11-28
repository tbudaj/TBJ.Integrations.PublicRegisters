using TBJ.Integrations.PublicRegisters.Internal;

namespace TBJ.Integrations.PublicRegisters.Regon;

/// <summary>Options for the REGON client (GUS BIR 1.2 SOAP service).</summary>
public sealed class RegonOptions : RegistrySourceOptions
{
    /// <summary>Creates options defaulting to the production BIR service.</summary>
    public RegonOptions()
        : base(ProductionBaseUrl)
    {
    }

    /// <summary>GUS BIR production service URL.</summary>
    public const string ProductionBaseUrl = "https://wyszukiwarkaregon.stat.gov.pl/wsBIR/UslugaBIRzewnPubl.svc";

    /// <summary>GUS BIR test service URL.</summary>
    public const string TestBaseUrl = "https://wyszukiwarkaregontest.stat.gov.pl/wsBIR/UslugaBIRzewnPubl.svc";

    /// <summary>
    /// BIR user key (secret). Empty means the source reports
    /// <c>not_configured</c> without any HTTP call. The test environment
    /// accepts the public key <see cref="RegonEndpoints.TestApiKey"/>.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;
}
