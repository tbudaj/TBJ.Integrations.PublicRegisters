using System.Text.Json;
using System.Text.Json.Serialization;

namespace TBJ.Integrations.PublicRegisters.Internal;

/// <summary>Shared JSON settings: web defaults (camelCase) + case-insensitive reads.</summary>
internal static class RegistryJson
{
    internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}
