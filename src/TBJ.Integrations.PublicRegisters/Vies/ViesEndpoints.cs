namespace TBJ.Integrations.PublicRegisters.Vies;

/// <summary>VIES REST endpoint paths (relative to the options <c>BaseUrl</c>).</summary>
public static class ViesEndpoints
{
    /// <summary>Production VAT-number check.</summary>
    public const string CheckVatNumber = "check-vat-number";

    /// <summary>Test-service VAT-number check (same host, separate operation).</summary>
    public const string CheckVatTestService = "check-vat-test-service";

    /// <summary>Service/country availability status.</summary>
    public const string CheckStatus = "check-status";
}
