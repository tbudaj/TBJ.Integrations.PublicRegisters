using System.Text.Json;
using System.Text.Json.Serialization;

namespace TBJ.Integrations.PublicRegisters.Krs;

/// <summary>KRS sub-register: P = entrepreneurs, S = associations/other organizations.</summary>
public enum KrsRegister
{
    /// <summary>Rejestr Przedsiębiorców.</summary>
    P,

    /// <summary>Rejestr Stowarzyszeń i innych organizacji.</summary>
    S,
}

/// <summary>
/// Lifecycle status derived from extract section 6 (postępowania upadłościowe,
/// restrukturyzacyjne, likwidacyjne, wykreślenia) plus name suffixes.
/// </summary>
public enum KrsLifecycleStatus
{
    /// <summary>No lifecycle event recorded — entity operates normally.</summary>
    Active,

    /// <summary>Bankruptcy (upadłość) proceedings recorded.</summary>
    Bankruptcy,

    /// <summary>Restructuring/repair proceedings recorded (not liquidation).</summary>
    Restructuring,

    /// <summary>Liquidation (likwidacja) proceedings recorded.</summary>
    Liquidating,

    /// <summary>Entity removed from the register (wykreślenie).</summary>
    Dissolved,

    /// <summary>Lifecycle cannot be determined from the payload.</summary>
    Unknown,
}

/// <summary>Header (nagłówek A) of a KRS extract.</summary>
public sealed record KrsExtractHeader
{
    /// <summary>Sub-register: "RejP" or "RejS".</summary>
    public string? Register { get; init; }

    /// <summary>KRS number as filed (10 digits).</summary>
    public string? KrsNumber { get; init; }

    /// <summary>Extract generation timestamp (dd.MM.yyyy HH:mm:ss).</summary>
    public string? ExtractDateTime { get; init; }

    /// <summary>Register state date (dd.MM.yyyy).</summary>
    public string? StateDate { get; init; }

    /// <summary>WKRS registration date (dd.MM.yyyy).</summary>
    public DateOnly? RegistrationDate { get; init; }

    /// <summary>Number of the last filed entry.</summary>
    public int? LastEntryNumber { get; init; }

    /// <summary>Date of the last filed entry (dd.MM.yyyy).</summary>
    public DateOnly? LastEntryDate { get; init; }

    /// <summary>Case signature of the last entry.</summary>
    public string? LastEntryCaseSignature { get; init; }

    /// <summary>Court that made the last entry.</summary>
    public string? LastEntryCourt { get; init; }

    /// <summary>Position state (≥1 means the entity has filed entries).</summary>
    public int? PositionState { get; init; }
}

/// <summary>Section 1 (dane podmiotu): identity, seat/address, capital.</summary>
public sealed record KrsDzial1
{
    /// <summary>Entity identity block.</summary>
    public KrsDanePodmiotu? Entity { get; init; }

    /// <summary>Seat and address block.</summary>
    public KrsSiedzibaIAdres? SeatAndAddress { get; init; }

    /// <summary>Capital block (share capital etc.).</summary>
    public KrsKapital? Capital { get; init; }

    /// <summary>Articles-of-association block, kept raw.</summary>
    public JsonElement? Articles { get; init; }

    /// <summary>sp. z o.o. partners, kept raw (names are masked by KRS).</summary>
    public IReadOnlyList<JsonElement>? SpzooPartners { get; init; }

    /// <summary>sp. k. partners, kept raw.</summary>
    public IReadOnlyList<JsonElement>? SpkPartners { get; init; }

    /// <summary>Remaining section-1 blocks, kept raw.</summary>
    public JsonElement? Other { get; init; }
}

/// <summary>Entity identity inside section 1.</summary>
public sealed record KrsDanePodmiotu
{
    /// <summary>Registered name.</summary>
    public string? Name { get; init; }

    /// <summary>Legal form (forma prawna), e.g. "SPÓŁKA Z OGRANICZONĄ ODPOWIEDZIALNOŚCIĄ".</summary>
    public string? LegalForm { get; init; }

    /// <summary>NIP and REGON identifiers.</summary>
    public KrsIdentifiers? Identifiers { get; init; }

    /// <summary>Whether the entity conducts activity with other entities.</summary>
    public bool? ConductsActivityWithOthers { get; init; }

    /// <summary>Whether the entity holds public-benefit-organisation status.</summary>
    public bool? HasOppStatus { get; init; }
}

/// <summary>NIP/REGON pair from a KRS extract.</summary>
public sealed record KrsIdentifiers
{
    /// <summary>NIP (10 digits) when filed.</summary>
    public string? Nip { get; init; }

    /// <summary>REGON (9 or 14 digits) when filed.</summary>
    public string? Regon { get; init; }
}

/// <summary>Seat (siedziba) and postal address inside section 1.</summary>
public sealed record KrsSiedzibaIAdres
{
    /// <summary>Administrative seat: country, voivodeship, county, commune, town.</summary>
    public KrsSeat? Seat { get; init; }

