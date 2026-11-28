using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TBJ.Integrations.PublicRegisters.Diagnostics;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Internal;
using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.Krs;

/// <summary>KRS open API client with client-side request throttling.</summary>
internal sealed class KrsClient : IKrsClient
{
    private const string Source = PublicRegistersMetrics.Sources.Krs;
    private const string OpCurrent = "current_extract";
    private const string OpFull = "full_extract";
    private const string OpBulletin = "bulletin";

    private readonly HttpClient _http;
    private readonly IOptionsMonitor<KrsOptions> _options;
    private readonly RegistryResultCache _cache;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTimeOffset _lastRequest = DateTimeOffset.MinValue;

    public KrsClient(
        HttpClient http,
        IOptionsMonitor<KrsOptions> options,
        RegistryResultCache cache,
        TimeProvider timeProvider,
        ILoggerFactory loggerFactory)
    {
        _http = http;
        _options = options;
        _cache = cache;
        _time = timeProvider;
        _logger = PublicRegistersLogCategories.CreateLogger(loggerFactory, typeof(KrsClient));
    }

    private readonly TimeProvider _time;

    /// <inheritdoc />
    public Task<RegistryResult<KrsExtract>> GetCurrentExtractAsync(
        KrsNumber krs, KrsRegister? register = null, CancellationToken ct = default)
        => RegistryCall.RunAsync(Source, OpCurrent, _logger, () => ExtractCoreAsync(krs, register, full: false, ct));

    /// <inheritdoc />
    public Task<RegistryResult<KrsExtract>> GetFullExtractAsync(
        KrsNumber krs, KrsRegister? register = null, CancellationToken ct = default)
        => RegistryCall.RunAsync(Source, OpFull, _logger, () => ExtractCoreAsync(krs, register, full: true, ct));

    private async Task<RegistryResult<KrsExtract>> ExtractCoreAsync(
        KrsNumber krs, KrsRegister? register, bool full, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!RegistryOptionsGuard.IsConfigured(options))
        {
            return RegistryErrors.Fail<KrsExtract>(RegistryErrorKind.NotConfigured, "not_configured");
        }

        var operation = full ? OpFull : OpCurrent;
        var cacheId = $"{krs.Value}|{register?.ToString() ?? "auto"}|{(full ? "full" : "current")}";
        var cacheEnabled = RegistryResultCache.Enabled(options);
        if (_cache.TryGet<KrsExtract>(Source, operation, cacheId, cacheEnabled, out var cached) && cached is not null)
        {
            RegistryCall.RecordCacheHit(Source);
            return cached;
        }

        var registers = register is null ? new[] { KrsRegister.P, KrsRegister.S } : [register.Value];
        RegistryResult<KrsExtract>? result = null;
        foreach (var reg in registers)
        {
            result = await FetchExtractAsync(krs, reg, full, options, ct).ConfigureAwait(false);
            if (result is not RegistryResult<KrsExtract>.NotFound || reg == registers[^1])
            {
                break;
            }
        }

