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

namespace TBJ.Integrations.PublicRegisters.Vies;

/// <summary>VIES REST client implementation.</summary>
internal sealed class ViesClient : IViesClient
{
    private const string Source = PublicRegistersMetrics.Sources.Vies;
    private const string OpCheck = "check";
    private const string OpStatus = "status";

    private readonly HttpClient _http;
    private readonly IOptionsMonitor<ViesOptions> _options;
    private readonly RegistryResultCache _cache;
    private readonly ILogger _logger;

    public ViesClient(
        HttpClient http,
        IOptionsMonitor<ViesOptions> options,
        RegistryResultCache cache,
        ILoggerFactory loggerFactory)
    {
        _http = http;
        _options = options;
        _cache = cache;
        _logger = PublicRegistersLogCategories.CreateLogger(loggerFactory, typeof(ViesClient));
    }

    /// <inheritdoc />
    public Task<RegistryResult<ViesCheckResult>> CheckVatNumberAsync(
        EuVatNumber number, EuVatNumber? requester = null, CancellationToken ct = default)
    {
        if (number.Number is null)
        {
            return Task.FromResult(RegistryErrors.Fail<ViesCheckResult>(
                RegistryErrorKind.InvalidInput, "invalid_input", "The VAT number is empty."));
        }

        return RegistryCall.RunAsync(Source, OpCheck, _logger, () => CheckCoreAsync(number, requester, ct));
    }

    private async Task<RegistryResult<ViesCheckResult>> CheckCoreAsync(
        EuVatNumber number, EuVatNumber? requester, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!RegistryOptionsGuard.IsConfigured(options))
        {
            return RegistryErrors.Fail<ViesCheckResult>(RegistryErrorKind.NotConfigured, "not_configured");
        }

        var cacheId = requester is null ? number.ToString() : $"{number}|req:{requester}";
        var cacheEnabled = RegistryResultCache.Enabled(options);
        if (_cache.TryGet<ViesCheckResult>(Source, OpCheck, cacheId, cacheEnabled, out var cached) && cached is not null)
        {
            RegistryCall.RecordCacheHit(Source);
            return cached;
        }

