# KRS — National Court Register open API

Client: `IKrsClient` (`TBJ.Integrations.PublicRegisters.Krs`).

## What it covers

Register extracts (odpisy) and change bulletins for entities in the
National Court Register:

- entrepreneurs — `RejP` (`KrsRegister.P`),
- associations, foundations and other organizations — `RejS`
  (`KrsRegister.S`).

`GetCurrentExtractAsync` returns the extract as of today;
`GetFullExtractAsync` includes history (deleted entries). Passing
`register: null` probes `P` then `S` on 404.

`KrsExtract` models `naglowekA` (header), `dzial1` and `dzial6`
(structured), keeps `dzial2`–`dzial5` as raw `JsonElement` extension data,
derives a `LifecycleStatus` (bankruptcy/restructuring/liquidation/dissolved
signals from section 6 plus name suffixes) and retains the raw payload.

Bulletins: `GetDailyBulletinAsync(date)` and
`GetHourlyBulletinAsync(date, hourFrom, hourTo)` return the list of changed
KRS numbers. Coverage starts **2021-12-08**; earlier dates get an upstream
HTTP 400 → `Failed(InvalidInput)`.

## Endpoint

`https://api-krs.ms.gov.pl/api/` — plain REST/JSON, **no credential, no
registration**. Paths (see `KrsEndpoints`):

- `krs/OdpisAktualny/{krs10}?rejestr={P|S}&format=json`
- `krs/OdpisPelny/{krs10}?rejestr={P|S}&format=json`
- `Krs/Biuletyn/{yyyy-MM-dd}`
- `Krs/BiuletynGodzinowy/{yyyy-MM-dd}?godzinaOd={HH}&godzinaDo={HH}`

## Limits — enforced client-side

No published quota, but the service is shared infrastructure: the client
serializes requests with a minimum interval (`KrsOptions.MinRequestInterval`,
default **1 s**, `TimeProvider`-based — respects the configured timeout).

## Credentials

None.

## Freshness and caveats

- The current extract reflects the register at request time; KRS writes
  are batched, so expect same-day (occasionally next-day) freshness.
- Member names/PESELs in the raw extract are masked upstream with `*`.
- `numerKRS` in bulletin payloads may arrive as string or number — the
  client accepts both and normalizes to 10 digits.
- During maintenance windows the API may answer HTTP 200 with an HTML
  "Przerwa techniczna" page — the client reports `invalid_response`
  (contract change); retry later.
