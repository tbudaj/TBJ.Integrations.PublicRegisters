namespace TBJ.Integrations.PublicRegisters.Results;

/// <summary>
/// Kind of a registry lookup failure. The value maps to the closed set of
/// <c>status</c> metric tags and drives caller-side handling decisions.
/// </summary>
public enum RegistryErrorKind
{
    /// <summary>The source is disabled or its credentials/base URL are not configured.</summary>
    NotConfigured,

    /// <summary>The caller supplied an identifier or query the source cannot accept.</summary>
    InvalidInput,

    /// <summary>The source rejected the configured credentials (HTTP 401/403 or SOAP auth fault).</summary>
    Unauthorized,

    /// <summary>A local request budget was exhausted or the source returned HTTP 429.</summary>
    RateLimited,

    /// <summary>The HTTP client timeout elapsed (distinct from caller cancellation).</summary>
    Timeout,

    /// <summary>A transport-level failure (DNS, TLS, connection reset, ...).</summary>
    Network,

    /// <summary>The source answered but reported a service-level failure (HTTP 5xx, SOAP fault, source error code).</summary>
    ServiceError,

    /// <summary>The source answered with a payload that does not match the expected contract.</summary>
    InvalidResponse,
}
