using System.Diagnostics.CodeAnalysis;

namespace TBJ.Integrations.PublicRegisters.Identifiers;

/// <summary>
/// EU VAT identification number composed of an ISO country code and the
/// national VAT number (e.g. PL + 6423209905). Parsing accepts the canonical
/// "CCnumber" form as well as common decorations (spaces, dashes after the
/// country prefix). <see cref="ToString"/> returns "CCnumber" with no separator.
/// </summary>
public readonly record struct EuVatNumber
{
    /// <summary>Creates an EU VAT number from parts.</summary>
    public EuVatNumber(CountryCode country, string number)
    {
        if (string.IsNullOrWhiteSpace(number))
        {
            throw new ArgumentException("VAT number cannot be empty.", nameof(number));
        }

        Country = country;
        Number = number.Trim().ToUpperInvariant();
    }

    /// <summary>ISO country code of the VAT number.</summary>
    public CountryCode Country { get; }

    /// <summary>National VAT number (digits and/or letters, uppercase).</summary>
    public string Number { get; }

    /// <summary>Tries to parse an EU VAT number from free-form input.</summary>
    public static bool TryParse([NotNullWhen(true)] string? input, out EuVatNumber vatNumber)
    {
        vatNumber = default;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var span = input.AsSpan().Trim();
        if (span.Length < 4 || !char.IsAsciiLetter(span[0]) || !char.IsAsciiLetter(span[1]))
        {
            return false;
        }

        if (!CountryCode.TryParse(span[..2].ToString(), out var country))
        {
            return false;
        }

        var rest = span[2..];
        var digits = new List<char>(rest.Length);
        foreach (var c in rest)
        {
            if (c is ' ' or '-')
            {
                continue;
            }

            if (!char.IsAsciiLetterOrDigit(c))
            {
                return false;
            }

            digits.Add(char.ToUpperInvariant(c));
        }

        if (digits.Count == 0)
        {
            return false;
        }

        vatNumber = new EuVatNumber(country, new string([.. digits]));
        return true;
    }

    /// <summary>Parses an EU VAT number or throws <see cref="FormatException"/>.</summary>
    public static EuVatNumber Parse(string input)
        => TryParse(input, out var vatNumber) ? vatNumber : throw new FormatException($"'{input}' is not a valid EU VAT number.");

    /// <summary>Creates from explicit country code and national number.</summary>
    public static EuVatNumber Parse(CountryCode country, string number)
        => new(country, number);

    /// <inheritdoc />
    public override string ToString() => $"{Country.Value}{Number}";
}
