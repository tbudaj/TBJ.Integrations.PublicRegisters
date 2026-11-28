using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TBJ.Integrations.PublicRegisters.Diagnostics;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Internal;
using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.VatWhitelist;

/// <summary>MF VAT whitelist client (search/check/WL2) with a local daily query budget.</summary>
internal sealed class VatWhitelistClient : IVatWhitelistClient
{
    private const string Source = PublicRegistersMetrics.Sources.VatWhitelist;
    private const string OpSearch = "search";
    private const string OpCheck = "check";
    private const string OpStatus = "status";
    private const int MaxBatchSize = 30;

    private readonly HttpClient _http;
    private readonly IOptionsMonitor<VatWhitelistOptions> _options;
    private readonly RegistryResultCache _cache;
    private readonly VatWhitelistRequestBudget _budget;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;

    public VatWhitelistClient(
        HttpClient http,
        IOptionsMonitor<VatWhitelistOptions> options,
        RegistryResultCache cache,
        VatWhitelistRequestBudget budget,
        TimeProvider timeProvider,
        ILoggerFactory loggerFactory)
    {
        _http = http;
        _options = options;
        _cache = cache;
        _budget = budget;
        _time = timeProvider;
        _logger = PublicRegistersLogCategories.CreateLogger(loggerFactory, typeof(VatWhitelistClient));
    }

    /// <inheritdoc />
    public Task<RegistryResult<VatWhitelistSubject>> SearchByNipAsync(Nip nip, DateOnly? date = null, CancellationToken ct = default)
        => RegistryCall.RunAsync(Source, OpSearch, _logger, () => SearchSingleCoreAsync($"nip/{nip.Value}", $"nip:{nip.Value}", date, ct));

    /// <inheritdoc />
    public Task<RegistryResult<VatWhitelistSubject>> SearchByRegonAsync(Identifiers.Regon regon, DateOnly? date = null, CancellationToken ct = default)
        => RegistryCall.RunAsync(Source, OpSearch, _logger, () => SearchSingleCoreAsync($"regon/{regon.Value}", $"regon:{regon.Value}", date, ct));

    /// <inheritdoc />
    public Task<RegistryResult<VatWhitelistSubject>> SearchByBankAccountAsync(string account, DateOnly? date = null, CancellationToken ct = default)
    {
        var digits = NormalizeAccount(account);
        if (digits is null)
        {
            return Task.FromResult(RegistryErrors.Fail<VatWhitelistSubject>(
                RegistryErrorKind.InvalidInput, "invalid_input", "The bank account number must contain digits only."));
        }

        return RegistryCall.RunAsync(Source, OpSearch, _logger, () => SearchSingleCoreAsync($"bank-account/{digits}", $"account:{digits}", date, ct));
    }

    private async Task<RegistryResult<VatWhitelistSubject>> SearchSingleCoreAsync(
        string path, string cacheKey, DateOnly? date, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!RegistryOptionsGuard.IsConfigured(options))
        {
            return RegistryErrors.Fail<VatWhitelistSubject>(RegistryErrorKind.NotConfigured, "not_configured");
        }

        var effectiveDate = date ?? Today();
        var cacheId = $"{cacheKey}|{effectiveDate:yyyy-MM-dd}";
        var cacheEnabled = RegistryResultCache.Enabled(options);
        if (_cache.TryGet<VatWhitelistSubject>(Source, OpSearch, cacheId, cacheEnabled, out var cached) && cached is not null)
        {
            RegistryCall.RecordCacheHit(Source);
            return cached;
        }

        var result = await SendAsync<VatWhitelistSubject>(
            options, OpSearch, $"search/{path}", effectiveDate, isWl2: false, consumeBudget: true,
            async (response, token) =>
            {
                var read = await ReadJsonAsync<WlSearchResponse>(response, token).ConfigureAwait(false);
                if (read.Error is not null)
                {
                    return RegistryErrors.Fail<VatWhitelistSubject>(read.Error.Kind, read.Error.Code, read.Error.Detail);
                }

                if (read.Value?.Result is null)
                {
                    return RegistryErrors.Fail<VatWhitelistSubject>(RegistryErrorKind.InvalidResponse, "invalid_response", "The WL search response has no result.");
                }

                return read.Value.Result.Subject is null
                    ? RegistryResult<VatWhitelistSubject>.NotFound.Instance
                    : new RegistryResult<VatWhitelistSubject>.Found(MapSubject(read.Value.Result.Subject));
            }, ct).ConfigureAwait(false);

