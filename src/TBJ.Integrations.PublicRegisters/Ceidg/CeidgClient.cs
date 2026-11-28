using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TBJ.Integrations.PublicRegisters.Diagnostics;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Internal;
using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.Ceidg;

/// <summary>CEIDG v3 API client with Bearer auth and a local sliding-window budget.</summary>
internal sealed class CeidgClient : ICeidgClient
{
    private const string Source = PublicRegistersMetrics.Sources.Ceidg;
    private const string OpSearch = "search";
    private const string OpCompany = "company";

    private readonly HttpClient _http;
    private readonly IOptionsMonitor<CeidgOptions> _options;
    private readonly RegistryResultCache _cache;
    private readonly CeidgRequestBudget _budget;
    private readonly ILogger _logger;

    public CeidgClient(
        HttpClient http,
        IOptionsMonitor<CeidgOptions> options,
        RegistryResultCache cache,
        CeidgRequestBudget budget,
        ILoggerFactory loggerFactory)
    {
        _http = http;
        _options = options;
        _cache = cache;
        _budget = budget;
        _logger = PublicRegistersLogCategories.CreateLogger(loggerFactory, typeof(CeidgClient));
    }

    /// <inheritdoc />
    public Task<RegistryResult<CeidgSearchResult>> SearchAsync(CeidgSearchQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.IsEmpty)
        {
            return Task.FromResult(RegistryErrors.Fail<CeidgSearchResult>(
                RegistryErrorKind.InvalidInput, "invalid_input", "At least one search criterion is required."));
        }

        if (query.Page is < 0 || query.Limit is <= 0)
        {
            return Task.FromResult(RegistryErrors.Fail<CeidgSearchResult>(
                RegistryErrorKind.InvalidInput, "invalid_input", "Page must be >= 0 and Limit must be positive."));
        }

