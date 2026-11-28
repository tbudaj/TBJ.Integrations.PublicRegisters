# VIES — EU VAT validation

Client: `IViesClient` (`TBJ.Integrations.PublicRegisters.Vies`).

## What it covers

The EU VAT Information Exchange System — validates an EU VAT number
(`EuVatNumber`: ISO country code + national number) against the national
VAT register of the member state and returns trader name/address plus
established/trader match fields. `GetStatusAsync` reports VOW and per-country
availability (`check-status`).

## Endpoint

`https://ec.europa.eu/taxation_customs/vies/rest-api/` — REST/JSON.

- `POST check-vat-number` — body `{countryCode, vatNumber,
  requesterCountryCode?, requesterVatNumber?}`.
- `GET check-status`.
- `UseTestService = true` switches the check to `check-vat-test-service`
  (deterministic test data).

## Contract notes

- `valid: true` → `Found(ViesCheckResult)`; `valid: false` or
  `userError: INVALID` → `NotFound`.
- `userError` values `MS_MAX_CONCURRENT_REQ` /
  `GLOBAL_MAX_CONCURRENT_REQ` → `Failed(RateLimited)`; other `userError`
  values → `Failed(ServiceError)` with the upstream code.
- Contract source: the VIES public swagger
  (`swagger_publicVAT.yaml`, linked from the VIES information page).

## Credentials

None.

## Freshness and caveats

- Results are live queries to national systems; member states occasionally
  time out — those surface as `userError`/`ServiceError`, not `NotFound`.
- VIES concurrency is limited globally; bursts may be rejected — the client
  maps them to `RateLimited` so callers can back off.
- For Polish numbers prefer the VAT-whitelist client when you also need
  bank accounts; VIES gives the EU-wide validity check.
