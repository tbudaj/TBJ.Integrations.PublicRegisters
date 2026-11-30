using System.Net;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Krs;
using TBJ.Integrations.PublicRegisters.Lookup;
using TBJ.Integrations.PublicRegisters.Results;
using TBJ.Integrations.PublicRegisters.Tests.Helpers;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests;

public sealed class PublicRegistersLookupTests
{
    // NOTE: facade tests enqueue minimal response stubs — they exercise
    // orchestration/applicability, not per-source mapping (that is covered
    // by the fixture-driven client tests).
    private static readonly Nip Nip = Nip.Parse("6423209905");
    private static readonly Identifiers.Regon Regon = Identifiers.Regon.Parse("123456785");
    private static readonly KrsNumber Krs = KrsNumber.Parse("726204");

    private static PublicRegistersLookup NewLookup(
        FakeHttpHandler? regon = null, FakeHttpHandler? ceidg = null,
        FakeHttpHandler? wl = null, FakeHttpHandler? krs = null, FakeHttpHandler? vies = null)
        => new(
            regon is null ? TestDoubles.NewRegonClient(new FakeHttpHandler()) : TestDoubles.NewRegonClient(regon),
            ceidg is null ? TestDoubles.NewCeidgClient(new FakeHttpHandler()) : TestDoubles.NewCeidgClient(ceidg),
            wl is null ? TestDoubles.NewVatWhitelistClient(new FakeHttpHandler()) : TestDoubles.NewVatWhitelistClient(wl),
            krs is null ? TestDoubles.NewKrsClient(new FakeHttpHandler()) : TestDoubles.NewKrsClient(krs),
            vies is null ? TestDoubles.NewViesClient(new FakeHttpHandler()) : TestDoubles.NewViesClient(vies),
            new FakeTimeProvider());