        _cache.Set(Source, OpSearch, cacheId, result, options.CacheDuration, options.NotFoundCacheDuration);
        return result;
    }

    /// <inheritdoc />
    public Task<RegistryResult<IReadOnlyList<VatWhitelistSearchEntry>>> SearchByNipsAsync(
        IReadOnlyList<Nip> nips, DateOnly? date = null, CancellationToken ct = default)
    {
        var ids = nips?.Select(n => n.Value).ToArray() ?? [];
        return BatchCoreAsync("nips", ids, date, ct);
    }

    /// <inheritdoc />
    public Task<RegistryResult<IReadOnlyList<VatWhitelistSearchEntry>>> SearchByRegonsAsync(
        IReadOnlyList<Identifiers.Regon> regons, DateOnly? date = null, CancellationToken ct = default)
    {
        var ids = regons?.Select(r => r.Value).ToArray() ?? [];
        return BatchCoreAsync("regons", ids, date, ct);
    }

    private Task<RegistryResult<IReadOnlyList<VatWhitelistSearchEntry>>> BatchCoreAsync(
        string kind, string[] ids, DateOnly? date, CancellationToken ct)
    {
        if (ids.Length == 0 || ids.Length > MaxBatchSize)
        {
            return Task.FromResult(RegistryErrors.Fail<IReadOnlyList<VatWhitelistSearchEntry>>(
                RegistryErrorKind.InvalidInput, "invalid_input", $"Batch search requires 1-{MaxBatchSize} identifiers."));
        }

        return RegistryCall.RunAsync(Source, OpSearch, _logger, () => BatchSearchCoreAsync(kind, ids, date, ct));
    }

    private async Task<RegistryResult<IReadOnlyList<VatWhitelistSearchEntry>>> BatchSearchCoreAsync(
        string kind, string[] ids, DateOnly? date, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!RegistryOptionsGuard.IsConfigured(options))
        {
            return RegistryErrors.Fail<IReadOnlyList<VatWhitelistSearchEntry>>(RegistryErrorKind.NotConfigured, "not_configured");
        }

        var effectiveDate = date ?? Today();
        var cacheId = $"batch:{kind}:{string.Join(',', ids)}|{effectiveDate:yyyy-MM-dd}";
        var cacheEnabled = RegistryResultCache.Enabled(options);
        if (_cache.TryGet<IReadOnlyList<VatWhitelistSearchEntry>>(Source, OpSearch, cacheId, cacheEnabled, out var cached) && cached is not null)
        {
            RegistryCall.RecordCacheHit(Source);
            return cached;
        }

        var result = await SendAsync<IReadOnlyList<VatWhitelistSearchEntry>>(
            options, OpSearch, $"search/{kind}/{string.Join(',', ids)}", effectiveDate, isWl2: false, consumeBudget: true,
            async (response, token) =>
            {
                var read = await ReadJsonAsync<WlSearchResponse>(response, token).ConfigureAwait(false);
                if (read.Error is not null)
                {
                    return RegistryErrors.Fail<IReadOnlyList<VatWhitelistSearchEntry>>(read.Error.Kind, read.Error.Code, read.Error.Detail);
                }

                if (read.Value?.Result is null)
                {
                    return RegistryErrors.Fail<IReadOnlyList<VatWhitelistSearchEntry>>(RegistryErrorKind.InvalidResponse, "invalid_response", "The WL search response has no result.");
                }

                var entries = (read.Value.Result.Entries ?? []).Select(e => new VatWhitelistSearchEntry
                {
                    Identifier = e.Identifier ?? string.Empty,
                    Subjects = (e.Subjects ?? []).Select(MapSubject).ToList(),
                    // The MF code is stable and PII-free; the message may echo input.
                    Error = e.Error?.Code,
                }).ToList();
                return new RegistryResult<IReadOnlyList<VatWhitelistSearchEntry>>.Found(entries);
            }, ct).ConfigureAwait(false);

        _cache.Set(Source, OpSearch, cacheId, result, options.CacheDuration, options.NotFoundCacheDuration);
        return result;
    }

    /// <inheritdoc />
    public Task<RegistryResult<VatWhitelistCheckResult>> CheckByNipAsync(Nip nip, string account, DateOnly? date = null, CancellationToken ct = default)
        => CheckEntryAsync($"nip/{nip.Value}", account, date, ct);

    /// <inheritdoc />
    public Task<RegistryResult<VatWhitelistCheckResult>> CheckByRegonAsync(Identifiers.Regon regon, string account, DateOnly? date = null, CancellationToken ct = default)
        => CheckEntryAsync($"regon/{regon.Value}", account, date, ct);

    private Task<RegistryResult<VatWhitelistCheckResult>> CheckEntryAsync(
        string idPath, string account, DateOnly? date, CancellationToken ct)
    {
        var digits = NormalizeAccount(account);
        if (digits is null)
        {
            return Task.FromResult(RegistryErrors.Fail<VatWhitelistCheckResult>(
                RegistryErrorKind.InvalidInput, "invalid_input", "The bank account number must contain digits only."));
        }

        return RegistryCall.RunAsync(Source, OpCheck, _logger, () => CheckCoreAsync(idPath, digits, date, ct));
    }

    private async Task<RegistryResult<VatWhitelistCheckResult>> CheckCoreAsync(
        string idPath, string accountDigits, DateOnly? date, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!RegistryOptionsGuard.IsConfigured(options))
        {
            return RegistryErrors.Fail<VatWhitelistCheckResult>(RegistryErrorKind.NotConfigured, "not_configured");
        }

        var effectiveDate = date ?? Today();
        var cacheId = $"check:{idPath}|{accountDigits}|{effectiveDate:yyyy-MM-dd}";
        var cacheEnabled = RegistryResultCache.Enabled(options);
        if (_cache.TryGet<VatWhitelistCheckResult>(Source, OpCheck, cacheId, cacheEnabled, out var cached) && cached is not null)
        {
            RegistryCall.RecordCacheHit(Source);
            return cached;
        }

        var result = await SendAsync<VatWhitelistCheckResult>(
            options, OpCheck, $"check/{idPath}/bank-account/{accountDigits}", effectiveDate, isWl2: false, consumeBudget: false,
            async (response, token) =>
            {
                var read = await ReadJsonAsync<WlCheckResponse>(response, token).ConfigureAwait(false);
                if (read.Error is not null)
                {
                    return RegistryErrors.Fail<VatWhitelistCheckResult>(read.Error.Kind, read.Error.Code, read.Error.Detail);
                }

                if (read.Value?.Result is null)
                {
                    return RegistryErrors.Fail<VatWhitelistCheckResult>(RegistryErrorKind.InvalidResponse, "invalid_response", "The WL check response has no result.");
                }

                return new RegistryResult<VatWhitelistCheckResult>.Found(new VatWhitelistCheckResult
                {
                    AccountAssigned = string.Equals(read.Value.Result.AccountAssigned, "TAK", StringComparison.OrdinalIgnoreCase),
                    RequestId = read.Value.Result.RequestId,
                    RequestDateTime = read.Value.Result.RequestDateTime,
                });
            }, ct).ConfigureAwait(false);

        _cache.Set(Source, OpCheck, cacheId, result, options.CacheDuration, options.NotFoundCacheDuration);
        return result;
    }

    /// <inheritdoc />
    public Task<RegistryResult<VatWhitelistStatus>> GetVatStatusAsync(Nip nip, DateOnly? date = null, CancellationToken ct = default)
        => RegistryCall.RunAsync(Source, OpStatus, _logger, () => StatusCoreAsync(nip, date, ct));

    private async Task<RegistryResult<VatWhitelistStatus>> StatusCoreAsync(Nip nip, DateOnly? date, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!RegistryOptionsGuard.IsConfigured(options))
        {
            return RegistryErrors.Fail<VatWhitelistStatus>(RegistryErrorKind.NotConfigured, "not_configured");
        }

        var effectiveDate = date ?? Today();
        var cacheId = $"wl2:nip:{nip.Value}|{effectiveDate:yyyy-MM-dd}";
        var cacheEnabled = RegistryResultCache.Enabled(options);
        if (_cache.TryGet<VatWhitelistStatus>(Source, OpStatus, cacheId, cacheEnabled, out var cached) && cached is not null)
        {
            RegistryCall.RecordCacheHit(Source);
            return cached;
        }

        var result = await SendAsync<VatWhitelistStatus>(
            options, OpStatus, $"status/nip/{nip.Value}", effectiveDate, isWl2: true, consumeBudget: false,
            async (response, token) =>
            {
                var read = await ReadJsonAsync<Wl2StatusResponse>(response, token).ConfigureAwait(false);
                if (read.Error is not null)
                {
                    return RegistryErrors.Fail<VatWhitelistStatus>(read.Error.Kind, read.Error.Code, read.Error.Detail);
                }

                var subject = read.Value?.Result?.Subject;
                if (subject is null)
                {
                    return RegistryErrors.Fail<VatWhitelistStatus>(RegistryErrorKind.InvalidResponse, "invalid_response", "The WL2 response has no subject.");
                }

                var code = ParseStatusCode(subject.StatusCode);
                if (code is VatWhitelistStatusCode.InvalidQuery or VatWhitelistStatusCode.DateOutOfRange
                    or VatWhitelistStatusCode.ServiceInactive)
                {
                    var kind = code == VatWhitelistStatusCode.ServiceInactive
                        ? RegistryErrorKind.ServiceError
                        : RegistryErrorKind.InvalidInput;
                    return RegistryErrors.Fail<VatWhitelistStatus>(kind, $"WL2-{subject.StatusCode}", subject.Status);
                }

                return new RegistryResult<VatWhitelistStatus>.Found(new VatWhitelistStatus
                {
                    Nip = subject.Nip ?? nip.Value,
                    Status = subject.Status,
                    StatusCode = code,
                    StatusVat = subject.StatusVat,
                    RequestedDate = subject.RequestedDate,
                    ResponseDateTime = subject.ResponseDateTime,
                    RequestId = subject.RequestId,
                });
            }, ct).ConfigureAwait(false);

        _cache.Set(Source, OpStatus, cacheId, result, options.CacheDuration, options.NotFoundCacheDuration);
        return result;
    }

    // ---- shared send pipeline ----

    private async Task<RegistryResult<T>> SendAsync<T>(
        VatWhitelistOptions options, string operation, string path, DateOnly date,
        bool isWl2, bool consumeBudget,
        Func<HttpResponseMessage, CancellationToken, Task<RegistryResult<T>>> handle,
        CancellationToken ct)
    {
        if (consumeBudget && !_budget.TryConsume())
        {
            PublicRegistersMetrics.BudgetRejected.Add(1,
                new KeyValuePair<string, object?>("source", Source));
            _logger.LogInformation("VAT whitelist daily query budget exhausted; rejecting {Operation}.", operation);
            return RegistryErrors.Fail<T>(RegistryErrorKind.RateLimited, "budget", "The local daily query budget is exhausted.");
        }

        var baseUrl = isWl2 ? options.ResolveWl2BaseUrl() : options.BaseUrl;
        var url = $"{baseUrl.TrimEnd('/')}/{path}?date={date:yyyy-MM-dd}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            var sent = await RegistryTransport.SendAsync(_http, request, options.Timeout, ct).ConfigureAwait(false);
            if (!sent.IsSuccess)
            {
                return RegistryErrors.Fail<T>(sent.Error!.Kind, sent.Error.Code, sent.Error.Detail);
            }

            using (sent.Response)
            {
                var httpError = await MapHttpErrorAsync<T>(sent.Response, ct).ConfigureAwait(false);
                if (httpError is not null)
                {
                    return httpError;
                }

                return await handle(sent.Response, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "VAT whitelist {Operation} failed with {ExceptionType}.", operation, ex.GetType().Name);
            return RegistryErrors.FromException<T>(ex);
        }
    }

    private async Task<RegistryResult<T>?> MapHttpErrorAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        var code = response.StatusCode;
        if (code == HttpStatusCode.OK)
        {
            return null;
        }

        if (code == HttpStatusCode.BadRequest)
        {
            // MF returns {"message","code"} — WL-1xx are input-validation errors.
            WlErrorResponse? error = null;
            try
            {
                error = await response.Content.ReadFromJsonAsync<WlErrorResponse>(RegistryJson.Options, ct).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                // fall through to generic mapping
            }

            var wlCode = error?.Code;
            var isInput = wlCode?.StartsWith("WL-1", StringComparison.Ordinal) == true;
            return RegistryErrors.Fail<T>(
                isInput ? RegistryErrorKind.InvalidInput : RegistryErrorKind.ServiceError,
                string.IsNullOrEmpty(wlCode) ? "invalid_input" : wlCode,
                error?.Message ?? $"MF answered HTTP {(int)code}.");
        }

        if (code == HttpStatusCode.TooManyRequests)
        {
            // Logged centrally by RegistryCall as upstream throttling.
            return RegistryErrors.Fail<T>(RegistryErrorKind.RateLimited, "rate_limited", "The MF API rate limit was reached.");
        }

        return RegistryErrors.Fail<T>(
            RegistryErrorKind.ServiceError, $"http_{(int)code}", $"MF answered HTTP {(int)code}.");
    }

    private readonly record struct JsonRead<T>(T? Value, RegistryError? Error);

    private static async Task<JsonRead<T>> ReadJsonAsync<T>(HttpResponseMessage response, CancellationToken ct)
        where T : class
    {
        try
        {
            var value = await response.Content.ReadFromJsonAsync<T>(RegistryJson.Options, ct).ConfigureAwait(false);
            return new JsonRead<T>(value, null);
        }
        catch (JsonException)
        {
            return new JsonRead<T>(null, new RegistryError(RegistryErrorKind.InvalidResponse, "invalid_response", "The MF response is not valid JSON."));
        }
    }

    private static VatWhitelistSubject MapSubject(WlSubjectDto dto) => new()
    {
        Name = dto.Name,
        Nip = dto.Nip,
        Regon = dto.Regon,
        Pesel = dto.Pesel,
        Krs = dto.Krs,
        StatusVat = MapVatStatus(dto.StatusVat),
        ResidenceAddress = dto.ResidenceAddress,
        WorkingAddress = dto.WorkingAddress,
        Representatives = (dto.Representatives ?? []).Select(MapPerson).ToList(),
        AuthorizedClerks = (dto.AuthorizedClerks ?? []).Select(MapPerson).ToList(),
        Partners = (dto.Partners ?? []).Select(MapPerson).ToList(),
        RegistrationLegalDate = dto.RegistrationLegalDate,
        RegistrationDenialDate = dto.RegistrationDenialDate,
        RegistrationDenialBasis = dto.RegistrationDenialBasis,
        RestorationDate = dto.RestorationDate,
        RestorationBasis = dto.RestorationBasis,
        RemovalDate = dto.RemovalDate,
        ExemptionSmeDate = dto.ExemptionSmeDate,
        RemovalBasis = dto.RemovalBasis,
        AccountNumbers = dto.AccountNumbers ?? [],
        HasVirtualAccounts = dto.HasVirtualAccounts,
    };

    private static VatWhitelistPerson MapPerson(WlPersonDto dto) => new()
    {
        CompanyName = dto.CompanyName,
        FirstName = dto.FirstName,
        LastName = dto.LastName,
        Pesel = dto.Pesel,
        Nip = dto.Nip,
    };

    private static VatWhitelistVatStatus MapVatStatus(string? statusVat)
        => statusVat switch
        {
            "Czynny" => VatWhitelistVatStatus.Active,
            "Zwolniony" => VatWhitelistVatStatus.Exempt,
            "Niezarejestrowany" => VatWhitelistVatStatus.NotRegistered,
            _ => VatWhitelistVatStatus.Unknown,
        };

    private static VatWhitelistStatusCode ParseStatusCode(string? code)
        => code switch
        {
            "B" => VatWhitelistStatusCode.NotInRegister,
            "N" => VatWhitelistStatusCode.NotRegistered,
            "C" => VatWhitelistStatusCode.Active,
            "Z" => VatWhitelistStatusCode.Exempt,
            "I" => VatWhitelistStatusCode.InvalidQuery,
            "D" => VatWhitelistStatusCode.DateOutOfRange,
            "X" => VatWhitelistStatusCode.ServiceInactive,
            _ => VatWhitelistStatusCode.Unknown,
        };

    private static string? NormalizeAccount(string? account)
    {
        if (string.IsNullOrWhiteSpace(account))
        {
            return null;
        }

        var chars = account.Where(c => c is not (' ' or '-')).ToArray();
        return chars.Length > 0 && chars.All(char.IsAsciiDigit) ? new string(chars) : null;
    }

    private DateOnly Today() => RegistryTimeZones.Today(_time);
}
