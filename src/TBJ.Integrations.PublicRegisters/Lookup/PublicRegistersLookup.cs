using System.Diagnostics;
using TBJ.Integrations.PublicRegisters.Ceidg;
using TBJ.Integrations.PublicRegisters.Identifiers;
using TBJ.Integrations.PublicRegisters.Krs;
using TBJ.Integrations.PublicRegisters.Regon;
using TBJ.Integrations.PublicRegisters.Results;
using TBJ.Integrations.PublicRegisters.VatWhitelist;
using TBJ.Integrations.PublicRegisters.Vies;

namespace TBJ.Integrations.PublicRegisters.Lookup;

/// <summary>
/// Facade over the five register clients. Sources are queried in parallel;
/// each source maps its own payload to <see cref="EntityRecord"/> — no merging,
/// no cross-source priority. <see cref="LookupRequest.FollowKrs"/> adds a second
/// phase that resolves a KRS number discovered in phase one.
/// </summary>
internal sealed class PublicRegistersLookup : IPublicRegistersLookup
{
    private static readonly RegistrySource[] AllSources =
        [RegistrySource.Regon, RegistrySource.Ceidg, RegistrySource.VatWhitelist, RegistrySource.Krs, RegistrySource.Vies];

    private readonly IRegonClient _regon;
    private readonly ICeidgClient _ceidg;
    private readonly IVatWhitelistClient _vatWhitelist;
    private readonly IKrsClient _krs;
    private readonly IViesClient _vies;
    private readonly TimeProvider _time;

    public PublicRegistersLookup(
        IRegonClient regon,
        ICeidgClient ceidg,
        IVatWhitelistClient vatWhitelist,
        IKrsClient krs,
        IViesClient vies,
        TimeProvider time)
    {
        _regon = regon;
        _ceidg = ceidg;
        _vatWhitelist = vatWhitelist;
        _krs = krs;
        _vies = vies;
        _time = time;
    }

    /// <inheritdoc />
    public async Task<EntityLookupReport> FindAsync(LookupRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var selected = request.Sources is null
            ? AllSources
            : AllSources.Where(s => request.Sources.Contains(s)).ToArray();

        var results = new Dictionary<RegistrySource, SourceLookupResult>();
        var pending = new List<Task<(RegistrySource Source, SourceLookupResult Result)>>();

        foreach (var source in selected)
        {
            if (source == RegistrySource.Krs && request.Identifier.Kind != EntityIdentifierKind.Krs)
            {
                // KRS either resolves via FollowKrs (phase two) or is NotApplicable.
                if (request.FollowKrs)
                {
                    continue;
                }

                results[source] = NotApplicable(source);
                continue;
            }

            if (!IsApplicable(source, request.Identifier.Kind))
            {
                results[source] = NotApplicable(source);
                continue;
            }

            pending.Add(LookupTimedAsync(source, request.Identifier, ct));
        }

        foreach (var task in await Task.WhenAll(pending).ConfigureAwait(false))
        {
            results[task.Source] = task.Result;
        }

        if (selected.Contains(RegistrySource.Krs) && request.FollowKrs && request.Identifier.Kind != EntityIdentifierKind.Krs)
        {
            var krs = FirstKrsNumber(results.Values);
            results[RegistrySource.Krs] = krs is null
                ? NotApplicable(RegistrySource.Krs)
                : (await LookupTimedAsync(RegistrySource.Krs, EntityIdentifier.FromKrs(krs.Value), ct).ConfigureAwait(false)).Result;
        }
        else if (selected.Contains(RegistrySource.Krs) && request.Identifier.Kind != EntityIdentifierKind.Krs)
        {
            results[RegistrySource.Krs] = NotApplicable(RegistrySource.Krs);
        }

        var ordered = AllSources
            .Where(results.ContainsKey)
            .Select(source => results[source])
            .ToList();
        return new EntityLookupReport { Identifier = request.Identifier, Results = ordered };
    }

