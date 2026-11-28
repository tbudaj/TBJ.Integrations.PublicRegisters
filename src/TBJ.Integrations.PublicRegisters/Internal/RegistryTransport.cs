using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.Internal;

/// <summary>Outcome of a single HTTP send: either a response or a mapped failure.</summary>
internal readonly record struct TransportResult(HttpResponseMessage? Response, RegistryError? Error)
{
    [System.Diagnostics.CodeAnalysis.MemberNotNullWhen(true, nameof(Response))]
    internal bool IsSuccess => Response is not null;
}

/// <summary>
/// Sends an <see cref="HttpRequestMessage"/> honoring the per-source timeout.
/// Transport failures are mapped to <see cref="RegistryError"/> values; caller
/// cancellation (<c>ct</c>) always propagates as
/// <see cref="OperationCanceledException"/>.
/// </summary>
internal static class RegistryTransport
{
    internal static async Task<TransportResult> SendAsync(
        HttpClient client, HttpRequestMessage request, TimeSpan timeout, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);
        try
        {
            var response = await client.SendAsync(request, timeoutCts.Token).ConfigureAwait(false);
            return new TransportResult(response, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return new TransportResult(null, new RegistryError(RegistryErrorKind.Timeout, "timeout", "The request timed out."));
        }
        catch (HttpRequestException)
        {
            return new TransportResult(null, new RegistryError(RegistryErrorKind.Network, "network_error", "A network error occurred while contacting the register."));
        }
        catch (Exception ex)
        {
            return new TransportResult(null, new RegistryError(RegistryErrorKind.ServiceError, "unexpected_error", ex.GetType().Name));
        }
    }

    /// <summary>Reads the response body as text; transport failures map to Network.</summary>
    internal static async Task<string> ReadStringAsync(HttpResponseMessage response, CancellationToken ct)
        => await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

    /// <summary>Reads the response body as bytes (MTOM/binary payloads).</summary>
    internal static async Task<byte[]> ReadBytesAsync(HttpResponseMessage response, CancellationToken ct)
        => await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
}
