using System.Text.Json;
using TBJ.Integrations.PublicRegisters.Internal;

namespace TBJ.Integrations.PublicRegisters.Krs;

/// <summary>Maps the wire DTO to the public <see cref="KrsExtract"/> model and derives the lifecycle status.</summary>
internal static class KrsExtractMapper
{
    private const string OpeningKeyFragment = "otwarciePostepowania";
    private const string ClosingKeyFragment = "zakonczeniePostepowania";

    internal static KrsExtract Map(KrsOdpisDto dto, JsonElement raw, string? entityName)
    {
        var dane = dto.Dane;
        var dzial1 = dane?.Dzial1;
        var lifecycle = ComputeLifecycle(dane?.Dzial6, entityName);

        return new KrsExtract
        {
            Kind = dto.Rodzaj,
            Header = dto.NaglowekA is null ? null : new KrsExtractHeader
            {
                Register = dto.NaglowekA.Rejestr,
                KrsNumber = dto.NaglowekA.NumerKRS,
                ExtractDateTime = dto.NaglowekA.DataCzasOdpisu,
                StateDate = dto.NaglowekA.StanZDnia,
                RegistrationDate = ParseDate(dto.NaglowekA.DataRejestracjiWKRS),
                LastEntryNumber = dto.NaglowekA.NumerOstatniegoWpisu,
                LastEntryDate = ParseDate(dto.NaglowekA.DataOstatniegoWpisu),
                LastEntryCaseSignature = dto.NaglowekA.Sygnatura,
                LastEntryCourt = dto.NaglowekA.Sad,
                PositionState = dto.NaglowekA.StanPozycji,
            },
            Data = dane is null ? null : new KrsDane
            {
                Section1 = dzial1 is null ? null : new KrsDzial1
                {
                    Entity = dzial1.DanePodmiotu is null ? null : new KrsDanePodmiotu
                    {
                        Name = dzial1.DanePodmiotu.Nazwa,
                        LegalForm = dzial1.DanePodmiotu.FormaPrawna,
                        Identifiers = dzial1.DanePodmiotu.Identyfikatory is null ? null : new KrsIdentifiers
                        {
                            Nip = dzial1.DanePodmiotu.Identyfikatory.Nip,
                            Regon = dzial1.DanePodmiotu.Identyfikatory.Regon,
                        },
                        ConductsActivityWithOthers = dzial1.DanePodmiotu.CzyProwadzi,
                        HasOppStatus = dzial1.DanePodmiotu.CzyOpp,
                    },
                    SeatAndAddress = dzial1.SiedzibaIAdres is null ? null : new KrsSiedzibaIAdres
                    {
                        Seat = dzial1.SiedzibaIAdres.Siedziba is null ? null : new KrsSeat
                        {
                            Country = dzial1.SiedzibaIAdres.Siedziba.Kraj,
                            Voivodeship = dzial1.SiedzibaIAdres.Siedziba.Wojewodztwo,
                            County = dzial1.SiedzibaIAdres.Siedziba.Powiat,
                            Commune = dzial1.SiedzibaIAdres.Siedziba.Gmina,
                            Town = dzial1.SiedzibaIAdres.Siedziba.Miejscowosc,
                        },
                        Address = dzial1.SiedzibaIAdres.Adres is null ? null : new KrsAddress
                        {
                            Street = dzial1.SiedzibaIAdres.Adres.Ulica,
                            BuildingNumber = dzial1.SiedzibaIAdres.Adres.NrDomu,
                            UnitNumber = dzial1.SiedzibaIAdres.Adres.NrLokalu,
                            Town = dzial1.SiedzibaIAdres.Adres.Miejscowosc,
                            PostalCode = dzial1.SiedzibaIAdres.Adres.KodPocztowy,
                            PostOffice = dzial1.SiedzibaIAdres.Adres.Poczta,
                            Country = dzial1.SiedzibaIAdres.Adres.Kraj,
                        },
                        Email = dzial1.SiedzibaIAdres.Email,
                        Website = dzial1.SiedzibaIAdres.Website,
                        ElectronicDeliveryAddress = dzial1.SiedzibaIAdres.Bae,
                    },
                    Capital = dzial1.Kapital?.WysokoscKapitaluZakladowego is null ? null : new KrsKapital
                    {
                        ShareCapital = new KrsMonetaryValue
                        {
                            Amount = dzial1.Kapital.WysokoscKapitaluZakladowego.Wartosc,
                            Currency = dzial1.Kapital.WysokoscKapitaluZakladowego.Waluta,
                        },
                    },
                    Articles = dzial1.UmowaStatut,
                    SpzooPartners = dzial1.WspolnicySpzoo,
                    SpkPartners = dzial1.WspolnicyPartnerzy,
                    Other = dzial1.Other is { Count: > 0 } other
                        ? JsonSerializer.SerializeToElement(other, RegistryJson.Options)
                        : null,
                },
                Section2 = dane.Dzial2,
                Section3 = dane.Dzial3,
                Section4 = dane.Dzial4,
                Section5 = dane.Dzial5,
                Section6 = dane.Dzial6 is null ? null : new KrsDzial6
                {
                    MergersAndTransformations = dane.Dzial6.Polaczenie,
                    BankruptcyProceedings = dane.Dzial6.Upadlosciowe,
                    RestructuringProceedings = dane.Dzial6.Restrukturyzacyjne,
                    Removals = dane.Dzial6.Wykreslenia,
                },
            },
            LifecycleStatus = lifecycle,
            Raw = raw,
        };
    }