    /// <inheritdoc />
    public async Task<RegistryResult<EntityRecord>> FindAsync(
        RegistrySource source, EntityIdentifier identifier, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        if (!IsApplicable(source, identifier.Kind))
        {
            return new RegistryResult<EntityRecord>.Failed(new RegistryError(
                RegistryErrorKind.InvalidInput, "invalid_input",
                $"Source {source} does not accept {identifier.Kind} identifiers."));
        }

        var lookup = await LookupTimedAsync(source, identifier, ct).ConfigureAwait(false);
        return lookup.Item2.Result ?? RegistryResult<EntityRecord>.NotFound.Instance;
    }

    // ---- per-source dispatch ----

    private static bool IsApplicable(RegistrySource source, EntityIdentifierKind kind) => source switch
    {
        RegistrySource.Regon => true, // NIP, REGON, KRS
        RegistrySource.Ceidg => kind is EntityIdentifierKind.Nip or EntityIdentifierKind.Regon,
        RegistrySource.VatWhitelist => kind is EntityIdentifierKind.Nip or EntityIdentifierKind.Regon,
        RegistrySource.Krs => kind == EntityIdentifierKind.Krs,
        RegistrySource.Vies => kind == EntityIdentifierKind.Nip,
        _ => false,
    };

    private async Task<(RegistrySource Source, SourceLookupResult Result)> LookupTimedAsync(
        RegistrySource source, EntityIdentifier identifier, CancellationToken ct)
    {
        var started = Stopwatch.GetTimestamp();
        var result = await FindOneAsync(source, identifier, ct).ConfigureAwait(false);
        return (source, new SourceLookupResult
        {
            Source = source,
            Status = SourceLookupStatus.Completed,
            Result = result,
            Duration = Stopwatch.GetElapsedTime(started),
        });
    }

    private async Task<RegistryResult<EntityRecord>> FindOneAsync(
        RegistrySource source, EntityIdentifier identifier, CancellationToken ct) => source switch
    {
        RegistrySource.Regon => await LookupRegonAsync(identifier, ct).ConfigureAwait(false),
        RegistrySource.Ceidg => await LookupCeidgAsync(identifier, ct).ConfigureAwait(false),
        RegistrySource.VatWhitelist => await LookupVatWhitelistAsync(identifier, ct).ConfigureAwait(false),
        RegistrySource.Krs => await LookupKrsAsync(identifier, ct).ConfigureAwait(false),
        RegistrySource.Vies => await LookupViesAsync(identifier, ct).ConfigureAwait(false),
        _ => RegistryResult<EntityRecord>.NotFound.Instance,
    };

    private async Task<RegistryResult<EntityRecord>> LookupRegonAsync(EntityIdentifier id, CancellationToken ct)
    {
        var result = await _regon.FindMainEntityAsync(id, ct).ConfigureAwait(false);
        return result.Match<RegistryResult<EntityRecord>>(
            entity => new RegistryResult<EntityRecord>.Found(MapRegon(entity)),
            () => RegistryResult<EntityRecord>.NotFound.Instance,
            error => new RegistryResult<EntityRecord>.Failed(error));
    }

    private async Task<RegistryResult<EntityRecord>> LookupCeidgAsync(EntityIdentifier id, CancellationToken ct)
    {
        if (id.Kind == EntityIdentifierKind.Nip)
        {
            return MapCeidgCompany(await _ceidg.GetCompanyByNipAsync(id.Nip, ct).ConfigureAwait(false));
        }

        // REGON: search first, then fetch the company detail by CEIDG id.
        var search = await _ceidg.SearchAsync(new CeidgSearchQuery { Regons = [id.Regon] }, ct).ConfigureAwait(false);
        if (search is RegistryResult<CeidgSearchResult>.Failed failed)
        {
            return new RegistryResult<EntityRecord>.Failed(failed.Error);
        }

        var first = search is RegistryResult<CeidgSearchResult>.Found found && found.Value.Companies.Count > 0
            ? found.Value.Companies[0]
            : null;
        if (first is null)
        {
            return RegistryResult<EntityRecord>.NotFound.Instance;
        }

        return MapCeidgCompany(await _ceidg.GetCompanyAsync(first.Id, ct).ConfigureAwait(false));
    }

