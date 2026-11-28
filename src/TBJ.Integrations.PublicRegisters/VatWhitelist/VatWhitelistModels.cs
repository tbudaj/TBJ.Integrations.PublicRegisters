using System.Text.Json.Serialization;

namespace TBJ.Integrations.PublicRegisters.VatWhitelist;

/// <summary>VAT registration status reported by the whitelist (<c>statusVat</c>).</summary>
public enum VatWhitelistVatStatus
{
    /// <summary>Czynny — active VAT taxpayer.</summary>
    Active,

    /// <summary>Zwolniony — exempt VAT taxpayer.</summary>
    Exempt,

    /// <summary>Niezarejestrowany — not registered as a VAT taxpayer.</summary>
    NotRegistered,

    /// <summary>Value not recognised — see the raw payload.</summary>
    Unknown,
}

/// <summary>Person/company block inside a whitelist subject (representative, clerk, partner).</summary>
public sealed record VatWhitelistPerson
{
    /// <summary>Company name when the person acts for a company.</summary>
    public string? CompanyName { get; init; }

    /// <summary>First name — personal data; never logged.</summary>
    public string? FirstName { get; init; }

    /// <summary>Last name — personal data; never logged.</summary>
    public string? LastName { get; init; }

    /// <summary>PESEL — personal data; never logged.</summary>
    public string? Pesel { get; init; }

    /// <summary>NIP of the person/company, when filed.</summary>
    public string? Nip { get; init; }
}

/// <summary>
/// A VAT-whitelist subject (podmiot z białej listy): identity, addresses,
/// representatives, account numbers and VAT-registration lifecycle dates.
/// Address fields are one-line strings as returned by MF — parse them at the
/// application boundary. All person-identifying fields are personal data.
/// </summary>
public sealed record VatWhitelistSubject
{
    /// <summary>Registered name.</summary>
    public string? Name { get; init; }

    /// <summary>NIP (10 digits).</summary>
    public string? Nip { get; init; }

    /// <summary>REGON (9 or 14 digits).</summary>
    public string? Regon { get; init; }

    /// <summary>PESEL — personal data; never logged.</summary>
    public string? Pesel { get; init; }

    /// <summary>KRS number (10 digits) when the subject is a court-registered entity.</summary>
    public string? Krs { get; init; }

    /// <summary>VAT registration status.</summary>
    public VatWhitelistVatStatus StatusVat { get; init; }

    /// <summary>Residence address, one line as returned by MF.</summary>
    public string? ResidenceAddress { get; init; }

    /// <summary>Business address, one line as returned by MF.</summary>
    public string? WorkingAddress { get; init; }

    /// <summary>Representatives (osoby reprezentujące).</summary>
    public IReadOnlyList<VatWhitelistPerson> Representatives { get; init; } = [];

    /// <summary>Authorized clerks (osoby uprawnione do wystawiania faktur).</summary>
    public IReadOnlyList<VatWhitelistPerson> AuthorizedClerks { get; init; } = [];

    /// <summary>Partners (wspólnicy).</summary>
    public IReadOnlyList<VatWhitelistPerson> Partners { get; init; } = [];

    /// <summary>Legal registration date.</summary>
    public DateOnly? RegistrationLegalDate { get; init; }

    /// <summary>Date of registration denial.</summary>
    public DateOnly? RegistrationDenialDate { get; init; }

    /// <summary>Basis of registration denial.</summary>
    public string? RegistrationDenialBasis { get; init; }

    /// <summary>Restoration date.</summary>
    public DateOnly? RestorationDate { get; init; }

    /// <summary>Basis of restoration.</summary>
    public string? RestorationBasis { get; init; }

    /// <summary>Removal date.</summary>
    public DateOnly? RemovalDate { get; init; }

    /// <summary>Small-taxpayer exemption date.</summary>
    public DateOnly? ExemptionSmeDate { get; init; }

    /// <summary>Basis of removal.</summary>
    public string? RemovalBasis { get; init; }

