using System.Net;
using System.Text.Json;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Krs;
using TBJ.Integrations.PublicRegisters.Results;
using TBJ.Integrations.PublicRegisters.Tests.Helpers;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests;

public sealed class KrsClientTests
{
    // NOTE: KRS response fixtures are synthetic — api-krs.ms.gov.pl was in
    // maintenance ("Przerba techniczna" HTML page) during fixture recording.
    // Shapes follow the documented odpis structure; replace with recorded
    // responses once the API recovers.
    private static string ExtractJson() => GoldenFiles.Read("krs", "responses", "extract-current.synthetic.json");

    private static readonly KrsNumber Krs = KrsNumber.Parse("726204");

    [Fact]
    public async Task GetCurrentExtract_MapsExtract()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, ExtractJson());
        var client = TestDoubles.NewKrsClient(handler);

        var result = await client.GetCurrentExtractAsync(Krs, KrsRegister.P);
        var found = Assert.IsType<RegistryResult<KrsExtract>.Found>(result);
        Assert.Equal("0000726204", found.Value.Header?.KrsNumber);
        Assert.Equal("TEST SPÓŁKA Z OGRANICZONĄ ODPOWIEDZIALNOŚCIĄ", found.Value.Data?.Section1?.Entity?.Name);
        Assert.Equal("6423209905", found.Value.Data?.Section1?.Entity?.Identifiers?.Nip);
        Assert.Equal(KrsLifecycleStatus.Dissolved, found.Value.LifecycleStatus);
        Assert.Contains("OdpisAktualny/0000726204", handler.Requests[0].Uri);
        Assert.Contains("rejestr=P", handler.Requests[0].Uri);
    }

    [Fact]
    public async Task GetCurrentExtract_404_ReturnsNotFound()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.NotFound,
            """{"type":"about:blank","title":"Not Found","status":404}""");
        var client = TestDoubles.NewKrsClient(handler);

        var result = await client.GetCurrentExtractAsync(Krs, KrsRegister.P);
        Assert.IsType<RegistryResult<KrsExtract>.NotFound>(result);
    }

    [Fact]
    public async Task GetCurrentExtract_NoRegister_ProbesPThenS()
    {
        var handler = new FakeHttpHandler();
        // synthetic: 404 error shape cannot be recorded while the API is down
        handler.Enqueue(HttpStatusCode.NotFound, """{"status":404}""");
        handler.Enqueue(HttpStatusCode.OK, ExtractJson().Replace("\"rejestr\":\"RejP\"", "\"rejestr\":\"RejS\""));
        var client = TestDoubles.NewKrsClient(handler);

        var result = await client.GetCurrentExtractAsync(Krs);
        Assert.True(result.IsFound);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Contains("rejestr=P", handler.Requests[0].Uri);
        Assert.Contains("rejestr=S", handler.Requests[1].Uri);
    }

    [Fact]
    public async Task GetDailyBulletin_ParsesKrsNumbers()
    {
        var handler = new FakeHttpHandler();
        handler.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("krs", "responses", "bulletin-daily.synthetic.json"));
        var client = TestDoubles.NewKrsClient(handler);

        var result = await client.GetDailyBulletinAsync(new DateOnly(2026, 1, 15));
        var found = Assert.IsType<RegistryResult<IReadOnlyList<KrsNumber>>.Found>(result);
        Assert.Equal(2, found.Value.Count);
        Assert.Equal("0000726204", found.Value[0].ToString());
        Assert.Equal("0000726205", found.Value[1].ToString()); // bulletin pads to 10
        Assert.Contains("Biuletyn/2026-01-15", handler.Requests[0].Uri);
    }

    [Fact]
    public async Task GetCurrentExtract_MaintenancePage_MapsInvalidResponse()
    {
        var handler = new FakeHttpHandler();
        // recorded live 2026-11-28: the API answered HTTP 200 text/html
        // "Przerwa techniczna" for every endpoint during maintenance
        handler.Enqueue(HttpStatusCode.OK,
            GoldenFiles.Read("krs", "responses", "maintenance-page.html"), "text/html");
        var client = TestDoubles.NewKrsClient(handler);

        var result = await client.GetCurrentExtractAsync(Krs, KrsRegister.P);
        var failed = Assert.IsType<RegistryResult<KrsExtract>.Failed>(result);
        Assert.Equal(RegistryErrorKind.InvalidResponse, failed.Error.Kind);
    }

    [Fact]
    public async Task GetCurrentExtract_ThrottlesRequests()
    {
        var handler = new FakeHttpHandler();
        handler.EnqueueRepeat(HttpStatusCode.OK, ExtractJson());
        var options = new KrsOptions { MinRequestInterval = TimeSpan.FromSeconds(5) };
        var client = TestDoubles.NewKrsClient(handler, options);

        await client.GetCurrentExtractAsync(Krs, KrsRegister.P);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await client.GetCurrentExtractAsync(Krs, KrsRegister.P);
        sw.Stop();
        Assert.True(sw.Elapsed >= TimeSpan.FromSeconds(4), $"expected throttle, elapsed {sw.Elapsed}");
    }
}
