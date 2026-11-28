using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Lookup;
using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.Regon;

/// <summary>Search criteria for <c>DaneSzukajPodmioty</c>. Single-value and list
/// criteria may be combined; list criteria accept up to 20 identifiers each.</summary>
public sealed record RegonSearchQuery
{
    private const int MaxListSize = 20;

    /// <summary>Single NIP.</summary>
    public Nip? Nip { get; init; }

    /// <summary>Single REGON (9 or 14 digits).</summary>
    public Identifiers.Regon? Regon { get; init; }

    /// <summary>Single KRS number.</summary>
    public KrsNumber? Krs { get; init; }

    /// <summary>List of NIPs.</summary>
    public IReadOnlyList<Nip>? Nipy { get; init; }

    /// <summary>List of 9-digit REGONs.</summary>
    public IReadOnlyList<Identifiers.Regon>? Regony9zn { get; init; }

    /// <summary>List of 14-digit REGONs.</summary>
    public IReadOnlyList<Identifiers.Regon>? Regony14zn { get; init; }

    /// <summary>List of KRS numbers.</summary>
    public IReadOnlyList<KrsNumber>? Krsy { get; init; }

    /// <summary>True when no criterion is supplied.</summary>
    public bool IsEmpty
        => Nip is null && Regon is null && Krs is null
           && (Nipy is null || Nipy.Count == 0)
           && (Regony9zn is null || Regony9zn.Count == 0)
           && (Regony14zn is null || Regony14zn.Count == 0)
           && (Krsy is null || Krsy.Count == 0);

    /// <summary>Validates list sizes and REGON lengths; returns an error or null.</summary>
    public RegistryError? Validate()
    {
        if (IsEmpty)
        {
            return new RegistryError(RegistryErrorKind.InvalidInput, "invalid_input", "At least one search criterion is required.");
        }

        if (Exceeds(Nipy) || Exceeds(Regony9zn) || Exceeds(Regony14zn) || Exceeds(Krsy))
        {
            return new RegistryError(RegistryErrorKind.InvalidInput, "invalid_input", $"List criteria accept at most {MaxListSize} identifiers.");
        }

        if (Regony9zn is { } r9 && r9.Any(r => r.Length != 9))
        {
            return new RegistryError(RegistryErrorKind.InvalidInput, "invalid_input", "Regony9zn accepts only 9-digit REGONs.");
        }

        if (Regony14zn is { } r14 && r14.Any(r => r.Length != 14))
        {
            return new RegistryError(RegistryErrorKind.InvalidInput, "invalid_input", "Regony14zn accepts only 14-digit REGONs.");
        }

        return null;

        static bool Exceeds<T>(IReadOnlyList<T>? list) => list is { Count: > MaxListSize };
    }
}

/// <summary>One row of a REGON search result (podmiot z wyniku DaneSzukajPodmioty).</summary>
public sealed record RegonSearchEntry
{
    /// <summary>REGON of the entry (9 or 14 digits).</summary>
    public string? Regon { get; init; }

    /// <summary>NIP when assigned.</summary>
    public string? Nip { get; init; }

    /// <summary>NIP status (Uchylony/Unieważniony) when reported.</summary>
    public string? NipStatus { get; init; }

    /// <summary>Registered name.</summary>
    public string? Name { get; init; }

    /// <summary>Voivodeship name.</summary>
    public string? Voivodeship { get; init; }

    /// <summary>County name.</summary>
    public string? County { get; init; }

    /// <summary>Commune name.</summary>
    public string? Commune { get; init; }

    /// <summary>Town name.</summary>
    public string? Town { get; init; }

    /// <summary>Postal code.</summary>
    public string? PostalCode { get; init; }

    /// <summary>Street name.</summary>
    public string? Street { get; init; }

    /// <summary>Building number.</summary>
    public string? BuildingNumber { get; init; }

    /// <summary>Unit number.</summary>
    public string? UnitNumber { get; init; }

    /// <summary>Entity type: P = legal entity, F = natural person's activity, LP/LF = local units.</summary>
    public string? Type { get; init; }

    /// <summary>Silos identifier selecting the report variant.</summary>
    public string? SilosId { get; init; }

    /// <summary>Activity end date, when reported.</summary>
    public DateOnly? ActivityEndDate { get; init; }

    /// <summary>Post-office town name.</summary>
    public string? PostTown { get; init; }
}

/// <summary>
/// A BIR report: typed common view plus the raw field dictionary. Reports with
/// repeated rows (PKD lists, local-unit lists, partnership lists) expose them
/// via <see cref="Rows"/>; single-record reports fill <see cref="Fields"/>.
/// </summary>
public sealed record RegonReport
{
    /// <summary>Report name as requested (BIR12*).</summary>
    public required string ReportName { get; init; }

    /// <summary>Field name → value map of the single <c>dane</c> record, when the report has one.</summary>
    public IReadOnlyDictionary<string, string>? Fields { get; init; }

    /// <summary>Row dictionaries for list reports (each row = one <c>dane</c> element).</summary>
    public IReadOnlyList<IReadOnlyDictionary<string, string>>? Rows { get; init; }
}

/// <summary>Activity status derived from report dates.</summary>
public enum RegonActivityStatus
{
    /// <summary>Activity running (no end/removal date, or a later resumption).</summary>
    Active,

    /// <summary>Activity suspended without a later resumption.</summary>
    Suspended,

    /// <summary>Activity terminated (end/removal date present).</summary>
    Terminated,

    /// <summary>Status cannot be determined from the payload.</summary>
    Unknown,
}

/// <summary>A REGON entity: the search hit plus its full report.</summary>
public sealed record RegonEntity
{
    /// <summary>The search row that identified the entity.</summary>
    public required RegonSearchEntry SearchEntry { get; init; }

    /// <summary>The fetched full report.</summary>
    public required RegonReport Report { get; init; }

    /// <summary>Derived activity status.</summary>
    public RegonActivityStatus ActivityStatus { get; init; }
}
