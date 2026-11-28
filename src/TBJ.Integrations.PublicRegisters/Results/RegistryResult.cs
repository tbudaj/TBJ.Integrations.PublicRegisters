using System.Diagnostics.CodeAnalysis;

namespace TBJ.Integrations.PublicRegisters.Results;

/// <summary>
/// Result of a registry lookup: either a value (<see cref="Found"/>), an explicit
/// "not present in the register" (<see cref="NotFound"/>), or a failure
/// (<see cref="Failed"/>). The type is closed — exactly these three outcomes —
/// so callers handle every case exhaustively via <see cref="Match{TResult}"/>.
/// Expected outcomes (not found, service errors) are values, not exceptions;
/// only argument validation throws (<see cref="ArgumentNullException"/>) and
/// caller-token cancellation propagates <see cref="OperationCanceledException"/>.
/// </summary>
/// <typeparam name="T">Type of the payload carried by <see cref="Found"/>.</typeparam>
public abstract record RegistryResult<T>
{
    private RegistryResult()
    {
    }

    /// <summary>Successful lookup carrying the payload.</summary>
    public sealed record Found(T Value) : RegistryResult<T>;

    /// <summary>The register answered successfully but has no matching record.</summary>
    public sealed record NotFound : RegistryResult<T>
    {
        /// <summary>Shared instance — <see cref="NotFound"/> carries no state.</summary>
        public static readonly NotFound Instance = new();
    }

    /// <summary>The lookup could not be completed; see <see cref="RegistryError"/>.</summary>
    public sealed record Failed(RegistryError Error) : RegistryResult<T>;

    /// <summary>True when the result is <see cref="Found"/>.</summary>
    public bool IsFound => this is Found;

    /// <summary>True when the result is <see cref="NotFound"/>.</summary>
    public bool IsNotFound => this is NotFound;

    /// <summary>True when the result is <see cref="Failed"/>.</summary>
    public bool IsFailed => this is Failed;

    /// <summary>Extracts the payload for <see cref="Found"/> results.</summary>
    public bool TryGetValue([NotNullWhen(true)] out T? value)
    {
        if (this is Found found)
        {
            value = found.Value!;
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>
    /// Folds the three outcomes into a single value — the idiomatic way to
    /// consume a result without exception handling.
    /// </summary>
    public TResult Match<TResult>(
        Func<T, TResult> found,
        Func<TResult> notFound,
        Func<RegistryError, TResult> failed)
    {
        ArgumentNullException.ThrowIfNull(found);
        ArgumentNullException.ThrowIfNull(notFound);
        ArgumentNullException.ThrowIfNull(failed);

        return this switch
        {
            Found f => found(f.Value),
            NotFound => notFound(),
            Failed f => failed(f.Error),
            _ => throw new InvalidOperationException($"Unknown {nameof(RegistryResult<T>)} subtype."),
        };
    }

    /// <summary>Convenience failure factory.</summary>
    public static Failed FailedResult(RegistryErrorKind kind, string code, string? detail = null)
        => new(new RegistryError(kind, code, detail));
}