    /// <summary>Postal address.</summary>
    public KrsAddress? Address { get; init; }

    /// <summary>E-mail address filed in the register.</summary>
    public string? Email { get; init; }

    /// <summary>Website filed in the register.</summary>
    public string? Website { get; init; }

    /// <summary>Address for electronic service (BAE).</summary>
    public string? ElectronicDeliveryAddress { get; init; }
}

/// <summary>Administrative seat coordinates.</summary>
public sealed record KrsSeat
{
    /// <summary>Country.</summary>
    public string? Country { get; init; }

    /// <summary>Voivodeship.</summary>
    public string? Voivodeship { get; init; }

    /// <summary>County (powiat).</summary>
    public string? County { get; init; }

    /// <summary>Commune (gmina).</summary>
    public string? Commune { get; init; }

    /// <summary>Town (miejscowość).</summary>
    public string? Town { get; init; }
}

/// <summary>Postal address inside a KRS extract.</summary>
public sealed record KrsAddress
{
    /// <summary>Street.</summary>
    public string? Street { get; init; }

    /// <summary>Building number.</summary>
    public string? BuildingNumber { get; init; }

    /// <summary>Unit/flat number.</summary>
    public string? UnitNumber { get; init; }

    /// <summary>Town.</summary>
    public string? Town { get; init; }

    /// <summary>Postal code.</summary>
    public string? PostalCode { get; init; }

    /// <summary>Post office name.</summary>
    public string? PostOffice { get; init; }

    /// <summary>Country.</summary>
    public string? Country { get; init; }
}

/// <summary>Monetary value with currency (KRS writes amounts as strings, Polish decimal comma).</summary>
public sealed record KrsMonetaryValue
{
    /// <summary>Amount as filed, e.g. "250000,00".</summary>
    public string? Amount { get; init; }

    /// <summary>ISO currency code, e.g. "PLN".</summary>
    public string? Currency { get; init; }
}

/// <summary>Capital block of section 1.</summary>
public sealed record KrsKapital
{
    /// <summary>Share capital (kapitał zakładowy).</summary>
    public KrsMonetaryValue? ShareCapital { get; init; }
}

/// <summary>
/// Section 6 (dane o postępowaniach): bankruptcy, restructuring, liquidation,
/// mergers and removals. Arrays are present only when the event was recorded.
/// </summary>
public sealed record KrsDzial6
{
    /// <summary>Mergers/splits/transformations, kept raw.</summary>
    public IReadOnlyList<JsonElement>? MergersAndTransformations { get; init; }

    /// <summary>Bankruptcy proceedings (postępowanie upadłościowe).</summary>
    public IReadOnlyList<JsonElement>? BankruptcyProceedings { get; init; }

    /// <summary>
    /// Combined restructuring/repair/compulsory-restructuring/orderly-liquidation
    /// proceedings — inspect <see cref="KrsLifecycleStatus"/> for the derived status.
    /// </summary>
    public IReadOnlyList<JsonElement>? RestructuringProceedings { get; init; }

    /// <summary>Removals from the register (wykreślenia).</summary>
    public IReadOnlyList<JsonElement>? Removals { get; init; }
}

/// <summary>A KRS extract (odpis aktualny or pełny).</summary>
public sealed record KrsExtract
{
    /// <summary>Extract kind as returned: "Aktualny" or "Pelny".</summary>
    public string? Kind { get; init; }

    /// <summary>Header block (nagłówek A).</summary>
    public KrsExtractHeader? Header { get; init; }

    /// <summary>Data sections (działy 1–6).</summary>
    public KrsDane? Data { get; init; }

    /// <summary>Lifecycle status derived from section 6 and the entity name.</summary>
    public KrsLifecycleStatus LifecycleStatus { get; init; }

    /// <summary>Raw JSON of the whole <c>odpis</c> node for forward compatibility.</summary>
    public JsonElement? Raw { get; init; }
}

/// <summary>Sections 2–5 of the extract, kept raw (representation, PKD, arrears, curator).</summary>
public sealed record KrsDane
{
    /// <summary>Section 1 — identity, seat/address, capital.</summary>
    public KrsDzial1? Section1 { get; init; }

    /// <summary>Section 2 — representation and supervision, raw.</summary>
    public JsonElement? Section2 { get; init; }

    /// <summary>Section 3 — business activity (PKD) and filings, raw.</summary>
    public JsonElement? Section3 { get; init; }

    /// <summary>Section 4 — arrears and claims, raw.</summary>
    public JsonElement? Section4 { get; init; }

    /// <summary>Section 5 — curator, raw.</summary>
    public JsonElement? Section5 { get; init; }

    /// <summary>Section 6 — proceedings and lifecycle events.</summary>
    public KrsDzial6? Section6 { get; init; }
}