    private static void EnqueueRegonSession(FakeHttpHandler h, string search, string report)
    {
        h.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-response.xml"), "application/soap+xml");
        h.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", search), "application/soap+xml");
        h.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", report), "application/soap+xml");
        h.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), "application/soap+xml");
    }

    [Fact]
    public async Task FindAsync_Nip_RunsApplicableSources()
    {
        var regon = new FakeHttpHandler();
        EnqueueRegonSession(regon, "search-legal-gus.xml", "report-legal-krs.xml");
        var wl = new FakeHttpHandler();
        wl.Enqueue(HttpStatusCode.OK, """{"result":{"subject":{"name":"X","nip":"6423209905","statusVat":"Czynny","krs":"0000726204"}}}""");
        var vies = new FakeHttpHandler();
        vies.Enqueue(HttpStatusCode.OK, """{"countryCode":"PL","vatNumber":"6423209905","requestDate":"2026-01-15T10:00:00Z","valid":true,"name":"X","address":"A"}""");
        var lookup = NewLookup(regon: regon, wl: wl, vies: vies);

        var report = await lookup.FindAsync(new LookupRequest
        {
            Identifier = EntityIdentifier.FromNip(Nip),
            Sources = [RegistrySource.Regon, RegistrySource.VatWhitelist, RegistrySource.Vies, RegistrySource.Krs],
        });

        Assert.Equal(4, report.Results.Count);
        var bySource = report.Results.ToDictionary(r => r.Source);
        Assert.Equal(SourceLookupStatus.Completed, bySource[RegistrySource.Regon].Status);
        Assert.Equal(SourceLookupStatus.NotApplicable, bySource[RegistrySource.Krs].Status);
        Assert.True(bySource[RegistrySource.VatWhitelist].Result!.IsFound);
        Assert.True(bySource[RegistrySource.Vies].Result!.IsFound);
    }

    [Fact]
    public async Task FindAsync_RegonLegalPersonReport_MapsPrefixedRegisteredAddress()
    {
        var regon = new FakeHttpHandler();
        EnqueueRegonSession(regon, "search-legal-europejska.xml", "report-legal-krs.xml");
        var lookup = NewLookup(regon: regon);

        var result = await lookup.FindAsync(RegistrySource.Regon, EntityIdentifier.FromNip(Nip.Parse("9542300619")));

        Assert.True(result.TryGetValue(out var record));
        var address = record!.RegisteredAddress;
        Assert.NotNull(address);
        Assert.Equal("ul. Test-Krucza", address!.Street);
        Assert.Equal("50", address.BuildingNumber);
        Assert.Null(address.UnitNumber);
        Assert.Equal("02-672", address.PostalCode);
        Assert.Equal("Warszawa", address.City);
        Assert.Equal("POLSKA", address.Country);
        Assert.Null(record.BusinessAddress);
        Assert.Equal("SPÓŁKI Z OGRANICZONĄ ODPOWIEDZIALNOŚCIĄ", record.LegalForm);
        Assert.Equal("0000135115", record.Krs?.ToString());
    }

    [Fact]
    public async Task FindAsync_VatWhitelistNullAddresses_StayNull()
    {
        var wl = new FakeHttpHandler();
        wl.Enqueue(HttpStatusCode.OK, """{"result":{"subject":{"name":"X","nip":"6423209905","statusVat":"Czynny","residenceAddress":null,"workingAddress":null}}}""");
        var lookup = NewLookup(wl: wl);

        var result = await lookup.FindAsync(RegistrySource.VatWhitelist, EntityIdentifier.FromNip(Nip));

        Assert.True(result.TryGetValue(out var record));
        Assert.Null(record!.RegisteredAddress);
        Assert.Null(record.BusinessAddress);
    }

    [Fact]
    public async Task FindAsync_RegonNonKrsRegisterNumber_DoesNotMapToKrs()
    {
        var report = GoldenFiles.Read("regon", "responses", "report-legal-association.xml")
            .Replace(
                "&lt;praw_numerWRejestrzeEwidencji&gt;331&lt;/praw_numerWRejestrzeEwidencji&gt;",
                "&lt;praw_numerWRejestrzeEwidencji&gt;0000123456&lt;/praw_numerWRejestrzeEwidencji&gt;",
                StringComparison.Ordinal);
        Assert.Contains("0000123456", report, StringComparison.Ordinal);
        var regon = new FakeHttpHandler();
        regon.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "login-response.xml"), "application/soap+xml");
        regon.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "search-legal-association.xml"), "application/soap+xml");
        regon.Enqueue(HttpStatusCode.OK, report, "application/soap+xml");
        regon.Enqueue(HttpStatusCode.OK, GoldenFiles.Read("regon", "responses", "logout-response.xml"), "application/soap+xml");
        var lookup = NewLookup(regon: regon);

        var result = await lookup.FindAsync(RegistrySource.Regon, EntityIdentifier.FromNip(Nip.Parse("5260001246")));

        Assert.True(result.TryGetValue(out var record));
        Assert.Null(record!.Krs);
    }

    [Fact]
    public async Task FindAsync_RegonNaturalPersonReport_MapsPrefixedRegisteredAddress()
    {
        var regon = new FakeHttpHandler();
        EnqueueRegonSession(regon, "search-person-fhu.xml", "report-person-ceidg.xml");
        var lookup = NewLookup(regon: regon);

        var result = await lookup.FindAsync(RegistrySource.Regon, EntityIdentifier.FromNip(Nip.Parse("5831117693")));

        Assert.True(result.TryGetValue(out var record));
        var address = record!.RegisteredAddress;
        Assert.NotNull(address);
        Assert.Equal("ul. Test-Krucza", address!.Street);
        Assert.Equal("1", address.BuildingNumber);
        Assert.Null(address.UnitNumber);
        Assert.Equal("00-001", address.PostalCode);
        Assert.Equal("Testowo", address.City);
        Assert.Null(address.Country);
        Assert.Null(record.BusinessAddress);
    }

    [Fact]
    public async Task FindAsync_KrsIdentifier_OnlyKrsApplies()
    {
        var krs = new FakeHttpHandler();
        krs.Enqueue(HttpStatusCode.OK, """
            {"odpis":{"rodzaj":"Aktualny","naglowekA":{"rejestr":"RejP","numerKRS":"0000726204"},
             "dane":{"dzial1":{"danePodmiotu":{"nazwa":"TEST SPÓŁKA"}}}}}
            """);
        var lookup = NewLookup(krs: krs);

        var report = await lookup.FindAsync(new LookupRequest { Identifier = EntityIdentifier.FromKrs(Krs) });
        var bySource = report.Results.ToDictionary(r => r.Source);
        Assert.Equal(SourceLookupStatus.Completed, bySource[RegistrySource.Krs].Status);
        Assert.Equal(SourceLookupStatus.Completed, bySource[RegistrySource.Regon].Status);
        Assert.Equal(SourceLookupStatus.NotApplicable, bySource[RegistrySource.Ceidg].Status);
        Assert.Equal(SourceLookupStatus.NotApplicable, bySource[RegistrySource.VatWhitelist].Status);
        Assert.Equal(SourceLookupStatus.NotApplicable, bySource[RegistrySource.Vies].Status);
        Assert.True(bySource[RegistrySource.Krs].Result!.IsFound);
        Assert.Equal("0000726204", bySource[RegistrySource.Krs].Result!.TryGetValue(out var rec) ? rec!.Krs?.ToString() : null);
    }

    [Fact]
    public async Task FindAsync_FollowKrs_ResolvesKrsFromVatWhitelist()
    {
        var wl = new FakeHttpHandler();
        wl.Enqueue(HttpStatusCode.OK, """{"result":{"subject":{"name":"X","nip":"6423209905","statusVat":"Czynny","krs":"0000726204"}}}""");
        var krs = new FakeHttpHandler();
        krs.Enqueue(HttpStatusCode.OK, """
            {"odpis":{"rodzaj":"Aktualny","naglowekA":{"rejestr":"RejP","numerKRS":"0000726204"},
             "dane":{"dzial1":{"danePodmiotu":{"nazwa":"TEST SPÓŁKA"}}}}}
            """);
        var lookup = NewLookup(wl: wl, krs: krs);

        var report = await lookup.FindAsync(new LookupRequest
        {
            Identifier = EntityIdentifier.FromNip(Nip),
            Sources = [RegistrySource.VatWhitelist, RegistrySource.Krs],
            FollowKrs = true,
        });

        var bySource = report.Results.ToDictionary(r => r.Source);
        Assert.Equal(SourceLookupStatus.Completed, bySource[RegistrySource.Krs].Status);
        Assert.True(bySource[RegistrySource.Krs].Result!.IsFound);
        Assert.Single(krs.Requests);
        Assert.Contains("0000726204", krs.Requests[0].Uri);
    }

    [Fact]
    public async Task FindAsync_FollowKrs_NoKrsFound_NotApplicable()
    {
        var wl = new FakeHttpHandler();
        wl.Enqueue(HttpStatusCode.OK, """{"result":{"subject":{"name":"X","nip":"6423209905","statusVat":"Czynny"}}}""");
        var lookup = NewLookup(wl: wl);

        var report = await lookup.FindAsync(new LookupRequest
        {
            Identifier = EntityIdentifier.FromNip(Nip),
            Sources = [RegistrySource.VatWhitelist, RegistrySource.Krs],
            FollowKrs = true,
        });

        var bySource = report.Results.ToDictionary(r => r.Source);
        Assert.Equal(SourceLookupStatus.NotApplicable, bySource[RegistrySource.Krs].Status);
    }

    [Fact]
    public async Task FindAsync_SingleSource_KrsOnly()
    {
        var krs = new FakeHttpHandler();
        krs.Enqueue(HttpStatusCode.OK, """
            {"odpis":{"rodzaj":"Aktualny","naglowekA":{"rejestr":"RejP","numerKRS":"0000726204"},
             "dane":{"dzial1":{"danePodmiotu":{"nazwa":"TEST SPÓŁKA"}}}}}
            """);
        var lookup = NewLookup(krs: krs);

        var result = await lookup.FindAsync(RegistrySource.Krs, EntityIdentifier.FromKrs(Krs));
        Assert.True(result.IsFound);
        Assert.Equal(RegistrySource.Krs, result.TryGetValue(out var rec) ? rec!.Source : default);
    }

    [Fact]
    public async Task FindAsync_SingleSource_NotApplicable_ReturnsFailed()
    {
        var lookup = NewLookup();
        var result = await lookup.FindAsync(RegistrySource.Krs, EntityIdentifier.FromNip(Nip));
        Assert.Equal(RegistryErrorKind.InvalidInput,
            Assert.IsType<RegistryResult<EntityRecord>.Failed>(result).Error.Kind);
    }

    [Fact]
    public async Task FindAsync_RegonIdentifier_CeidgSearchesByRegon()
    {
        var ceidg = new FakeHttpHandler();
        ceidg.Enqueue(HttpStatusCode.OK, """
            {"firmy":[{"id":"abc","nazwa":"X","status":"AKTYWNY"}],"count":1}
            """);
        ceidg.Enqueue(HttpStatusCode.OK, """
            {"firma":[{"id":"abc","nazwa":"X","status":"AKTYWNY","wlasciciel":{"nip":"6423209905","regon":"123456785"},
             "adresDzialalnosci":{"ulica":"T","miasto":"W"}}]}
            """);
        var lookup = NewLookup(ceidg: ceidg);

        var result = await lookup.FindAsync(RegistrySource.Ceidg, EntityIdentifier.FromRegon(Regon));
        Assert.True(result.IsFound);
        Assert.Equal(2, ceidg.Requests.Count); // search then detail
        Assert.Contains("regon=123456785", ceidg.Requests[0].Uri);
    }
}
