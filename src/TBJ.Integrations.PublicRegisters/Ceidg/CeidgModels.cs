using System.Text.Json.Serialization;

namespace TBJ.Integrations.PublicRegisters.Ceidg;

/// <summary>CEIDG activity status (status polskiej działalności).</summary>
public enum CeidgStatus
{
    /// <summary>AKTYWNY — active.</summary>
    Active,

    /// <summary>ZAWIESZONY — suspended.</summary>
    Suspended,

    /// <summary>WYKRESLONY — removed from the register.</summary>
    Deleted,

    /// <summary>OCZEKUJE_NA_ROZPOCZECIE_DZIALANOSCI — awaiting activity start.</summary>
    PendingStart,

    /// <summary>WYLACZNIE_W_FORMI_SPOLKI — operates only as a civil-law partnership member.</summary>
    CivilCompanyOnly,
}

/// <summary>Address block shared by search hits and company details.</summary>
public sealed record CeidgAddress
{
    /// <summary>Street (ulica).</summary>
    public string? Street { get; init; }

    /// <summary>Building number (budynek).</summary>
    public string? Building { get; init; }

    /// <summary>Unit (lokal).</summary>
    public string? Unit { get; init; }

    /// <summary>City (miasto).</summary>
    public string? City { get; init; }

    /// <summary>Voivodeship (wojewodztwo).</summary>
    public string? Voivodeship { get; init; }

    /// <summary>County (powiat).</summary>
    public string? County { get; init; }

    /// <summary>Commune (gmina).</summary>
    public string? Commune { get; init; }

    /// <summary>Postal code (kod).</summary>
    public string? PostalCode { get; init; }

    /// <summary>Country (kraj).</summary>
    public string? Country { get; init; }

    /// <summary>PO box (skrytkaPocztowa).</summary>
    public string? PostOfficeBox { get; init; }

    /// <summary>Description of an atypical place (opisNietypowegoMiejsca).</summary>
    public string? AtypicalPlace { get; init; }

    /// <summary>Addressee (adresat).</summary>
    public string? Addressee { get; init; }
}

/// <summary>Owner (właściciel) block — contains personal data of a natural person.</summary>
public sealed record CeidgOwner
{
    /// <summary>First name — personal data; never logged.</summary>
    public string? FirstName { get; init; }

    /// <summary>Last name — personal data; never logged.</summary>
    public string? LastName { get; init; }

    /// <summary>NIP when filed.</summary>
    public string? Nip { get; init; }

    /// <summary>NIP revoked flag date info (nipUchylony).</summary>
    public string? NipRevoked { get; init; }

    /// <summary>NIP invalidated info (nipUniewazniony).</summary>
    public string? NipInvalidated { get; init; }

    /// <summary>REGON when filed.</summary>
    public string? Regon { get; init; }
}

/// <summary>A company hit from the /firmy search.</summary>
public sealed record CeidgCompanySummary
{
    /// <summary>CEIDG record id (GUID).</summary>
    public required string Id { get; init; }

    /// <summary>Full registered name.</summary>
    public string? Name { get; init; }

    /// <summary>Activity status.</summary>
    public CeidgStatus Status { get; init; }

    /// <summary>Activity start date.</summary>
    public DateOnly? StartDate { get; init; }

    /// <summary>Direct link to the record detail.</summary>
    public string? Link { get; init; }

    /// <summary>Business address.</summary>
    public CeidgAddress? Address { get; init; }

    /// <summary>Owner block (personal data).</summary>
    public CeidgOwner? Owner { get; init; }
}

/// <summary>Pagination links of a /firmy response.</summary>
public sealed record CeidgPageLinks
{
    /// <summary>Next page URL.</summary>
    public string? Next { get; init; }

    /// <summary>Previous page URL.</summary>
    public string? Prev { get; init; }

    /// <summary>Current page URL.</summary>
    public string? Self { get; init; }

    /// <summary>First page URL.</summary>
    public string? First { get; init; }

    /// <summary>Last page URL.</summary>
    public string? Last { get; init; }
}

/// <summary>One page of /firmy results.</summary>
public sealed record CeidgSearchResult
{
    /// <summary>Company hits on this page.</summary>
    public required IReadOnlyList<CeidgCompanySummary> Companies { get; init; }

    /// <summary>Total number of matching records.</summary>
    public int? Count { get; init; }

    /// <summary>Pagination links.</summary>
    public CeidgPageLinks? Links { get; init; }
}

/// <summary>PKD code entry.</summary>
public sealed record CeidgPkd
{
    /// <summary>PKD code symbol.</summary>
    public string? Code { get; init; }

    /// <summary>PKD code name.</summary>
    public string? Name { get; init; }
}

/// <summary>Ban/prohibition entry (zakaz).</summary>
public sealed record CeidgBan
{
    /// <summary>Ban type.</summary>
    public string? Type { get; init; }

