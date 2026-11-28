using TBJ.Integrations.PublicRegisters.Internal;

namespace TBJ.Integrations.PublicRegisters.Internal;

/// <summary>Shared "is this source callable" check: enabled + absolute http(s) URL.</summary>
internal static class RegistryOptionsGuard
{
    internal static bool IsConfigured(RegistrySourceOptions options)
        => options.Enabled
           && Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri)
           && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
