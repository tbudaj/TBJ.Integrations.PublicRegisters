using System.Text;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TBJ.Integrations.PublicRegisters.Diagnostics;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Internal;
using TBJ.Integrations.PublicRegisters.Lookup;
using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.Regon;

/// <summary>GUS BIR client: fresh SOAP session per call, fail-closed error mapping.</summary>
internal sealed class RegonClient : IRegonClient
{
    private const string Source = PublicRegistersMetrics.Sources.Regon;
    private const string OpLogin = "login";
    private const string OpSearch = "search";
    private const string OpReport = "report";
    private const string OpValue = "value";
    private const string OpLogout = "logout";

    private readonly HttpClient _http;
    private readonly IOptionsMonitor<RegonOptions> _options;
    private readonly RegistryResultCache _cache;
    private readonly ILogger _logger;

    public RegonClient(
        HttpClient http,
        IOptionsMonitor<RegonOptions> options,
        RegistryResultCache cache,
        ILoggerFactory loggerFactory)
    {
        _http = http;
        _options = options;
        _cache = cache;
        _logger = PublicRegistersLogCategories.CreateLogger(loggerFactory, typeof(RegonClient));
    }

    /// <inheritdoc />
    public Task<RegistryResult<IReadOnlyList<RegonSearchEntry>>> SearchAsync(RegonSearchQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var invalid = query.Validate();
        if (invalid is not null)
        {
            return Task.FromResult(RegistryErrors.Fail<IReadOnlyList<RegonSearchEntry>>(invalid.Kind, invalid.Code, invalid.Detail));
        }

        return RegistryCall.RunAsync(Source, OpSearch, _logger, () => SearchCoreAsync(query, ct));
    }

    private async Task<RegistryResult<IReadOnlyList<RegonSearchEntry>>> SearchCoreAsync(RegonSearchQuery query, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!IsConfigured(options))
        {
            return RegistryErrors.Fail<IReadOnlyList<RegonSearchEntry>>(RegistryErrorKind.NotConfigured, "not_configured");
        }

        var cacheId = CacheKey(query);
        var cacheEnabled = RegistryResultCache.Enabled(options);
        if (cacheId is not null
            && _cache.TryGet<IReadOnlyList<RegonSearchEntry>>(Source, OpSearch, cacheId, cacheEnabled, out var cached)
            && cached is not null)
        {
            RegistryCall.RecordCacheHit(Source);
            return cached;
        }

        var result = await WithSessionAsync<IReadOnlyList<RegonSearchEntry>>(
            options, OpSearch, async sessionId =>
            {
                var searchResponse = await SendSoapAsync(
                    RegonSoap.SearchRequest(query), "DaneSzukajPodmioty", sessionId, options, ct).ConfigureAwait(false);
                var rows = ParseSearchRows(searchResponse, out var serviceReportedNotFound);
                if (rows is null)
                {
                    return serviceReportedNotFound
                        ? RegistryResult<IReadOnlyList<RegonSearchEntry>>.NotFound.Instance
                        : await DiagnoseEmptySearchAsync<IReadOnlyList<RegonSearchEntry>>(sessionId, options, ct).ConfigureAwait(false);
                }

                var entries = rows.Select(MapSearchEntry).ToList();
                return new RegistryResult<IReadOnlyList<RegonSearchEntry>>.Found(entries);
            }, ct).ConfigureAwait(false);

        if (cacheId is not null)
        {
            _cache.Set(Source, OpSearch, cacheId, result, options.CacheDuration, options.NotFoundCacheDuration);
        }

