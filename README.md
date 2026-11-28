# TBJ.Integrations.PublicRegisters

Typed .NET clients for Polish public registers, published as a single NuGet
package `TBJ.Integrations.PublicRegisters` (`net10.0`, `net11.0`).

Covered sources:

| Source | What it provides | Credential |
| --- | --- | --- |
| REGON (GUS BIR 1.2) | Entity search + full activity reports (SOAP/MTOM) | API key (free, by e-mail) |
| CEIDG v3 | Sole-trader (JDG) company search and details (REST/JSON) | Bearer token |
| VAT whitelist (MF) | "Biała lista VAT" search, account check, WL2 VAT status | none (rate-limited) |
| KRS (Ministry of Justice) | Current/full extracts, daily & hourly bulletins (open API) | none (throttled) |
| VIES (EU) | EU VAT number validation and trader data (REST/JSON) | none |

A unified facade, `IPublicRegistersLookup`, queries several registers in
parallel for one identifier and merges nothing — each source reports its own
`EntityRecord`.

## Install

```bash
dotnet add package TBJ.Integrations.PublicRegisters
```

## Quick start

```csharp
using TBJ.Integrations.PublicRegisters;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Results;

// Program.cs (or Startup / extension method)
builder.Services.AddPublicRegisters(builder.Configuration.GetSection("PublicRegisters"));
```

```json
{
  "PublicRegisters": {
    "Regon": {
      "ApiKey": "<your GUS BIR key>",
      "BaseUrl": "https://wyszukiwarkaregon.stat.gov.pl/wsBIR/UslugaBIRzewnPubl.svc"
    },
    "Ceidg": {
      "ApiToken": "<your CEIDG token>",
      "RequestsPer3Minutes": 45,
      "RequestsPerHour": 900
    },
    "VatWhitelist": { "SearchRequestsPerDay": 90 },
    "Krs": { "MinRequestInterval": "00:00:01" },
    "Vies": { "UseTestService": false }
  }
}
```

Every client returns `RegistryResult<T>` — a closed union of
`Found(value)`, `NotFound` and `Failed(RegistryError)`. Nothing throws for
expected outcomes; only null arguments throw `ArgumentNullException` and the
caller's cancellation token propagates `OperationCanceledException`.

```csharp
var lookup = serviceProvider.GetRequiredService<IPublicRegistersLookup>();

var report = await lookup.FindAsync(new LookupRequest
{
    Identifier = EntityIdentifier.FromNip(Nip.Parse("6423209905")),
    FollowKrs = true, // resolve the KRS number via the other sources, then query KRS
});

foreach (var source in report.Results)
{
    Console.WriteLine($"{source.Source}: {source.Status}");
    if (source.Result is { } result && result.TryGetValue(out var entity))
    {
        Console.WriteLine($"  {entity.Name} — VAT: {entity.VatStatus}");
    }
}
```

Or use a single client directly:

```csharp
var krs = serviceProvider.GetRequiredService<IKrsClient>();
var extract = await krs.GetCurrentExtractAsync(KrsNumber.Parse("0000726204"));

var status = extract.Match(
    found: e => $"KRS {e.Header.KrsNumber}: {e.Data.Dzial1.DanePodmiotu?.Name}",
    notFound: () => "not in KRS",
    failed: error => $"error: {error.Kind}/{error.Code}");
```

## Error handling

`RegistryError.Kind` is a closed set:

`NotConfigured`, `InvalidInput`, `Unauthorized`, `RateLimited`, `Timeout`,
`Network`, `ServiceError`, `InvalidResponse`.

`RegistryError.Code` is a stable machine-readable code (`budget`,
`http_503`, `soap_fault`, `WL-113`, `MS_UNAVAILABLE`, `timeout`, …) safe to
log and branch on. `Detail` may contain service-provided text — it never
contains request identifiers you did not already have.

A missing API key/token or `Enabled = false` yields `Failed(NotConfigured)`
without any HTTP call — it is a runtime outcome, not a startup error.

## Telemetry

- Meter `TBJ.Integrations.PublicRegisters`, ActivitySource of the same name
  (`AddPublicRegistersInstrumentation()` on your `MeterProviderBuilder` /
  `TracerProviderBuilder`).
- Histogram `publicregisters.request.duration` (unit `s`) tagged with closed
  sets: `source`, `operation`, `outcome`, `status`.
- Counters `publicregisters.budget.rejected`, `publicregisters.cache.hits`;
  gauge `publicregisters.budget.remaining` (per budget window `3m`/`1h`/`1d`).
- Log categories `TBJ.Integrations.PublicRegisters.<ClientType>`; identifiers
  and personal data are logged only at `Debug` level, never at `Information`+.

## Documentation

- [docs/api.md](docs/api.md) — full API reference, result idiom, options,
  caching, facade semantics.
- [docs/sources/README.md](docs/sources/README.md) — coverage matrix, field
  matrix, glossary, deferred sources (RPWDL, KSeF, …).
- [docs/sources/](docs/sources/) — per-source guides: coverage, endpoints,
  credentials, limits.

## Development

```bash
dotnet build TBJ.Integrations.PublicRegisters.slnx -c Release
dotnet test  TBJ.Integrations.PublicRegisters.slnx -c Release
```

Environment variables: `TBJ_UPDATE_GOLDEN=1` regenerates request goldens,
`TBJ_LIVE_TESTS=1` runs live API tests (optionally `TBJ_CEIDG_TOKEN=<token>`).
See [AGENTS.md](AGENTS.md).

## License

MIT — see [LICENSE](LICENSE).
