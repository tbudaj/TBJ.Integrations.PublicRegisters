# API reference

Package `TBJ.Integrations.PublicRegisters`, namespaces
`TBJ.Integrations.PublicRegisters[.Identifiers|.Results|.<Source>|.Lookup|.Diagnostics]`.
Targets `net10.0` and `net11.0`. English-only public surface; Polish field and
operation names of the upstream APIs are preserved where they are part of the
wire contract.

## Identifiers (`…​.Identifiers`)

All are `readonly record struct` with `TryParse`/`Parse` and canonical
`ToString()`.

| Type | Format | Notes |
| --- | --- | --- |
| `Nip` | 10 digits, mod-11 checksum (weights 6,5,7,2,3,4,5,6,7; check digit 10 invalid) | accepts spaces, dashes, `PL` prefix |
| `Regon` | 9 or 14 digits | both checksums verified |
| `KrsNumber` | 1–10 digits | normalized to 10 digits, leading zeros |
| `EuVatNumber` | `CountryCode` + national number | `CountryCode` is a two-letter ISO code |
| `CountryCode` | ISO 3166-1 alpha-2, uppercase | |

Parsing never hits the network; invalid input is a `FormatException` from
`Parse` or `false` from `TryParse`.

## Results (`…​.Results`)

```csharp
public abstract record RegistryResult<T>
{
    public sealed record Found(T Value);
    public sealed record NotFound;          // singleton: NotFound.Instance
    public sealed record Failed(RegistryError Error);

    public bool IsFound / IsNotFound / IsFailed;
    public bool TryGetValue(out T? value);
    public TResult Match<TResult>(found, notFound, failed);
}

public sealed record RegistryError(RegistryErrorKind Kind, string Code, string? Detail = null);

public enum RegistryErrorKind
{
    NotConfigured, InvalidInput, Unauthorized, RateLimited,
    Timeout, Network, ServiceError, InvalidResponse,
}
```

### Why a result type instead of exceptions

Register lookups have three *expected* outcomes — hit, miss, service
failure — and callers almost always handle all three. Encoding them as a
closed union makes the handling exhaustive (`Match`) and keeps exception
flow for genuinely exceptional cases only:

- `ArgumentNullException` — null arguments (programmer error).
- `OperationCanceledException` — the **caller's** token was cancelled.
- Everything else — a `RegistryResult` value.

A failure of the client's own HTTP timeout is `Failed(Timeout)` (a value),
not a thrown `TaskCanceledException`, so it cannot be confused with caller
cancellation.

`Code` values are stable and safe to log: `not_configured`, `invalid_input`,
`budget`, `unauthorized`, `timeout`, `network_error`, `invalid_response`,
`http_<status>`, `soap_fault`, `search_error`, `WL-<n>`, `MS_UNAVAILABLE`,
`service_unavailable`, upstream `userError` codes, … `Detail` is
human-readable diagnostics and may quote the service's own message; it never
contains request payloads.

## Source clients

All clients are registered as typed `HttpClient`s via
`AddPublicRegisters` and are safe to inject as their public interfaces.

### `IRegonClient` (`…​.Regon`)

GUS BIR 1.2 public web service (SOAP 1.2 + WS-Addressing, MTOM responses).
Each call opens a fresh session: `Zaloguj` → operation → `Wyloguj` (in
`finally`). Report names are the BIR12 family only.

```csharp
Task<RegistryResult<IReadOnlyList<RegonSearchEntry>>> SearchAsync(RegonSearchQuery query, CancellationToken ct = default);
Task<RegistryResult<RegonReport>> GetFullReportAsync(Regon regon, RegonReportType report, CancellationToken ct = default);
Task<RegistryResult<string>> GetValueAsync(RegonParameter parameter, CancellationToken ct = default);
Task<RegistryResult<RegonEntity>> FindMainEntityAsync(EntityIdentifier identifier, CancellationToken ct = default);
```

