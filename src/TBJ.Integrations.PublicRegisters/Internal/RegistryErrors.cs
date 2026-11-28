using TBJ.Integrations.PublicRegisters.Diagnostics;
using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.Internal;

/// <summary>
/// Shared helpers: failure factories, exception→error mapping and the closed
/// <c>status</c> metric tag for a result.
/// </summary>
internal static class RegistryErrors
{
    internal static RegistryResult<T> Fail<T>(RegistryErrorKind kind, string code, string? detail = null)
        => new RegistryResult<T>.Failed(new RegistryError(kind, code, detail));

    /// <summary>Maps a thrown exception to a failure result. Caller cancellation
    /// is detected by the caller and rethrown before this runs.</summary>
    internal static RegistryResult<T> FromException<T>(Exception exception)
    {
        return exception switch
        {
            TaskCanceledException or OperationCanceledException =>
                Fail<T>(RegistryErrorKind.Timeout, "timeout", "The request timed out."),
            HttpRequestException =>
                Fail<T>(RegistryErrorKind.Network, "network_error", "A network error occurred while contacting the register."),
            _ => Fail<T>(RegistryErrorKind.ServiceError, "unexpected_error", exception.GetType().Name),
        };
    }

    /// <summary>Closed-set <c>status</c> tag for the duration histogram.</summary>
    internal static string StatusTag<T>(RegistryResult<T> result)
        => result switch
        {
            RegistryResult<T>.Found => PublicRegistersMetrics.Statuses.Found,
            RegistryResult<T>.NotFound => PublicRegistersMetrics.Statuses.NotFound,
            RegistryResult<T>.Failed { Error.Kind: RegistryErrorKind.NotConfigured } => PublicRegistersMetrics.Statuses.NotConfigured,
            RegistryResult<T>.Failed { Error.Kind: RegistryErrorKind.InvalidInput } => PublicRegistersMetrics.Statuses.InvalidInput,
            RegistryResult<T>.Failed { Error.Kind: RegistryErrorKind.Unauthorized } => PublicRegistersMetrics.Statuses.Unauthorized,
            RegistryResult<T>.Failed { Error.Kind: RegistryErrorKind.RateLimited } => PublicRegistersMetrics.Statuses.RateLimited,
            RegistryResult<T>.Failed { Error.Kind: RegistryErrorKind.Timeout } => PublicRegistersMetrics.Statuses.Timeout,
            RegistryResult<T>.Failed { Error.Kind: RegistryErrorKind.Network } => PublicRegistersMetrics.Statuses.NetworkError,
            RegistryResult<T>.Failed { Error.Kind: RegistryErrorKind.InvalidResponse } => PublicRegistersMetrics.Statuses.InvalidResponse,
            _ => PublicRegistersMetrics.Statuses.ServiceError,
        };

    /// <summary><c>outcome</c> tag: only Found/NotFound count as success.</summary>
    internal static string OutcomeTag<T>(RegistryResult<T> result)
        => result is RegistryResult<T>.Failed ? PublicRegistersMetrics.Outcomes.Error : PublicRegistersMetrics.Outcomes.Success;
}
