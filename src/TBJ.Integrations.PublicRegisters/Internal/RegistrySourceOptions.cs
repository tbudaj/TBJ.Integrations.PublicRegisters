namespace TBJ.Integrations.PublicRegisters.Internal;

/// <summary>
/// Common options for every register source. Bound from the
/// <c>PublicRegisters:{Source}</c> configuration section.
/// </summary>
public abstract class RegistrySourceOptions
{
    /// <summary>Creates options; <paramref name="baseUrl"/> becomes the default <see cref="BaseUrl"/>.</summary>
    protected RegistrySourceOptions(string? baseUrl = null)
    {
        BaseUrl = baseUrl ?? string.Empty;
    }

    /// <summary>When false, every call returns <c>not_configured</c> without HTTP.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Base URL of the source endpoint. For REST sources it must end with '/'
    /// (enforced by validation); for REGON it is the SOAP service (.svc) URL.
    /// </summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>Per-call HTTP timeout. The client's own timeout produces a
    /// <c>timeout</c> failure; the caller's cancellation token still cancels.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long <c>Found</c> results are cached; <see cref="TimeSpan.Zero"/> disables caching.</summary>
    public TimeSpan CacheDuration { get; set; } = TimeSpan.Zero;

    /// <summary>How long <c>NotFound</c> results are cached; <see cref="TimeSpan.Zero"/> disables caching.</summary>
    public TimeSpan NotFoundCacheDuration { get; set; } = TimeSpan.Zero;
}