        return RegistryCall.RunAsync(Source, OpSearch, _logger, () => SearchCoreAsync(query, ct));
    }

    private async Task<RegistryResult<CeidgSearchResult>> SearchCoreAsync(CeidgSearchQuery query, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!IsConfigured(options))
        {
            return RegistryErrors.Fail<CeidgSearchResult>(RegistryErrorKind.NotConfigured, "not_configured");
        }

        var cacheId = CacheKey(query);
        var cacheEnabled = RegistryResultCache.Enabled(options);
        if (_cache.TryGet<CeidgSearchResult>(Source, OpSearch, cacheId, cacheEnabled, out var cached) && cached is not null)
        {
            RegistryCall.RecordCacheHit(Source);
            return cached;
        }

        var queryString = BuildQueryString(query);
        var result = await SendAsync<CeidgSearchResult>(
            options, OpSearch, $"{CeidgEndpoints.Companies}?{queryString}",
            async (response, token) =>
            {
                var read = await ReadJsonAsync<CeidgSearchResponse>(response, token).ConfigureAwait(false);
                if (read.Error is not null)
                {
                    return RegistryErrors.Fail<CeidgSearchResult>(read.Error.Kind, read.Error.Code, read.Error.Detail);
                }

                var dto = read.Value;
                if (dto is null)
                {
                    return RegistryErrors.Fail<CeidgSearchResult>(RegistryErrorKind.InvalidResponse, "invalid_response", "The CEIDG search response is empty.");
                }

                var companies = (dto.firmy ?? []).Select(MapSummary).ToList();
                return new RegistryResult<CeidgSearchResult>.Found(new CeidgSearchResult
                {
                    Companies = companies,
                    Count = dto.Count,
                    Links = dto.Links is null ? null : new CeidgPageLinks
                    {
                        Next = dto.Links.Next,
                        Prev = dto.Links.Prev,
                        Self = dto.Links.Self,
                        First = dto.Links.First,
                        Last = dto.Links.Last,
                    },
                });
            }, ct).ConfigureAwait(false);

        _cache.Set(Source, OpSearch, cacheId, result, options.CacheDuration, options.NotFoundCacheDuration);
        return result;
    }

    /// <inheritdoc />
    public Task<RegistryResult<CeidgCompany>> GetCompanyAsync(string id, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return Task.FromResult(RegistryErrors.Fail<CeidgCompany>(
                RegistryErrorKind.InvalidInput, "invalid_input", "Company id cannot be empty."));
        }

        return RegistryCall.RunAsync(Source, OpCompany, _logger, () => CompanyCoreAsync($"firma/{Uri.EscapeDataString(id.Trim())}", $"id:{id.Trim()}", ct));
    }

    /// <inheritdoc />
    public Task<RegistryResult<CeidgCompany>> GetCompanyByNipAsync(Nip nip, CancellationToken ct = default)
        => RegistryCall.RunAsync(Source, OpCompany, _logger, () => CompanyCoreAsync($"firma?nip={nip.Value}", $"nip:{nip.Value}", ct));

    private async Task<RegistryResult<CeidgCompany>> CompanyCoreAsync(string pathAndQuery, string cacheKey, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!IsConfigured(options))
        {
            return RegistryErrors.Fail<CeidgCompany>(RegistryErrorKind.NotConfigured, "not_configured");
        }

        var cacheEnabled = RegistryResultCache.Enabled(options);
        if (_cache.TryGet<CeidgCompany>(Source, OpCompany, cacheKey, cacheEnabled, out var cached) && cached is not null)
        {
            RegistryCall.RecordCacheHit(Source);
            return cached;
        }

        var result = await SendAsync<CeidgCompany>(
            options, OpCompany, pathAndQuery,
            async (response, token) =>
            {
                var read = await ReadJsonAsync<CeidgCompanyResponse>(response, token).ConfigureAwait(false);
                if (read.Error is not null)
                {
                    return RegistryErrors.Fail<CeidgCompany>(read.Error.Kind, read.Error.Code, read.Error.Detail);
                }

                var dto = read.Value?.Firma?.FirstOrDefault();
                return dto is null
                    ? RegistryResult<CeidgCompany>.NotFound.Instance
                    : new RegistryResult<CeidgCompany>.Found(MapCompany(dto));
            }, ct).ConfigureAwait(false);

        _cache.Set(Source, OpCompany, cacheKey, result, options.CacheDuration, options.NotFoundCacheDuration);
        return result;
    }

    // ---- shared send pipeline ----

    private async Task<RegistryResult<T>> SendAsync<T>(
        CeidgOptions options, string operation, string pathAndQuery,
        Func<HttpResponseMessage, CancellationToken, Task<RegistryResult<T>>> handle,
        CancellationToken ct)
    {
        if (!_budget.TryConsume())
        {
            PublicRegistersMetrics.BudgetRejected.Add(1,
                new KeyValuePair<string, object?>("source", Source));
            _logger.LogInformation("CEIDG request budget exhausted; rejecting {Operation}.", operation);
            return RegistryErrors.Fail<T>(RegistryErrorKind.RateLimited, "budget", "The local request budget is exhausted.");
        }

        var url = $"{options.BaseUrl.TrimEnd('/')}/{pathAndQuery}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiToken);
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
                var httpError = MapHttpError<T>(sent.Response.StatusCode);
                if (httpError is not null)
                {
                    return httpError;
                }

                if (sent.Response.StatusCode == HttpStatusCode.NoContent)
                {
                    return RegistryResult<T>.NotFound.Instance;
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
            _logger.LogDebug(ex, "CEIDG {Operation} failed with {ExceptionType}.", operation, ex.GetType().Name);
            return RegistryErrors.FromException<T>(ex);
        }
    }

    private static RegistryResult<T>? MapHttpError<T>(HttpStatusCode code)
    {
        if (code is HttpStatusCode.OK or HttpStatusCode.NoContent)
        {
            return null;
        }

        if (code == HttpStatusCode.NotFound)
        {
            return RegistryResult<T>.NotFound.Instance;
        }

        if (code is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return RegistryErrors.Fail<T>(RegistryErrorKind.Unauthorized, "unauthorized", "The CEIDG token was rejected.");
        }

        if (code == HttpStatusCode.BadRequest)
        {
            return RegistryErrors.Fail<T>(RegistryErrorKind.InvalidInput, "invalid_input", "The CEIDG query was rejected.");
        }

        if (code == HttpStatusCode.TooManyRequests)
        {
            return RegistryErrors.Fail<T>(RegistryErrorKind.RateLimited, "rate_limited", "The CEIDG API rate limit was reached.");
        }

        return RegistryErrors.Fail<T>(
            RegistryErrorKind.ServiceError, $"http_{(int)code}", $"CEIDG answered HTTP {(int)code}.");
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
            return new JsonRead<T>(null, new RegistryError(RegistryErrorKind.InvalidResponse, "invalid_response", "The CEIDG response is not valid JSON."));
        }
    }

    private static bool IsConfigured(CeidgOptions options)
        => options.Enabled
           && !string.IsNullOrWhiteSpace(options.ApiToken)
           && RegistryOptionsGuard.IsConfigured(options);

    private static string BuildQueryString(CeidgSearchQuery query)
    {
        var parts = new List<string>();
        if (query.Nips is { Count: > 0 } nips)
        {
            parts.AddRange(nips.Select(n => $"nip={Uri.EscapeDataString(n.Value)}"));
        }

        if (query.Regons is { Count: > 0 } regons)
        {
            parts.AddRange(regons.Select(r => $"regon={Uri.EscapeDataString(r.Value)}"));
        }

        if (query.Statuses is { Count: > 0 } statuses)
        {
            parts.AddRange(statuses.Select(s => $"status={StatusName(s)}"));
        }

        if (query.Page is { } page)
        {
            parts.Add($"page={page}");
        }

        if (query.Limit is { } limit)
        {
            parts.Add($"limit={limit}");
        }

        return string.Join('&', parts);
    }

    private static string StatusName(CeidgStatus status)
        => status switch
        {
            CeidgStatus.Active => "AKTYWNY",
            CeidgStatus.Suspended => "ZAWIESZONY",
            CeidgStatus.Deleted => "WYKRESLONY",
            CeidgStatus.PendingStart => "OCZEKUJE_NA_ROZPOCZECIE_DZIALANOSCI",
            CeidgStatus.CivilCompanyOnly => "WYLACZNIE_W_FORMI_SPOLKI",
            _ => status.ToString().ToUpperInvariant(),
        };

    private static CeidgStatus ParseStatus(string? status)
        => status switch
        {
            "AKTYWNY" => CeidgStatus.Active,
            "ZAWIESZONY" => CeidgStatus.Suspended,
            "WYKRESLONY" => CeidgStatus.Deleted,
            "OCZEKUJE_NA_ROZPOCZECIE_DZIALANOSCI" => CeidgStatus.PendingStart,
            "WYLACZNIE_W_FORMI_SPOLKI" => CeidgStatus.CivilCompanyOnly,
            _ => CeidgStatus.Active,
        };

    private static string CacheKey(CeidgSearchQuery query)
    {
        var sb = new StringBuilder();
        if (query.Nips is { Count: > 0 } nips)
        {
            sb.Append("nip:").Append(string.Join(',', nips.Select(n => n.Value))).Append('|');
        }

        if (query.Regons is { Count: > 0 } regons)
        {
            sb.Append("regon:").Append(string.Join(',', regons.Select(r => r.Value))).Append('|');
        }

        if (query.Statuses is { Count: > 0 } statuses)
        {
            sb.Append("st:").Append(string.Join(',', statuses.Select(StatusName))).Append('|');
        }

        sb.Append("p:").Append(query.Page).Append("|l:").Append(query.Limit);
        return sb.ToString();
    }

    private static CeidgCompanySummary MapSummary(CeidgCompanySummaryDto dto)
        => new()
        {
            Id = dto.Id ?? string.Empty,
            Name = dto.Nazwa,
            Status = ParseStatus(dto.Status),
            StartDate = dto.DataRozpoczecia,
            Link = dto.Link,
            Address = MapAddress(dto.AdresDzialalnosci),
            Owner = MapOwner(dto.Wlasciciel),
        };

    private static CeidgCompany MapCompany(CeidgCompanyDto dto)
        => new()
        {
            Id = dto.Id ?? string.Empty,
            Name = dto.Nazwa,
            Status = ParseStatus(dto.Status),
            StatusNumber = dto.NumerStatusu?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            StartDate = dto.DataRozpoczecia,
            SuspensionDate = dto.DataZawieszenia,
            EndDate = dto.DataZakonczenia,
            RemovalDate = dto.DataWykreslenia,
            ResumptionDate = dto.DataWznowienia,
            Owner = MapOwner(dto.Wlasciciel),
            Address = MapAddress(dto.AdresDzialalnosci),
            CorrespondenceAddress = MapAddress(dto.AdresKorespondencyjny),
            AdditionalAddresses = (dto.AdresyDodatkowe ?? []).Select(MapAddress).OfType<CeidgAddress>().ToList(),
            Phone = dto.Telefon,
            Email = dto.Email,
            Website = dto.Www,
            ElectronicDeliveryAddress = dto.AdresDoreczen,
            OtherContactForm = dto.InnaFormaKontaktu,
            JointPropertyFlag = dto.WspolnoscMajatkowa,
            JointPropertyEndDate = dto.WspolnoscDataUstania,
            DeathDate = dto.DataZgonu,
            SuccessionManagerStartDate = dto.ZarzadDataUstanowienia,
            SuccessionManagerEndDate = dto.ZarzadDataWygasniecia,
            RemovalBases = dto.PodstawyWykreslenia ?? [],
            PkdYear = dto.RokPkd,
            PkdCodes = (dto.Pkd ?? []).Select(p => new CeidgPkd { Code = p.Kod, Name = p.Nazwa }).ToList(),
            MainPkd = dto.PkdGlowny is null ? null : new CeidgPkd { Code = dto.PkdGlowny.Kod, Name = dto.PkdGlowny.Nazwa },
            CivilCompany = dto.Spolka is null ? null : new CeidgCivilCompany
            {
                Nip = dto.Spolka.Nip,
                Regon = dto.Spolka.Regon,
                SuspensionDate = dto.Spolka.Zawieszenia,
            },
            Bans = (dto.Zakazy ?? []).Select(b => new CeidgBan
            {
                Type = b.Typ,
                Description = b.Opis,
                Period = b.Okres,
                IssueDate = b.DataWydania,
                FinalityDate = b.DataUprawomocnienia,
            }).ToList(),
            Insolvency = (dto.Upadlosc ?? []).Select(u => new CeidgInsolvency
            {
                Kind = u.RodzajInformacji,
                RulingDate = u.DataOrzeczenia,
                TrusteeFirstName = u.Imie,
                TrusteeLastName = u.Nazwisko,
            }).ToList(),
        };

    private static CeidgAddress? MapAddress(CeidgAddressDto? dto)
        => dto is null ? null : new CeidgAddress
        {
            Street = dto.Ulica,
            Building = dto.Budynek,
            Unit = dto.Lokal,
            City = dto.Miasto,
            Voivodeship = dto.Wojewodztwo,
            County = dto.Powiat,
            Commune = dto.Gmina,
            PostalCode = dto.Kod,
            Country = dto.Kraj,
            PostOfficeBox = dto.SkrytkaPocztowa,
            AtypicalPlace = dto.OpisNietypowegoMiejsca,
            Addressee = dto.Adresat,
        };

    private static CeidgOwner? MapOwner(CeidgOwnerDto? dto)
        => dto is null ? null : new CeidgOwner
        {
            FirstName = dto.Imie,
            LastName = dto.Nazwisko,
            Nip = dto.Nip,
            NipRevoked = dto.NipUchylony,
            NipInvalidated = dto.NipUniewazniony,
            Regon = dto.Regon,
        };
}
