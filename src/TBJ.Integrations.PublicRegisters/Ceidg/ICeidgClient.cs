using System.Text.Json.Serialization;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.Ceidg;

/// <summary>Search criteria for the CEIDG /firmy endpoint.</summary>
public sealed record CeidgSearchQuery
{
    /// <summary>NIPs to match (repeated query parameters).</summary>
    public IReadOnlyList<Nip>? Nips { get; init; }

    /// <summary>REGONs to match (repeated query parameters).</summary>
    public IReadOnlyList<Identifiers.Regon>? Regons { get; init; }

    /// <summary>Activity statuses to match (repeated query parameters).</summary>
    public IReadOnlyList<CeidgStatus>? Statuses { get; init; }

    /// <summary>Page number (API is 0-based).</summary>
    public int? Page { get; init; }

    /// <summary>Page size.</summary>
    public int? Limit { get; init; }

    /// <summary>True when no search criterion is supplied.</summary>
    public bool IsEmpty
        => (Nips is null || Nips.Count == 0)
           && (Regons is null || Regons.Count == 0)
           && (Statuses is null || Statuses.Count == 0);
}

/// <summary>
/// Client for the CEIDG v3 API (Central Registration and Information on
/// Business). Requires a Bearer JWT token; requests are counted against a local
/// sliding-window budget (<see cref="CeidgOptions.RequestsPer3Minutes"/> /
/// <see cref="CeidgOptions.RequestsPerHour"/>).
/// </summary>
public interface ICeidgClient
{
    /// <summary>Searches companies via /firmy with the given criteria.</summary>
    Task<RegistryResult<CeidgSearchResult>> SearchAsync(CeidgSearchQuery query, CancellationToken ct = default);

    /// <summary>Gets full company detail by CEIDG record id via /firma/{id}.</summary>
    Task<RegistryResult<CeidgCompany>> GetCompanyAsync(string id, CancellationToken ct = default);

    /// <summary>Gets full company detail by NIP via /firma?nip=.</summary>
    Task<RegistryResult<CeidgCompany>> GetCompanyByNipAsync(Nip nip, CancellationToken ct = default);
}

// ---- Wire DTOs ----

internal sealed class CeidgSearchResponse
{
    [JsonPropertyName("firmy")] public List<CeidgCompanySummaryDto>? firmy { get; set; }
    [JsonPropertyName("links")] public CeidgLinksDto? Links { get; set; }
    [JsonPropertyName("count")] public int? Count { get; set; }
}

internal sealed class CeidgLinksDto
{
    [JsonPropertyName("next")] public string? Next { get; set; }
    [JsonPropertyName("prev")] public string? Prev { get; set; }
    [JsonPropertyName("self")] public string? Self { get; set; }
    [JsonPropertyName("first")] public string? First { get; set; }
    [JsonPropertyName("last")] public string? Last { get; set; }
}

internal sealed class CeidgCompanySummaryDto
{
    [JsonPropertyName("id")] public string? Id { get; set; }
    [JsonPropertyName("nazwa")] public string? Nazwa { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("dataRozpoczecia")] public DateOnly? DataRozpoczecia { get; set; }
    [JsonPropertyName("link")] public string? Link { get; set; }
    [JsonPropertyName("adresDzialalnosci")] public CeidgAddressDto? AdresDzialalnosci { get; set; }
    [JsonPropertyName("wlasciciel")] public CeidgOwnerDto? Wlasciciel { get; set; }
}

internal sealed class CeidgCompanyResponse
{
    /// <summary>The API wraps the record in a single-element array.</summary>
    [JsonPropertyName("firma")] public List<CeidgCompanyDto>? Firma { get; set; }
}

