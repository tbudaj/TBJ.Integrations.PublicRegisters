using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Lookup;
using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.Regon;

/// <summary>
/// Client for the GUS BIR 1.2 service (REGON). Every call opens a fresh SOAP
/// session (Zaloguj → operation(s) → Wyloguj); sessions are never pooled —
/// the service binds them to the caller IP and expires them.
/// </summary>
public interface IRegonClient
{
    /// <summary>Searches entities via DaneSzukajPodmioty.</summary>
    Task<RegistryResult<IReadOnlyList<RegonSearchEntry>>> SearchAsync(RegonSearchQuery query, CancellationToken ct = default);

    /// <summary>Fetches a full BIR report (DanePobierzPelnyRaport) for a REGON.</summary>
    Task<RegistryResult<RegonReport>> GetFullReportAsync(Identifiers.Regon regon, RegonReportType report, CancellationToken ct = default);

    /// <summary>Reads a service parameter via GetValue (e.g. StanDanych, StatusUslugi).</summary>
    Task<RegistryResult<string>> GetValueAsync(RegonParameter parameter, CancellationToken ct = default);

    /// <summary>
    /// Finds the main entity for an identifier: searches, picks the legal-entity
    /// (Typ P) or natural-person activity (Typ F) row — skipping local units —
    /// and fetches its report.
    /// </summary>
    Task<RegistryResult<RegonEntity>> FindMainEntityAsync(EntityIdentifier identifier, CancellationToken ct = default);
}