    private RegistryResult<EntityRecord> MapCeidgCompany(RegistryResult<CeidgCompany> result)
        => result.Match<RegistryResult<EntityRecord>>(
            company => new RegistryResult<EntityRecord>.Found(MapCeidg(company)),
            () => RegistryResult<EntityRecord>.NotFound.Instance,
            error => new RegistryResult<EntityRecord>.Failed(error));

    private async Task<RegistryResult<EntityRecord>> LookupVatWhitelistAsync(EntityIdentifier id, CancellationToken ct)
    {
        var result = id.Kind == EntityIdentifierKind.Nip
            ? await _vatWhitelist.SearchByNipAsync(id.Nip, null, ct).ConfigureAwait(false)
            : await _vatWhitelist.SearchByRegonAsync(id.Regon, null, ct).ConfigureAwait(false);
        return result.Match<RegistryResult<EntityRecord>>(
            subject => new RegistryResult<EntityRecord>.Found(MapVatWhitelist(subject)),
            () => RegistryResult<EntityRecord>.NotFound.Instance,
            error => new RegistryResult<EntityRecord>.Failed(error));
    }

    private async Task<RegistryResult<EntityRecord>> LookupKrsAsync(EntityIdentifier id, CancellationToken ct)
    {
        if (id.Kind != EntityIdentifierKind.Krs)
        {
            return RegistryResult<EntityRecord>.NotFound.Instance;
        }

        var result = await _krs.GetCurrentExtractAsync(id.Krs, null, ct).ConfigureAwait(false);
        return result.Match<RegistryResult<EntityRecord>>(
            extract => new RegistryResult<EntityRecord>.Found(MapKrs(extract)),
            () => RegistryResult<EntityRecord>.NotFound.Instance,
            error => new RegistryResult<EntityRecord>.Failed(error));
    }

    private async Task<RegistryResult<EntityRecord>> LookupViesAsync(EntityIdentifier id, CancellationToken ct)
    {
        // A NIP is a PL VAT number.
        var vat = new EuVatNumber(CountryCode.Parse("PL"), id.Nip.Value);
        var result = await _vies.CheckVatNumberAsync(vat, null, ct).ConfigureAwait(false);
        return result.Match<RegistryResult<EntityRecord>>(
            check => new RegistryResult<EntityRecord>.Found(MapVies(check, vat)),
            () => RegistryResult<EntityRecord>.NotFound.Instance,
            error => new RegistryResult<EntityRecord>.Failed(error));
    }

    // ---- mappers ----

