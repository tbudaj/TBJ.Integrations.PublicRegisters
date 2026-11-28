using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TBJ.Integrations.PublicRegisters.Internal;

namespace TBJ.Integrations.PublicRegisters.Tests.Helpers;

/// <summary>Static <see cref="IOptionsMonitor{T}"/> for tests.</summary>
internal sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
{
    public T CurrentValue => value;

    public T Get(string? name) => value;

    public IDisposable? OnChange(Action<T, string?> listener) => null;
}

/// <summary>Client factories wiring internal constructors to fakes.</summary>
internal static class TestDoubles
{
    internal static RegistryResultCache NewCache() => new(new MemoryCache(new MemoryCacheOptions()));

    internal static Regon.RegonClient NewRegonClient(
        FakeHttpHandler handler, Regon.RegonOptions? options = null, ILoggerFactory? loggerFactory = null)
        => new(new HttpClient(handler),
            new StaticOptionsMonitor<Regon.RegonOptions>(options ?? new Regon.RegonOptions { ApiKey = "test-key" }),
            NewCache(), loggerFactory ?? new Helpers.NullLoggerFactory());

    internal static Vies.ViesClient NewViesClient(
        FakeHttpHandler handler, Vies.ViesOptions? options = null, ILoggerFactory? loggerFactory = null)
        => new(new HttpClient(handler),
            new StaticOptionsMonitor<Vies.ViesOptions>(options ?? new Vies.ViesOptions()),
            NewCache(), loggerFactory ?? new Helpers.NullLoggerFactory());

    internal static Krs.KrsClient NewKrsClient(
        FakeHttpHandler handler, Krs.KrsOptions? options = null, FakeTimeProvider? time = null,
        ILoggerFactory? loggerFactory = null)
        => new(new HttpClient(handler),
            new StaticOptionsMonitor<Krs.KrsOptions>(options ?? new Krs.KrsOptions()),
            NewCache(), time ?? new FakeTimeProvider(), loggerFactory ?? new Helpers.NullLoggerFactory());

    internal static VatWhitelist.VatWhitelistClient NewVatWhitelistClient(
        FakeHttpHandler handler, VatWhitelist.VatWhitelistOptions? options = null, FakeTimeProvider? time = null,
        ILoggerFactory? loggerFactory = null)
    {
        var opts = options ?? new VatWhitelist.VatWhitelistOptions();
        return new VatWhitelist.VatWhitelistClient(new HttpClient(handler),
            new StaticOptionsMonitor<VatWhitelist.VatWhitelistOptions>(opts),
            NewCache(), new VatWhitelist.VatWhitelistRequestBudget(
                new StaticOptionsMonitor<VatWhitelist.VatWhitelistOptions>(opts),
                time ?? new FakeTimeProvider()),
            time ?? new FakeTimeProvider(), loggerFactory ?? new Helpers.NullLoggerFactory());
    }

    internal static Ceidg.CeidgClient NewCeidgClient(
        FakeHttpHandler handler, Ceidg.CeidgOptions? options = null, FakeTimeProvider? time = null,
        ILoggerFactory? loggerFactory = null)
    {
        var opts = options ?? new Ceidg.CeidgOptions { ApiToken = "test-token" };
        var monitor = new StaticOptionsMonitor<Ceidg.CeidgOptions>(opts);
        return new Ceidg.CeidgClient(new HttpClient(handler), monitor, NewCache(),
            new Ceidg.CeidgRequestBudget(monitor, time ?? new FakeTimeProvider()),
            loggerFactory ?? new Helpers.NullLoggerFactory());
    }
}
