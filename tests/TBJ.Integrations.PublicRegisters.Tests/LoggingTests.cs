using System.Net;
using Microsoft.Extensions.Logging;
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
/// Logging hygiene: representative found/not-found/error flows must never
/// emit identifiers or personal data at Information level or above, and the
/// severity mapping must hold (credentials/contract → Warning, throttling →
/// Information).
/// </summary>
public sealed class LoggingTests
{
    private const string SoapXml = "application/soap+xml";

    // Values that must never appear in Information+ entries (fixture identifiers/PII).
    private static readonly string[] Forbidden =
    [
        "6423209905", "5261040828", "6165172864", "8963224720", "7792348587",
        "380079642", "0000726204", "726204", "000331501", "707429262",
        "RELAX-MED", "PRZYKLAD", "Testowy", "SA SODIMAS", "test@example.com",
        "30331111951060496985520385", "00000000-0000-4000-8000-000000000001",
    ];

    private static void EnqueueRegonSession(FakeHttpHandler handler, string operationResponse)
    {
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-response.xml"), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", operationResponse), SoapXml);
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), SoapXml);
    }

    [Fact]
    public async Task RepresentativeFlows_NeverLogIdentifiers_AndLevelsAreCorrect()
    {
        var logs = new CapturingLoggerFactory();

        // ---- REGON: found, not-found, rejected credentials ----
        var regonHandler = new FakeHttpHandler();
        EnqueueRegonSession(regonHandler, "search-legal-gus.xml");
        EnqueueRegonSession(regonHandler, "search-not-found.xml");
        regonHandler.Enqueue(HttpStatusCode.OK,
            GoldenFiles.Read("regon", "responses", "login-empty-response.xml"), SoapXml);
        var regon = TestDoubles.NewRegonClient(regonHandler, loggerFactory: logs);

        await regon.SearchAsync(new RegonSearchQuery { Nip = Nip.Parse("5261040828") });
        await regon.SearchAsync(new RegonSearchQuery { Nip = Nip.Parse("5261040828") });
        await regon.SearchAsync(new RegonSearchQuery { Nip = Nip.Parse("5261040828") });

        // ---- CEIDG: found + rejected token (synthetic 401) ----
        var ceidgHandler = new FakeHttpHandler();
        ceidgHandler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("ceidg", "responses", "search-active.json"));
        // synthetic: auth errors cannot be recorded on demand
        ceidgHandler.Enqueue(HttpStatusCode.Unauthorized, """{"message":"unauthorized"}""");
        var ceidg = TestDoubles.NewCeidgClient(ceidgHandler, loggerFactory: logs);

        await ceidg.SearchAsync(new CeidgSearchQuery { Nips = [Nip.Parse("6165172864")] });
        await ceidg.SearchAsync(new CeidgSearchQuery { Nips = [Nip.Parse("6165172864")] });

        // ---- VAT whitelist: found + upstream 429 (synthetic) ----
        var wlHandler = new FakeHttpHandler();
        wlHandler.Enqueue(HttpStatusCode.OK,
            GoldenFiles.Read("vat_whitelist", "responses", "search-nip-found.json"));
        // synthetic: rate-limit errors cannot be recorded on demand
        wlHandler.Enqueue(HttpStatusCode.TooManyRequests, """{"message":"slow down"}""");
        var wl = TestDoubles.NewVatWhitelistClient(wlHandler, loggerFactory: logs);

        await wl.SearchByNipAsync(Nip.Parse("6423209905"), new DateOnly(2026, 1, 15));
        await wl.SearchByNipAsync(Nip.Parse("6423209905"), new DateOnly(2026, 1, 15));

        // ---- KRS: invalid_response (recorded maintenance page) + found bulletin ----
        var krsHandler = new FakeHttpHandler();
        krsHandler.Enqueue(HttpStatusCode.OK,
            GoldenFiles.Read("krs", "responses", "maintenance-page.html"), "text/html");
        krsHandler.Enqueue(HttpStatusCode.OK, "[]");
        var krs = TestDoubles.NewKrsClient(krsHandler, loggerFactory: logs);

        await krs.GetCurrentExtractAsync(KrsNumber.Parse("0000726204"), KrsRegister.P);
        await krs.GetDailyBulletinAsync(new DateOnly(2026, 1, 15));

        // ---- VIES: found + concurrency throttle (recorded errorWrappers) ----
        var viesHandler = new FakeHttpHandler();
        viesHandler.Enqueue(HttpStatusCode.OK,
            GoldenFiles.Read("vies", "responses", "check-pl-valid.json"));
        viesHandler.Enqueue(HttpStatusCode.OK,
            GoldenFiles.Read("vies", "responses", "error-ms-max-concurrent.json"));
        var vies = TestDoubles.NewViesClient(viesHandler, loggerFactory: logs);

        await vies.CheckVatNumberAsync(EuVatNumber.Parse("PL 6423209905"));
        await vies.CheckVatNumberAsync(EuVatNumber.Parse("PL 6423209905"));

        // ---- assertions ----
        var infoAndAbove = logs.Entries
            .Where(e => e.Level >= LogLevel.Information)
            .ToList();

        Assert.NotEmpty(infoAndAbove); // throttling + severity logs must exist
        foreach (var entry in infoAndAbove)
        {
            foreach (var forbidden in Forbidden)
            {
                Assert.DoesNotContain(forbidden, entry.Message, StringComparison.OrdinalIgnoreCase);
            }
        }

        // severity mapping
        Assert.Contains(infoAndAbove, e =>
            e.Level == LogLevel.Warning
            && e.Message.Contains("rejected the credentials", StringComparison.Ordinal));
        Assert.Contains(infoAndAbove, e =>
            e.Level == LogLevel.Warning
            && e.Message.Contains("unparseable response", StringComparison.Ordinal));
        Assert.Contains(infoAndAbove, e =>
            e.Level == LogLevel.Information
            && e.Message.Contains("throttled", StringComparison.Ordinal));
    }
}
