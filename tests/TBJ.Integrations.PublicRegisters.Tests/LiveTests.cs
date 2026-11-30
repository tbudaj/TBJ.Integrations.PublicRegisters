using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TBJ.Integrations.PublicRegisters.Ceidg;
using TBJ.Integrations.PublicRegisters.Internal;
using TBJ.Integrations.PublicRegisters.Krs;
using TBJ.Integrations.PublicRegisters.Lookup;
using TBJ.Integrations.PublicRegisters.Regon;
using TBJ.Integrations.PublicRegisters.Results;
using TBJ.Integrations.PublicRegisters.Tests.Helpers;
using TBJ.Integrations.PublicRegisters.VatWhitelist;
using TBJ.Integrations.PublicRegisters.Vies;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests;

/// <summary>Fact that runs only when <c>TBJ_LIVE_TESTS=1</c>.</summary>
public sealed class LiveFactAttribute : FactAttribute
{
    /// <summary>Creates the attribute, skipping unless the env flag is set.</summary>
    public LiveFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("TBJ_LIVE_TESTS") != "1")
        {
            Skip = "Set TBJ_LIVE_TESTS=1 to run live API tests.";
        }
    }
}

/// <summary>Live fact additionally requiring <c>TBJ_CEIDG_TOKEN</c>.</summary>
public sealed class LiveCeidgFactAttribute : FactAttribute
{
    /// <summary>Creates the attribute, skipping unless both env vars are set.</summary>
    public LiveCeidgFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("TBJ_LIVE_TESTS") != "1")
        {
            Skip = "Set TBJ_LIVE_TESTS=1 to run live API tests.";
        }
        else if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TBJ_CEIDG_TOKEN")))
        {
            Skip = "TBJ_CEIDG_TOKEN is not set.";
        }
    }
}

/// <summary>Live fact additionally requiring <c>TBJ_REGON_PROD_KEY</c>.</summary>
public sealed class LiveRegonProdFactAttribute : FactAttribute
{
    /// <summary>Creates the attribute, skipping unless both env vars are set.</summary>
    public LiveRegonProdFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("TBJ_LIVE_TESTS") != "1")
        {
            Skip = "Set TBJ_LIVE_TESTS=1 to run live API tests.";
        }
        else if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TBJ_REGON_PROD_KEY")))
        {
            Skip = "TBJ_REGON_PROD_KEY is not set.";
        }
    }
}

/// <summary>
/// Live API smoke tests — real public endpoints; keep them few (MF prod is
/// rate-limited, CEIDG has a hard 50/3min cap).
/// </summary>
[Trait("Category", "Live")]
public sealed class LiveTests
{
    private static RegistryResultCache NewCache()
        => new(new MemoryCache(new MemoryCacheOptions()));

    [LiveFact]
    public async Task Vies_PolandNip_IsValid()
    {
        var client = new ViesClient(new HttpClient(),
            new StaticOptionsMonitor<ViesOptions>(new ViesOptions()), NewCache(), new NullLoggerFactory());
        var result = await client.CheckVatNumberAsync(
            Identifiers.EuVatNumber.Parse(Identifiers.CountryCode.Parse("PL"), "6423209905"));
        Assert.True(result.IsFound, $"VIES check failed: {result}");
    }

    [LiveFact]
    public async Task Krs_Extract_ReturnsData()
    {
        var client = new KrsClient(new HttpClient(),
            new StaticOptionsMonitor<KrsOptions>(new KrsOptions()), NewCache(),
            TimeProvider.System, new NullLoggerFactory());
        var result = await client.GetCurrentExtractAsync(Identifiers.KrsNumber.Parse("726204"), KrsRegister.P);
        Assert.True(result.IsFound || result.IsNotFound, $"KRS extract failed: {result}");
    }

    [LiveFact]
    public async Task Facade_Nip_FollowKrs_CompletesKrs()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPublicRegisters(null);
        using var provider = services.BuildServiceProvider();
        var lookup = provider.GetRequiredService<IPublicRegistersLookup>();

