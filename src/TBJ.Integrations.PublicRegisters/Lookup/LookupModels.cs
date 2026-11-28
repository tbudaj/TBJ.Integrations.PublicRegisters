using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.Lookup;

/// <summary>Outcome of a single source within a facade lookup.</summary>
public enum SourceLookupStatus
{
    /// <summary>The source does not accept this identifier kind.</summary>
    NotApplicable,

    /// <summary>The source was queried and produced a result.</summary>
    Completed,
}

/// <summary>Result of one register inside a <see cref="EntityLookupReport"/>.</summary>
public sealed record SourceLookupResult
{
    /// <summary>Which register produced this result.</summary>
    public required RegistrySource Source { get; init; }

    /// <summary>Whether the source ran or was skipped.</summary>
    public required SourceLookupStatus Status { get; init; }

    /// <summary>The lookup result; null when <see cref="Status"/> is NotApplicable.</summary>
    public RegistryResult<EntityRecord>? Result { get; init; }

    /// <summary>Wall-clock time spent on this source.</summary>
    public TimeSpan Duration { get; init; }
}

/// <summary>Full multi-source lookup response.</summary>
public sealed record EntityLookupReport
{
    /// <summary>The identifier that was looked up.</summary>
    public required EntityIdentifier Identifier { get; init; }

    /// <summary>Per-source results (one entry per selected source).</summary>
    public required IReadOnlyList<SourceLookupResult> Results { get; init; }
}

/// <summary>Facade request: identifier + optional source subset + KRS follow-up.</summary>
public sealed record LookupRequest
{
    /// <summary>Entity identifier.</summary>
    public required EntityIdentifier Identifier { get; init; }

    /// <summary>Sources to query; null = all applicable sources.</summary>
    public IReadOnlyCollection<RegistrySource>? Sources { get; init; }

    /// <summary>
    /// When true and KRS is applicable, first run the other sources, take the
    /// first KRS number found and query KRS with it.
    /// </summary>
    public bool FollowKrs { get; init; }
}
