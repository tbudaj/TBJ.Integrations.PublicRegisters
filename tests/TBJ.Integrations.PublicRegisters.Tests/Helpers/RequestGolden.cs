using System.Text;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests.Helpers;

/// <summary>
/// Asserts an exact outgoing request against a golden file under
/// <c>Golden/{source}/requests/</c>. Regenerate only with
/// <c>TBJ_UPDATE_GOLDEN=1</c>. Credential values (Authorization header) are
/// always redacted to <c>&lt;redacted&gt;</c>.
/// </summary>
internal static class RequestGolden
{
    /// <summary>Formats the captured request canonically and compares it to the golden file.</summary>
    internal static void AssertRequest(FakeHttpHandler.CapturedRequest request, string source, string name)
    {
        var actual = Format(request);
        var expected = GoldenFiles.ReadOrUpdate(source, "requests", name, actual);
        Assert.Equal(expected, actual);
    }

    /// <summary>METHOD + URI, sorted headers (credentials redacted), blank line, body.</summary>
    internal static string Format(FakeHttpHandler.CapturedRequest request)
    {
        var sb = new StringBuilder();
        sb.Append(request.Method.Method).Append(' ').Append(request.Uri).Append('\n');
        foreach (var header in request.Headers.OrderBy(h => h, StringComparer.OrdinalIgnoreCase))
        {
            sb.Append(Redact(header)).Append('\n');
        }

        sb.Append('\n').Append(request.Body);
        return sb.ToString();
    }

    private static string Redact(string header)
    {
        const string prefix = "Authorization:";
        return header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? prefix + " <redacted>"
            : header;
    }
}
