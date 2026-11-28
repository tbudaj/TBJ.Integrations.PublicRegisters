using TBJ.Integrations.PublicRegisters.Identifiers;

namespace TBJ.Integrations.PublicRegisters.Lookup;

/// <summary>Which public register a lookup targets.</summary>
public enum RegistrySource
{
    /// <summary>REGON — GUS BIR.</summary>
    Regon,

    /// <summary>CEIDG — Central Registration and Information on Business.</summary>
    Ceidg,

    /// <summary>MF VAT whitelist (biała lista), incl. WL2 status.</summary>
    VatWhitelist,

    /// <summary>KRS — National Court Register.</summary>
    Krs,

    /// <summary>VIES — EU VAT validation.</summary>
    Vies,
}

/// <summary>Kind of entity identifier.</summary>
public enum EntityIdentifierKind
{
    /// <summary>Polish tax identifier (NIP).</summary>
    Nip,

    /// <summary>Statistical identifier (REGON).</summary>
    Regon,

    /// <summary>Court register number (KRS).</summary>
    Krs,
}

/// <summary>An entity identifier for facade lookups — exactly one kind is set.</summary>
public sealed record EntityIdentifier
{
    private EntityIdentifier(EntityIdentifierKind kind, Nip nip, Identifiers.Regon regon, KrsNumber krs)
    {
        Kind = kind;
        Nip = nip;
        Regon = regon;
        Krs = krs;
    }

    /// <summary>Identifier kind.</summary>
    public EntityIdentifierKind Kind { get; }

    /// <summary>NIP value when <see cref="Kind"/> is Nip.</summary>
    public Nip Nip { get; }

    /// <summary>REGON value when <see cref="Kind"/> is Regon.</summary>
    public Identifiers.Regon Regon { get; }

    /// <summary>KRS value when <see cref="Kind"/> is Krs.</summary>
    public KrsNumber Krs { get; }

    /// <summary>Creates an identifier from a NIP.</summary>
    public static EntityIdentifier FromNip(Nip nip) => new(EntityIdentifierKind.Nip, nip, default, default);

    /// <summary>Creates an identifier from a REGON.</summary>
    public static EntityIdentifier FromRegon(Identifiers.Regon regon) => new(EntityIdentifierKind.Regon, default, regon, default);

    /// <summary>Creates an identifier from a KRS number.</summary>
    public static EntityIdentifier FromKrs(KrsNumber krs) => new(EntityIdentifierKind.Krs, default, default, krs);
}
