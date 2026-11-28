using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TBJ.Integrations.PublicRegisters.Ceidg;
using TBJ.Integrations.PublicRegisters.Internal;
using TBJ.Integrations.PublicRegisters.Krs;
using TBJ.Integrations.PublicRegisters.Lookup;
using TBJ.Integrations.PublicRegisters.Regon;
using TBJ.Integrations.PublicRegisters.VatWhitelist;
using TBJ.Integrations.PublicRegisters.Vies;

namespace TBJ.Integrations.PublicRegisters;

/// <summary>
/// Dependency-injection registration for all register clients and the lookup
/// facade. Bind the <c>PublicRegisters</c> configuration section (with
/// <c>Regon</c>, <c>Ceidg</c>, <c>VatWhitelist</c>, <c>Krs</c>, <c>Vies</c>
/// subsections) or pass <see langword="null"/> to use defaults.
/// </summary>
public static class PublicRegistersServiceCollectionExtensions
{
    /// <summary>
    /// Registers the five typed clients, the <see cref="IPublicRegistersLookup"/>
    /// facade, request budgets, the result cache and <see cref="TimeProvider.System"/>.
    /// Options are bound from <c>PublicRegisters:{Source}</c> and validated at startup.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="configuration">Configuration section to bind; may be null.</param>
    public static IServiceCollection AddPublicRegisters(
        this IServiceCollection services, IConfiguration? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var section = configuration?.GetSection("PublicRegisters");

        services.TryAddSingleton(TimeProvider.System);
        services.AddLogging();
        services.AddMemoryCache();
        services.TryAddSingleton<RegistryResultCache>();

        AddSource<RegonOptions, RegonOptionsValidator, IRegonClient, RegonClient>(services, section, "Regon");
        AddSource<CeidgOptions, CeidgOptionsValidator, ICeidgClient, CeidgClient>(services, section, "Ceidg");
        AddSource<VatWhitelistOptions, VatWhitelistOptionsValidator, IVatWhitelistClient, VatWhitelistClient>(services, section, "VatWhitelist");
        AddSource<KrsOptions, KrsOptionsValidator, IKrsClient, KrsClient>(services, section, "Krs");
        AddSource<ViesOptions, ViesOptionsValidator, IViesClient, ViesClient>(services, section, "Vies");

        // Request budgets (singletons feeding the budget.remaining gauge).
        services.TryAddSingleton<CeidgRequestBudget>();
        services.TryAddSingleton<VatWhitelistRequestBudget>();

        services.TryAddSingleton<IPublicRegistersLookup, PublicRegistersLookup>();
        return services;
    }

    private static void AddSource<TOptions, TValidator, TClient, TImplementation>(
        IServiceCollection services, IConfigurationSection? section, string name)
        where TOptions : RegistrySourceOptions, new()
        where TValidator : class, IValidateOptions<TOptions>
        where TClient : class
        where TImplementation : class, TClient
    {
        var optionsBuilder = services.AddOptions<TOptions>();
        if (section is not null)
        {
            optionsBuilder.Bind(section.GetSection(name));
        }

        optionsBuilder.ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<TOptions>, TValidator>());
        services.AddHttpClient<TClient, TImplementation>();
    }
}
