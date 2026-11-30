using System.Net;
using TBJ.Integrations.PublicRegisters.Ceidg;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Krs;
using TBJ.Integrations.PublicRegisters.Regon;
using TBJ.Integrations.PublicRegisters.Tests.Helpers;
using TBJ.Integrations.PublicRegisters.VatWhitelist;
using TBJ.Integrations.PublicRegisters.Vies;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests;

/// <summary>
/// Exact outgoing-request goldens under <c>Golden/{source}/requests/</c>.
/// Regenerate only with <c>TBJ_UPDATE_GOLDEN=1</c>.
/// </summary>
public sealed class RequestGoldenTests
{
    private const string SoapXml = "application/soap+xml";

    private static void EnqueueRegonSession(FakeHttpHandler handler, string operationResponse)
    {
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-response.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", operationResponse), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), SoapXml);
    }

    // ---- REGON (SOAP 1.2 envelopes + wsa headers + sid) ----

    [Fact]
    public async Task Regon_Login_Envelope()
    {
        var handler = new FakeHttpHandler();
        EnqueueRegonSession(handler, "search-legal-gus.xml");
        var client = TestDoubles.NewRegonClient(handler);

        await client.SearchAsync(new RegonSearchQuery { Nip = Nip.Parse("5261040828") });

        RequestGolden.AssertRequest(handler.Requests[0], "regon", "login.txt");
    }

    [Fact]
    public async Task Regon_Search_ByNip_Envelope()
    {
        var handler = new FakeHttpHandler();
        EnqueueRegonSession(handler, "search-legal-gus.xml");
        var client = TestDoubles.NewRegonClient(handler);

        await client.SearchAsync(new RegonSearchQuery { Nip = Nip.Parse("5261040828") });

        RequestGolden.AssertRequest(handler.Requests[1], "regon", "search-by-nip.txt");
    }

    [Fact]
    public async Task Regon_Search_ByRegon_Envelope()
    {
        var handler = new FakeHttpHandler();
        EnqueueRegonSession(handler, "search-legal-gus.xml");
        var client = TestDoubles.NewRegonClient(handler);

        await client.SearchAsync(new RegonSearchQuery { Regon = Identifiers.Regon.Parse("000331501") });

        RequestGolden.AssertRequest(handler.Requests[1], "regon", "search-by-regon.txt");
    }

    [Fact]
    public async Task Regon_Search_ByKrs_Envelope()
    {
        var handler = new FakeHttpHandler();
        EnqueueRegonSession(handler, "search-legal-gus.xml");
        var client = TestDoubles.NewRegonClient(handler);

        await client.SearchAsync(new RegonSearchQuery { Krs = KrsNumber.Parse("0000726204") });

        RequestGolden.AssertRequest(handler.Requests[1], "regon", "search-by-krs.txt");
    }

    [Fact]
    public async Task Regon_Search_ByList_Envelope()
    {
        var handler = new FakeHttpHandler();
        EnqueueRegonSession(handler, "search-legal-gus.xml");
        var client = TestDoubles.NewRegonClient(handler);

        await client.SearchAsync(new RegonSearchQuery
        {
            Nipy = [Nip.Parse("5261040828"), Nip.Parse("1111111111")],
        });

        RequestGolden.AssertRequest(handler.Requests[1], "regon", "search-by-list.txt");
    }

    [Fact]
    public async Task Regon_Report_Envelope()
    {
        var handler = new FakeHttpHandler();
        EnqueueRegonSession(handler, "report-legal-krs.xml");
        var client = TestDoubles.NewRegonClient(handler);

        await client.GetFullReportAsync(
            Identifiers.Regon.Parse("276592498"), RegonReportType.BIR12OsPrawna);

        RequestGolden.AssertRequest(handler.Requests[1], "regon", "report.txt");
    }

    [Fact]
    public async Task Regon_GetValue_Envelope()
    {
        var handler = new FakeHttpHandler();
        // Synthetic GetValue response — only the request shape is under test.
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-response.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "value-response.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), SoapXml);
        var client = TestDoubles.NewRegonClient(handler);

        await client.GetValueAsync(RegonParameter.StanDanych);

        RequestGolden.AssertRequest(handler.Requests[1], "regon", "get-value.txt");
    }

    [Fact]
    public async Task Regon_GetValueKomunikatKod_Envelope()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-response.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "value-response.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), SoapXml);
        var client = TestDoubles.NewRegonClient(handler);

        await client.GetValueAsync(RegonParameter.KomunikatKod);