internal sealed class CeidgCompanyDto
{
    [JsonPropertyName("id")] public string? Id { get; set; }
    [JsonPropertyName("nazwa")] public string? Nazwa { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("numerStatusu")] public int? NumerStatusu { get; set; }
    [JsonPropertyName("dataRozpoczecia")] public DateOnly? DataRozpoczecia { get; set; }
    [JsonPropertyName("dataZawieszenia")] public DateOnly? DataZawieszenia { get; set; }
    [JsonPropertyName("dataZakonczenia")] public DateOnly? DataZakonczenia { get; set; }
    [JsonPropertyName("dataWykreslenia")] public DateOnly? DataWykreslenia { get; set; }
    [JsonPropertyName("dataWznowienia")] public DateOnly? DataWznowienia { get; set; }
    [JsonPropertyName("wlasciciel")] public CeidgOwnerDto? Wlasciciel { get; set; }
    [JsonPropertyName("adresDzialalnosci")] public CeidgAddressDto? AdresDzialalnosci { get; set; }
    [JsonPropertyName("adresKorespondencyjny")] public CeidgAddressDto? AdresKorespondencyjny { get; set; }
    [JsonPropertyName("adresyDzialalosciDodatkowe")] public List<CeidgAddressDto>? AdresyDodatkowe { get; set; }
    [JsonPropertyName("telefon")] public string? Telefon { get; set; }
    [JsonPropertyName("email")] public string? Email { get; set; }
    [JsonPropertyName("www")] public string? Www { get; set; }
    [JsonPropertyName("adresDoreczenElektronicznych")] public string? AdresDoreczen { get; set; }
    [JsonPropertyName("innaFormaKontaktu")] public string? InnaFormaKontaktu { get; set; }
    [JsonPropertyName("wspolnoscMajatkowa")] public string? WspolnoscMajatkowa { get; set; }
    [JsonPropertyName("wspolnoscMajatkowaDataUstania")] public string? WspolnoscDataUstania { get; set; }
    [JsonPropertyName("dataZgonu")] public DateOnly? DataZgonu { get; set; }
    [JsonPropertyName("zarzadSukcesyjnyDataUstanowienia")] public string? ZarzadDataUstanowienia { get; set; }
    [JsonPropertyName("zarzadSukcesyjnyDataWygasniecia")] public string? ZarzadDataWygasniecia { get; set; }
    [JsonPropertyName("podstawyPrawneWykreslenia")] public List<string>? PodstawyWykreslenia { get; set; }
    [JsonPropertyName("rokPkd")] public string? RokPkd { get; set; }
    [JsonPropertyName("pkd")] public List<CeidgPkdDto>? Pkd { get; set; }
    [JsonPropertyName("pkdGlowny")] public CeidgPkdDto? PkdGlowny { get; set; }
    [JsonPropertyName("spolka")] public CeidgSpolkaDto? Spolka { get; set; }
    [JsonPropertyName("zakazy")] public List<CeidgBanDto>? Zakazy { get; set; }
    [JsonPropertyName("upadlosc")] public List<CeidgUpadloscDto>? Upadlosc { get; set; }
}

internal sealed class CeidgAddressDto
{
    [JsonPropertyName("ulica")] public string? Ulica { get; set; }
    [JsonPropertyName("budynek")] public string? Budynek { get; set; }
    [JsonPropertyName("lokal")] public string? Lokal { get; set; }
    [JsonPropertyName("miasto")] public string? Miasto { get; set; }
    [JsonPropertyName("wojewodztwo")] public string? Wojewodztwo { get; set; }
    [JsonPropertyName("powiat")] public string? Powiat { get; set; }
    [JsonPropertyName("gmina")] public string? Gmina { get; set; }
    [JsonPropertyName("kod")] public string? Kod { get; set; }
    [JsonPropertyName("kraj")] public string? Kraj { get; set; }
    [JsonPropertyName("skrytkaPocztowa")] public string? SkrytkaPocztowa { get; set; }
    [JsonPropertyName("opisNietypowegoMiejsca")] public string? OpisNietypowegoMiejsca { get; set; }
    [JsonPropertyName("adresat")] public string? Adresat { get; set; }
}

internal sealed class CeidgOwnerDto
{
    [JsonPropertyName("imie")] public string? Imie { get; set; }
    [JsonPropertyName("nazwisko")] public string? Nazwisko { get; set; }
    [JsonPropertyName("nip")] public string? Nip { get; set; }
    [JsonPropertyName("nipUchylony")] public string? NipUchylony { get; set; }
    [JsonPropertyName("nipUniewazniony")] public string? NipUniewazniony { get; set; }
    [JsonPropertyName("regon")] public string? Regon { get; set; }
}

internal sealed class CeidgPkdDto
{
    [JsonPropertyName("kod")] public string? Kod { get; set; }
    [JsonPropertyName("nazwa")] public string? Nazwa { get; set; }
}

internal sealed class CeidgSpolkaDto
{
    [JsonPropertyName("nip")] public string? Nip { get; set; }
    [JsonPropertyName("regon")] public string? Regon { get; set; }
    [JsonPropertyName("zawieszenia")] public string? Zawieszenia { get; set; }
}

internal sealed class CeidgBanDto
{
    [JsonPropertyName("typ")] public string? Typ { get; set; }
    [JsonPropertyName("opis")] public string? Opis { get; set; }
    [JsonPropertyName("okres")] public string? Okres { get; set; }
    [JsonPropertyName("dataWydania")] public string? DataWydania { get; set; }
    [JsonPropertyName("dataUprawomocnienia")] public string? DataUprawomocnienia { get; set; }
}

internal sealed class CeidgUpadloscDto
{
    [JsonPropertyName("rodzajInformacji")] public string? RodzajInformacji { get; set; }
    [JsonPropertyName("dataOrzeczenia")] public string? DataOrzeczenia { get; set; }
    [JsonPropertyName("imie")] public string? Imie { get; set; }
    [JsonPropertyName("nazwisko")] public string? Nazwisko { get; set; }
}
