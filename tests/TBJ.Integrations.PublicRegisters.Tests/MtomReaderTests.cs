using System.Text;
using TBJ.Integrations.PublicRegisters.Regon;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests;

public sealed class MtomReaderTests
{
    private static byte[] Part(string boundary, string innerXml)
    {
        var sb = new StringBuilder();
        sb.Append("\r\n--").Append(boundary).Append("\r\n");
        sb.Append("Content-ID: <http://tempuri.org/0>\r\n");
        sb.Append("Content-Transfer-Encoding: 8bit\r\n");
        sb.Append("Content-Type: application/soap+xml; charset=utf-8; type=\"application/soap+xml\"\r\n");
        sb.Append("\r\n");
        sb.Append(innerXml);
        sb.Append("\r\n--").Append(boundary).Append("--\r\n");
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    [Fact]
    public void ReadFirstPart_ExtractsSoapEnvelope()
    {
        var xml = "<s:Envelope xmlns:s=\"http://www.w3.org/2003/05/soap-envelope\"><s:Body/></s:Envelope>";
        var body = Part("uuid:abc-123", xml);
        var part = MtomReader.ReadFirstPart(body, "uuid:abc-123");
        Assert.NotNull(part);
        Assert.Equal(xml, Encoding.UTF8.GetString(part));
    }

    [Fact]
    public void ReadFirstPart_ToleratesLfOnly()
    {
        var xml = "<x/>";
        var body = Encoding.UTF8.GetBytes(
            "--b1\nContent-Type: text/xml\n\n" + xml + "\n--b1--\n");
        var part = MtomReader.ReadFirstPart(body, "b1");
        Assert.Equal(xml, Encoding.UTF8.GetString(part!));
    }

    [Fact]
    public void ReadFirstPart_QuotedBoundaryValue()
    {
        // Boundary arrives unquoted from MultipartBoundary; test quoted param parsing separately.
        Assert.Equal("abc", RegonSoap.MultipartBoundary("multipart/related; boundary=\"abc\"; type=\"text/xml\""));
        Assert.Equal("uuid:x", RegonSoap.MultipartBoundary("multipart/related; boundary=uuid:x"));
        Assert.Null(RegonSoap.MultipartBoundary("text/xml"));
        Assert.Null(RegonSoap.MultipartBoundary("multipart/related"));
    }

    [Fact]
    public void ReadFirstPart_MissingBoundary_ReturnsNull()
    {
        Assert.Null(MtomReader.ReadFirstPart(Encoding.UTF8.GetBytes("plain text"), "nope"));
    }

    [Fact]
    public void ReadFirstPart_IgnoresPreamble()
    {
        var xml = "<y/>";
        var body = Encoding.UTF8.GetBytes("preamble junk\r\n" +
            "--bb\r\nContent-Type: text/xml\r\n\r\n" + xml + "\r\n--bb--\r\n");
        var part = MtomReader.ReadFirstPart(body, "bb");
        Assert.Equal(xml, Encoding.UTF8.GetString(part!));
    }
}