    /// <summary>Bank account numbers assigned to the subject.</summary>
    public IReadOnlyList<string> AccountNumbers { get; init; } = [];

    /// <summary>Whether the subject uses virtual accounts.</summary>
    public bool HasVirtualAccounts { get; init; }
}

/// <summary>One entry of a batch search result: identifier → subjects or error.</summary>
public sealed record VatWhitelistSearchEntry
{
    /// <summary>The queried identifier (NIP/REGON/account as sent).</summary>
    public required string Identifier { get; init; }

    /// <summary>Matching subjects; empty when the identifier is not on the whitelist.</summary>
    public IReadOnlyList<VatWhitelistSubject> Subjects { get; init; } = [];

    /// <summary>Per-identifier error reported by MF, when present.</summary>
    public string? Error { get; init; }
}

/// <summary>Result of an account-assignment check (TAK/NIE).</summary>
public sealed record VatWhitelistCheckResult
{
    /// <summary>True when the account is assigned to the queried active subject.</summary>
    public required bool AccountAssigned { get; init; }

    /// <summary>MF request identifier.</summary>
    public string? RequestId { get; init; }

    /// <summary>MF response timestamp (dd-MM-yyyy HH:mm:ss).</summary>
    public string? RequestDateTime { get; init; }
}

/// <summary>Status codes of the WL2 status API (api2).</summary>
public enum VatWhitelistStatusCode
{
    /// <summary>B — subject not present in the VAT register.</summary>
    NotInRegister,

    /// <summary>N — subject not registered as a VAT taxpayer.</summary>
    NotRegistered,

    /// <summary>C — active VAT taxpayer (czynny).</summary>
    Active,

    /// <summary>Z — exempt VAT taxpayer (zwolniony).</summary>
    Exempt,

    /// <summary>I — invalid tax-identification number in the query.</summary>
    InvalidQuery,

    /// <summary>D — requested date outside the allowed range.</summary>
    DateOutOfRange,

    /// <summary>X — service inactive.</summary>
    ServiceInactive,

    /// <summary>Unrecognised code.</summary>
    Unknown,
}

/// <summary>WL2 status answer for a NIP (always answered, incl. negative statuses).</summary>
public sealed record VatWhitelistStatus
{
    /// <summary>NIP queried.</summary>
    public required string Nip { get; init; }

    /// <summary>Human-readable status description (Polish source text).</summary>
    public string? Status { get; init; }

    /// <summary>Machine status code.</summary>
    public VatWhitelistStatusCode StatusCode { get; init; }

    /// <summary>VAT status (Czynny/Zwolniony/Niezarejestrowany) when applicable.</summary>
    public string? StatusVat { get; init; }

    /// <summary>Requested date (dd-MM-yyyy).</summary>
    public string? RequestedDate { get; init; }

    /// <summary>Response timestamp (dd-MM-yyyy HH:mm:ss).</summary>
    public string? ResponseDateTime { get; init; }

    /// <summary>MF request identifier.</summary>
    public string? RequestId { get; init; }
}

// ---- Wire DTOs ----

internal sealed class WlSearchResponse
{
    [JsonPropertyName("result")] public WlSearchResult? Result { get; set; }
}

internal sealed class WlSearchResult
{
    [JsonPropertyName("subject")] public WlSubjectDto? Subject { get; set; }
    [JsonPropertyName("entries")] public List<WlEntryDto>? Entries { get; set; }
    [JsonPropertyName("requestDateTime")] public string? RequestDateTime { get; set; }
    [JsonPropertyName("requestId")] public string? RequestId { get; set; }
}

internal sealed class WlEntryDto
{
    [JsonPropertyName("identifier")] public string? Identifier { get; set; }
    [JsonPropertyName("subjects")] public List<WlSubjectDto>? Subjects { get; set; }
    [JsonPropertyName("error")] public WlEntryErrorDto? Error { get; set; }
}