- `RegonSearchQuery` — one of `Nip`/`Regon`/`Krs`, or lists `Nipy`,
  `Regony9zn`, `Regony14zn`, `Krsy` (max 20 identifiers total; `Validate()`
  reports violations as `Failed(InvalidInput)` before any HTTP).
- `RegonSearchEntry` — raw search row (`Regon`, `Nip`, `Name`, `Typ`
  (`P`/`F`/`LP`/`LF`), address parts, `SilosID`, …).
- `RegonReport` — `ReportName`, flattened `Fields` for single-record
  reports, `Rows` for list/PKD reports. `RegonReportType` covers all BIR12
  report names (person/legal-entity general data, CEIDG activity, agriculture,
  other, PKD, local units, civil-law partnerships, `TypPodmiotu`).
- `GetValueAsync` — service parameters (`StanDanych`, `KomunikatKod`,
  `KomunikatTresc`, …).
- `FindMainEntityAsync` — search → pick the legal entity (`P`) or
  natural-person activity (`F`) row → fetch the matching report → returns
  `RegonEntity { SearchEntry, Report, ActivityStatus }`.

`ErrorCode = 4` maps to `NotFound`; an empty `DaneSzukajPodmiotyResult`
payload also maps to `NotFound`. SOAP faults map to
`Failed(ServiceError, "soap_fault")`.

### `ICeidgClient` (`…​.Ceidg`)

CEIDG v3 REST API (`dane.biznes.gov.pl/api/ceidg/v3`). Bearer token.

```csharp
Task<RegistryResult<CeidgSearchResult>> SearchAsync(CeidgSearchQuery query, CancellationToken ct = default);
Task<RegistryResult<CeidgCompany>> GetCompanyAsync(string id, CancellationToken ct = default);
Task<RegistryResult<CeidgCompany>> GetCompanyByNipAsync(Nip nip, CancellationToken ct = default);
```

`CeidgSearchQuery`: `Nips`, `Regons`, `Statuses` (`CeidgStatus`), `Page`
(0-based), `Limit`. `CeidgCompany` carries owner, addresses, PKD codes,
insolvency/ban flags, civil-company data — the full v3 model.

Budgets are enforced **before** the request: defaults 45 requests / 3 min
and 900 / hour (the public limits are stricter — see
[docs/sources/ceidg.md](sources/ceidg.md)). Exhaustion returns
`Failed(RateLimited, "budget")`. HTTP 204/404 → `NotFound`, 401/403 →
`Unauthorized`, 429 → `RateLimited`.

### `IVatWhitelistClient` (`…​.VatWhitelist`)

MF "biała lista podatników VAT" — WL (`/api/`) plus WL2 VAT-status endpoint
(`/api2/`). No credential; a **local daily budget** (default 90/day, reset at
Europe/Warsaw midnight) protects the ~100 queries/day/IP upstream limit —
and it applies to the **search methods only** (`SearchBy*`); `CheckBy*` and
`GetVatStatusAsync` never consume it.

```csharp
Task<RegistryResult<VatWhitelistSubject>> SearchByNipAsync(Nip nip, DateOnly? date = null, CancellationToken ct = default);
Task<RegistryResult<VatWhitelistSubject>> SearchByRegonAsync(Regon regon, DateOnly? date = null, CancellationToken ct = default);
Task<RegistryResult<VatWhitelistSubject>> SearchByBankAccountAsync(string account, DateOnly? date = null, CancellationToken ct = default);
Task<RegistryResult<IReadOnlyList<VatWhitelistSearchEntry>>> SearchByNipsAsync(IReadOnlyList<Nip> nips, DateOnly? date = null, CancellationToken ct = default);
Task<RegistryResult<IReadOnlyList<VatWhitelistSearchEntry>>> SearchByRegonsAsync(IReadOnlyList<Regon> regons, DateOnly? date = null, CancellationToken ct = default);
Task<RegistryResult<VatWhitelistCheckResult>> CheckByNipAsync(Nip nip, string account, DateOnly? date = null, CancellationToken ct = default);
Task<RegistryResult<VatWhitelistCheckResult>> CheckByRegonAsync(Regon regon, string account, DateOnly? date = null, CancellationToken ct = default);
Task<RegistryResult<VatWhitelistStatus>> GetVatStatusAsync(Nip nip, DateOnly? date = null, CancellationToken ct = default);
```

