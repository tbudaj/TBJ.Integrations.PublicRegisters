using Microsoft.Extensions.Options;
using TBJ.Integrations.PublicRegisters.Ceidg;
using TBJ.Integrations.PublicRegisters.Krs;
using TBJ.Integrations.PublicRegisters.Regon;
using TBJ.Integrations.PublicRegisters.VatWhitelist;
using TBJ.Integrations.PublicRegisters.Vies;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests;

public sealed class OptionsValidationTests
{
    private static void AssertValid<T>(IValidateOptions<T> validator, T options) where T : class
        => Assert.True(validator.Validate(null, options).Succeeded);

    private static void AssertInvalid<T>(IValidateOptions<T> validator, T options) where T : class
        => Assert.False(validator.Validate(null, options).Succeeded);

    [Fact]
    public void Defaults_AreValid()
    {
        AssertValid(new RegonOptionsValidator(), new RegonOptions());
        AssertValid(new CeidgOptionsValidator(), new CeidgOptions());
        AssertValid(new VatWhitelistOptionsValidator(), new VatWhitelistOptions());
        AssertValid(new KrsOptionsValidator(), new KrsOptions());
        AssertValid(new ViesOptionsValidator(), new ViesOptions());
    }

    [Fact]
    public void InvalidTimeout_Fails()
    {
        AssertInvalid(new KrsOptionsValidator(), new KrsOptions { Timeout = TimeSpan.Zero });
        AssertInvalid(new ViesOptionsValidator(), new ViesOptions { Timeout = TimeSpan.FromSeconds(-1) });
    }

    [Fact]
    public void InvalidBaseUrl_Fails()
    {
        AssertInvalid(new CeidgOptionsValidator(), new CeidgOptions { BaseUrl = "not-a-url" });
        AssertInvalid(new KrsOptionsValidator(), new KrsOptions { BaseUrl = "ftp://x" });
        AssertInvalid(new RegonOptionsValidator(), new RegonOptions { BaseUrl = "" });
    }

    [Fact]
    public void RestBaseUrl_MustEndWithSlash()
    {
        AssertInvalid(new CeidgOptionsValidator(), new CeidgOptions { BaseUrl = "https://x/api" });
        AssertInvalid(new VatWhitelistOptionsValidator(), new VatWhitelistOptions { BaseUrl = "https://x/api" });
        AssertInvalid(new ViesOptionsValidator(), new ViesOptions { BaseUrl = "https://x/api" });
        AssertInvalid(new KrsOptionsValidator(), new KrsOptions { BaseUrl = "https://x/api" });
        AssertValid(new CeidgOptionsValidator(), new CeidgOptions { BaseUrl = "https://x/api/" });
    }

    [Fact]
    public void RegonBaseUrl_Svc_DoesNotNeedSlash()
    {
        AssertValid(new RegonOptionsValidator(), new RegonOptions { BaseUrl = "https://x/service.svc" });
    }

    [Fact]
    public void NonPositiveLimits_Fail()
    {
        AssertInvalid(new CeidgOptionsValidator(), new CeidgOptions { RequestsPer3Minutes = 0 });
        AssertInvalid(new VatWhitelistOptionsValidator(), new VatWhitelistOptions { SearchRequestsPerDay = -1 });
        AssertInvalid(new KrsOptionsValidator(), new KrsOptions { MinRequestInterval = TimeSpan.Zero });
    }
}