        var report = await lookup.FindAsync(new LookupRequest
        {
            Identifier = EntityIdentifier.FromNip(Identifiers.Nip.Parse("6423209905")),
            Sources = [RegistrySource.VatWhitelist, RegistrySource.Krs],
            FollowKrs = true,
        });
        var krs = report.Results.First(r => r.Source == RegistrySource.Krs);
        Assert.Equal(SourceLookupStatus.Completed, krs.Status);
    }

    [LiveFact]
    public async Task Regon_TestEnv_PublicKey_SearchWorks()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PublicRegisters:Regon:BaseUrl"] = RegonOptions.TestBaseUrl,
            ["PublicRegisters:Regon:ApiKey"] = RegonEndpoints.TestApiKey,
        }).Build();
        var services = new ServiceCollection();
        services.AddPublicRegisters(configuration);
        using var provider = services.BuildServiceProvider();
        var lookup = provider.GetRequiredService<IPublicRegistersLookup>();
        var regon = provider.GetRequiredService<IRegonClient>();
        var serviceStatus = await regon.GetValueAsync(RegonParameter.StatusUslugi);
        Assert.True(serviceStatus.IsFound, $"REGON GetValue failed: {serviceStatus}");

        var result = await lookup.FindAsync(
            RegistrySource.Regon, EntityIdentifier.FromNip(Identifiers.Nip.Parse("5261040828")));

        var found = Assert.IsType<RegistryResult<EntityRecord>.Found>(result);
        Assert.Equal(EntityActivityStatus.Active, found.Value.ActivityStatus);
        Assert.NotNull(found.Value.RegisteredAddress);
        Assert.False(string.IsNullOrWhiteSpace(found.Value.RegisteredAddress!.PostalCode));
    }

    [LiveRegonProdFact]
    public async Task Regon_Production_RelaxMed_MapsCompanyData()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PublicRegisters:Regon:ApiKey"] = Environment.GetEnvironmentVariable("TBJ_REGON_PROD_KEY"),
        }).Build();
        var services = new ServiceCollection();
        services.AddPublicRegisters(configuration);
        using var provider = services.BuildServiceProvider();
        var lookup = provider.GetRequiredService<IPublicRegistersLookup>();

        var result = await lookup.FindAsync(
            RegistrySource.Regon, EntityIdentifier.FromNip(Identifiers.Nip.Parse("6423209905")));

        var found = Assert.IsType<RegistryResult<EntityRecord>.Found>(result);
        Assert.StartsWith("RELAX-MED", found.Value.Name, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("0000726204", found.Value.Krs?.ToString());
        Assert.Equal(EntityActivityStatus.Active, found.Value.ActivityStatus);
        Assert.NotNull(found.Value.RegisteredAddress);
        var address = found.Value.RegisteredAddress!;
        Assert.Equal("ul. Piasta", address.Street);
        Assert.Equal("21", address.BuildingNumber);
        Assert.Equal("44-200", address.PostalCode);
        Assert.Equal("Rybnik", address.City);
    }

    [LiveCeidgFact]
    public async Task Ceidg_Search_Works_WhenTokenProvided()
    {
        var token = Environment.GetEnvironmentVariable("TBJ_CEIDG_TOKEN")!;
        var options = new CeidgOptions { ApiToken = token };
        var monitor = new StaticOptionsMonitor<CeidgOptions>(options);
        var client = new CeidgClient(new HttpClient(), monitor, NewCache(),
            new CeidgRequestBudget(monitor, TimeProvider.System), new NullLoggerFactory());
        var result = await client.SearchAsync(new CeidgSearchQuery { Nips = [Identifiers.Nip.Parse("6423209905")] });
        Assert.True(result.IsFound || result.IsNotFound, $"CEIDG search failed: {result}");
    }

    [LiveFact]
    public async Task VatWhitelist_TestHost_SearchWorks()
    {
        var options = new VatWhitelistOptions { BaseUrl = VatWhitelistOptions.TestBaseUrl };
        var monitor = new StaticOptionsMonitor<VatWhitelistOptions>(options);
        var client = new VatWhitelistClient(new HttpClient(), monitor, NewCache(),
            new VatWhitelistRequestBudget(monitor, TimeProvider.System), TimeProvider.System, new NullLoggerFactory());
        var result = await client.SearchByNipAsync(Identifiers.Nip.Parse("1111111111"));
        Assert.True(result.IsFound || result.IsNotFound, $"WL test search failed: {result}");
    }
}
