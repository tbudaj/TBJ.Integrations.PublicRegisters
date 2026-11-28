using TBJ.Integrations.PublicRegisters.Internal;

namespace TBJ.Integrations.PublicRegisters.Vies;

/// <summary>Options for the VIES (EU VAT validation) client.</summary>
public sealed class ViesOptions : RegistrySourceOptions
{
    /// <summary>Creates options defaulting to the production VIES API.</summary>
    public ViesOptions()
        : base(ProductionBaseUrl)
    {
    }

    /// <summary>VIES REST API production base URL.</summary>
    public const string ProductionBaseUrl = "https://ec.europa.eu/taxation_customs/vies/rest-api/";

    /// <summary>When true, calls the VIES test service endpoint instead of production.</summary>
    public bool UseTestService { get; set; }
}
