using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.Lookup;

/// <summary>
/// Unified lookup facade across all public registers. Sources run in parallel;
/// results are returned per source without merging — the caller decides which
/// record to trust. See <see cref="LookupRequest.FollowKrs"/> for the optional
/// KRS follow-up that resolves a KRS number found in another register.
/// </summary>
public interface IPublicRegistersLookup
{
    /// <summary>
    /// Looks the identifier up in every applicable (or explicitly selected)
    /// register and returns one <see cref="SourceLookupResult"/> per source.
    /// </summary>
    /// <param name="request">Lookup request.</param>
    /// <param name="ct">Caller cancellation token.</param>
    Task<EntityLookupReport> FindAsync(LookupRequest request, CancellationToken ct = default);

    /// <summary>Looks the identifier up in a single register.</summary>
    /// <param name="source">Register to query.</param>
    /// <param name="identifier">Entity identifier.</param>
    /// <param name="ct">Caller cancellation token.</param>
    Task<RegistryResult<EntityRecord>> FindAsync(
        RegistrySource source, EntityIdentifier identifier, CancellationToken ct = default);
}
