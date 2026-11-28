# CEIDG v3

Client: `ICeidgClient` (`TBJ.Integrations.PublicRegisters.Ceidg`).

## What it covers

The Central Register of Business Activity — sole traders (osoby fizyczne
prowadzące działalność gospodarczą, JDG). Search by NIP/REGON lists,
status filter and paging; full company details including owner, addresses,
PKD codes, insolvency/ban flags, civil-company (spółka cywilna) data.

## Endpoint

`https://dane.biznes.gov.pl/api/ceidg/v3/` — REST/JSON, Bearer token.
Operations used: `GET /firmy` (search), `GET /firma/{id}`,
`GET /firma?nip=…`.

HTTP mapping: 204/404 → `NotFound`; 401/403 → `Unauthorized`;
429 → `RateLimited`; 400 → `InvalidInput`.

## Getting a token

1. Create a **biznes.gov.pl** account and link it to your **Profil
   Zaufany** (trusted profile).
2. On the CEIDG API page
   (<https://www.biznes.gov.pl/pl/portal/3823>, section "API dla
   integratorów") submit the integrator registration form describing your
   application.
3. After approval you receive an API token; send it as
   `Authorization: Bearer <token>`.

Configure:

```json
"PublicRegisters": {
  "Ceidg": {
    "ApiToken": "<token>",
    "RequestsPer3Minutes": 45,
    "RequestsPerHour": 900
  }
}
```

An empty `ApiToken` yields `Failed(NotConfigured)` without HTTP.

## Limits — enforced client-side

The public API is strict: roughly **45 requests per 3 minutes** and a hard
ceiling around **900 per hour**, with a ~180 s lockout on violations. The
client keeps a sliding-window budget (`CeidgRequestBudget`) and rejects
excess calls **before** sending with `Failed(RateLimited, "budget")` —
tune `RequestsPer3Minutes`/`RequestsPerHour` to your contract. Do not run
many instances against the same token: the budget is per process.

## Freshness and caveats

- Register data is updated continuously by CEIDG; status transitions
  (suspension, removal, resumption) are reflected with `CeidgStatus`:
  `AKTYWNY`, `ZAWIESZONY`, `WYKRESLONY`,
  `OCZEKUJE_NA_ROZPOCZECIE_DZIALANOSCI`, `WYLACZNIE_W_FORMI_SPOLKI`.
- Search results are paged (`Page` is **0-based** in this API); use
  `Links`/`Count` in `CeidgSearchResult` for navigation.
- Owner personal data (name, PESEL-adjacent fields, contact) is part of
  the model but never logged.
