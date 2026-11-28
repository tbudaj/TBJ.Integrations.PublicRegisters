using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.VatWhitelist;

/// <summary>
/// Client for the MF VAT whitelist (biała lista podatników VAT) — full search,
/// batch search, account-assignment check and the WL2 status API.
/// Queries are counted against a local daily budget
/// (<see cref="VatWhitelistOptions.SearchRequestsPerDay"/>).
/// </summary>
public interface IVatWhitelistClient
{
    /// <summary>Searches a single subject by NIP as of <paramref name="date"/> (default: today, Europe/Warsaw).</summary>
    Task<RegistryResult<VatWhitelistSubject>> SearchByNipAsync(Nip nip, DateOnly? date = null, CancellationToken ct = default);

    /// <summary>Searches a single subject by REGON.</summary>
    Task<RegistryResult<VatWhitelistSubject>> SearchByRegonAsync(Identifiers.Regon regon, DateOnly? date = null, CancellationToken ct = default);

    /// <summary>Searches a single subject by bank account number (26 digits, no country prefix).</summary>
    Task<RegistryResult<VatWhitelistSubject>> SearchByBankAccountAsync(string account, DateOnly? date = null, CancellationToken ct = default);

    /// <summary>Batch search by up to 30 NIPs; per-identifier results preserve order.</summary>
    Task<RegistryResult<IReadOnlyList<VatWhitelistSearchEntry>>> SearchByNipsAsync(IReadOnlyList<Nip> nips, DateOnly? date = null, CancellationToken ct = default);

    /// <summary>Batch search by up to 30 REGONs.</summary>
    Task<RegistryResult<IReadOnlyList<VatWhitelistSearchEntry>>> SearchByRegonsAsync(IReadOnlyList<Identifiers.Regon> regons, DateOnly? date = null, CancellationToken ct = default);

    /// <summary>Checks whether <paramref name="account"/> is assigned to the subject identified by NIP.</summary>
    Task<RegistryResult<VatWhitelistCheckResult>> CheckByNipAsync(Nip nip, string account, DateOnly? date = null, CancellationToken ct = default);

    /// <summary>Checks whether <paramref name="account"/> is assigned to the subject identified by REGON.</summary>
    Task<RegistryResult<VatWhitelistCheckResult>> CheckByRegonAsync(Identifiers.Regon regon, string account, DateOnly? date = null, CancellationToken ct = default);

    /// <summary>WL2 status query by NIP — always answered (incl. negative statuses); date optional.</summary>
    Task<RegistryResult<VatWhitelistStatus>> GetVatStatusAsync(Nip nip, DateOnly? date = null, CancellationToken ct = default);
}
