using System.Diagnostics.CodeAnalysis;

namespace TBJ.Integrations.PublicRegisters.Identifiers;

/// <summary>
/// Statistical identifier (REGON) — either the 9-digit entity number or the
/// 14-digit number (9-digit entity number + 5-digit local-unit number).
/// The checksum covers the first 9 digits only (weights 8,9,2,3,4,5,6,7 mod 11;
/// a remainder of 10 is invalid). Parsing ignores spaces and dashes;
/// <see cref="ToString"/> returns the canonical digit form as entered
/// (9 or 14 digits).
/// </summary>
public readonly record struct Regon
{
    private static readonly int[] ChecksumWeights = [8, 9, 2, 3, 4, 5, 6, 7];

    private Regon(string value)
    {
        Value = value;
    }

    /// <summary>Canonical REGON — 9 or 14 digits.</summary>
    public string Value { get; }

    /// <summary>Number of digits (9 or 14).</summary>
    public int Length => Value?.Length ?? 0;

    /// <summary>Tries to parse a REGON from free-form input.</summary>
    public static bool TryParse([NotNullWhen(true)] string? input, out Regon regon)
    {
        regon = default;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length is not (9 or 14) || !HasValidChecksum(digits))
        {
            return false;
        }

        regon = new Regon(digits);
        return true;
    }

    /// <summary>Parses a REGON or throws <see cref="FormatException"/>.</summary>
    public static Regon Parse(string input)
        => TryParse(input, out var regon) ? regon : throw new FormatException($"'{input}' is not a valid REGON.");

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;

    private static bool HasValidChecksum(string digits)
    {
        var sum = 0;
        for (var i = 0; i < 8; i++)
        {
            sum += (digits[i] - '0') * ChecksumWeights[i];
        }

        var check = sum % 11;
        return check != 10 && check == digits[8] - '0';
    }
}