- `subject: null` → `NotFound`.
- Batch search accepts 1–30 identifiers; more → `Failed(InvalidInput)`.
- `CheckBy*` answers "is this bank account on the whitelist for this
  entity" (`TAK`/`NIE` + MF `requestId`).
- `GetVatStatusAsync` uses the WL2 endpoint and returns the current VAT
  status (`Czynny`/`Zwolniony`/`Niezarejestrowany`/`Wykreslony`).
- HTTP 400 `{message, code}` maps to `InvalidInput`/`ServiceError` with the
  upstream `WL-<n>` code preserved. Budget exhaustion →
  `Failed(RateLimited, "budget")`.
- `date` defaults to today in Europe/Warsaw.

Models include `requestId`, `requestDateTime`, account numbers,
representatives, authorized clerks and partners — **personal data**:
modeled for completeness, never logged.

### `IKrsClient` (`…​.Krs`)

Ministry of Justice open API (`api-krs.ms.gov.pl`). No credential; requests
are throttled to `MinRequestInterval` (default 1 s) via a semaphore.

```csharp
Task<RegistryResult<KrsExtract>> GetCurrentExtractAsync(KrsNumber krs, KrsRegister? register = null, CancellationToken ct = default);
Task<RegistryResult<KrsExtract>> GetFullExtractAsync(KrsNumber krs, KrsRegister? register = null, CancellationToken ct = default);
Task<RegistryResult<IReadOnlyList<KrsNumber>>> GetDailyBulletinAsync(DateOnly date, CancellationToken ct = default);
Task<RegistryResult<IReadOnlyList<KrsNumber>>> GetHourlyBulletinAsync(DateOnly date, int hourFrom, int hourTo, CancellationToken ct = default);
```

- `register`: `KrsRegister.P` (przedsiębiorcy) or `.S` (organizations).
  `null` probes `P` then `S` on 404.
- `KrsExtract`: header (`naglowekA`), `Dzial1`/`Dzial6` modeled, `Dzial2`–`Dzial5`
  kept as raw `JsonElement`, plus `LifecycleStatus` derived from section 6
  and `Raw` payload.
- Bulletins cover dates after 2021-12-08 (earlier → upstream 400 →
  `Failed(InvalidInput)`).

### `IViesClient` (`…​.Vies`)

EU VIES REST API (`check-vat-number`, `check-status`).

```csharp
Task<RegistryResult<ViesCheckResult>> CheckVatNumberAsync(EuVatNumber number, EuVatNumber? requester = null, CancellationToken ct = default);
Task<RegistryResult<ViesServiceStatus>> GetStatusAsync(CancellationToken ct = default);
```

- `valid: true` → `Found` with name/address/trader match fields;
  `valid: false` or `userError: INVALID` → `NotFound`.
- `userError` `MS_MAX_CONCURRENT_REQ`/`GLOBAL_MAX_CONCURRENT_REQ` →
  `RateLimited`; other `userError` values → `ServiceError` with the code.
- `UseTestService = true` switches to `check-vat-test-service`.

## Facade (`…​.Lookup`)

```csharp
public interface IPublicRegistersLookup
{
    Task<EntityLookupReport> FindAsync(LookupRequest request, CancellationToken ct = default);
    Task<RegistryResult<EntityRecord>> FindAsync(RegistrySource source, EntityIdentifier identifier, CancellationToken ct = default);
}
```

