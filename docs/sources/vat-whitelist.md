# VAT whitelist (biała lista podatników VAT)

Client: `IVatWhitelistClient` (`TBJ.Integrations.PublicRegisters.VatWhitelist`).

## What it covers

The Ministry of Finance public whitelist of VAT-registered bank accounts,
plus the WL2 VAT-status endpoint:

- **WL `/api/`** — search by NIP, REGON or bank account (single or batch
  up to 30), and "check" whether a specific account belongs to an entity.
- **WL2 `/api2/`** — current VAT status of a NIP
  (`GetVatStatusAsync`).

`subject: null` maps to `NotFound`. HTTP 400 `{message, code}` maps to
`InvalidInput` or `ServiceError` preserving the upstream `WL-<n>` code.

## Endpoints

| Environment | Base URL |
| --- | --- |
| Production | `https://wykazpodatnikowvat.mf.gov.pl/api/` |
| Test | `https://wykazpodatnikowvat-test.mf.gov.pl/api/` |

WL2 resolves `…/api/` → `…/api2/` automatically
(`VatWhitelistOptions.ResolveWl2BaseUrl()`); override `BaseUrl` for the
test host.

> **Host migration:** until **2026-12-01** the production host is being
> migrated; if calls start failing with DNS/connection errors, check
> <https://www.gov.pl/web/kas/api-wykazu-podatnikow-vat> for the announced
> new hostname and set `BaseUrl` accordingly.

## Limits — enforced client-side

Upstream allows roughly **100 queries per day per IP** and the limit
applies to the *search* endpoints only. The client keeps a local daily
budget (`SearchRequestsPerDay`, default 90) consumed exclusively by the
search methods (`SearchByNip/Regon/BankAccount`, `SearchByNips/Regons`);
it resets at **Europe/Warsaw midnight** and exhaustion returns
`Failed(RateLimited, "budget")` before any HTTP call. `CheckBy*` and the
WL2 `GetVatStatusAsync` do **not** consume the budget. Searches are GET
with a `date=yyyy-MM-dd` parameter defaulting to today (Warsaw).

## Credentials

None — the API is public. No key, no registration.

## Freshness and caveats

- Whitelist entries and `statusVat` reflect the register on the queried
  `date`; use `GetVatStatusAsync` (WL2) for the authoritative current VAT
  status.
- `statusVat` values: `Czynny` (active VAT payer), `Zwolniony` (exempt),
  `Niezarejestrowany` (not registered), `Wykreslony` (removed) — mapped to
  `VatWhitelistVatStatus` / facade `VatStatus`.
- Subjects include representatives, authorized clerks and partners —
  **personal data**. The models expose them; the library never logs them.
- Account numbers are returned as strings; `SearchByBankAccountAsync`
  normalizes to digits (accepts `PL` prefix and separators).
