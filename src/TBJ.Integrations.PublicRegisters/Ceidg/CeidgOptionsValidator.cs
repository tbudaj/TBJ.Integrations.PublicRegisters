using Microsoft.Extensions.Options;
using TBJ.Integrations.PublicRegisters.Internal;

namespace TBJ.Integrations.PublicRegisters.Ceidg;

/// <summary>Validates <see cref="CeidgOptions"/> at startup and on options reload.</summary>
internal sealed class CeidgOptionsValidator : IValidateOptions<CeidgOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, CeidgOptions options)
    {
        var failures = new List<string>();
        if (options.Timeout <= TimeSpan.Zero)
        {
            failures.Add("Timeout must be positive.");
        }

        if (options.RequestsPer3Minutes <= 0 || options.RequestsPerHour <= 0)
        {
            failures.Add("Request limits must be positive.");
        }

        if (options.RequestsPer3Minutes > 50 || options.RequestsPerHour > 1000)
        {
            failures.Add("Request limits must not exceed the CEIDG API limits (50 per 3 minutes, 1000 per hour).");
        }

        if (options.CacheDuration < TimeSpan.Zero || options.NotFoundCacheDuration < TimeSpan.Zero)
        {
            failures.Add("Cache durations cannot be negative.");
        }

        if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            failures.Add("BaseUrl must be an absolute http(s) URL.");
        }
        else if (!options.BaseUrl.EndsWith('/'))
        {
            failures.Add("BaseUrl must end with '/'.");
        }

        // ApiToken is intentionally not required here: an empty token surfaces as
        // not_configured at call time (or disable the source via Enabled=false).
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
