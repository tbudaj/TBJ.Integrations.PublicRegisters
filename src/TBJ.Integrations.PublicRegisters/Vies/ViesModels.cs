using System.Runtime.Serialization;
using System.Text.Json.Serialization;

namespace TBJ.Integrations.PublicRegisters.Vies;

/// <summary>VIES trader-match result for one address/name component.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ViesMatchResult>))]
public enum ViesMatchResult
{
    /// <summary>The component was not processed (no requester data supplied).</summary>
    [EnumMember(Value = "NOT_PROCESSED")]
    NotProcessed,

    /// <summary>The component matched the requester's data.</summary>
    [EnumMember(Value = "MATCH")]
    Match,

    /// <summary>The component did not match the requester's data.</summary>
    [EnumMember(Value = "NO_MATCH")]
    NoMatch,
}

/// <summary>
/// Result of a successful VIES VAT-number check (<c>valid == true</c>).
/// Name/address are the register-held values; trader* fields echo the
/// requester's data together with per-field match results.
/// </summary>
public sealed record ViesCheckResult
{
    /// <summary>Country code echoed by VIES.</summary>
    public required string CountryCode { get; init; }

    /// <summary>VAT number echoed by VIES.</summary>
    public required string VatNumber { get; init; }

    /// <summary>When VIES processed the request.</summary>
    public required DateTimeOffset RequestDate { get; init; }

    /// <summary>VIES request identifier (empty when no requester was supplied).</summary>
    public string? RequestIdentifier { get; init; }

    /// <summary>Registered name (may be "---" when the member state returns none).</summary>
    public string? Name { get; init; }

    /// <summary>Registered address, multi-line as returned by VIES.</summary>
    public string? Address { get; init; }

    /// <summary>Trader name supplied in the request.</summary>
    public string? TraderName { get; init; }

    /// <summary>Trader street supplied in the request.</summary>
    public string? TraderStreet { get; init; }

    /// <summary>Trader postal code supplied in the request.</summary>
    public string? TraderPostalCode { get; init; }

    /// <summary>Trader city supplied in the request.</summary>
    public string? TraderCity { get; init; }

    /// <summary>Trader company type supplied in the request.</summary>
    public string? TraderCompanyType { get; init; }

    /// <summary>Match result for the trader name.</summary>
    public ViesMatchResult TraderNameMatch { get; init; }

    /// <summary>Match result for the trader street.</summary>
    public ViesMatchResult TraderStreetMatch { get; init; }

    /// <summary>Match result for the trader postal code.</summary>
    public ViesMatchResult TraderPostalCodeMatch { get; init; }

    /// <summary>Match result for the trader city.</summary>
    public ViesMatchResult TraderCityMatch { get; init; }

    /// <summary>Match result for the trader company type.</summary>
    public ViesMatchResult TraderCompanyTypeMatch { get; init; }
}

/// <summary>Availability of one member state's VAT register in VIES.</summary>
public sealed record ViesCountryStatus
{
    /// <summary>ISO country code.</summary>
    public required string CountryCode { get; init; }

    /// <summary>Availability as reported by VIES (e.g. "Available", "Unavailable").</summary>
    public required string Availability { get; init; }
}

/// <summary>Overall VIES service status plus per-country availability.</summary>
public sealed record ViesServiceStatus
{
    /// <summary>Whether the VIES validation-of-VAT webservice itself is available.</summary>
    public required bool VowAvailable { get; init; }

    /// <summary>Per-country availability entries.</summary>
    public required IReadOnlyList<ViesCountryStatus> Countries { get; init; }
}