        var path = options.UseTestService ? ViesEndpoints.CheckVatTestService : ViesEndpoints.CheckVatNumber;
        var body = new
        {
            countryCode = number.Country.Value,
            vatNumber = number.Number,
            requesterCountryCode = requester?.Country.Value,
            requesterVatNumber = requester?.Number,
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint(options, path))
        {
            Content = JsonContent.Create(body, options: RegistryJson.Options),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        RegistryResult<ViesCheckResult> result;
        try
        {
            var sent = await RegistryTransport.SendAsync(_http, request, options.Timeout, ct).ConfigureAwait(false);
            if (!sent.IsSuccess)
            {
                result = RegistryErrors.Fail<ViesCheckResult>(sent.Error!.Kind, sent.Error.Code, sent.Error.Detail);
            }
            else
            {
                using (sent.Response)
                {
                    result = await HandleCheckResponseAsync(sent.Response, ct).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "VIES check failed with {ExceptionType}.", ex.GetType().Name);
            result = RegistryErrors.FromException<ViesCheckResult>(ex);
        }

        _cache.Set(Source, OpCheck, cacheId, result, options.CacheDuration, options.NotFoundCacheDuration);
        return result;
    }

    private static async Task<RegistryResult<ViesCheckResult>> HandleCheckResponseAsync(
        HttpResponseMessage response, CancellationToken ct)
    {
        var statusError = MapHttpStatus<ViesCheckResult>(response.StatusCode);
        if (statusError is not null)
        {
            return statusError;
        }

        ViesCheckResponse? dto;
        try
        {
            dto = await response.Content.ReadFromJsonAsync<ViesCheckResponse>(RegistryJson.Options, ct).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            return RegistryErrors.Fail<ViesCheckResult>(RegistryErrorKind.InvalidResponse, "invalid_response", "The VIES response is not valid JSON.");
        }

        if (dto is null)
        {
            return RegistryErrors.Fail<ViesCheckResult>(RegistryErrorKind.InvalidResponse, "invalid_response", "The VIES response body is empty.");
        }

        // Service errors arrive either as userError or — as observed on the
        // production endpoint — as {"actionSucceed":false,"errorWrappers":[…]}.
        var serviceError = dto.ErrorWrappers?
                .Select(w => w.Error)
                .FirstOrDefault(e => !string.IsNullOrEmpty(e))
            ?? dto.UserError;
        if (!string.IsNullOrEmpty(serviceError)
            && !string.Equals(serviceError, "VALID", StringComparison.OrdinalIgnoreCase))
        {
            return serviceError.ToUpperInvariant() switch
            {
                "INVALID" => RegistryResult<ViesCheckResult>.NotFound.Instance,
                "INVALID_INPUT" => RegistryErrors.Fail<ViesCheckResult>(
                    RegistryErrorKind.InvalidInput, "invalid_input", serviceError),
                "MS_MAX_CONCURRENT_REQ" or "GLOBAL_MAX_CONCURRENT_REQ" =>
                    RegistryErrors.Fail<ViesCheckResult>(RegistryErrorKind.RateLimited, "rate_limited", serviceError),
                _ => RegistryErrors.Fail<ViesCheckResult>(RegistryErrorKind.ServiceError, "service_error", serviceError),
            };
        }

        if (dto.ActionSucceed == false)
        {
            return RegistryErrors.Fail<ViesCheckResult>(
                RegistryErrorKind.InvalidResponse, "invalid_response",
                "VIES reported actionSucceed=false without an error code.");
        }

        if (!dto.Valid)
        {
            return RegistryResult<ViesCheckResult>.NotFound.Instance;
        }

        return new RegistryResult<ViesCheckResult>.Found(new ViesCheckResult
        {
            CountryCode = dto.CountryCode ?? string.Empty,
            VatNumber = dto.VatNumber ?? string.Empty,
            RequestDate = dto.RequestDate,
            RequestIdentifier = dto.RequestIdentifier,
            Name = dto.Name,
            Address = dto.Address,
            TraderName = dto.TraderName,
            TraderStreet = dto.TraderStreet,
            TraderPostalCode = dto.TraderPostalCode,
            TraderCity = dto.TraderCity,
            TraderCompanyType = dto.TraderCompanyType,
            TraderNameMatch = ParseMatch(dto.TraderNameMatch),
            TraderStreetMatch = ParseMatch(dto.TraderStreetMatch),
            TraderPostalCodeMatch = ParseMatch(dto.TraderPostalCodeMatch),
            TraderCityMatch = ParseMatch(dto.TraderCityMatch),
            TraderCompanyTypeMatch = ParseMatch(dto.TraderCompanyTypeMatch),
        });
    }

    /// <inheritdoc />
    public Task<RegistryResult<ViesServiceStatus>> GetStatusAsync(CancellationToken ct = default)
        => RegistryCall.RunAsync(Source, OpStatus, _logger, () => StatusCoreAsync(ct));

    private async Task<RegistryResult<ViesServiceStatus>> StatusCoreAsync(CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (!RegistryOptionsGuard.IsConfigured(options))
        {
            return RegistryErrors.Fail<ViesServiceStatus>(RegistryErrorKind.NotConfigured, "not_configured");
        }

        var cacheId = "status";
        var cacheEnabled = RegistryResultCache.Enabled(options);
        if (_cache.TryGet<ViesServiceStatus>(Source, OpStatus, cacheId, cacheEnabled, out var cached) && cached is not null)
        {
            RegistryCall.RecordCacheHit(Source);
            return cached;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, Endpoint(options, ViesEndpoints.CheckStatus));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        RegistryResult<ViesServiceStatus> result;
        try
        {
            var sent = await RegistryTransport.SendAsync(_http, request, options.Timeout, ct).ConfigureAwait(false);
            if (!sent.IsSuccess)
            {
                result = RegistryErrors.Fail<ViesServiceStatus>(sent.Error!.Kind, sent.Error.Code, sent.Error.Detail);
            }
            else
            {
                using (sent.Response)
                {
                    result = await HandleStatusResponseAsync(sent.Response, ct).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "VIES status check failed with {ExceptionType}.", ex.GetType().Name);
            result = RegistryErrors.FromException<ViesServiceStatus>(ex);
        }

        _cache.Set(Source, OpStatus, cacheId, result, options.CacheDuration, options.NotFoundCacheDuration);
        return result;
    }

    private static async Task<RegistryResult<ViesServiceStatus>> HandleStatusResponseAsync(
        HttpResponseMessage response, CancellationToken ct)
    {
        var statusError = MapHttpStatus<ViesServiceStatus>(response.StatusCode);
        if (statusError is not null)
        {
            return statusError;
        }

        ViesStatusResponse? dto;
        try
        {
            dto = await response.Content.ReadFromJsonAsync<ViesStatusResponse>(RegistryJson.Options, ct).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            return RegistryErrors.Fail<ViesServiceStatus>(RegistryErrorKind.InvalidResponse, "invalid_response", "The VIES status response is not valid JSON.");
        }

        if (dto is null)
        {
            return RegistryErrors.Fail<ViesServiceStatus>(RegistryErrorKind.InvalidResponse, "invalid_response", "The VIES status response body is empty.");
        }

        var countries = (dto.Countries ?? [])
            .Where(c => !string.IsNullOrEmpty(c.CountryCode))
            .Select(c => new ViesCountryStatus { CountryCode = c.CountryCode!, Availability = c.Availability ?? "Unknown" })
            .ToList();

        return new RegistryResult<ViesServiceStatus>.Found(new ViesServiceStatus
        {
            VowAvailable = dto.Vow?.Available ?? false,
            Countries = countries,
        });
    }

    private static RegistryResult<T>? MapHttpStatus<T>(HttpStatusCode code)
    {
        if (code == HttpStatusCode.OK)
        {
            return null;
        }

        if (code == HttpStatusCode.BadRequest)
        {
            return RegistryErrors.Fail<T>(RegistryErrorKind.InvalidInput, "invalid_input", "The request was rejected by VIES.");
        }

        if (code == HttpStatusCode.TooManyRequests)
        {
            return RegistryErrors.Fail<T>(RegistryErrorKind.RateLimited, "rate_limited", "VIES rate limit reached.");
        }

        return RegistryErrors.Fail<T>(
            RegistryErrorKind.ServiceError, $"http_{(int)code}", $"VIES answered HTTP {(int)code}.");
    }

    private static ViesMatchResult ParseMatch(string? value)
        => value?.ToUpperInvariant() switch
        {
            "MATCH" => ViesMatchResult.Match,
            "NO_MATCH" => ViesMatchResult.NoMatch,
            _ => ViesMatchResult.NotProcessed,
        };

    private static Uri Endpoint(RegistrySourceOptions options, string path)
        => new(options.BaseUrl.TrimEnd('/') + "/" + path);
}
