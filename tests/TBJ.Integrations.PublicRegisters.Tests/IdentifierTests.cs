using TBJ.Integrations.PublicRegisters.Identifiers;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests;

public sealed class IdentifierTests
{
    [Theory]
    [InlineData("6423209905", true)]
    [InlineData("642-320-99-05", true)]
    [InlineData("PL 6423209905", true)]
    [InlineData("pl6423209905", true)]
    [InlineData("6423209904", false)] // bad checksum
    [InlineData("1234567890", false)]
    [InlineData("642320990", false)]  // 9 digits
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Nip_TryParse_ValidatesChecksum(string? input, bool expected)
    {
        Assert.Equal(expected, Nip.TryParse(input, out var nip));
        if (expected)
        {
            Assert.Equal("6423209905", nip.ToString());
        }
    }

    [Theory]
    [InlineData("123456785", 9)]
    [InlineData("123 456 785", 9)]
    [InlineData("12345678500001", 14)]
    [InlineData("123456784", false)] // bad checksum (remainder would be 10/invalid)
    [InlineData("12345678", false)]
    [InlineData("1234567850000", false)] // 13 digits
    public void Regon_TryParse_ValidatesLengthAndChecksum(string input, object expected)
    {
        var ok = Identifiers.Regon.TryParse(input, out var regon);
        if (expected is bool b)
        {
            Assert.Equal(b, ok);
        }
        else
        {
            Assert.True(ok);
            Assert.Equal((int)expected, regon.Length);
        }
    }

    [Theory]
    [InlineData("726204", "0000726204")]
    [InlineData("0000726204", "0000726204")]
    [InlineData(" 726 204 ", "0000726204")]
    [InlineData("12345678901", false)] // 11 digits
    [InlineData("", false)]
    public void KrsNumber_TryParse_NormalizesTo10Digits(string input, object expected)
    {
        var ok = KrsNumber.TryParse(input, out var krs);
        if (expected is bool b)
        {
            Assert.Equal(b, ok);
        }
        else
        {
            Assert.True(ok);
            Assert.Equal((string)expected, krs.ToString());
        }
    }

    [Theory]
    [InlineData("PL6423209905", "PL", "6423209905")]
    [InlineData("pl 642-320-9905", "PL", "6423209905")]
    [InlineData("DE123456789", "DE", "123456789")]
    [InlineData("XX999", "XX", "999")]
    public void EuVatNumber_TryParse_SplitsCountryAndNumber(string input, string country, string number)
    {
        Assert.True(EuVatNumber.TryParse(input, out var vat));
        Assert.Equal(country, vat.Country.Value);
        Assert.Equal(number, vat.Number);
        Assert.Equal($"{country}{number}", vat.ToString());
    }

    [Theory]
    [InlineData("6423209905")]  // no country prefix
    [InlineData("PL")]
    [InlineData("P")]           // single-letter prefix
    [InlineData("PL!!!")]
    public void EuVatNumber_TryParse_RejectsInvalid(string input)
        => Assert.False(EuVatNumber.TryParse(input, out _));

    [Fact]
    public void CountryCode_Parse_Uppercases()
    {
        Assert.Equal("PL", CountryCode.Parse("pl").Value);
        Assert.False(CountryCode.TryParse("D", out _));
        Assert.False(CountryCode.TryParse("1L", out _));
    }
}