    private EntityRecord MapRegon(RegonEntity entity)
    {
        var fields = entity.Report.Fields;
        var entry = entity.SearchEntry;
        return new EntityRecord
        {
            Source = RegistrySource.Regon,
            Name = entry.Name
                ?? FirstField(fields, "fiz_nazwa", "praw_nazwa", "nazwa")
                ?? "(unnamed)",
            Nip = ParseNip(entry.Nip) ?? ParseNip(FirstField(fields, "fiz_nip", "praw_nip")),
            Regon = ParseRegon(entry.Regon) ?? ParseRegon(FirstField(fields, "fiz_regon9", "praw_regon9", "praw_regon")),
            Krs = ParseKrs(FirstField(fields, "praw_numerWRejestrzeEwidencji"), fields),
            LegalForm = FirstField(fields, "praw_szczegolnaFormaPrawna_Nazwa", "praw_podstawowaFormaPrawna_Nazwa",
                "praw_organizacyjnaFormaPrawna", "praw_rodzajRejestruEwidencji_Nazwa"),
            ActivityStatus = entity.ActivityStatus switch
            {
                RegonActivityStatus.Active => EntityActivityStatus.Active,
                RegonActivityStatus.Suspended => EntityActivityStatus.Suspended,
                RegonActivityStatus.Terminated => EntityActivityStatus.Terminated,
                _ => EntityActivityStatus.Unknown,
            },
            RegisteredAddress = RegonAddress(fields, "adSiedz"),
            BusinessAddress = RegonAddress(fields, "adDzialalnosci"),
            StartDate = ParseDate(FirstField(fields, "fiz_dataRozpoczeciaDzialalnosci", "praw_dataRozpoczeciaDzialalnosci")),
            EndDate = ParseDate(FirstField(fields, "fiz_dataZakonczeniaDzialalnosci", "praw_dataZakonczeniaDzialalnosci",
                "fiz_dataSkresleniaDzialalnosciZRegon", "fiz_dataSkresleniaZRegon", "praw_dataSkresleniaZRegon")),
            FetchedAt = _time.GetUtcNow(),
            SourceData = entity,
        };
    }

    private EntityRecord MapCeidg(CeidgCompany company)
    {
        var ownerNip = ParseNip(company.Owner?.Nip) ?? ParseNip(company.CivilCompany?.Nip);
        var ownerRegon = ParseRegon(company.Owner?.Regon) ?? ParseRegon(company.CivilCompany?.Regon);
        return new EntityRecord
        {
            Source = RegistrySource.Ceidg,
            Name = company.Name ?? "(unnamed)",
            Nip = ownerNip,
            Regon = ownerRegon,
            LegalForm = "JDG",
            ActivityStatus = company.Status switch
            {
                CeidgStatus.Active or CeidgStatus.PendingStart or CeidgStatus.CivilCompanyOnly => EntityActivityStatus.Active,
                CeidgStatus.Suspended => EntityActivityStatus.Suspended,
                CeidgStatus.Deleted => EntityActivityStatus.Terminated,
                _ => EntityActivityStatus.Unknown,
            },
            RegisteredAddress = ToPostalAddress(company.CorrespondenceAddress),
            BusinessAddress = ToPostalAddress(company.Address),
            StartDate = company.StartDate,
            EndDate = company.RemovalDate ?? company.EndDate,
            FetchedAt = _time.GetUtcNow(),
            SourceData = company,
        };
    }

    private EntityRecord MapVatWhitelist(VatWhitelistSubject subject)
    {
        return new EntityRecord
        {
            Source = RegistrySource.VatWhitelist,
            Name = subject.Name ?? subject.Nip ?? "(unnamed)",
            Nip = ParseNip(subject.Nip),
            Regon = ParseRegon(subject.Regon),
            Krs = ParseKrs(subject.Krs, null),
            VatStatus = subject.StatusVat switch
            {
                VatWhitelistVatStatus.Active => VatStatus.Active,
                VatWhitelistVatStatus.Exempt => VatStatus.Exempt,
                VatWhitelistVatStatus.NotRegistered => VatStatus.NotRegistered,
                _ => VatStatus.Unknown,
            },
            ActivityStatus = subject.RemovalDate is not null || subject.RegistrationDenialDate is not null
                ? EntityActivityStatus.Terminated
                : EntityActivityStatus.Active,
            RegisteredAddress = ParseOneLineAddress(subject.ResidenceAddress),
            BusinessAddress = ParseOneLineAddress(subject.WorkingAddress),
            StartDate = subject.RegistrationLegalDate,
            EndDate = subject.RemovalDate,
            FetchedAt = _time.GetUtcNow(),
            SourceData = subject,
        };
    }

