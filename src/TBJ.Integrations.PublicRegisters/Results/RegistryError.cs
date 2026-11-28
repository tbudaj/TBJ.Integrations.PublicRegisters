namespace TBJ.Integrations.PublicRegisters.Results;

/// <summary>
/// Describes why a registry lookup failed. <see cref="Code"/> is a stable,
/// machine-readable code (snake_case or the source's own code such as
/// <c>WL-113</c>) safe to switch on; <see cref="Detail"/> is a short human-readable
/// explanation and never contains identifiers or other personal data.
/// </summary>
public sealed record RegistryError(RegistryErrorKind Kind, string Code, string? Detail = null);
