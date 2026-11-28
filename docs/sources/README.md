# Register sources — coverage matrix

What each Polish (and EU) register answers, which identifiers it accepts,
how fresh the data is, and what it costs to call. Per-source details:
[regon.md](regon.md) · [ceidg.md](ceidg.md) · [vat-whitelist.md](vat-whitelist.md) · [krs.md](krs.md) · [vies.md](vies.md).

## Coverage matrix

| Source | Covers | Identifiers accepted | Data freshness | Credential | Limits / throttling |
| --- | --- | --- | --- | --- | --- |
| REGON (GUS BIR 1.2) | All REGON-registered entities: legal entities, sole traders, civil-law partnerships, local units | NIP, REGON (9/14), KRS | Near-real-time register data; CEIDG-sourced activity may lag days | API key (free) | Session per call; polite sequential use expected |
| CEIDG v3 | Sole traders (osoby fizyczne prowadzące działalność) | NIP, REGON lists, name search (API) | Register data, updated continuously | Bearer token | ~45 req / 3 min, ~900 req / h enforced client-side |
| VAT whitelist (WL + WL2) | VAT taxpayers on the "white list", VAT status | NIP, REGON, bank account; batch ≤ 30 | Same-day register data | none | ~100 queries/day/IP upstream; 90/day local budget |
| KRS open API | Entities in the National Court Register ( entrepreneurs `RejP`, organizations `RejS`) | KRS number only (10 digits) | Current extract = today; bulletins for changes | none | 1 req/s client-side throttle |
| VIES | EU VAT numbers (all member states) | EU VAT number (`CC` + number) | Live national VAT registers | none | VIES concurrency limits surfaced as `RateLimited` |

## Identifier → source applicability (facade)

| Identifier \ Source | REGON | CEIDG | VAT whitelist | KRS | VIES |
| --- | :-: | :-: | :-: | :-: | :-: |
| NIP | ✔ | ✔ | ✔ | via `FollowKrs` | ✔ (PL only) |
| REGON | ✔ | ✔ | ✔ | via `FollowKrs` | — |
| KRS | ✔ | — | — | ✔ | — |

`via FollowKrs`: with a non-KRS identifier, `FollowKrs = true` first collects
KRS numbers from the completed sources, then queries KRS in a second phase.

## Field coverage (per `EntityRecord` of the facade)

| Field | REGON | CEIDG | VAT whitelist | KRS | VIES |
| --- | :-: | :-: | :-: | :-: | :-: |
| Name | ✔ | ✔ | ✔ | ✔ | ✔ |
| NIP / REGON / KRS | ✔ | ✔ (NIP, REGON) | ✔ | ✔ (KRS, NIP, REGON in extract) | VAT number |
| Legal form | via report PKD/typ | — | — | ✔ | — |
| Activity status | derived from report | `CeidgStatus` | `statusVat` → `VatStatus` | lifecycle section | — |
| VAT status | — | — | ✔ (`Czynny`/`Zwolniony`/…) | — | `valid` flag |
| Addresses | search row + report | ✔ | one-line `Raw` + best-effort split | ✔ | one-line `Address` |
| Bank accounts | — | — | ✔ | — | — |

Source-specific rich models (PKD codes, representatives, shareholders,
procurement flags, CEIDG owner data, bulletin history) stay available on the
individual clients — the facade intentionally does not merge them.

## Deferred / rejected sources

| Source | Status | Reason |
| --- | --- | --- |
| RPWDL (healthcare providers register) | **deferred to 1.x** | No published public API contract; `rpwdl2.ezdrowie.gov.pl` is an SPA over an internal backend. Will be added once CeZ publishes the API contract. |
| KSeF (national e-invoice system) | rejected | No public entity lookup; API requires authenticated taxpayer context. |
| CRBR (credit information bureau) | rejected | Commercial API, not a public register. |
| dane.gov.pl bulk datasets | rejected | Bulk files, not per-entity lookup; out of scope for a request/response client. |
| eKRS web search | rejected | No public API; scraping is brittle and against terms. |

## Glossary (Polish terms kept in the API surface)

| Term | Meaning |
| --- | --- |
| NIP | Numer Identyfikacji Podatkowej — 10-digit tax id with checksum |
| REGON | Rejestr Gospodarki Narodowej id — 9-digit (unit) or 14-digit (entity) id |
| KRS | Krajowy Rejestr Sądowy — National Court Register number (10 digits) |
| CEIDG | Centralna Ewidencja i Informacja o Działalności Gospodarczej — sole-trader register |
| JDG | jednoosobowa działalność gospodarcza — sole proprietorship |
| BIR | Baza Internetowa Regon — the GUS SOAP web service |
| BIR12* | BIR report family version 1.2 used by this client (BIR11 is deprecated) |
| biały/wykaz VAT | MF "VAT whitelist" — public list of VAT-registered bank accounts |
| WL / WL2 | whitelist API versions (`/api/` search, `/api2/` VAT status) |
| odpis | KRS register extract (current `Aktualny` or `Pełny` with history) |
| biuletyn | KRS change bulletin (daily `Biuletyn`, hourly `BiuletynGodzinowy`) |
| VIES | EU VAT Information Exchange System |
| statusVat | WL field: `Czynny` (active), `Zwolniony` (exempt), `Niezarejestrowany` (not registered), `Wykreslony` (removed) |
| Typ | REGON entity type in search rows: `P` legal entity, `F` natural-person activity, `LP`/`LF` local units |
| PKD | Polish business-activity classification codes |
| CET/CEIDG status | `AKTYWNY`, `ZAWIESZONY`, `WYKRESLONY`, `OCZEKUJE_NA_ROZPOCZECIE_DZIALANOSCI`, `WYLACZNIE_W_FORMI_SPOLKI` |
