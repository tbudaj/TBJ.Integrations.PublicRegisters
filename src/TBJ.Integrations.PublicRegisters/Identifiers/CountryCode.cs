using System.Diagnostics.CodeAnalysis;

namespace TBJ.Integrations.PublicRegisters.Identifiers;

/// <summary>
/// ISO 3166-1 alpha-2 country code (e.g. "PL", "DE"), uppercase.
/// </summary>
public readonly record struct CountryCode : IEquatable<CountryCode>
{
    private CountryCode(string value)
    {
        Value = value;
    }

    /// <summary>Two-letter uppercase country code.</summary>
    public string Value { get; }

    /// <summary>Tries to parse a two-letter country code.</summary>
    public static bool TryParse([NotNullWhen(true)] string? input, out CountryCode countryCode)
    {
        countryCode = default;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var span = input.AsSpan().Trim();
        if (span.Length != 2 || !char.IsAsciiLetter(span[0]) || !char.IsAsciiLetter(span[1]))
        {
            return false;
        }

        countryCode = new CountryCode(span.ToString().ToUpperInvariant());
        return true;
    }

    /// <summary>Parses a country code or throws <see cref="FormatException"/>.</summary>
    public static CountryCode Parse(string input)
        => TryParse(input, out var code) ? code : throw new FormatException($"'{input}' is not a valid country code.");

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;
}