    private static KrsLifecycleStatus ComputeLifecycle(KrsDzial6Dto? dzial6, string? entityName)
    {
        if (dzial6 is null)
        {
            return KrsLifecycleStatus.Unknown;
        }

        if (dzial6.Wykreslenia is { Count: > 0 })
        {
            return KrsLifecycleStatus.Dissolved;
        }

        if (dzial6.Upadlosciowe is { Count: > 0 })
        {
            return KrsLifecycleStatus.Bankruptcy;
        }

        if (dzial6.Restrukturyzacyjne is { Count: > 0 } proceedings)
        {
            var kind = proceedings.Select(ExtractRodzajPostepowania).FirstOrDefault(k => k is not null);
            return kind?.Contains("LIKWIDAC", StringComparison.OrdinalIgnoreCase) == true
                ? KrsLifecycleStatus.Liquidating
                : KrsLifecycleStatus.Restructuring;
        }

        // KRS keeps suffixing the formal name even after the dzial6 entry is filed.
        if (entityName?.Contains("W UPADŁOŚCI", StringComparison.Ordinal) == true
            || entityName?.Contains("W UPADLOSCI", StringComparison.OrdinalIgnoreCase) == true)
        {
            return KrsLifecycleStatus.Bankruptcy;
        }

        if (entityName?.Contains("W LIKWIDACJI", StringComparison.Ordinal) == true
            || entityName?.Contains("W LIKWIDACJI", StringComparison.OrdinalIgnoreCase) == true)
        {
            return KrsLifecycleStatus.Liquidating;
        }

        return KrsLifecycleStatus.Active;
    }

    /// <summary>Reads <c>rodzajPostepowania</c> from either nested opening/closing block of a dzial6 entry.</summary>
    private static string? ExtractRodzajPostepowania(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var prop in entry.EnumerateObject())
        {
            var isProceeding = prop.Name.Contains(OpeningKeyFragment, StringComparison.Ordinal)
                || prop.Name.Contains(ClosingKeyFragment, StringComparison.Ordinal);
            if (!isProceeding || prop.Value.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (prop.Value.TryGetProperty("rodzajPostepowania", out var kind)
                && kind.ValueKind == JsonValueKind.String)
            {
                return kind.GetString();
            }
        }

        return null;
    }

    private static DateOnly? ParseDate(string? value)
        => !string.IsNullOrWhiteSpace(value)
           && DateOnly.TryParseExact(value.Trim(), "dd.MM.yyyy", out var date)
            ? date
            : null;
}
