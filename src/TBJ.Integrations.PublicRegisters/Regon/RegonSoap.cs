using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace TBJ.Integrations.PublicRegisters.Regon;

/// <summary>
/// SOAP 1.2 envelopes for the GUS BIR service (UslugaBIRzewnPubl): request
/// envelopes with WS-Addressing headers and response-body reading. The service
/// answers MTOM (<c>multipart/related</c>); the operation result is an embedded
/// XML document inside the <c>*Result</c> element.
/// </summary>
internal static class RegonSoap
{
    /// <summary>SOAP 1.2 envelope namespace.</summary>
    internal static readonly XNamespace Soap = "http://www.w3.org/2003/05/soap-envelope";

    /// <summary>BIR service contract namespace (PUBL).</summary>
    internal static readonly XNamespace Contract = "http://CIS/BIR/PUBL/2014/07";

    /// <summary>BIR data contract namespace (search parameters).</summary>
    internal static readonly XNamespace DataContract = "http://CIS/BIR/PUBL/2014/07/DataContract";

    /// <summary>GetValue contract namespace (different from the PUBL contract).</summary>
    internal static readonly XNamespace ContractValue = "http://CIS/BIR/2014/07";

    private static readonly XNamespace s_addressing = "http://www.w3.org/2005/08/addressing";

    /// <summary>SOAP action for the PUBL operations.</summary>
    internal static string Action(string operation)
        => $"{Contract.NamespaceName}/IUslugaBIRzewnPubl/{operation}";

    /// <summary>SOAP action for GetValue (legacy contract).</summary>
    internal const string GetValueAction = "http://CIS/BIR/2014/07/IUslugaBIR/GetValue";

    /// <summary>Builds a request envelope with wsa:To and wsa:Action headers.</summary>
    internal static XDocument BuildEnvelope(string serviceUrl, string action, XElement operation)
        => new(
            new XElement(Soap + "Envelope",
                new XAttribute(XNamespace.Xmlns + "s", Soap.NamespaceName),
                new XAttribute(XNamespace.Xmlns + "wsa", s_addressing.NamespaceName),
                new XElement(Soap + "Header",
                    new XElement(s_addressing + "To",
                        new XAttribute(Soap + "mustUnderstand", "1"), serviceUrl),
                    new XElement(s_addressing + "Action",
                        new XAttribute(Soap + "mustUnderstand", "1"), action)),
                new XElement(Soap + "Body", operation)));

    /// <summary>Zaloguj — opens a session, returns the session id.</summary>
    internal static XElement LoginRequest(string apiKey)
        => new(Contract + "Zaloguj",
            new XElement(Contract + "pKluczUzytkownika", apiKey));

    /// <summary>DaneSzukajPodmioty — entity search.</summary>
    internal static XElement SearchRequest(RegonSearchQuery query)
    {
        var parameters = new XElement(DataContract + "ParametryWyszukiwania");
        if (query.Nip is { } nip)
        {
            parameters.Add(new XElement(DataContract + "Nip", nip.Value));
        }

        if (query.Regon is { } regon)
        {
            parameters.Add(new XElement(DataContract + "Regon", regon.Value));
        }

        if (query.Krs is { } krs)
        {
            parameters.Add(new XElement(DataContract + "Krs", krs.Value));
        }

        if (query.Nipy is { Count: > 0 } nips)
        {
            parameters.Add(new XElement(DataContract + "Nipy", Join(nips.Select(n => n.Value))));
        }

        if (query.Regony9zn is { Count: > 0 } r9)
        {
            parameters.Add(new XElement(DataContract + "Regony9zn", Join(r9.Select(r => r.Value))));
        }

        if (query.Regony14zn is { Count: > 0 } r14)
        {
            parameters.Add(new XElement(DataContract + "Regony14zn", Join(r14.Select(r => r.Value))));
        }

        if (query.Krsy is { Count: > 0 } krsy)
        {
            parameters.Add(new XElement(DataContract + "Krsy", Join(krsy.Select(k => k.Value))));
        }

        return new XElement(Contract + "DaneSzukajPodmioty",
            new XElement(Contract + "pParametryWyszukiwania", parameters));

        static string Join(IEnumerable<string> values) => string.Join(' ', values);
    }

    /// <summary>DanePobierzPelnyRaport — full BIR report.</summary>
    internal static XElement ReportRequest(string regon, string reportName)
        => new(Contract + "DanePobierzPelnyRaport",
            new XElement(Contract + "pRegon", regon),
            new XElement(Contract + "pNazwaRaportu", reportName));

    /// <summary>GetValue — reads a service parameter (legacy contract namespace).</summary>
    internal static XElement ValueRequest(RegonParameter parameter)
        => new(ContractValue + "GetValue",
            new XElement(ContractValue + "pNazwaParametru", parameter.ToString()));

    /// <summary>Wyloguj — closes the session.</summary>
    internal static XElement LogoutRequest(string sessionId)
        => new(Contract + "Wyloguj",
            new XElement(Contract + "pIdentyfikatorSesji", sessionId));

    /// <summary>
    /// Reads the first body element of the response envelope (the
    /// <c>*Response</c> operation element or <c>s:Fault</c>); null when the
    /// payload cannot be parsed (empty, non-XML, broken MTOM).
    /// </summary>
    internal static async Task<XElement?> ReadBodyAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            XDocument envelope;
            var contentType = response.Content.Headers.ContentType?.ToString() ?? string.Empty;
            var boundary = MultipartBoundary(contentType);
            if (boundary is not null)
            {
                var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                var part = MtomReader.ReadFirstPart(bytes, boundary);
                if (part is null)
                {
                    return null;
                }

                envelope = XDocument.Load(new MemoryStream(part));
            }
            else
            {
                var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                envelope = XDocument.Parse(text);
            }

            return envelope.Root?.Element(Soap + "Body")?.Elements().FirstOrDefault();
        }
        catch (Exception exception) when (exception is XmlException or IOException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Unwraps the inner result document (<c>root</c>) from a <c>*Result</c> element.</summary>
    internal static XElement? ExtractResultRoot(XElement? resultElement)
        => resultElement is null || string.IsNullOrWhiteSpace(resultElement.Value)
            ? null
            : XDocument.Parse(resultElement.Value).Root;

    /// <summary>Extracts the boundary parameter from a Content-Type header value.</summary>
    internal static string? MultipartBoundary(string contentType)
    {
        if (!contentType.StartsWith("multipart/related", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        const string key = "boundary=";
        var index = contentType.IndexOf(key, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return null;
        }

        var value = contentType[(index + key.Length)..];
        var end = value.IndexOf(';');
        if (end >= 0)
        {
            value = value[..end];
        }

        value = value.Trim().Trim('"');
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
