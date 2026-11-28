using System.Net;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Results;
using TBJ.Integrations.PublicRegisters.Tests.Helpers;
using TBJ.Integrations.PublicRegisters.VatWhitelist;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests;

public sealed class VatWhitelistClientTests
{
    private static readonly Nip Nip = Nip.Parse("6423209905");
    private static readonly DateOnly Date = new(2026, 1, 15);

    private static string Response(string name) => GoldenFiles.Read("vat_whitelist", "responses", name);

    [Fact]
    public async Task SearchByNip_Found_MapsRecordedSubject()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28 (prod); bank accounts anonymized
        handler.Enqueue(HttpStatusCode.OK, Response("search-nip-found.json"));
        var client = TestDoubles.NewVatWhitelistClient(handler);

        var result = await client.SearchByNipAsync(Nip, Date);
        var found = Assert.IsType<RegistryResult<VatWhitelistSubject>.Found>(result);
        Assert.Equal(VatWhitelistVatStatus.Active, found.Value.StatusVat);
        Assert.Equal("0000726204", found.Value.Krs);
        Assert.Equal("380079642", found.Value.Regon);
        Assert.NotEmpty(found.Value.AccountNumbers);
        Assert.Contains("search/nip/6423209905", handler.Requests[0].Uri);
        Assert.Contains("date=2026-01-15", handler.Requests[0].Uri);
    }

    [Fact]
    public async Task SearchByNip_NotFound_WhenSubjectNull()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28 (test host)
        handler.Enqueue(HttpStatusCode.OK, Response("search-not-found.json"));
        var client = TestDoubles.NewVatWhitelistClient(handler);

        var result = await client.SearchByNipAsync(Nip, Date);
        Assert.IsType<RegistryResult<VatWhitelistSubject>.NotFound>(result);
    }

    [Fact]
    public async Task SearchByNip_WlError_MapsCode()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28 (test host): HTTP 400 {"message","code":"WL-113"}
        handler.Enqueue(HttpStatusCode.BadRequest, Response("error-wl113.json"));
        var client = TestDoubles.NewVatWhitelistClient(handler);

        var result = await client.SearchByNipAsync(Nip, Date);
        var failed = Assert.IsType<RegistryResult<VatWhitelistSubject>.Failed>(result);
        Assert.Equal("WL-113", failed.Error.Code);
        Assert.Equal(RegistryErrorKind.InvalidInput, failed.Error.Kind);
    }

    [Fact]
    public async Task CheckByNip_ReturnsAssignment()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28 (prod): accountAssigned TAK
        handler.Enqueue(HttpStatusCode.OK, Response("check-tak.json"));
        var client = TestDoubles.NewVatWhitelistClient(handler);

        var result = await client.CheckByNipAsync(Nip, "30331111951060496985520385", Date);
        var found = Assert.IsType<RegistryResult<VatWhitelistCheckResult>.Found>(result);
        Assert.True(found.Value.AccountAssigned);
        Assert.Equal("Iu8zW-99ci88f", found.Value.RequestId);
        Assert.Contains("check/nip/6423209905/bank-account/", handler.Requests[0].Uri);
    }

    [Fact]
    public async Task CheckByNip_NotAssigned()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28 (prod): account of a different NIP -> NIE
        handler.Enqueue(HttpStatusCode.OK, Response("check-nie.json"));
        var client = TestDoubles.NewVatWhitelistClient(handler);

        var result = await client.CheckByNipAsync(Nip.Parse("5261040828"), "30331111951060496985520385", Date);
        var found = Assert.IsType<RegistryResult<VatWhitelistCheckResult>.Found>(result);
        Assert.False(found.Value.AccountAssigned);
    }

    [Fact]
    public async Task GetVatStatus_Wl2_ReturnsStatus()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28 (prod /api2): statusCode C
        handler.Enqueue(HttpStatusCode.OK, Response("wl2-status.json"));
        var client = TestDoubles.NewVatWhitelistClient(handler);

        var result = await client.GetVatStatusAsync(Nip, Date);
        var found = Assert.IsType<RegistryResult<VatWhitelistStatus>.Found>(result);
        Assert.Equal(VatWhitelistStatusCode.Active, found.Value.StatusCode);
        Assert.Contains("/api2/status/nip/6423209905", handler.Requests[0].Uri);
    }

    [Fact]
    public async Task GetVatStatus_Wl2_NotRegistered()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28 (test host /api2): statusCode B
        handler.Enqueue(HttpStatusCode.OK, Response("wl2-status-not-registered.json"));
        var client = TestDoubles.NewVatWhitelistClient(handler);

        var result = await client.GetVatStatusAsync(Nip.Parse("5261040828"), Date);
        var found = Assert.IsType<RegistryResult<VatWhitelistStatus>.Found>(result);
        Assert.Equal(VatWhitelistStatusCode.NotInRegister, found.Value.StatusCode);
    }

    [Fact]
    public async Task SearchByNips_Batch_PreservesOrder()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28 (prod)
        handler.Enqueue(HttpStatusCode.OK, Response("search-batch.json"));
        var client = TestDoubles.NewVatWhitelistClient(handler);

        var result = await client.SearchByNipsAsync([Nip, Nip.Parse("5261040828")], Date);
        var found = Assert.IsType<RegistryResult<IReadOnlyList<VatWhitelistSearchEntry>>.Found>(result);
        Assert.Equal(2, found.Value.Count);
        Assert.Single(found.Value[0].Subjects);
        Assert.Contains("RELAX-MED", found.Value[0].Subjects[0].Name);
        // GUS is VAT-registered too — the prod fixture has a real subject for it
        Assert.Single(found.Value[1].Subjects);
        Assert.Contains("GŁÓWNY URZĄD STATYSTYCZNY", found.Value[1].Subjects[0].Name);
        Assert.Contains("search/nips/6423209905,5261040828", handler.Requests[0].Uri);
    }

    [Fact]
    public async Task SearchByNips_BatchEntryError_IsTolerated()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28 (test host): per-entry WL-115 error
        handler.Enqueue(HttpStatusCode.OK, Response("search-batch-errors.json"));
        var client = TestDoubles.NewVatWhitelistClient(handler);

        var result = await client.SearchByNipsAsync(
            [Nip, Nip.Parse("5261040828"), Nip.Parse("1111111111")], Date);
        var found = Assert.IsType<RegistryResult<IReadOnlyList<VatWhitelistSearchEntry>>.Found>(result);
        Assert.Equal(3, found.Value.Count);
        Assert.Empty(found.Value[2].Subjects);
        Assert.Equal("WL-115", found.Value[2].Error);
    }

    // ---- synthetic error shapes (cannot be recorded: server/edge errors) ----

    [Fact]
    public async Task SearchByNips_TooMany_InvalidInput()
    {
        var handler = new FakeHttpHandler();
        var client = TestDoubles.NewVatWhitelistClient(handler);
        var nips = Enumerable.Range(0, 31).Select(_ => Nip).ToList();
        var result = await client.SearchByNipsAsync(nips);
        Assert.Equal(RegistryErrorKind.InvalidInput,
            Assert.IsType<RegistryResult<IReadOnlyList<VatWhitelistSearchEntry>>.Failed>(result).Error.Kind);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task SearchByNip_ServerError_MapsServiceError()
    {
        var handler = new FakeHttpHandler();
        // synthetic: 5xx cannot be produced on demand
        handler.Enqueue(HttpStatusCode.InternalServerError, """{"message":"boom"}""");
        var client = TestDoubles.NewVatWhitelistClient(handler);

        var result = await client.SearchByNipAsync(Nip, Date);
        Assert.Equal(RegistryErrorKind.ServiceError,
            Assert.IsType<RegistryResult<VatWhitelistSubject>.Failed>(result).Error.Kind);
    }

    // ---- daily search budget (search methods only) ----

    [Fact]
    public async Task SearchByNip_DailyBudget_Exhausts()
    {
        var handler = new FakeHttpHandler();
        handler.EnqueueRepeat(HttpStatusCode.OK, Response("search-nip-found.json"));
        var options = new VatWhitelistOptions { SearchRequestsPerDay = 2 };
        var client = TestDoubles.NewVatWhitelistClient(handler, options);

        Assert.True((await client.SearchByNipAsync(Nip, Date)).IsFound);
        Assert.True((await client.SearchByNipAsync(Nip, Date)).IsFound);
        var third = await client.SearchByNipAsync(Nip, Date);
        var failed = Assert.IsType<RegistryResult<VatWhitelistSubject>.Failed>(third);
        Assert.Equal(RegistryErrorKind.RateLimited, failed.Error.Kind);
        Assert.Equal("budget", failed.Error.Code);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task SearchByNip_BudgetResetsNextDay()
    {
        var handler = new FakeHttpHandler();
        handler.EnqueueRepeat(HttpStatusCode.OK, Response("search-nip-found.json"));
        var time = new FakeTimeProvider();
        var options = new VatWhitelistOptions { SearchRequestsPerDay = 1 };
        var client = TestDoubles.NewVatWhitelistClient(handler, options, time);

        Assert.True((await client.SearchByNipAsync(Nip, Date)).IsFound);
        Assert.True((await client.SearchByNipAsync(Nip, Date)).IsFailed);
        time.Advance(TimeSpan.FromDays(1));
        Assert.True((await client.SearchByNipAsync(Nip, Date)).IsFound);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task CheckAndStatus_DoNotConsumeDailyBudget()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, Response("search-nip-found.json"));
        handler.Enqueue(HttpStatusCode.OK, Response("check-tak.json"));
        handler.Enqueue(HttpStatusCode.OK, Response("wl2-status.json"));
        var options = new VatWhitelistOptions { SearchRequestsPerDay = 1 };
        var client = TestDoubles.NewVatWhitelistClient(handler, options);

        // budget of 1 is consumed by the first search; the second is rejected locally
        Assert.True((await client.SearchByNipAsync(Nip, Date)).IsFound);
        Assert.True((await client.SearchByNipAsync(Nip, Date)).IsFailed); // budget exhausted

        // check + WL2 status must still go through — they are not searches
        var check = await client.CheckByNipAsync(Nip, "30331111951060496985520385", Date);
        Assert.True(check.IsFound);
        var status = await client.GetVatStatusAsync(Nip, Date);
        Assert.True(status.IsFound);
        Assert.Equal(3, handler.Requests.Count);
    }
}
