# REGON — GUS BIR 1.2

Client: `IRegonClient` (`TBJ.Integrations.PublicRegisters.Regon`).

## What it covers

The REGON register covers **all** entities with a REGON number: legal
entities (`Typ = P`), sole traders' economic activity (`Typ = F`),
civil-law partnerships and local units (`LP`/`LF`). Search accepts NIP,
REGON (9 or 14 digits) and KRS — single values or lists up to 20
identifiers.

Reports: the full BIR12 family — general data, CEIDG activity, agriculture,
other activities, terminated-before-2014-11-08, PKD, local-unit lists,
per-local-unit data and reports, civil-law partnership members,
`TypPodmiotu`. See `RegonReportType`.

## Endpoint

| Environment | URL |
| --- | --- |
| Production | `https://wyszukiwarkaregon.stat.gov.pl/wsBIR/UslugaBIRzewnPubl.svc` |
| Test | `https://wyszukiwarkaregontest.stat.gov.pl/wsBIR/UslugaBIRzewnPubl.svc` |

Protocol: SOAP 1.2 with WS-Addressing headers; responses are MTOM
(`multipart/related`). Every call opens a fresh session
(`Zaloguj` → operation(s) → `Wyloguj` in `finally`); the session id travels
in the `sid` HTTP header.

`ErrorCode = 4` ("no data found") and an empty `DaneSzukajPodmiotyResult`
payload both map to `NotFound`. Other `ErrorCode` values and SOAP faults
map to `Failed(ServiceError)`.

## Getting an API key

The BIR web service is free but requires a key:

1. Read the service description at
   <https://api.stat.gov.pl/Home/RegonApi> (polish; the "BIR" section).
2. Send an e-mail to **regon_bir@stat.gov.pl** requesting access. Include:
   - your name / organization,
   - the purpose of the integration,
   - the **test** environment first — GUS issues a test key
     (`abcde12345abcde12345` is the documented public test key, also exposed
     as `RegonEndpoints.TestApiKey`),
   - after testing, request the production key.
3. GUS replies with the key and usage conditions (attribution,
   reasonable request rate).

Configure:

```json
"PublicRegisters": {
  "Regon": {
    "ApiKey": "<key>",
    "BaseUrl": "https://wyszukiwarkaregon.stat.gov.pl/wsBIR/UslugaBIRzewnPubl.svc"
  }
}
```

An empty `ApiKey` yields `Failed(NotConfigured)` without HTTP.

## Freshness and caveats

- REGON is updated continuously; CEIDG-sourced sole-trader data may lag a
  few days behind the CEIDG register itself.
- Search rows are summaries — call `GetFullReportAsync` /
  `FindMainEntityAsync` for the full picture.
- Local units (`LP`/`LF`) appear as separate rows; `FindMainEntityAsync`
  skips them and picks the `P`/`F` row.
- Report field names stay in Polish (`DaneSzukajPodmioty`, `dane`, …) —
  they are the wire contract, mapped to `Fields`/`Rows` dictionaries.
