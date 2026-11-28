using System.Net;
using TBJ.Integrations.PublicRegisters.Ceidg;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Results;
using TBJ.Integrations.PublicRegisters.Tests.Helpers;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests;

public sealed class CeidgClientTests
{
    private static string Response(string name) => GoldenFiles.Read("ceidg", "responses", name);

    [Fact]
    public async Task SearchAsync_ParsesRecordedActiveCompanies()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, Response("search-active.json"));
        var client = TestDoubles.NewCeidgClient(handler);

        var result = await client.SearchAsync(new CeidgSearchQuery
        {
            Nips = [Nip.Parse("6165172864")],
        });
        var found = Assert.IsType<RegistryResult<CeidgSearchResult>.Found>(result);
        Assert.Equal(2, found.Value.Companies.Count);
        Assert.Equal(2645241, found.Value.Count);
        var company = found.Value.Companies[0];
        Assert.Equal("PRZYKLAD TESTOWY", company.Name);
        Assert.Equal(CeidgStatus.Active, company.Status);
        Assert.Equal("6165172864", company.Owner?.Nip);
        Assert.Equal("707429262", company.Owner?.Regon);
        Assert.Equal("Testowo", company.Address?.City);
        Assert.Contains("nip=6165172864", handler.Requests[0].Uri);
        Assert.Contains("Authorization: Bearer test-token",
            handler.Requests[0].Headers, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SearchAsync_MapsSuspendedAndDeletedStatuses()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, Response("search-suspended.json"));
        handler.Enqueue(HttpStatusCode.OK, Response("search-deleted.json"));
        var client = TestDoubles.NewCeidgClient(handler);

        var suspended = await client.SearchAsync(new CeidgSearchQuery { Statuses = [CeidgStatus.Suspended] });
        var deleted = await client.SearchAsync(new CeidgSearchQuery { Statuses = [CeidgStatus.Deleted] });

        Assert.Equal(CeidgStatus.Suspended,
            Assert.IsType<RegistryResult<CeidgSearchResult>.Found>(suspended).Value.Companies[0].Status);
        Assert.Equal(CeidgStatus.Deleted,
            Assert.IsType<RegistryResult<CeidgSearchResult>.Found>(deleted).Value.Companies[0].Status);
    }

    [Fact]
    public async Task GetCompanyByNip_ReturnsRecordedDetail()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, Response("company-active.json"));
        var client = TestDoubles.NewCeidgClient(handler);

        var result = await client.GetCompanyByNipAsync(Nip.Parse("6165172864"));
        var found = Assert.IsType<RegistryResult<CeidgCompany>.Found>(result);
        Assert.Equal(CeidgStatus.Active, found.Value.Status);
        Assert.Equal("1", found.Value.StatusNumber);
        Assert.Equal("PRZYKLAD TESTOWY", found.Value.Name);
        Assert.Equal("test@example.com", found.Value.Email);
        Assert.Equal("8699B", found.Value.MainPkd?.Code);
        Assert.Single(found.Value.PkdCodes);
        Assert.Contains("/firma?", handler.Requests[0].Uri);
    }

    [Fact]
    public async Task GetCompanyAsync_ById_ReturnsSuspendedDetail()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, Response("company-suspended.json"));
        var client = TestDoubles.NewCeidgClient(handler);

        var result = await client.GetCompanyAsync("00000000-0000-4000-8000-000000000003");
        var found = Assert.IsType<RegistryResult<CeidgCompany>.Found>(result);
        Assert.Equal(CeidgStatus.Suspended, found.Value.Status);
        Assert.Equal(new DateOnly(2026, 11, 27), found.Value.SuspensionDate);
        Assert.Contains("/firma/00000000-0000-4000-8000-000000000003", handler.Requests[0].Uri);
    }

    [Fact]
    public async Task GetCompanyByNip_204_ReturnsNotFound()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.NoContent, GoldenFiles.Read("ceidg", "responses", "company-not-found.json"));
        var client = TestDoubles.NewCeidgClient(handler);

        var result = await client.GetCompanyByNipAsync(Nip.Parse("6165172864"));
        Assert.IsType<RegistryResult<CeidgCompany>.NotFound>(result);
    }

    // ---- synthetic error shapes (cannot be recorded: auth/rate-limit/server errors) ----

    [Fact]
    public async Task SearchAsync_401_MapsUnauthorized()
    {
        var handler = new FakeHttpHandler();
        // synthetic: error responses cannot be recorded on demand
        handler.Enqueue(HttpStatusCode.Unauthorized, """{"message":"unauthorized"}""");
        var client = TestDoubles.NewCeidgClient(handler);

        var result = await client.SearchAsync(new CeidgSearchQuery { Nips = [Nip.Parse("6165172864")] });
        Assert.Equal(RegistryErrorKind.Unauthorized,
            Assert.IsType<RegistryResult<CeidgSearchResult>.Failed>(result).Error.Kind);
    }

    [Fact]
    public async Task SearchAsync_429_MapsRateLimited()
    {
        var handler = new FakeHttpHandler();
        // synthetic: error responses cannot be recorded on demand
        handler.Enqueue(HttpStatusCode.TooManyRequests, """{"message":"slow down"}""");
        var client = TestDoubles.NewCeidgClient(handler);

        var result = await client.SearchAsync(new CeidgSearchQuery { Nips = [Nip.Parse("6165172864")] });
        Assert.Equal(RegistryErrorKind.RateLimited,
            Assert.IsType<RegistryResult<CeidgSearchResult>.Failed>(result).Error.Kind);
    }

    [Fact]
    public async Task SearchAsync_InvalidJson_MapsInvalidResponse()
    {
        var handler = new FakeHttpHandler();
        // synthetic: contract-break shape
        handler.Enqueue(HttpStatusCode.OK, """{"firmy": "not-an-array"}""");
        var client = TestDoubles.NewCeidgClient(handler);

        var result = await client.SearchAsync(new CeidgSearchQuery { Nips = [Nip.Parse("6165172864")] });
        Assert.Equal(RegistryErrorKind.InvalidResponse,
            Assert.IsType<RegistryResult<CeidgSearchResult>.Failed>(result).Error.Kind);
    }

    [Fact]
    public async Task SearchAsync_LocalBudget_RejectsBeforeHttp()
    {
        var handler = new FakeHttpHandler();
        handler.EnqueueRepeat(HttpStatusCode.OK, Response("search-active.json"));
        var options = new CeidgOptions { ApiToken = "t", RequestsPer3Minutes = 2, RequestsPerHour = 100 };
        var client = TestDoubles.NewCeidgClient(handler, options);

        await client.SearchAsync(new CeidgSearchQuery { Nips = [Nip.Parse("6165172864")] });
        await client.SearchAsync(new CeidgSearchQuery { Nips = [Nip.Parse("6165172864")] });
        var third = await client.SearchAsync(new CeidgSearchQuery { Nips = [Nip.Parse("6165172864")] });
        Assert.Equal("budget",
            Assert.IsType<RegistryResult<CeidgSearchResult>.Failed>(third).Error.Code);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task SearchAsync_NotConfigured_WithoutToken()
    {
        var handler = new FakeHttpHandler();
        var client = TestDoubles.NewCeidgClient(handler, new CeidgOptions { ApiToken = "" });
        var result = await client.SearchAsync(new CeidgSearchQuery { Nips = [Nip.Parse("6165172864")] });
        Assert.Equal(RegistryErrorKind.NotConfigured,
            Assert.IsType<RegistryResult<CeidgSearchResult>.Failed>(result).Error.Kind);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetCompanyAsync_InvalidId_InvalidInput()
    {
        var handler = new FakeHttpHandler();
        var client = TestDoubles.NewCeidgClient(handler);
        var result = await client.GetCompanyAsync("");
        Assert.Equal(RegistryErrorKind.InvalidInput,
            Assert.IsType<RegistryResult<CeidgCompany>.Failed>(result).Error.Kind);
    }
}