- `EntityIdentifier.FromNip/FromRegon/FromKrs` + `Kind`.
- `LookupRequest { Identifier; Sources (null = all); FollowKrs }`.
- `RegistrySource { Regon, Ceidg, VatWhitelist, Krs, Vies }`.
- `EntityLookupReport { Identifier; Results }` — `SourceLookupResult` per
  selected source: `Status` (`Completed`/`NotApplicable`), `Result`,
  `Duration`. Sources run **in parallel**; results are never merged and no
  source has priority.
- Applicability: REGON accepts NIP/REGON/KRS; CEIDG and VAT whitelist accept
  NIP/REGON; KRS accepts KRS only; VIES accepts NIP only.
- `FollowKrs = true` with a non-KRS identifier: after phase 1 the first KRS
  number found in completed results is looked up in KRS (phase 2); if none
  is found, KRS is `NotApplicable`.
- `EntityRecord` — normalized fields (`Name`, `Nip`, `Regon`, `Krs`,
  `LegalForm`, `ActivityStatus`, `VatStatus`, `RegisteredAddress`,
  `BusinessAddress`, `StartDate`, `EndDate`, `FetchedAt`, `SourceData`).
  `PostalAddress` keeps the one-line upstream address in `Raw` plus a
  best-effort `PostalCode`/`City` split.

## Options & DI

Section `PublicRegisters:{Regon|Ceidg|VatWhitelist|Krs|Vies}`, all deriving
from `RegistrySourceOptions`:

| Option | Default | Meaning |
| --- | --- | --- |
| `Enabled` | `true` | `false` → every call returns `not_configured` |
| `BaseUrl` | production endpoint | absolute http(s) URL; REST sources must end with `/` |
| `Timeout` | 30 s | per-call HTTP timeout → `Failed(Timeout)` |
| `CacheDuration` | 0 (off) | cache `Found` results |
| `NotFoundCacheDuration` | 0 (off) | cache `NotFound` results |

Per-source: `Regon:ApiKey`, `Ceidg:ApiToken` + `RequestsPer3Minutes` (45) +
`RequestsPerHour` (900), `VatWhitelist:SearchRequestsPerDay` (90),
`Krs:MinRequestInterval` (1 s), `Vies:UseTestService` (false).

Validators run via `ValidateOnStart` (fail-fast on malformed config);
missing credentials are **not** a startup error.

Caching uses `IMemoryCache` with key
`publicregisters:{source}:{operation}:{id}`, `Size = 1`, and stores only
`Found`/`NotFound` results.

Registration:

```csharp
services.AddPublicRegisters(configuration.GetSection("PublicRegisters"));
// or: services.AddPublicRegisters(); // defaults only

// telemetry
services.AddOpenTelemetry()
    .WithMetrics(m => m.AddPublicRegistersInstrumentation())
    .WithTracing(t => t.AddPublicRegistersInstrumentation());
```

`AddPublicRegisters` also registers `IMemoryCache`, `TimeProvider.System`
(try-add), both request budgets as singletons and all five clients plus
`IPublicRegistersLookup` as typed HttpClients.

## Logging

Log categories are `TBJ.Integrations.PublicRegisters.<ClientType>` (never
`ILogger<T>` inside the library). Levels:

- **Warning** — credentials rejected by the source (REGON empty session /
  unauthorized, CEIDG 401/403) and responses that cannot be parsed
  (`invalid_response`, e.g. contract change or an upstream maintenance
  page).
- **Information** — local budget exhaustion and upstream throttling
  (HTTP 429, VIES `MS_MAX_CONCURRENT_REQ`/`GLOBAL_MAX_CONCURRENT_REQ`).
- **Debug** — identifiers, request/response details; the only level where
  NIP/REGON/KRS values or names may appear.

Exceptions are logged by type name only — never with messages that could
carry personal data.