    private EntityRecord MapKrs(KrsExtract extract)
    {
        var entity = extract.Data?.Section1?.Entity;
        var seatAndAddress = extract.Data?.Section1?.SeatAndAddress;
        var address = seatAndAddress?.Address;
        return new EntityRecord
        {
            Source = RegistrySource.Krs,
            Name = entity?.Name ?? extract.Header?.KrsNumber ?? "(unnamed)",
            Nip = ParseNip(entity?.Identifiers?.Nip),
            Regon = ParseRegon(entity?.Identifiers?.Regon),
            Krs = KrsNumber.TryParse(extract.Header?.KrsNumber, out var krs) ? krs : (KrsNumber?)null,
            LegalForm = entity?.LegalForm,
            ActivityStatus = extract.LifecycleStatus switch
            {
                KrsLifecycleStatus.Dissolved => EntityActivityStatus.Terminated,
                KrsLifecycleStatus.Unknown => EntityActivityStatus.Unknown,
                _ => EntityActivityStatus.Active,
            },
            RegisteredAddress = address is null
                ? null
                : new PostalAddress
                {
                    Street = address.Street,
                    BuildingNumber = address.BuildingNumber,
                    UnitNumber = address.UnitNumber,
                    PostalCode = NormalizePostalCode(address.PostalCode),
                    City = address.Town ?? address.PostOffice,
                    Country = address.Country ?? seatAndAddress?.Seat?.Country,
                },
            StartDate = extract.Header?.RegistrationDate,
            EndDate = extract.Header?.LastEntryDate,
            FetchedAt = _time.GetUtcNow(),
            SourceData = extract,
        };
    }

    private EntityRecord MapVies(ViesCheckResult check, EuVatNumber queried)
    {
        return new EntityRecord
        {
            Source = RegistrySource.Vies,
            Name = string.IsNullOrWhiteSpace(check.Name) || check.Name == "---"
                ? queried.ToString()
                : check.Name!,
            Nip = check.CountryCode.Equals("PL", StringComparison.OrdinalIgnoreCase)
                ? ParseNip(check.VatNumber)
                : null,
            VatStatus = VatStatus.Active,
            BusinessAddress = ParseViesAddress(check.Address),
            FetchedAt = _time.GetUtcNow(),
            SourceData = check,
        };
    }

    // ---- helpers ----

    private static SourceLookupResult NotApplicable(RegistrySource source)
        => new() { Source = source, Status = SourceLookupStatus.NotApplicable, Result = null, Duration = TimeSpan.Zero };

    private static KrsNumber? FirstKrsNumber(IEnumerable<SourceLookupResult> results)
    {
        foreach (var result in results)
        {
            if (result.Result is RegistryResult<EntityRecord>.Found { Value.Krs: { } krs })
            {
                return krs;
            }
        }

        return null;
    }

    private static Nip? ParseNip(string? value)
        => Nip.TryParse(value, out var nip) ? nip : null;

    private static Identifiers.Regon? ParseRegon(string? value)
        => Identifiers.Regon.TryParse(value, out var regon) ? regon : null;

    private static KrsNumber? ParseKrs(string? value, IReadOnlyDictionary<string, string>? fields)
    {
        if (value is null)
        {
            return null;
        }

        var digits = new string(value.Where(char.IsAsciiDigit).ToArray());
        // REGON uses one field for numbers of different registers; only symbols 138/139 identify KRS.
        if (fields is not null)
        {
            var symbol = FirstField(fields, "praw_rodzajRejestruEwidencji_Symbol");
            if (symbol is not ("138" or "139") || digits.Length != 10)
            {
                return null;
            }
        }
        else if (digits.Length != 10)
        {
            return null;
        }

        return KrsNumber.TryParse(digits, out var krs) ? krs : null;
    }

