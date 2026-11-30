# AGENTS.md — TBJ.Integrations.PublicRegisters

Public .NET library (`TBJ.Integrations.PublicRegisters`, nuget.org) with typed
clients for Polish public registers: REGON (GUS BIR 1.2), CEIDG v3, MF VAT
whitelist (+WL2), KRS open API, VIES. Single package, `net10.0;net11.0`.

## Layout

- `src/TBJ.Integrations.PublicRegisters` — the library. Per-source folders
  (`Regon/`, `Ceidg/`, `VatWhitelist/`, `Krs/`, `Vies/`) each hold the public
  interface, options(+validator), endpoints constants, client and models;
  `Lookup/` is the facade; `Identifiers/`, `Results/`, `Internal/`,
  `Diagnostics/` are shared.
- `tests/TBJ.Integrations.PublicRegisters.Tests` — xunit, sequential
  (`DisableTestParallelization` in `XunitConfig.cs`), `Helpers/` contains
  `FakeHttpHandler`, `FakeTimeProvider`, `GoldenFiles`, `TestDoubles`,
  `NullLoggerFactory`.
- `docs/` — `api.md` (API reference), `sources/` (per-source guides +
  coverage matrix + glossary).
- `artifacts/` — local `dotnet pack` output, gitignored.

## Commands

```bash
dotnet build TBJ.Integrations.PublicRegisters.slnx -c Release   # 0 errors, 0 warnings, both TFMs
dotnet test  TBJ.Integrations.PublicRegisters.slnx -c Release    # both TFMs
dotnet pack src/TBJ.Integrations.PublicRegisters -c Release -o ./artifacts
```

## Environment variables

- `TBJ_UPDATE_GOLDEN=1` — regenerate golden request fixtures under
  `tests/**/Golden/` (only for an intended wire-format change; goldens are
  the proof the SOAP/REST payloads did not change).
- `TBJ_LIVE_TESTS=1` — run `[Trait("Category","Live")]` tests against the
  real APIs (WL test host, KRS, VIES, REGON test env; CEIDG only when
  `TBJ_CEIDG_TOKEN` is set).
- `TBJ_CEIDG_TOKEN` — CEIDG API token for the live test; load it into the
  environment without printing or writing it anywhere.
- `TBJ_REGON_PROD_KEY` — production REGON key for the gated production live
  test; load it into the environment without printing or writing it anywhere.
- `TZ` — CI pins `Europe/Warsaw` (VAT-whitelist budget resets at Warsaw
  midnight). Tests must also pass on a UTC machine.

## Rules

- **English only**: code, identifiers, XML docs, comments, log messages,
  docs, README. Polish strings appear only where they are the upstream wire
  contract (field/operation names, status values) or in the glossary.
- **No PII in the repo or logs**: fixtures use fictitious names, valid-
  checksum dummy NIP/REGON/KRS, masked bank accounts. Natural-person data
  may exist in models but is never logged (Debug level at most for
  identifiers, never at Information+).
- **Golden policy**: response fixtures under `Golden/<source>/responses/`
  are evidence of real API shapes; request goldens prove wire stability.
  Regenerate only via `TBJ_UPDATE_GOLDEN=1` for intended changes.
- **Fixture provenance**: response fixtures are recorded from the live
  APIs and then anonymized (fictitious names, valid-checksum dummy
  NIP/REGON, masked bank accounts — see the per-file review in the repo
  docs/PR description). Files that could not be recorded carry a
  `.synthetic` suffix or an inline `NOTE:` comment (currently KRS —
  `api-krs.ms.gov.pl` was in maintenance during recording; only the
  recorded maintenance page is real).
- **Tests are sequential** — clients share static budget/metric state;
  do not enable parallelization.
- Packages only via `Directory.Packages.props` (CPM, per-TFM versions);
  stable versions published ≥ 7 days ago.
- Versioning: MinVer, tag prefix `publicregisters/v`, minimum 1.0.
- `internals` visible only to `TBJ.Integrations.PublicRegisters.Tests`.
- No git operations (init/commit/push) in this workspace — the maintainer
  owns git.

## Verification before reporting

1. `dotnet build … -c Release` → 0/0.
2. `dotnet test … -c Release` → green on net10.0 and net11.0.
3. Live run once with `TBJ_LIVE_TESTS=1` (+ `TBJ_CEIDG_TOKEN` when testing
   CEIDG); report per-source results.
4. `dotnet pack` → .nupkg contains README.md, LICENSE, XML docs, both TFMs,
   `.snupkg` produced.
