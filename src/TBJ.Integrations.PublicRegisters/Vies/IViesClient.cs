using System.Text.Json.Serialization;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.Vies;

/// <summary>
/// Client for the VIES REST API (EU VAT number validation).
/// </summary>
public interface IViesClient
{
    /// <summary>
    /// Checks an EU VAT number. A structurally valid but unregistered number
    /// yields <see cref="RegistryResult{T}.NotFound"/>; transport/service
    /// failures yield <see cref="RegistryResult{T}.Failed"/>.
    /// </summary>
    /// <param name="number">VAT number to check (country code + national number).</param>
    /// <param name="requester">Optional requester VAT number enabling trader-field matching.</param>
    /// <param name="ct">Caller cancellation token.</param>
    Task<RegistryResult<ViesCheckResult>> CheckVatNumberAsync(
        EuVatNumber number, EuVatNumber? requester = null, CancellationToken ct = default);

    /// <summary>Returns VIES service and per-country availability.</summary>
    Task<RegistryResult<ViesServiceStatus>> GetStatusAsync(CancellationToken ct = default);
}

// ---- Wire DTOs (internal) ----

internal sealed class ViesCheckResponse
{
    [JsonPropertyName("countryCode")] public string? CountryCode { get; set; }
    [JsonPropertyName("vatNumber")] public string? VatNumber { get; set; }
    [JsonPropertyName("requestDate")] public DateTimeOffset RequestDate { get; set; }
    [JsonPropertyName("valid")] public bool Valid { get; set; }
    [JsonPropertyName("requestIdentifier")] public string? RequestIdentifier { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("address")] public string? Address { get; set; }
    [JsonPropertyName("traderName")] public string? TraderName { get; set; }
    [JsonPropertyName("traderStreet")] public string? TraderStreet { get; set; }
    [JsonPropertyName("traderPostalCode")] public string? TraderPostalCode { get; set; }
    [JsonPropertyName("traderCity")] public string? TraderCity { get; set; }
    [JsonPropertyName("traderCompanyType")] public string? TraderCompanyType { get; set; }
    [JsonPropertyName("traderNameMatch")] public string? TraderNameMatch { get; set; }
    [JsonPropertyName("traderStreetMatch")] public string? TraderStreetMatch { get; set; }
    [JsonPropertyName("traderPostalCodeMatch")] public string? TraderPostalCodeMatch { get; set; }
    [JsonPropertyName("traderCityMatch")] public string? TraderCityMatch { get; set; }
    [JsonPropertyName("traderCompanyTypeMatch")] public string? TraderCompanyTypeMatch { get; set; }
    [JsonPropertyName("userError")] public string? UserError { get; set; }

    /// <summary>Present on service-level failures: <c>{"actionSucceed":false,"errorWrappers":[{"error":"…"}]}</c>.</summary>
    [JsonPropertyName("actionSucceed")] public bool? ActionSucceed { get; set; }
    [JsonPropertyName("errorWrappers")] public List<ViesErrorWrapper>? ErrorWrappers { get; set; }

    internal sealed class ViesErrorWrapper
    {
        [JsonPropertyName("error")] public string? Error { get; set; }
    }
}

internal sealed class ViesStatusResponse
{
    [JsonPropertyName("vow")] public VowStatus? Vow { get; set; }
    [JsonPropertyName("countries")] public List<CountryStatusDto>? Countries { get; set; }

    internal sealed class VowStatus
    {
        [JsonPropertyName("available")] public bool Available { get; set; }
    }

    internal sealed class CountryStatusDto
    {
        [JsonPropertyName("countryCode")] public string? CountryCode { get; set; }
        [JsonPropertyName("availability")] public string? Availability { get; set; }
    }
}