    /// <summary>Ban description.</summary>
    public string? Description { get; init; }

    /// <summary>Period of the ban.</summary>
    public string? Period { get; init; }

    /// <summary>Issue date of the ruling.</summary>
    public string? IssueDate { get; init; }

    /// <summary>Finality date of the ruling.</summary>
    public string? FinalityDate { get; init; }
}

/// <summary>Bankruptcy/insolvency information entry.</summary>
public sealed record CeidgInsolvency
{
    /// <summary>Kind of information.</summary>
    public string? Kind { get; init; }

    /// <summary>Ruling/proceeding start date.</summary>
    public string? RulingDate { get; init; }

    /// <summary>Trustee first name — personal data.</summary>
    public string? TrusteeFirstName { get; init; }

    /// <summary>Trustee last name — personal data.</summary>
    public string? TrusteeLastName { get; init; }
}

/// <summary>
/// Full company detail from /firma — the richest CEIDG record. Contact fields
/// (phone, e-mail, website) of a sole trader are personal data; never log them.
/// </summary>
public sealed record CeidgCompany
{
    /// <summary>CEIDG record id.</summary>
    public required string Id { get; init; }

    /// <summary>Full registered name.</summary>
    public string? Name { get; init; }

    /// <summary>Activity status.</summary>
    public CeidgStatus Status { get; init; }

    /// <summary>Numeric status id (numerStatusu).</summary>
    public string? StatusNumber { get; init; }

    /// <summary>Activity start date.</summary>
    public DateOnly? StartDate { get; init; }

    /// <summary>Suspension date.</summary>
    public DateOnly? SuspensionDate { get; init; }

    /// <summary>Termination date.</summary>
    public DateOnly? EndDate { get; init; }

    /// <summary>Removal date.</summary>
    public DateOnly? RemovalDate { get; init; }

    /// <summary>Resumption date.</summary>
    public DateOnly? ResumptionDate { get; init; }

    /// <summary>Owner block (personal data).</summary>
    public CeidgOwner? Owner { get; init; }

    /// <summary>Business address.</summary>
    public CeidgAddress? Address { get; init; }

    /// <summary>Correspondence address (same shape as the business address).</summary>
    public CeidgAddress? CorrespondenceAddress { get; init; }

    /// <summary>Additional activity addresses.</summary>
    public IReadOnlyList<CeidgAddress> AdditionalAddresses { get; init; } = [];

    /// <summary>Phone — personal data of a sole trader; never logged.</summary>
    public string? Phone { get; init; }

    /// <summary>E-mail — personal data; never logged.</summary>
    public string? Email { get; init; }

    /// <summary>Website — personal data of a sole trader; never logged.</summary>
    public string? Website { get; init; }

    /// <summary>Electronic-delivery address.</summary>
    public string? ElectronicDeliveryAddress { get; init; }

    /// <summary>Other contact form.</summary>
    public string? OtherContactForm { get; init; }

    /// <summary>Small-community property flag (0/1/2).</summary>
    public string? JointPropertyFlag { get; init; }

    /// <summary>Date the small-community property ended.</summary>
    public string? JointPropertyEndDate { get; init; }

    /// <summary>Date of death of the entrepreneur (succession cases).</summary>
    public DateOnly? DeathDate { get; init; }

    /// <summary>Succession-manager establishment date.</summary>
    public string? SuccessionManagerStartDate { get; init; }

    /// <summary>Succession-manager expiry date.</summary>
    public string? SuccessionManagerEndDate { get; init; }

    /// <summary>Legal bases of removal.</summary>
    public IReadOnlyList<string> RemovalBases { get; init; } = [];

    /// <summary>PKD year.</summary>
    public string? PkdYear { get; init; }

    /// <summary>All PKD codes.</summary>
    public IReadOnlyList<CeidgPkd> PkdCodes { get; init; } = [];

    /// <summary>Main PKD code.</summary>
    public CeidgPkd? MainPkd { get; init; }

    /// <summary>Civil-law partnership identifiers.</summary>
    public CeidgCivilCompany? CivilCompany { get; init; }

    /// <summary>Bans/prohibitions.</summary>
    public IReadOnlyList<CeidgBan> Bans { get; init; } = [];

    /// <summary>Insolvency/bankruptcy information.</summary>
    public IReadOnlyList<CeidgInsolvency> Insolvency { get; init; } = [];
}

/// <summary>Civil-law partnership (spółka cywilna) identifiers inside a company detail.</summary>
public sealed record CeidgCivilCompany
{
    /// <summary>Partnership NIP.</summary>
    public string? Nip { get; init; }

    /// <summary>Partnership REGON.</summary>
    public string? Regon { get; init; }

    /// <summary>Partnership suspension date.</summary>
    public string? SuspensionDate { get; init; }
}
