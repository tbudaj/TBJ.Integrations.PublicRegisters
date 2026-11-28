using System.Text.Json;
using System.Text.Json.Serialization;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Results;

namespace TBJ.Integrations.PublicRegisters.Krs;

/// <summary>
/// Client for the KRS (Krajowy Rejestr Sądowy) open API — current and full
/// extracts plus daily/hourly change bulletins. No credentials required;
/// requests are throttled client-side (see <see cref="KrsOptions.MinRequestInterval"/>).
/// </summary>
public interface IKrsClient
{
    /// <summary>
    /// Gets the current extract (odpis aktualny). When
    /// <paramref name="register"/> is null the client probes RejP then RejS.
    /// </summary>
    Task<RegistryResult<KrsExtract>> GetCurrentExtractAsync(
        KrsNumber krs, KrsRegister? register = null, CancellationToken ct = default);

    /// <summary>
    /// Gets the full extract with entry history (odpis pełny). When
    /// <paramref name="register"/> is null the client probes RejP then RejS.
    /// </summary>
    Task<RegistryResult<KrsExtract>> GetFullExtractAsync(
        KrsNumber krs, KrsRegister? register = null, CancellationToken ct = default);

    /// <summary>Gets the daily bulletin: KRS numbers of entities changed on <paramref name="date"/> (available for dates after 2021-12-08).</summary>
    Task<RegistryResult<IReadOnlyList<KrsNumber>>> GetDailyBulletinAsync(DateOnly date, CancellationToken ct = default);

    /// <summary>Gets the hourly bulletin for <paramref name="date"/> between <paramref name="hourFrom"/> and <paramref name="hourTo"/> (inclusive, 0–23).</summary>
    Task<RegistryResult<IReadOnlyList<KrsNumber>>> GetHourlyBulletinAsync(
        DateOnly date, int hourFrom, int hourTo, CancellationToken ct = default);
}

// ---- Wire DTOs mirroring the Polish JSON field names ----

internal sealed class KrsOdpisDto
{
    [JsonPropertyName("rodzaj")] public string? Rodzaj { get; set; }
    [JsonPropertyName("naglowekA")] public KrsNaglowekDto? NaglowekA { get; set; }
    [JsonPropertyName("dane")] public KrsDaneDto? Dane { get; set; }
}

internal sealed class KrsNaglowekDto
{
    [JsonPropertyName("rejestr")] public string? Rejestr { get; set; }
    [JsonPropertyName("numerKRS")] public string? NumerKRS { get; set; }
    [JsonPropertyName("dataCzasOdpisu")] public string? DataCzasOdpisu { get; set; }
    [JsonPropertyName("stanZDnia")] public string? StanZDnia { get; set; }
    [JsonPropertyName("dataRejestracjiWKRS")] public string? DataRejestracjiWKRS { get; set; }
    [JsonPropertyName("numerOstatniegoWpisu")] public int? NumerOstatniegoWpisu { get; set; }
    [JsonPropertyName("dataOstatniegoWpisu")] public string? DataOstatniegoWpisu { get; set; }
    [JsonPropertyName("sygnaturaAktSprawyDotyczacejOstatniegoWpisu")] public string? Sygnatura { get; set; }
    [JsonPropertyName("oznaczenieSaduDokonujacegoOstatniegoWpisu")] public string? Sad { get; set; }
    [JsonPropertyName("stanPozycji")] public int? StanPozycji { get; set; }
}

internal sealed class KrsDaneDto
{
    [JsonPropertyName("dzial1")] public KrsDzial1Dto? Dzial1 { get; set; }
    [JsonPropertyName("dzial2")] public JsonElement? Dzial2 { get; set; }
    [JsonPropertyName("dzial3")] public JsonElement? Dzial3 { get; set; }
    [JsonPropertyName("dzial4")] public JsonElement? Dzial4 { get; set; }
    [JsonPropertyName("dzial5")] public JsonElement? Dzial5 { get; set; }
    [JsonPropertyName("dzial6")] public KrsDzial6Dto? Dzial6 { get; set; }
}

