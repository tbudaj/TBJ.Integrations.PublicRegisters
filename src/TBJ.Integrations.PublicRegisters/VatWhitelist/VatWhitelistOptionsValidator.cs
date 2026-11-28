using Microsoft.Extensions.Options;
using TBJ.Integrations.PublicRegisters.Internal;

namespace TBJ.Integrations.PublicRegisters.VatWhitelist;

/// <summary>Validates <see cref="VatWhitelistOptions"/> at startup and on options reload.</summary>
internal sealed class VatWhitelistOptionsValidator : IValidateOptions<VatWhitelistOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, VatWhitelistOptions options)
    {
        var failures = new List<string>();
        if (options.Timeout <= TimeSpan.Zero)
        {
            failures.Add("Timeout must be positive.");
        }

        if (options.SearchRequestsPerDay <= 0)
        {
            failures.Add("SearchRequestsPerDay must be positive.");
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

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