        return result;
    }

    /// <inheritdoc />
    public Task<RegistryResult<RegonReport>> GetFullReportAsync(Identifiers.Regon regon, RegonReportType report, CancellationToken ct = default)
    {
        if (regon.Value is null)
        {
            return Task.FromResult(RegistryErrors.Fail<RegonReport>(RegistryErrorKind.InvalidInput, "invalid_input", "The REGON is empty."));
        }

        return RegistryCall.RunAsync(Source, OpReport, _logger, () => ReportCoreAsync(regon, report, ct));
    }

    private async Task<RegistryResult<RegonReport>> ReportCoreAsync(Identifiers.Regon regon, RegonReportType report, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!IsConfigured(options))
        {
            return RegistryErrors.Fail<RegonReport>(RegistryErrorKind.NotConfigured, "not_configured");
        }

        var cacheId = $"report:{regon.Value}|{report}";
        var cacheEnabled = RegistryResultCache.Enabled(options);
        if (_cache.TryGet<RegonReport>(Source, OpReport, cacheId, cacheEnabled, out var cached) && cached is not null)
        {
            RegistryCall.RecordCacheHit(Source);
            return cached;
        }

        var result = await WithSessionAsync<RegonReport>(
            options, OpReport, async sessionId =>
            {
                var response = await SendSoapAsync(
                    RegonSoap.ReportRequest(regon.Value, report.ToString()),
                    "DanePobierzPelnyRaport", sessionId, options, ct).ConfigureAwait(false);
                var reportRoot = RegonSoap.ExtractResultRoot(
                    response.Element(RegonSoap.Contract + "DanePobierzPelnyRaportResult"))
                    ?? throw new RegonCallException(InvalidResponse("The report payload is empty."));
                return new RegistryResult<RegonReport>.Found(MapReport(report.ToString(), reportRoot));
            }, ct).ConfigureAwait(false);

        _cache.Set(Source, OpReport, cacheId, result, options.CacheDuration, options.NotFoundCacheDuration);
        return result;
    }

    /// <inheritdoc />
    public Task<RegistryResult<string>> GetValueAsync(RegonParameter parameter, CancellationToken ct = default)
        => RegistryCall.RunAsync(Source, OpValue, _logger, () => ValueCoreAsync(parameter, ct));

    private async Task<RegistryResult<string>> ValueCoreAsync(RegonParameter parameter, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!IsConfigured(options))
        {
            return RegistryErrors.Fail<string>(RegistryErrorKind.NotConfigured, "not_configured");
        }

        return await WithSessionAsync<string>(
            options, OpValue, async sessionId =>
            {
                var value = await ReadValueInSessionAsync(parameter, sessionId, options, ct).ConfigureAwait(false);
                return string.IsNullOrEmpty(value)
                    ? RegistryResult<string>.NotFound.Instance
                    : new RegistryResult<string>.Found(value);
            }, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<RegistryResult<RegonEntity>> FindMainEntityAsync(EntityIdentifier identifier, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        return RegistryCall.RunAsync(Source, OpSearch, _logger, () => FindMainEntityCoreAsync(identifier, ct));
    }

    private async Task<RegistryResult<RegonEntity>> FindMainEntityCoreAsync(EntityIdentifier identifier, CancellationToken ct)
    {
        var query = identifier.Kind switch
        {
            EntityIdentifierKind.Nip => new RegonSearchQuery { Nip = identifier.Nip },
            EntityIdentifierKind.Regon => new RegonSearchQuery { Regon = identifier.Regon },
            EntityIdentifierKind.Krs => new RegonSearchQuery { Krs = identifier.Krs },
            _ => new RegonSearchQuery(),
        };

        var options = _options.CurrentValue;
        if (!IsConfigured(options))
        {
            return RegistryErrors.Fail<RegonEntity>(RegistryErrorKind.NotConfigured, "not_configured");
        }

        return await WithSessionAsync<RegonEntity>(
            options, OpSearch, async sessionId =>
            {
                var searchResponse = await SendSoapAsync(
                    RegonSoap.SearchRequest(query), "DaneSzukajPodmioty", sessionId, options, ct).ConfigureAwait(false);
                var rows = ParseSearchRows(searchResponse, out var serviceReportedNotFound);
                if (rows is null)
                {
                    return serviceReportedNotFound
                        ? RegistryResult<RegonEntity>.NotFound.Instance
                        : await DiagnoseEmptySearchAsync<RegonEntity>(sessionId, options, ct).ConfigureAwait(false);
                }

                // Prefer a non-terminated P/F row; skip LP/LF local units.
                var candidates = rows
                    .Where(row => Value(row, "Typ") is "P" or "F")
                    .Select(row => (Row: row, Entry: MapSearchEntry(row)))
                    .ToList();
                if (candidates.Count == 0)
                {
                    return RegistryResult<RegonEntity>.NotFound.Instance;
                }

                var chosen = candidates.FirstOrDefault(c => !IsTerminated(c.Row));
                if (chosen.Row is null)
                {
                    chosen = candidates[0];
                }

                var reportName = ReportNameOf(chosen.Row)
                    ?? throw new RegonCallException(InvalidResponse("Cannot select a report for the entity type."));
                var reportResponse = await SendSoapAsync(
                    RegonSoap.ReportRequest(Value(chosen.Row, "Regon")!, reportName),
                    "DanePobierzPelnyRaport", sessionId, options, ct).ConfigureAwait(false);
                var reportRoot = RegonSoap.ExtractResultRoot(
                    reportResponse.Element(RegonSoap.Contract + "DanePobierzPelnyRaportResult"))
                    ?? throw new RegonCallException(InvalidResponse("The report payload is empty."));
                var report = MapReport(reportName, reportRoot);

                return new RegistryResult<RegonEntity>.Found(new RegonEntity
                {
                    SearchEntry = chosen.Entry,
                    Report = report,
                    ActivityStatus = DeriveActivityStatus(report.Fields, chosen.Row),
                });
            }, ct).ConfigureAwait(false);
    }

    private async Task<string?> ReadValueInSessionAsync(
        RegonParameter parameter, string sessionId, RegonOptions options, CancellationToken ct)
    {
        var response = await SendSoapAsync(
            RegonSoap.ValueRequest(parameter), "GetValue", sessionId, options, ct,
            RegonSoap.GetValueAction, RegonSoap.ContractValue).ConfigureAwait(false);
        var resultElement = response.Descendants().FirstOrDefault(e => e.Name.LocalName == "GetValueResult");
        return resultElement?.Value.Trim();
    }

    private async Task<RegistryResult<T>> DiagnoseEmptySearchAsync<T>(
        string sessionId, RegonOptions options, CancellationToken ct)
    {
        string? code;
        try
        {
            code = await ReadValueInSessionAsync(RegonParameter.KomunikatKod, sessionId, options, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return RegistryErrors.Fail<T>(RegistryErrorKind.ServiceError, "bir_unknown", exception.GetType().Name);
        }

        var normalizedCode = code?.Trim();
        if (normalizedCode == "4")
        {
            return RegistryResult<T>.NotFound.Instance;
        }

        string? detail = null;
        try
        {
            detail = await ReadValueInSessionAsync(RegonParameter.KomunikatTresc, sessionId, options, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            detail = exception.GetType().Name;
        }

        return string.IsNullOrEmpty(normalizedCode)
            ? RegistryErrors.Fail<T>(RegistryErrorKind.ServiceError, "bir_unknown", detail)
            : RegistryErrors.Fail<T>(RegistryErrorKind.ServiceError, $"bir_{normalizedCode}", detail);
    }

    // ---- session orchestration ----

    private async Task<RegistryResult<T>> WithSessionAsync<T>(
        RegonOptions options, string operation,
        Func<string, Task<RegistryResult<T>>> core, CancellationToken ct)
    {
        string? sessionId = null;
        try
        {
            var loginResponse = await SendSoapAsync(
                RegonSoap.LoginRequest(options.ApiKey), "Zaloguj", null, options, ct).ConfigureAwait(false);
            var sid = loginResponse.Element(RegonSoap.Contract + "ZalogujResult")?.Value.Trim();
            if (string.IsNullOrEmpty(sid))
            {
                return RegistryErrors.Fail<T>(RegistryErrorKind.Unauthorized, "unauthorized", "The BIR service rejected the API key.");
            }

            sessionId = sid;
            return await core(sessionId).ConfigureAwait(false);
        }
        catch (RegonCallException exception)
        {
            _logger.LogDebug("BIR {Operation} failed ({ErrorCode}).", operation, exception.Error.Code);
            return RegistryErrors.Fail<T>(exception.Error.Kind, exception.Error.Code, exception.Error.Detail);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return RegistryErrors.Fail<T>(RegistryErrorKind.Timeout, "timeout", "The BIR request timed out.");
        }
        catch (HttpRequestException)
        {
            return RegistryErrors.Fail<T>(RegistryErrorKind.Network, "network_error", "A network error occurred while contacting the BIR service.");
        }
        catch (XmlException)
        {
            return RegistryErrors.Fail<T>(RegistryErrorKind.InvalidResponse, "invalid_response", "The BIR response is not valid XML.");
        }
        catch (Exception exception)
        {
            _logger.LogDebug(exception, "BIR {Operation} failed with {ExceptionType}.", operation, exception.GetType().Name);
            return RegistryErrors.Fail<T>(RegistryErrorKind.ServiceError, "unexpected_error", exception.GetType().Name);
        }
        finally
        {
            if (sessionId is not null)
            {
                await TryLogoutAsync(sessionId, options, ct).ConfigureAwait(false);
            }
        }
    }

    private async Task TryLogoutAsync(string sessionId, RegonOptions options, CancellationToken ct)
    {
        try
        {
            await SendSoapAsync(
                RegonSoap.LogoutRequest(sessionId), "Wyloguj", sessionId, options, ct).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            _logger.LogDebug("BIR logout failed ({ExceptionType}).", exception.GetType().Name);
        }
    }

    private async Task<XElement> SendSoapAsync(
        XElement operation, string action, string? sessionId, RegonOptions options,
        CancellationToken ct, string? actionOverride = null, XNamespace? elementNs = null)
    {
        var actionUri = actionOverride ?? RegonSoap.Action(action);
        var envelope = RegonSoap.BuildEnvelope(options.BaseUrl, actionUri, operation);
        using var content = new StringContent(
            envelope.ToString(SaveOptions.DisableFormatting), Encoding.UTF8, "application/soap+xml");
        using var request = new HttpRequestMessage(HttpMethod.Post, options.BaseUrl) { Content = content };
        if (sessionId is not null)
        {
            request.Headers.TryAddWithoutValidation("sid", sessionId);
        }

        var sent = await RegistryTransport.SendAsync(_http, request, options.Timeout, ct).ConfigureAwait(false);
        if (!sent.IsSuccess)
        {
            throw new RegonCallException(sent.Error!);
        }

        using (sent.Response)
        {
            var body = await RegonSoap.ReadBodyAsync(sent.Response, ct).ConfigureAwait(false);
            if (body?.Name.LocalName == "Fault")
            {
                throw new RegonCallException(ServiceError("soap_fault", "The BIR service returned a SOAP fault."));
            }

            if (!sent.Response.IsSuccessStatusCode)
            {
                throw new RegonCallException(ServiceError($"http_{(int)sent.Response.StatusCode}", $"The BIR service answered HTTP {(int)sent.Response.StatusCode}."));
            }

            return body ?? throw new RegonCallException(InvalidResponse("The BIR response body is empty or not XML."));
        }
    }

    /// <summary>
    /// Parses <c>DaneSzukajPodmiotyResult</c> rows. Returns null for an empty result
    /// or service error code 4; <paramref name="serviceReportedNotFound"/> tells the
    /// caller whether code 4 was already present in the payload. Other service error
    /// codes throw <see cref="RegonCallException"/>.
    /// </summary>
    private static List<XElement>? ParseSearchRows(XElement searchResponse, out bool serviceReportedNotFound)
    {
        serviceReportedNotFound = false;
        var searchResult = RegonSoap.ExtractResultRoot(
            searchResponse.Element(RegonSoap.Contract + "DaneSzukajPodmiotyResult"));
        if (searchResult is null)
        {
            return null;
        }

        var rows = searchResult.Elements("dane").ToList();
        var errorCode = rows
            .Select(row => Value(row, "ErrorCode")?.Trim())
            .FirstOrDefault(code => code is not null);
        if (errorCode is "4")
        {
            serviceReportedNotFound = true;
            return null;
        }

        if (errorCode is not null)
        {
            throw new RegonCallException(ServiceError("search_error", $"The search reported service error code {errorCode}."));
        }

        return rows.Count == 0 ? null : rows;
    }

    // ---- mapping ----

    private static RegonSearchEntry MapSearchEntry(XElement row) => new()
    {
        Regon = Value(row, "Regon"),
        Nip = Value(row, "Nip"),
        NipStatus = Value(row, "StatusNip"),
        Name = Value(row, "Nazwa"),
        Voivodeship = Value(row, "Wojewodztwo"),
        County = Value(row, "Powiat"),
        Commune = Value(row, "Gmina"),
        Town = Value(row, "Miejscowosc"),
        PostalCode = Value(row, "KodPocztowy"),
        Street = Value(row, "Ulica"),
        BuildingNumber = Value(row, "NrNieruchomosci"),
        UnitNumber = Value(row, "NrLokalu"),
        Type = Value(row, "Typ"),
        SilosId = Value(row, "SilosID"),
        ActivityEndDate = ParseDate(Value(row, "DataZakonczeniaDzialalnosci")),
        PostTown = Value(row, "MiejscowoscPoczty"),
    };

    /// <summary>
    /// Maps a report root: multiple <c>dane</c> elements → Rows; a single one →
    /// Fields. Nested elements inside a row are flattened with dotted names.
    /// </summary>
    private static RegonReport MapReport(string reportName, XElement reportRoot)
    {
        var daneElements = reportRoot.Elements("dane").ToList();
        if (daneElements.Count == 0)
        {
            return new RegonReport { ReportName = reportName };
        }

        if (daneElements.Count == 1)
        {
            return new RegonReport
            {
                ReportName = reportName,
                Fields = Flatten(daneElements[0]),
            };
        }

        return new RegonReport
        {
            ReportName = reportName,
            Rows = daneElements.Select(Flatten).ToList(),
        };
    }

    private static IReadOnlyDictionary<string, string> Flatten(XElement element)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var child in element.Elements())
        {
            if (!child.HasElements)
            {
                var text = child.Value.Trim();
                if (text.Length > 0)
                {
                    fields[child.Name.LocalName] = text;
                }
            }
            else
            {
                foreach (var grandChild in child.Descendants().Where(d => !d.HasElements))
                {
                    var path = $"{child.Name.LocalName}.{grandChild.Name.LocalName}";
                    var text = grandChild.Value.Trim();
                    if (text.Length > 0 && !fields.ContainsKey(path))
                    {
                        fields[path] = text;
                    }
                }
            }
        }

        return fields;
    }

    private static string? ReportNameOf(XElement row)
        => Value(row, "Typ") == "P"
            ? nameof(RegonReportType.BIR12OsPrawna)
            : Value(row, "SilosID") switch
            {
                "1" => nameof(RegonReportType.BIR12OsFizycznaDzialalnoscCeidg),
                "2" => nameof(RegonReportType.BIR12OsFizycznaDzialalnoscRolnicza),
                "3" => nameof(RegonReportType.BIR12OsFizycznaDzialalnoscPozostala),
                _ => null,
            };

    private static bool IsTerminated(XElement row)
        => Value(row, "DataZakonczeniaDzialalnosci") is not null
            || (Value(row, "Typ") == "F" && Value(row, "SilosID") == "4");

    private static RegonActivityStatus DeriveActivityStatus(
        IReadOnlyDictionary<string, string>? fields, XElement row)
    {
        var terminated = IsTerminated(row)
            || (fields is not null && (Has(fields, "fiz_dataZakonczeniaDzialalnosci")
                || Has(fields, "fiz_dataSkresleniaZRegon")
                || Has(fields, "fiz_dataSkresleniaDzialalnosciZRegon")
                || Has(fields, "fizC_dataSkresleniaZRejestruEwidencji")
                || Has(fields, "praw_dataZakonczeniaDzialalnosci")
                || Has(fields, "praw_dataSkresleniaZRegon")));
        if (terminated)
        {
            return RegonActivityStatus.Terminated;
        }

        var suspendedAt = First(fields, "fiz_dataZawieszeniaDzialalnosci", "praw_dataZawieszeniaDzialalnosci");
        var resumedAt = First(fields, "fiz_dataWznowieniaDzialalnosci", "praw_dataWznowieniaDzialalnosci");
        if (suspendedAt is not null && (resumedAt is null || string.CompareOrdinal(resumedAt, suspendedAt) <= 0))
        {
            return RegonActivityStatus.Suspended;
        }

        if (fields is null)
        {
            return RegonActivityStatus.Unknown;
        }

        return RegonActivityStatus.Active;
    }

    private static bool Has(IReadOnlyDictionary<string, string> fields, string key)
        => fields.ContainsKey(key);

    private static string? First(IReadOnlyDictionary<string, string>? fields, params string[] keys)
    {
        if (fields is null)
        {
            return null;
        }

        foreach (var key in keys)
        {
            if (fields.TryGetValue(key, out var value))
            {
                return value;
            }
        }

        return null;
    }

    private static string? CacheKey(RegonSearchQuery query)
    {
        // Only single-criterion queries are cached — list queries are rare.
        if (query.Nip is { } nip) return $"nip:{nip.Value}";
        if (query.Regon is { } regon) return $"regon:{regon.Value}";
        if (query.Krs is { } krs) return $"krs:{krs.Value}";
        return null;
    }

    private static string? Value(XElement element, string name)
    {
        var value = element.Element(name)?.Value.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static DateOnly? ParseDate(string? value)
        => !string.IsNullOrWhiteSpace(value)
           && DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", out var date)
            ? date
            : null;

    private static bool IsConfigured(RegonOptions options)
        => options.Enabled
           && !string.IsNullOrWhiteSpace(options.ApiKey)
           && RegistryOptionsGuard.IsConfigured(options);

    private static RegistryError ServiceError(string code, string detail)
        => new(RegistryErrorKind.ServiceError, code, detail);

    private static RegistryError InvalidResponse(string detail)
        => new(RegistryErrorKind.InvalidResponse, "invalid_response", detail);

    /// <summary>Expected BIR call failure carrying a stable <see cref="RegistryError"/>.</summary>
    private sealed class RegonCallException(RegistryError error) : Exception(error.Code)
    {
        internal RegistryError Error { get; } = error;
    }
}
