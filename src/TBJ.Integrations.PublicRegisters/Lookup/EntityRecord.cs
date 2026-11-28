using TBJ.Integrations.PublicRegisters.Identifiers;

namespace TBJ.Integrations.PublicRegisters.Lookup;

/// <summary>Lifecycle status of the entity's activity.</summary>
public enum EntityActivityStatus
{
    /// <summary>Activity running.</summary>
    Active,

    /// <summary>Activity suspended.</summary>
    Suspended,

    /// <summary>Activity terminated/removed.</summary>
    Terminated,

    /// <summary>Cannot be determined from the source payload.</summary>
    Unknown,
}

/// <summary>VAT registration status reported by the VAT whitelist.</summary>
public enum VatStatus
{
    /// <summary>Active VAT taxpayer.</summary>
    Active,

    /// <summary>VAT-exempt taxpayer.</summary>
    Exempt,

    /// <summary>Not registered for VAT.</summary>
    NotRegistered,

    /// <summary>Source did not report a status.</summary>
    Unknown,
}

/// <summary>A postal address. One-line addresses are kept in <see cref="Raw"/>.</summary>
public sealed record PostalAddress
{
    /// <summary>Street name.</summary>
    public string? Street { get; init; }

    /// <summary>Building number.</summary>
    public string? BuildingNumber { get; init; }

    /// <summary>Unit number.</summary>
    public string? UnitNumber { get; init; }

    /// <summary>Postal code in NN-NNN form when known.</summary>
    public string? PostalCode { get; init; }

    /// <summary>City/town.</summary>
    public string? City { get; init; }

    /// <summary>Country.</summary>
    public string? Country { get; init; }

    /// <summary>Original address text as returned by the source.</summary>
    public string? Raw { get; init; }
}

/// <summary>Unified entity record returned by the lookup facade.</summary>
public sealed record EntityRecord
{
    /// <summary>Which register produced this record.</summary>
    public required RegistrySource Source { get; init; }

    /// <summary>Entity name.</summary>
    public required string Name { get; init; }

    /// <summary>NIP when reported.</summary>
    public Nip? Nip { get; init; }

    /// <summary>REGON when reported.</summary>
    public Identifiers.Regon? Regon { get; init; }

    /// <summary>KRS number when reported.</summary>
    public KrsNumber? Krs { get; init; }

    /// <summary>Legal form (e.g. sp. z o.o., JDG).</summary>
    public string? LegalForm { get; init; }

    /// <summary>Activity lifecycle status.</summary>
    public EntityActivityStatus ActivityStatus { get; init; } = EntityActivityStatus.Unknown;

    /// <summary>VAT registration status (VAT whitelist source).</summary>
    public VatStatus? VatStatus { get; init; }

    /// <summary>Registered (legal) address.</summary>
    public PostalAddress? RegisteredAddress { get; init; }

    /// <summary>Business/trading address.</summary>
    public PostalAddress? BusinessAddress { get; init; }

    /// <summary>Activity start date when reported.</summary>
    public DateOnly? StartDate { get; init; }

    /// <summary>Activity end date when reported.</summary>
    public DateOnly? EndDate { get; init; }

    /// <summary>UTC time the data was fetched.</summary>
    public required DateTimeOffset FetchedAt { get; init; }

    /// <summary>Source-specific payload (client model object).</summary>
    public required object SourceData { get; init; }
}
