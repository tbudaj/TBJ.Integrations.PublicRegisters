using System.Diagnostics.CodeAnalysis;

namespace TBJ.Integrations.PublicRegisters.Identifiers;

/// <summary>
/// National Court Register number (KRS) — 1 to 10 digits, normalized to the
/// canonical 10-digit form with leading zeros. There is no checksum.
/// </summary>
public readonly record struct KrsNumber
{
    private KrsNumber(string value)
    {
        Value = value;
    }

    /// <summary>Canonical 10-digit KRS number (leading zeros padded).</summary>
    public string Value { get; }

    /// <summary>Tries to parse a KRS number from free-form input.</summary>
    public static bool TryParse([NotNullWhen(true)] string? input, out KrsNumber krs)
    {
        krs = default;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length is < 1 or > 10)
        {
            return false;
        }

        krs = new KrsNumber(digits.PadLeft(10, '0'));
        return true;
    }

    /// <summary>Parses a KRS number or throws <see cref="FormatException"/>.</summary>
    public static KrsNumber Parse(string input)
        => TryParse(input, out var krs) ? krs : throw new FormatException($"'{input}' is not a valid KRS number.");

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;
}
