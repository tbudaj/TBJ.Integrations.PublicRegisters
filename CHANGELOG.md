# Changelog

All notable changes to `TBJ.Integrations.PublicRegisters` are documented in
this file. The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/)
and this project adheres to [Semantic Versioning](https://semver.org/).

## 1.0.2

### Fixed

- REGON search requests now use the BIR wire shape without the extra
  `ParametryWyszukiwania` wrapper; searches that previously returned no rows
  with service message code 13 now reach the register correctly.
- Empty REGON search results are diagnosed in the same session through
  `KomunikatKod`/`KomunikatTresc`: code 4 is `NotFound`, other service codes
  become `Failed(ServiceError, bir_{code})`.
- VAT whitelist one-line addresses are null when the corresponding MF field is
  null or whitespace instead of empty `PostalAddress` objects.

## 1.0.1

### Fixed

- REGON lookup facade addresses are mapped from the prefixed BIR12 full-report
  fields (`praw_adSiedz...`/`fiz_adSiedz...`), including normalized postal
  codes; legal-form, REGON and natural-person removal-date fallback keys now
  match the BIR12 field names.
- REGON KRS mapping is strict: register numbers are exposed as KRS only for
  BIR12 register symbols 138/139 with a 10-digit number.

## 1.0.0

Initial release.

### Added

- Typed clients for five Polish/EU public registers:
  - **REGON** (`IRegonClient`) — GUS BIR 1.2 SOAP/MTOM: entity search by
    NIP/REGON/KRS (single or lists), full BIR12 reports, service values,
    `FindMainEntityAsync`.
  - **CEIDG v3** (`ICeidgClient`) — search and company details with a
    client-side sliding-window request budget.
  - **VAT whitelist** (`IVatWhitelistClient`) — MF WL search/check (NIP,
    REGON, bank account, batches ≤ 30), WL2 VAT status, daily search-only
    budget reset at Europe/Warsaw midnight (`CheckBy*`/`GetVatStatusAsync`
    do not consume it).
  - **KRS** (`IKrsClient`) — current/full extracts (`RejP`/`RejS` probing),
    daily and hourly bulletins, request throttling.
  - **VIES** (`IViesClient`) — EU VAT number check and service status.
- `IPublicRegistersLookup` facade — parallel per-source lookup with
  applicability rules, `FollowKrs` two-phase resolution and normalized
  `EntityRecord`/`PostalAddress` models.
- `RegistryResult<T>` closed-union result type (`Found`/`NotFound`/`Failed`)
  with stable `RegistryErrorKind`/`Code` taxonomy.
- Strongly-typed identifiers with checksum validation: `Nip`, `Regon`,
  `KrsNumber`, `EuVatNumber`, `CountryCode`.
- Optional `IMemoryCache` result caching (`Found`/`NotFound` only).
- OpenTelemetry: meter `TBJ.Integrations.PublicRegisters`, histogram
  `publicregisters.request.duration`, budget/cache counters and
  `budget.remaining` gauge, per-call activities.
- Logging: Warning on rejected credentials and `invalid_response`,
  Information on budget exhaustion and upstream throttling; identifiers
  only at Debug — see `docs/api.md` → Logging.
- DI: `AddPublicRegisters(IConfiguration)` with validated options
  (`PublicRegisters:{Source}` sections) and
  `AddPublicRegistersInstrumentation()` for meter/tracer providers.
