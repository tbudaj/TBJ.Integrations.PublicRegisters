namespace TBJ.Integrations.PublicRegisters.Regon;

/// <summary>BIR 1.2 full-report names accepted by <c>DanePobierzPelnyRaport</c> (wire values, GUS XSD names).</summary>
public enum RegonReportType
{
    /// <summary>BIR12OsFizycznaDaneOgolne — general data of a natural person's activity.</summary>
    BIR12OsFizycznaDaneOgolne,

    /// <summary>BIR12OsFizycznaDzialalnoscCeidg — CEIDG-registered activity.</summary>
    BIR12OsFizycznaDzialalnoscCeidg,

    /// <summary>BIR12OsFizycznaDzialalnoscRolnicza — agricultural activity.</summary>
    BIR12OsFizycznaDzialalnoscRolnicza,

    /// <summary>BIR12OsFizycznaDzialalnoscPozostala — other activity.</summary>
    BIR12OsFizycznaDzialalnoscPozostala,

    /// <summary>BIR12OsFizycznaDzialalnoscSkreslonaDo20141108 — activity removed before 2014-11-08.</summary>
    BIR12OsFizycznaDzialalnoscSkreslonaDo20141108,

    /// <summary>BIR12OsFizycznaPkd — PKD codes of a natural person's activity.</summary>
    BIR12OsFizycznaPkd,

    /// <summary>BIR12OsFizycznaListaJednLokalnych — list of local units of a natural person's activity.</summary>
    BIR12OsFizycznaListaJednLokalnych,

    /// <summary>BIR12JednLokalnaOsFizycznej — local unit of a natural person's activity.</summary>
    BIR12JednLokalnaOsFizycznej,

    /// <summary>BIR12JednLokalnaOsFizycznejPkd — PKD codes of a local unit.</summary>
    BIR12JednLokalnaOsFizycznejPkd,

    /// <summary>BIR12OsPrawna — legal entity.</summary>
    BIR12OsPrawna,

    /// <summary>BIR12OsPrawnaPkd — PKD codes of a legal entity.</summary>
    BIR12OsPrawnaPkd,

    /// <summary>BIR12OsPrawnaListaJednLokalnych — list of local units of a legal entity.</summary>
    BIR12OsPrawnaListaJednLokalnych,

    /// <summary>BIR12JednLokalnaOsPrawnej — local unit of a legal entity.</summary>
    BIR12JednLokalnaOsPrawnej,

    /// <summary>BIR12JednLokalnaOsPrawnejPkd — PKD codes of a legal entity's local unit.</summary>
    BIR12JednLokalnaOsPrawnejPkd,

    /// <summary>BIR121JednLokalnaOsPrawnej — alternate local-unit report name used by GUS.</summary>
    BIR121JednLokalnaOsPrawnej,

    /// <summary>BIR12OsPrawnaSpCywilnaWspolnicy — civil-law partnership members of a legal entity.</summary>
    BIR12OsPrawnaSpCywilnaWspolnicy,

    /// <summary>BIR12TypPodmiotu — entity-type dictionary report.</summary>
    BIR12TypPodmiotu,
}

/// <summary>Parameter names accepted by the BIR <c>GetValue</c> operation.</summary>
public enum RegonParameter
{
    /// <summary>StanDanych — service data state.</summary>
    StanDanych,

    /// <summary>KomunikatKod — service message code.</summary>
    KomunikatKod,

    /// <summary>KomunikatTresc — service message text.</summary>
    KomunikatTresc,

    /// <summary>StatusSesji — session status.</summary>
    StatusSesji,

    /// <summary>StatusUslugi — service status.</summary>
    StatusUslugi,

    /// <summary>KomunikatUslugi — service message.</summary>
    KomunikatUslugi,
}