        result ??= RegistryResult<KrsExtract>.NotFound.Instance;
        _cache.Set(Source, operation, cacheId, result, options.CacheDuration, options.NotFoundCacheDuration);
        return result;
    }

    private async Task<RegistryResult<KrsExtract>> FetchExtractAsync(
        KrsNumber krs, KrsRegister register, bool full, KrsOptions options, CancellationToken ct)
    {
        var template = full ? KrsEndpoints.OdpisPelny : KrsEndpoints.OdpisAktualny;
        var path = string.Format(template, krs.Value, register.ToString());
        using var request = new HttpRequestMessage(HttpMethod.Get, Endpoint(options, path));
        request.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            await WaitTurnAsync(options.MinRequestInterval, ct).ConfigureAwait(false);
            var sent = await RegistryTransport.SendAsync(_http, request, options.Timeout, ct).ConfigureAwait(false);
            if (!sent.IsSuccess)
            {
                return RegistryErrors.Fail<KrsExtract>(sent.Error!.Kind, sent.Error.Code, sent.Error.Detail);
            }

            using (sent.Response)
            {
                if (sent.Response.StatusCode == HttpStatusCode.NotFound)
                {
                    return RegistryResult<KrsExtract>.NotFound.Instance;
                }

                if (sent.Response.StatusCode != HttpStatusCode.OK)
                {
                    return MapHttpError<KrsExtract>(sent.Response.StatusCode)!;
                }

                return await ParseExtractAsync(sent.Response, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "KRS extract request failed with {ExceptionType}.", ex.GetType().Name);
            return RegistryErrors.FromException<KrsExtract>(ex);
        }
    }

    /// <inheritdoc />
    public Task<RegistryResult<IReadOnlyList<KrsNumber>>> GetDailyBulletinAsync(DateOnly date, CancellationToken ct = default)
        => RegistryCall.RunAsync(Source, OpBulletin, _logger, () => BulletinCoreAsync($"Krs/Biuletyn/{date:yyyy-MM-dd}", $"{date:yyyy-MM-dd}", ct));

    /// <inheritdoc />
    public Task<RegistryResult<IReadOnlyList<KrsNumber>>> GetHourlyBulletinAsync(
        DateOnly date, int hourFrom, int hourTo, CancellationToken ct = default)
    {
        if (hourFrom is < 0 or > 23 || hourTo is < 0 or > 23 || hourFrom > hourTo)
        {
            return Task.FromResult(RegistryErrors.Fail<IReadOnlyList<KrsNumber>>(
                RegistryErrorKind.InvalidInput, "invalid_input", "Hours must be within 0-23 and hourFrom <= hourTo."));
        }

        var path = string.Format(KrsEndpoints.BiuletynGodzinowy, $"{date:yyyy-MM-dd}", $"{hourFrom:D2}", $"{hourTo:D2}");
        return RegistryCall.RunAsync(Source, OpBulletin, _logger, () => BulletinCoreAsync(path, $"{date:yyyy-MM-dd}|{hourFrom:D2}-{hourTo:D2}", ct));
    }

    private async Task<RegistryResult<IReadOnlyList<KrsNumber>>> BulletinCoreAsync(
        string path, string cacheId, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!RegistryOptionsGuard.IsConfigured(options))
        {
            return RegistryErrors.Fail<IReadOnlyList<KrsNumber>>(RegistryErrorKind.NotConfigured, "not_configured");
        }

        var cacheEnabled = RegistryResultCache.Enabled(options);
        if (_cache.TryGet<IReadOnlyList<KrsNumber>>(Source, OpBulletin, cacheId, cacheEnabled, out var cached) && cached is not null)
        {
            RegistryCall.RecordCacheHit(Source);
            return cached;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, Endpoint(options, path));
        request.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));

        RegistryResult<IReadOnlyList<KrsNumber>> result;
        try
        {
            await WaitTurnAsync(options.MinRequestInterval, ct).ConfigureAwait(false);
            var sent = await RegistryTransport.SendAsync(_http, request, options.Timeout, ct).ConfigureAwait(false);
            if (!sent.IsSuccess)
            {
                result = RegistryErrors.Fail<IReadOnlyList<KrsNumber>>(sent.Error!.Kind, sent.Error.Code, sent.Error.Detail);
            }
            else
            {
                using (sent.Response)
                {
                    result = await HandleBulletinResponseAsync(sent.Response, ct).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "KRS bulletin request failed with {ExceptionType}.", ex.GetType().Name);
            result = RegistryErrors.FromException<IReadOnlyList<KrsNumber>>(ex);
        }

        _cache.Set(Source, OpBulletin, cacheId, result, options.CacheDuration, options.NotFoundCacheDuration);
        return result;
    }

    private static async Task<RegistryResult<IReadOnlyList<KrsNumber>>> HandleBulletinResponseAsync(
        HttpResponseMessage response, CancellationToken ct)
    {
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            return RegistryErrors.Fail<IReadOnlyList<KrsNumber>>(
                RegistryErrorKind.InvalidInput, "invalid_input", "The bulletin date is not available (only dates after 2021-12-08).");
        }

        var statusError = MapHttpError<IReadOnlyList<KrsNumber>>(response.StatusCode);
        if (statusError is not null)
        {
            return statusError;
        }

        JsonElement root;
        try
        {
            var json = await RegistryTransport.ReadStringAsync(response, ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            root = doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return RegistryErrors.Fail<IReadOnlyList<KrsNumber>>(RegistryErrorKind.InvalidResponse, "invalid_response", "The KRS bulletin is not valid JSON.");
        }

        var numbers = ExtractKrsNumbers(root);
        return new RegistryResult<IReadOnlyList<KrsNumber>>.Found(numbers);
    }

    /// <summary>
    /// Tolerantly extracts KRS numbers from the bulletin payload: the API has
    /// returned both plain arrays of numbers/strings and wrapped objects —
    /// any property named krs/numerKRS (string or number) is collected.
    /// </summary>
    private static IReadOnlyList<KrsNumber> ExtractKrsNumbers(JsonElement root)
    {
        var results = new List<KrsNumber>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        Collect(root);
        return results;

        void Collect(JsonElement element)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Array:
                    foreach (var item in element.EnumerateArray())
                    {
                        Collect(item);
                    }

                    break;
                case JsonValueKind.Object:
                    foreach (var prop in element.EnumerateObject())
                    {
                        if ((prop.NameEquals("krs") || prop.NameEquals("numerKRS"))
                            && prop.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number)
                        {
                            var text = prop.Value.ValueKind == JsonValueKind.Number
                                ? prop.Value.GetRawText()
                                : prop.Value.GetString();
                            if (KrsNumber.TryParse(text, out var parsed) && seen.Add(parsed.Value))
                            {
                                results.Add(parsed);
                            }
                        }
                        else
                        {
                            Collect(prop.Value);
                        }
                    }

                    break;
                case JsonValueKind.String:
                    if (KrsNumber.TryParse(element.GetString(), out var krs) && seen.Add(krs.Value))
                    {
                        results.Add(krs);
                    }

                    break;
            }
        }
    }

    private async Task<RegistryResult<KrsExtract>> ParseExtractAsync(HttpResponseMessage response, CancellationToken ct)
    {
        string json;
        try
        {
            json = await RegistryTransport.ReadStringAsync(response, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return RegistryErrors.FromException<KrsExtract>(ex);
        }

        JsonElement raw;
        KrsOdpisDto? dto;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("odpis", out var odpis) || odpis.ValueKind != JsonValueKind.Object)
            {
                return RegistryErrors.Fail<KrsExtract>(RegistryErrorKind.InvalidResponse, "invalid_response", "The KRS response has no 'odpis' object.");
            }

            raw = odpis.Clone();
            dto = raw.Deserialize<KrsOdpisDto>(RegistryJson.Options);
        }
        catch (JsonException)
        {
            return RegistryErrors.Fail<KrsExtract>(RegistryErrorKind.InvalidResponse, "invalid_response", "The KRS extract is not valid JSON.");
        }

        if (dto is null)
        {
            return RegistryErrors.Fail<KrsExtract>(RegistryErrorKind.InvalidResponse, "invalid_response", "The KRS extract body is empty.");
        }

        var name = dto.Dane?.Dzial1?.DanePodmiotu?.Nazwa;
        return new RegistryResult<KrsExtract>.Found(KrsExtractMapper.Map(dto, raw, name));
    }

    private static RegistryResult<T>? MapHttpError<T>(HttpStatusCode code)
    {
        if (code == HttpStatusCode.OK || code == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (code == HttpStatusCode.TooManyRequests)
        {
            return RegistryErrors.Fail<T>(RegistryErrorKind.RateLimited, "rate_limited");
        }

        return RegistryErrors.Fail<T>(RegistryErrorKind.ServiceError, $"http_{(int)code}", $"KRS answered HTTP {(int)code}.");
    }

    /// <summary>Serializes requests: at most one in flight, spaced by MinRequestInterval.</summary>
    private async Task WaitTurnAsync(TimeSpan minInterval, CancellationToken ct)
    {
        if (minInterval <= TimeSpan.Zero)
        {
            return;
        }

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var elapsed = _time.GetUtcNow() - _lastRequest;
            var wait = minInterval - elapsed;
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, ct).ConfigureAwait(false);
            }

            _lastRequest = _time.GetUtcNow();
        }
        finally
        {
            _gate.Release();
        }
    }

    private static Uri Endpoint(RegistrySourceOptions options, string path)
        => new(options.BaseUrl.TrimEnd('/') + "/" + path);
}
