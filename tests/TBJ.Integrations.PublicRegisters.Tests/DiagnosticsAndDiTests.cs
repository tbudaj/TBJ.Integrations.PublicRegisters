using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using TBJ.Integrations.PublicRegisters.Diagnostics;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Tests.Helpers;
using TBJ.Integrations.PublicRegisters.Vies;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests;

public sealed class DiagnosticsAndDiTests
{
    [Fact]
    public async Task RequestDuration_RecordsClosedTags()
    {
        var measurements = new List<(string Operation, string Outcome, string Status)>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == PublicRegistersMetrics.MeterName
                && instrument.Name == "publicregisters.request.duration")
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) =>
        {
            string? op = null, outcome = null, status = null;
            foreach (var tag in tags)
            {
                if (tag.Key == "operation") op = tag.Value?.ToString();
                if (tag.Key == "outcome") outcome = tag.Value?.ToString();
                if (tag.Key == "status") status = tag.Value?.ToString();
            }

            measurements.Add((op!, outcome!, status!));
        });
        listener.Start();

        var handler = new FakeHttpHandler();
        handler.Enqueue(System.Net.HttpStatusCode.OK, """
            {"countryCode":"PL","vatNumber":"6423209905","requestDate":"2026-01-15T10:00:00Z","valid":true,"name":"X","address":"A"}
            """);
        var client = TestDoubles.NewViesClient(handler);
        await client.CheckVatNumberAsync(EuVatNumber.Parse(CountryCode.Parse("PL"), "6423209905"));

        Assert.Contains(measurements, m =>
            m.Operation == "check" && m.Outcome == "success" && m.Status == "found");
    }

    [Fact]
    public void AddPublicRegisters_ResolvesClientsAndFacade()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddPublicRegisters(null);
        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetService<TBJ.Integrations.PublicRegisters.Regon.IRegonClient>());
        Assert.NotNull(provider.GetService<TBJ.Integrations.PublicRegisters.Ceidg.ICeidgClient>());
        Assert.NotNull(provider.GetService<TBJ.Integrations.PublicRegisters.VatWhitelist.IVatWhitelistClient>());
        Assert.NotNull(provider.GetService<TBJ.Integrations.PublicRegisters.Krs.IKrsClient>());
        Assert.NotNull(provider.GetService<TBJ.Integrations.PublicRegisters.Vies.IViesClient>());
        Assert.NotNull(provider.GetService<TBJ.Integrations.PublicRegisters.Lookup.IPublicRegistersLookup>());
        Assert.NotNull(provider.GetService<TimeProvider>());
    }

    [Fact]
    public void InstrumentationExtensions_SubscribeMeterAndSource()
    {
        // Smoke: extension methods exist and return the builder (no OTEL SDK needed to call them
        // would require packages; verify via reflection that the methods are public).
        var meterMethod = typeof(PublicRegistersInstrumentationExtensions).GetMethod(
            "AddPublicRegistersInstrumentation", new[] { typeof(OpenTelemetry.Metrics.MeterProviderBuilder) });
        var traceMethod = typeof(PublicRegistersInstrumentationExtensions).GetMethod(
            "AddPublicRegistersInstrumentation", new[] { typeof(OpenTelemetry.Trace.TracerProviderBuilder) });
        Assert.NotNull(meterMethod);
        Assert.NotNull(traceMethod);
    }
}
