using System.Net;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Results;
using TBJ.Integrations.PublicRegisters.Tests.Helpers;
using TBJ.Integrations.PublicRegisters.Vies;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests;

public sealed class ViesClientTests
{
    private static readonly EuVatNumber Vat = EuVatNumber.Parse(CountryCode.Parse("PL"), "6423209905");

    private static string Response(string name) => GoldenFiles.Read("vies", "responses", name);

    [Fact]
    public async Task CheckVatNumber_Valid_ReturnsFound()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28
        handler.Enqueue(HttpStatusCode.OK, Response("check-pl-valid.json"));
        var client = TestDoubles.NewViesClient(handler);

        var result = await client.CheckVatNumberAsync(Vat);
        var found = Assert.IsType<RegistryResult<ViesCheckResult>.Found>(result);
        Assert.Equal("PL", found.Value.CountryCode);
        Assert.Contains("RELAX-MED", found.Value.Name);
        Assert.Contains("check-vat-number", handler.Requests[0].Uri);
        Assert.Contains("\"countryCode\":\"PL\"", handler.Requests[0].Body);
        Assert.Contains("\"vatNumber\":\"6423209905\"", handler.Requests[0].Body);
    }

    [Fact]
    public async Task CheckVatNumber_Invalid_ReturnsNotFound()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28
        handler.Enqueue(HttpStatusCode.OK, Response("check-pl-invalid.json"));
        var client = TestDoubles.NewViesClient(handler);

        var result = await client.CheckVatNumberAsync(Vat);
        Assert.IsType<RegistryResult<ViesCheckResult>.NotFound>(result);
    }

    [Fact]
    public async Task CheckVatNumber_UnavailableCountry_ReturnsNotFound()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28 — DE returns valid:false with "---" placeholders
        handler.Enqueue(HttpStatusCode.OK, Response("check-de-unavailable.json"));
        var client = TestDoubles.NewViesClient(handler);

        var result = await client.CheckVatNumberAsync(EuVatNumber.Parse(CountryCode.Parse("DE"), "811234871"));
        Assert.IsType<RegistryResult<ViesCheckResult>.NotFound>(result);
    }

    [Fact]
    public async Task CheckVatNumber_OtherCountry_ParsesTraderFields()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28
        handler.Enqueue(HttpStatusCode.OK, Response("check-fr-valid.json"));
        var client = TestDoubles.NewViesClient(handler);

        var result = await client.CheckVatNumberAsync(EuVatNumber.Parse(CountryCode.Parse("FR"), "40303265045"));
        var found = Assert.IsType<RegistryResult<ViesCheckResult>.Found>(result);
        Assert.Equal("SA SODIMAS", found.Value.Name);
        Assert.Equal("FR", found.Value.CountryCode);
    }

    [Fact]
    public async Task CheckVatNumber_ErrorWrappers_MapsToRateLimited()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28 — real service error shape:
        // {"actionSucceed":false,"errorWrappers":[{"error":"MS_MAX_CONCURRENT_REQ"}]}
        handler.Enqueue(HttpStatusCode.OK, Response("error-ms-max-concurrent.json"));
        var client = TestDoubles.NewViesClient(handler);

        var result = await client.CheckVatNumberAsync(Vat);
        var failed = Assert.IsType<RegistryResult<ViesCheckResult>.Failed>(result);
        Assert.Equal(RegistryErrorKind.RateLimited, failed.Error.Kind);
    }

    [Fact]
    public async Task CheckVatNumber_UserError_MapsToRateLimited()
    {
        var handler = new FakeHttpHandler();
        // synthetic: the userError variant (test service shape), not observed on prod
        handler.Enqueue(HttpStatusCode.OK,
            """{"valid":false,"userError":"GLOBAL_MAX_CONCURRENT_REQ"}""");
        var client = TestDoubles.NewViesClient(handler);

        var result = await client.CheckVatNumberAsync(Vat);
        Assert.Equal(RegistryErrorKind.RateLimited,
            Assert.IsType<RegistryResult<ViesCheckResult>.Failed>(result).Error.Kind);
    }

    [Fact]
    public async Task GetStatus_ReturnsAvailability()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28
        handler.Enqueue(HttpStatusCode.OK, Response("check-status.json"));
        var client = TestDoubles.NewViesClient(handler);

        var result = await client.GetStatusAsync();
        var found = Assert.IsType<RegistryResult<ViesServiceStatus>.Found>(result);
        Assert.True(found.Value.VowAvailable);
        Assert.Contains("PL", found.Value.Countries.Select(c => c.CountryCode));
        Assert.Contains("check-status", handler.Requests[0].Uri);
    }

    [Fact]
    public async Task CheckVatNumber_NotConfigured_WithoutHttp()
    {
        var handler = new FakeHttpHandler();
        var client = TestDoubles.NewViesClient(handler, new ViesOptions { Enabled = false });
        var result = await client.CheckVatNumberAsync(Vat);
        Assert.Equal(RegistryErrorKind.NotConfigured,
            Assert.IsType<RegistryResult<ViesCheckResult>.Failed>(result).Error.Kind);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task CheckVatNumber_Cache_HitOnSecondCall()
    {
        var handler = new FakeHttpHandler();
        handler.EnqueueRepeat(HttpStatusCode.OK, Response("check-pl-valid.json"));
        var options = new ViesOptions { CacheDuration = TimeSpan.FromMinutes(5) };
        var client = TestDoubles.NewViesClient(handler, options);

        await client.CheckVatNumberAsync(Vat);
        await client.CheckVatNumberAsync(Vat);
        Assert.Single(handler.Requests);
    }
}
