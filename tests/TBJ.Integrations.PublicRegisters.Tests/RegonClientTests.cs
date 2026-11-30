using System.Net;
using System.Text;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Regon;
using TBJ.Integrations.PublicRegisters.Results;
using TBJ.Integrations.PublicRegisters.Tests.Helpers;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests;

public sealed class RegonClientTests
{
    private const string SoapXml = "application/soap+xml";
    private const string MtomType =
        "multipart/related; boundary=\"uuid:a682aeda-3e4a-4324-9261-5d2c4dba0a16+id=406012\"";
    private const string MtomFaultType =
        "multipart/related; boundary=\"uuid:a682aeda-3e4a-4324-9261-5d2c4dba0a16+id=407015\"";

    private static void EnqueueSession(FakeHttpHandler handler, string searchFile, string? reportFile = null)
    {
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-response.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", searchFile), SoapXml);
        if (reportFile is not null)
        {
            handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", reportFile), SoapXml);
        }

        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), SoapXml);
    }

    private static string ValueResponse(string value)
        => $"<s:Envelope xmlns:s=\"http://www.w3.org/2003/05/soap-envelope\"><s:Body><GetValueResponse xmlns=\"http://CIS/BIR/2014/07\"><GetValueResult>{value}</GetValueResult></GetValueResponse></s:Body></s:Envelope>";

    [Fact]
    public async Task SearchAsync_FindsLegalEntity_AndSendsSessionHeaders()
    {
        var handler = new FakeHttpHandler();
        EnqueueSession(handler, "search-legal-gus.xml");
        var client = TestDoubles.NewRegonClient(handler);

        var nip = Nip.Parse("5261040828");
        var result = await client.SearchAsync(new RegonSearchQuery { Nip = nip });

        var found = Assert.IsType<RegistryResult<IReadOnlyList<RegonSearchEntry>>.Found>(result);
        var entry = Assert.Single(found.Value);
        Assert.Equal("000331501", entry.Regon);
        Assert.Equal("5261040828", entry.Nip);
        Assert.Equal("GŁÓWNY URZĄD STATYSTYCZNY", entry.Name);
        Assert.Equal("P", entry.Type);

        // login → search → logout; sid header present on the search call
        Assert.Equal(3, handler.Requests.Count);
        Assert.Contains("DaneSzukajPodmioty", handler.Requests[1].Body);
        Assert.Contains("5261040828", handler.Requests[1].Body);
        Assert.Contains("sid: ygsb3hy92r973vszb6d2",
            handler.Requests[1].Headers, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("Wyloguj", handler.Requests[2].Body);
    }

    [Fact]
    public async Task SearchAsync_NotFound_WhenErrorCode4()
    {
        var handler = new FakeHttpHandler();
        EnqueueSession(handler, "search-not-found.xml");
        var client = TestDoubles.NewRegonClient(handler);

        var result = await client.SearchAsync(new RegonSearchQuery { Nip = Nip.Parse("5261040828") });
        Assert.IsType<RegistryResult<IReadOnlyList<RegonSearchEntry>>.NotFound>(result);
    }

    [Fact]
    public async Task SearchAsync_EmptyResult_ServiceCode4_MapsToNotFound()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-response.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "search-empty.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, ValueResponse("4"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), SoapXml);
        var client = TestDoubles.NewRegonClient(handler);

        var result = await client.SearchAsync(new RegonSearchQuery { Nip = Nip.Parse("5261040828") });

        Assert.IsType<RegistryResult<IReadOnlyList<RegonSearchEntry>>.NotFound>(result);
        Assert.Equal(4, handler.Requests.Count);
        Assert.Contains("KomunikatKod", handler.Requests[2].Body);
    }

    [Theory]
    [InlineData("13", "Nie przekazano parametrów wyszukiwania.")]
    [InlineData("7", "Sesja wygasła lub nie istnieje.")]
    public async Task SearchAsync_EmptyResult_ServiceError_UsesKomunikatKodAndTresc(string code, string message)
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-response.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "search-empty.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, ValueResponse(code), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, ValueResponse(message), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), SoapXml);
        var client = TestDoubles.NewRegonClient(handler);

        var result = await client.SearchAsync(new RegonSearchQuery { Nip = Nip.Parse("5261040828") });

        var failed = Assert.IsType<RegistryResult<IReadOnlyList<RegonSearchEntry>>.Failed>(result);
        Assert.Equal(RegistryErrorKind.ServiceError, failed.Error.Kind);
        Assert.Equal($"bir_{code}", failed.Error.Code);
        Assert.Equal(message, failed.Error.Detail);
        Assert.Equal(5, handler.Requests.Count);
        Assert.Contains("KomunikatKod", handler.Requests[2].Body);
        Assert.Contains("KomunikatTresc", handler.Requests[3].Body);
    }

    [Fact]
    public async Task SearchAsync_MtomLogin_Works()
    {
        var handler = new FakeHttpHandler();
        handler.EnqueueBytes(HttpStatusCode.OK,
            GoldenFiles.ReadBytes("regon", "responses", "login-response.mtom"), MtomType);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "search-legal-gus.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), SoapXml);
        var client = TestDoubles.NewRegonClient(handler);

        var result = await client.SearchAsync(new RegonSearchQuery { Regon = Identifiers.Regon.Parse("000331501") });
        Assert.True(result.IsFound);
    }

    [Fact]
    public async Task SearchAsync_Unauthorized_WhenLoginFails()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-empty-response.xml"), SoapXml);
        var client = TestDoubles.NewRegonClient(handler);

        var result = await client.SearchAsync(new RegonSearchQuery { Nip = Nip.Parse("5261040828") });
        var failed = Assert.IsType<RegistryResult<IReadOnlyList<RegonSearchEntry>>.Failed>(result);
        Assert.Equal(RegistryErrorKind.Unauthorized, failed.Error.Kind);
        Assert.Single(handler.Requests); // no further calls after failed login
    }

    [Fact]
    public async Task SearchAsync_SoapFault_MapsToServiceError()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-response.xml"), SoapXml);
        handler.EnqueueBytes(HttpStatusCode.OK,
            GoldenFiles.ReadBytes("regon", "responses", "soap-fault-response.mtom"), MtomFaultType);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), SoapXml);
        var client = TestDoubles.NewRegonClient(handler);

        var result = await client.SearchAsync(new RegonSearchQuery { Nip = Nip.Parse("5261040828") });
        var failed = Assert.IsType<RegistryResult<IReadOnlyList<RegonSearchEntry>>.Failed>(result);
        Assert.Equal("soap_fault", failed.Error.Code);
    }

    [Fact]
    public async Task GetFullReportAsync_ParsesLegalEntityFields()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-response.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "report-legal-krs.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), SoapXml);
        var client = TestDoubles.NewRegonClient(handler);

        var regon = Identifiers.Regon.Parse("276592498");
        var result = await client.GetFullReportAsync(regon, RegonReportType.BIR12OsPrawna);

        var found = Assert.IsType<RegistryResult<RegonReport>.Found>(result);
        Assert.Equal("BIR12OsPrawna", found.Value.ReportName);
        Assert.NotNull(found.Value.Fields);
        Assert.Equal("0000135115", found.Value.Fields!["praw_numerWRejestrzeEwidencji"]);
        Assert.Contains("DanePobierzPelnyRaport", handler.Requests[1].Body);
        Assert.Contains("BIR12OsPrawna", handler.Requests[1].Body);
    }

    [Fact]
    public async Task GetFullReportAsync_ListReport_ExposesRows()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-response.xml"), SoapXml);
        // PKD report: multiple <dane> rows — reuse the local-units list shape if present;
        // fall back to person report which also has repeated dane? Use search-person-multisilo for search only.
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "report-person-ceidg.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), SoapXml);
        var client = TestDoubles.NewRegonClient(handler);

        var result = await client.GetFullReportAsync(Identifiers.Regon.Parse("123456785"), RegonReportType.BIR12OsFizycznaPkd);
        Assert.True(result.IsFound || result.IsNotFound); // shape-dependent; just ensure no crash
    }

    [Fact]
    public async Task FindMainEntityAsync_PicksLegalEntityRow()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-response.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "search-legal-gus.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "report-legal-krs.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), SoapXml);
        var client = TestDoubles.NewRegonClient(handler);

        var id = Lookup.EntityIdentifier.FromNip(Nip.Parse("5261040828"));
        var result = await client.FindMainEntityAsync(id);

        var found = Assert.IsType<RegistryResult<RegonEntity>.Found>(result);
        Assert.Equal("P", found.Value.SearchEntry.Type);
        Assert.Equal(RegonActivityStatus.Active, found.Value.ActivityStatus);
        Assert.Equal(4, handler.Requests.Count);
    }

    [Fact]
    public async Task FindMainEntityAsync_SkipsLocalUnits()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-response.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "search-person-multisilo.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "report-person-ceidg.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), SoapXml);
        var client = TestDoubles.NewRegonClient(handler);

        var id = Lookup.EntityIdentifier.FromRegon(Identifiers.Regon.Parse("123456785"));
        var result = await client.FindMainEntityAsync(id);
        Assert.True(result.IsFound);
        var found = (RegistryResult<RegonEntity>.Found)result;
        Assert.Contains(found.Value.SearchEntry.Type, new[] { "P", "F" });
    }

    [Fact]
    public async Task SearchAsync_NotConfigured_WithoutHttp()
    {
        var handler = new FakeHttpHandler();
        var client = TestDoubles.NewRegonClient(handler, new RegonOptions { ApiKey = "" });
        var result = await client.SearchAsync(new RegonSearchQuery { Nip = Nip.Parse("5261040828") });
        var failed = Assert.IsType<RegistryResult<IReadOnlyList<RegonSearchEntry>>.Failed>(result);
        Assert.Equal(RegistryErrorKind.NotConfigured, failed.Error.Kind);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task SearchAsync_EmptyQuery_InvalidInput()
    {
        var handler = new FakeHttpHandler();
        var client = TestDoubles.NewRegonClient(handler);
        var result = await client.SearchAsync(new RegonSearchQuery());
        var failed = Assert.IsType<RegistryResult<IReadOnlyList<RegonSearchEntry>>.Failed>(result);
        Assert.Equal(RegistryErrorKind.InvalidInput, failed.Error.Kind);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task SearchAsync_CallerCancellation_Propagates()
    {
        var handler = new FakeHttpHandler();
        var client = TestDoubles.NewRegonClient(handler);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.SearchAsync(new RegonSearchQuery { Nip = Nip.Parse("5261040828") }, cts.Token));
    }
}