internal sealed class KrsDzial1Dto
{
    [JsonPropertyName("danePodmiotu")] public KrsPodmiotuDto? DanePodmiotu { get; set; }
    [JsonPropertyName("siedzibaIAdres")] public KrsSiedzibaIAdresDto? SiedzibaIAdres { get; set; }
    [JsonPropertyName("kapital")] public KrsKapitalDto? Kapital { get; set; }
    [JsonPropertyName("umowaStatut")] public JsonElement? UmowaStatut { get; set; }
    [JsonPropertyName("wspolnicySpzoo")] public List<JsonElement>? WspolnicySpzoo { get; set; }
    [JsonPropertyName("wspolnicyPartnerzy")] public List<JsonElement>? WspolnicyPartnerzy { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Other { get; set; }
}

internal sealed class KrsPodmiotuDto
{
    [JsonPropertyName("nazwa")] public string? Nazwa { get; set; }
    [JsonPropertyName("formaPrawna")] public string? FormaPrawna { get; set; }
    [JsonPropertyName("identyfikatory")] public KrsIdentyfikatoryDto? Identyfikatory { get; set; }
    [JsonPropertyName("czyProwadziDzialalnoscZInnymiPodmiotami")] public bool? CzyProwadzi { get; set; }
    [JsonPropertyName("czyPosiadaStatusOPP")] public bool? CzyOpp { get; set; }
}

internal sealed class KrsIdentyfikatoryDto
{
    [JsonPropertyName("nip")] public string? Nip { get; set; }
    [JsonPropertyName("regon")] public string? Regon { get; set; }
}

internal sealed class KrsSiedzibaIAdresDto
{
    [JsonPropertyName("siedziba")] public KrsSiedzibaDto? Siedziba { get; set; }
    [JsonPropertyName("adres")] public KrsAdresDto? Adres { get; set; }
    [JsonPropertyName("adresPocztyElektronicznej")] public string? Email { get; set; }
    [JsonPropertyName("adresStronyInternetowej")] public string? Website { get; set; }
    [JsonPropertyName("adresDoDoreczenElektronicznychWpisanyDoBAE")] public string? Bae { get; set; }
}

internal sealed class KrsSiedzibaDto
{
    [JsonPropertyName("kraj")] public string? Kraj { get; set; }
    [JsonPropertyName("wojewodztwo")] public string? Wojewodztwo { get; set; }
    [JsonPropertyName("powiat")] public string? Powiat { get; set; }
    [JsonPropertyName("gmina")] public string? Gmina { get; set; }
    [JsonPropertyName("miejscowosc")] public string? Miejscowosc { get; set; }
}

internal sealed class KrsAdresDto
{
    [JsonPropertyName("ulica")] public string? Ulica { get; set; }
    [JsonPropertyName("nrDomu")] public string? NrDomu { get; set; }
    [JsonPropertyName("nrLokalu")] public string? NrLokalu { get; set; }
    [JsonPropertyName("miejscowosc")] public string? Miejscowosc { get; set; }
    [JsonPropertyName("kodPocztowy")] public string? KodPocztowy { get; set; }
    [JsonPropertyName("poczta")] public string? Poczta { get; set; }
    [JsonPropertyName("kraj")] public string? Kraj { get; set; }
}

internal sealed class KrsKapitalDto
{
    [JsonPropertyName("wysokoscKapitaluZakladowego")] public KrsPieniadzeDto? WysokoscKapitaluZakladowego { get; set; }
}

internal sealed class KrsPieniadzeDto
{
    [JsonPropertyName("wartosc")] public string? Wartosc { get; set; }
    [JsonPropertyName("waluta")] public string? Waluta { get; set; }
}

internal sealed class KrsDzial6Dto
{
    [JsonPropertyName("polaczeniePodzialPrzeksztalcenie")] public List<JsonElement>? Polaczenie { get; set; }
    [JsonPropertyName("postepowanieUpadlosciowe")] public List<JsonElement>? Upadlosciowe { get; set; }
    [JsonPropertyName("postepowanieRestrukturyzacyjneNaprawczePrzymusowaRestrukturyzacjaUporzadkowanaLikwidacja")]
    public List<JsonElement>? Restrukturyzacyjne { get; set; }
    [JsonPropertyName("wykreslenia")] public List<JsonElement>? Wykreslenia { get; set; }
}
