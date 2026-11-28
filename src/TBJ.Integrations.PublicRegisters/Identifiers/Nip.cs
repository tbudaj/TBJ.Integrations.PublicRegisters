using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace TBJ.Integrations.PublicRegisters.Identifiers;

/// <summary>
/// Polish tax identifier (NIP) — 10 digits with a mod-11 checksum.
/// Parsing accepts the canonical 10-digit form as well as common decorations
/// (spaces, dashes, a leading "PL" country prefix); <see cref="ToString"/> always
/// returns the canonical 10-digit form.
/// </summary>
public readonly record struct Nip
{
    private static readonly int[] ChecksumWeights = [6, 5, 7, 2, 3, 4, 5, 6, 7];

    private Nip(string value)
    {
        Value = value;
    }

    /// <summary>Canonical 10-digit NIP.</summary>
    public string Value { get; }

    /// <summary>Tries to parse a NIP from free-form input.</summary>
    public static bool TryParse([NotNullWhen(true)] string? input, out Nip nip)
    {
        nip = default;
        var digits = Normalize(input);
        if (digits is null || digits.Length != 10 || !HasValidChecksum(digits))
        {
            return false;
        }

        nip = new Nip(digits);
        return true;
    }

    /// <summary>Parses a NIP or throws <see cref="FormatException"/>.</summary>
    public static Nip Parse(string input)
        => TryParse(input, out var nip) ? nip : throw new FormatException($"'{input}' is not a valid NIP.");

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;

    private static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var span = input.AsSpan().Trim();
        if (span.StartsWith("PL", StringComparison.OrdinalIgnoreCase))
        {
            span = span[2..].TrimStart(" -");
        }

        var builder = new StringBuilder(10);
        foreach (var c in span)
        {
            if (c is >= '0' and <= '9')
            {
                builder.Append(c);
            }
            else if (c is not (' ' or '-'))
            {
                return null;
            }
        }

        var digits = builder.ToString();
        return digits.Length == 10 ? digits : null;
    }

    private static bool HasValidChecksum(string digits)
    {
        var sum = 0;
        for (var i = 0; i < 9; i++)
        {
            sum += (digits[i] - '0') * ChecksumWeights[i];
        }

        var check = sum % 11;
        return check != 10 && check == digits[9] - '0';
    }
}