    private static string? FirstField(IReadOnlyDictionary<string, string>? fields, params string[] keys)
    {
        if (fields is null)
        {
            return null;
        }

        foreach (var key in keys)
        {
            if (fields.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    private static DateOnly? ParseDate(string? value)
        => !string.IsNullOrWhiteSpace(value)
           && DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", out var date)
            ? date
            : null;

    private static PostalAddress? RegonAddress(IReadOnlyDictionary<string, string>? fields, string prefix)
    {
        if (fields is null)
        {
            return null;
        }

        var street = FirstField(fields,
            $"praw_{prefix}Ulica_Nazwa", $"fiz_{prefix}Ulica_Nazwa", $"{prefix}Ulica");
        var number = FirstField(fields,
            $"praw_{prefix}NumerNieruchomosci", $"fiz_{prefix}NumerNieruchomosci", $"{prefix}NrNieruchomosci");
        var unit = FirstField(fields,
            $"praw_{prefix}NumerLokalu", $"fiz_{prefix}NumerLokalu", $"{prefix}NrLokalu");
        var town = FirstField(fields,
            $"praw_{prefix}Miejscowosc_Nazwa", $"fiz_{prefix}Miejscowosc_Nazwa", $"{prefix}Miejscowosc");
        var postal = FirstField(fields,
            $"praw_{prefix}KodPocztowy", $"fiz_{prefix}KodPocztowy", $"{prefix}KodPocztowy");
        var country = FirstField(fields,
            $"praw_{prefix}Kraj_Nazwa", $"fiz_{prefix}Kraj_Nazwa", $"{prefix}Kraj");
        if (street is null && town is null && postal is null)
        {
            return null;
        }

        return new PostalAddress
        {
            Street = street,
            BuildingNumber = number,
            UnitNumber = unit,
            PostalCode = NormalizePostalCode(postal),
            City = town,
            Country = country,
        };
    }

    private static PostalAddress? ToPostalAddress(CeidgAddress? address)
    {
        if (address is null)
        {
            return null;
        }

        return new PostalAddress
        {
            Street = address.Street,
            BuildingNumber = address.Building,
            UnitNumber = address.Unit,
            PostalCode = NormalizePostalCode(address.PostalCode),
            City = address.City,
            Country = address.Country,
        };
    }

    /// <summary>Best-effort parse of a one-line MF/VIES address: extracts the NN-NNN postal code.</summary>
    private static PostalAddress ParseOneLineAddress(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new PostalAddress { Raw = raw };
        }

        var trimmed = raw.Trim();
        // MF one-line addresses end with "NN-NNN CITY" or "CITY NN-NNN"; look for the pattern anywhere.
        var match = System.Text.RegularExpressions.Regex.Match(trimmed, @"\b\d{2}-\d{3}\b");
        if (!match.Success)
        {
            return new PostalAddress { Raw = trimmed };
        }

        var postal = match.Value;
        var city = trimmed[(match.Index + match.Length)..].Trim().Trim(',', ';');
        if (city.Length == 0)
        {
            // postal code at the end — take the word before it as the city
            var before = trimmed[..match.Index].TrimEnd();
            var lastSpace = before.LastIndexOf(' ');
            city = lastSpace >= 0 ? before[(lastSpace + 1)..] : before;
        }

        return new PostalAddress
        {
            PostalCode = postal,
            City = city.Length > 0 ? city : null,
            Raw = trimmed,
        };
    }

    private static PostalAddress? ParseViesAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return null;
        }

        var lines = address.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var postal = lines.Select(l => System.Text.RegularExpressions.Regex.Match(l, @"\b\d{4,5}\b")).FirstOrDefault(m => m.Success);
        var cityLine = lines.LastOrDefault();
        return new PostalAddress
        {
            Raw = address,
            PostalCode = postal is { Success: true } ? NormalizePostalCode(postal.Value) : null,
            City = cityLine,
        };
    }

    private static string? NormalizePostalCode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var digits = new string(value.Where(char.IsAsciiDigit).ToArray());
        return digits.Length == 5 ? $"{digits[..2]}-{digits[2..]}" : value.Trim();
    }
}