        RequestGolden.AssertRequest(handler.Requests[1], "regon", "get-value-komunikat-kod.txt");
    }

    [Fact]
    public async Task Regon_Logout_Envelope()
    {
        var handler = new FakeHttpHandler();
        EnqueueRegonSession(handler, "search-legal-gus.xml");
        var client = TestDoubles.NewRegonClient(handler);

        await client.SearchAsync(new RegonSearchQuery { Nip = Nip.Parse("5261040828") });

        RequestGolden.AssertRequest(handler.Requests[2], "regon", "logout.txt");
    }

    // ---- CEIDG (GET + Bearer scheme; token value redacted) ----

    [Fact]
    public async Task Ceidg_Search_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("ceidg", "responses", "search-active.json"));
        var client = TestDoubles.NewCeidgClient(handler);

        await client.SearchAsync(new CeidgSearchQuery
        {
            Nips = [Nip.Parse("6165172864")],
            Statuses = [CeidgStatus.Active],
            Page = 0,
            Limit = 25,
        });

        RequestGolden.AssertRequest(handler.Requests[0], "ceidg", "search.txt");
    }

    [Fact]
    public async Task Ceidg_CompanyById_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("ceidg", "responses", "company-active.json"));
        var client = TestDoubles.NewCeidgClient(handler);

        await client.GetCompanyAsync("00000000-0000-4000-8000-000000000001");

        RequestGolden.AssertRequest(handler.Requests[0], "ceidg", "company-by-id.txt");
    }

    [Fact]
    public async Task Ceidg_CompanyByNip_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("ceidg", "responses", "company-suspended.json"));
        var client = TestDoubles.NewCeidgClient(handler);

        await client.GetCompanyByNipAsync(Nip.Parse("8963224720"));

        RequestGolden.AssertRequest(handler.Requests[0], "ceidg", "company-by-nip.txt");
    }

    // ---- VAT whitelist (GET + ?date=) ----

    private static readonly DateOnly Date = new(2026, 1, 15);

    [Fact]
    public async Task VatWhitelist_SearchByNip_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("vat_whitelist", "responses", "search-nip-found.json"));
        var client = TestDoubles.NewVatWhitelistClient(handler);

        await client.SearchByNipAsync(Nip.Parse("6423209905"), Date);

        RequestGolden.AssertRequest(handler.Requests[0], "vat_whitelist", "search-nip.txt");
    }

    [Fact]
    public async Task VatWhitelist_SearchByRegon_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("vat_whitelist", "responses", "search-nip-found.json"));
        var client = TestDoubles.NewVatWhitelistClient(handler);

        await client.SearchByRegonAsync(Identifiers.Regon.Parse("380079642"), Date);

        RequestGolden.AssertRequest(handler.Requests[0], "vat_whitelist", "search-regon.txt");
    }

    [Fact]
    public async Task VatWhitelist_SearchByNips_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("vat_whitelist", "responses", "search-batch.json"));
        var client = TestDoubles.NewVatWhitelistClient(handler);

        await client.SearchByNipsAsync([Nip.Parse("6423209905"), Nip.Parse("5261040828")], Date);

        RequestGolden.AssertRequest(handler.Requests[0], "vat_whitelist", "search-nips.txt");
    }

    [Fact]
    public async Task VatWhitelist_Check_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("vat_whitelist", "responses", "check-tak.json"));
        var client = TestDoubles.NewVatWhitelistClient(handler);

        await client.CheckByNipAsync(Nip.Parse("6423209905"), "30331111951060496985520385", Date);

        RequestGolden.AssertRequest(handler.Requests[0], "vat_whitelist", "check.txt");
    }

    [Fact]
    public async Task VatWhitelist_Wl2Status_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("vat_whitelist", "responses", "wl2-status.json"));
        var client = TestDoubles.NewVatWhitelistClient(handler);

        await client.GetVatStatusAsync(Nip.Parse("6423209905"), Date);

        RequestGolden.AssertRequest(handler.Requests[0], "vat_whitelist", "wl2-status.txt");
    }

    // ---- KRS (GET paths; response bodies irrelevant to the request shape) ----

    [Fact]
    public async Task Krs_CurrentExtract_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.NotFound, "{}");
        var client = TestDoubles.NewKrsClient(handler);

        await client.GetCurrentExtractAsync(KrsNumber.Parse("0000726204"), KrsRegister.P);

        RequestGolden.AssertRequest(handler.Requests[0], "krs", "extract-current.txt");
    }

    [Fact]
    public async Task Krs_FullExtract_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.NotFound, "{}");
        var client = TestDoubles.NewKrsClient(handler);

        await client.GetFullExtractAsync(KrsNumber.Parse("0000726204"), KrsRegister.P);

        RequestGolden.AssertRequest(handler.Requests[0], "krs", "extract-full.txt");
    }

    [Fact]
    public async Task Krs_DailyBulletin_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, "[]");
        var client = TestDoubles.NewKrsClient(handler);

        await client.GetDailyBulletinAsync(new DateOnly(2026, 1, 15));

        RequestGolden.AssertRequest(handler.Requests[0], "krs", "bulletin-daily.txt");
    }

    [Fact]
    public async Task Krs_HourlyBulletin_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, "[]");
        var client = TestDoubles.NewKrsClient(handler);

        await client.GetHourlyBulletinAsync(new DateOnly(2026, 1, 15), 8, 12);

        RequestGolden.AssertRequest(handler.Requests[0], "krs", "bulletin-hourly.txt");
    }

    // ---- VIES (POST JSON body) ----

    [Fact]
    public async Task Vies_Check_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("vies", "responses", "check-pl-valid.json"));
        var client = TestDoubles.NewViesClient(handler);

        await client.CheckVatNumberAsync(EuVatNumber.Parse("PL 6423209905"));

        RequestGolden.AssertRequest(handler.Requests[0], "vies", "check.txt");
    }

    [Fact]
    public async Task Vies_Check_WithRequester_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("vies", "responses", "check-pl-valid.json"));
        var client = TestDoubles.NewViesClient(handler);

        await client.CheckVatNumberAsync(
            EuVatNumber.Parse("PL 6423209905"), EuVatNumber.Parse("DE 811234871"));

        RequestGolden.AssertRequest(handler.Requests[0], "vies", "check-with-requester.txt");
    }

    [Fact]
    public async Task Vies_Status_Request()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("vies", "responses", "check-status.json"));
        var client = TestDoubles.NewViesClient(handler);

        await client.GetStatusAsync();

        RequestGolden.AssertRequest(handler.Requests[0], "vies", "status.txt");
    }
}