/// <summary>Per-entry MF error object inside a batch search result.</summary>
internal sealed class WlEntryErrorDto
{
    [JsonPropertyName("message")] public string? Message { get; set; }
    [JsonPropertyName("code")] public string? Code { get; set; }
}

internal sealed class WlSubjectDto
{
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("nip")] public string? Nip { get; set; }
    [JsonPropertyName("statusVat")] public string? StatusVat { get; set; }
    [JsonPropertyName("regon")] public string? Regon { get; set; }
    [JsonPropertyName("pesel")] public string? Pesel { get; set; }
    [JsonPropertyName("krs")] public string? Krs { get; set; }
    [JsonPropertyName("residenceAddress")] public string? ResidenceAddress { get; set; }
    [JsonPropertyName("workingAddress")] public string? WorkingAddress { get; set; }
    [JsonPropertyName("representatives")] public List<WlPersonDto>? Representatives { get; set; }
    [JsonPropertyName("authorizedClerks")] public List<WlPersonDto>? AuthorizedClerks { get; set; }
    [JsonPropertyName("partners")] public List<WlPersonDto>? Partners { get; set; }
    [JsonPropertyName("registrationLegalDate")] public DateOnly? RegistrationLegalDate { get; set; }
    [JsonPropertyName("registrationDenialDate")] public DateOnly? RegistrationDenialDate { get; set; }
    [JsonPropertyName("registrationDenialBasis")] public string? RegistrationDenialBasis { get; set; }
    [JsonPropertyName("restorationDate")] public DateOnly? RestorationDate { get; set; }
    [JsonPropertyName("restorationBasis")] public string? RestorationBasis { get; set; }
    [JsonPropertyName("removalDate")] public DateOnly? RemovalDate { get; set; }
    [JsonPropertyName("exemptionSmeDate")] public DateOnly? ExemptionSmeDate { get; set; }
    [JsonPropertyName("removalBasis")] public string? RemovalBasis { get; set; }
    [JsonPropertyName("accountNumbers")] public List<string>? AccountNumbers { get; set; }
    [JsonPropertyName("hasVirtualAccounts")] public bool HasVirtualAccounts { get; set; }
}

internal sealed class WlPersonDto
{
    [JsonPropertyName("companyName")] public string? CompanyName { get; set; }
    [JsonPropertyName("firstName")] public string? FirstName { get; set; }
    [JsonPropertyName("lastName")] public string? LastName { get; set; }
    [JsonPropertyName("pesel")] public string? Pesel { get; set; }
    [JsonPropertyName("nip")] public string? Nip { get; set; }
}

internal sealed class WlCheckResponse
{
    [JsonPropertyName("result")] public WlCheckResult? Result { get; set; }
}

internal sealed class WlCheckResult
{
    [JsonPropertyName("accountAssigned")] public string? AccountAssigned { get; set; }
    [JsonPropertyName("requestDateTime")] public string? RequestDateTime { get; set; }
    [JsonPropertyName("requestId")] public string? RequestId { get; set; }
}

internal sealed class Wl2StatusResponse
{
    [JsonPropertyName("result")] public Wl2StatusResult? Result { get; set; }
}

internal sealed class Wl2StatusResult
{
    [JsonPropertyName("subject")] public Wl2SubjectDto? Subject { get; set; }
}

internal sealed class Wl2SubjectDto
{
    [JsonPropertyName("nip")] public string? Nip { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("statusCode")] public string? StatusCode { get; set; }
    [JsonPropertyName("statusVat")] public string? StatusVat { get; set; }
    [JsonPropertyName("requestedDate")] public string? RequestedDate { get; set; }
    [JsonPropertyName("responseDateTime")] public string? ResponseDateTime { get; set; }
    [JsonPropertyName("requestId")] public string? RequestId { get; set; }
}

internal sealed class WlErrorResponse
{
    [JsonPropertyName("message")] public string? Message { get; set; }
    [JsonPropertyName("code")] public string? Code { get; set; }
}
