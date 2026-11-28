using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace TBJ.Integrations.PublicRegisters.Regon;

/// <summary>
/// Minimal reader for the first MIME part of a <c>multipart/related</c> (MTOM)
/// body: returns the bytes between the first boundary and the next one.
/// Tolerates CRLF/LF line endings and quoted boundary parameters.
/// </summary>
internal static class MtomReader
{
    /// <summary>Extracts the first part body; null when no part is found.</summary>
    internal static byte[]? ReadFirstPart(byte[] body, string boundary)
    {
        var marker = Encoding.ASCII.GetBytes("--" + boundary);
        var start = IndexOf(body, marker, 0);
        if (start < 0)
        {
            return null;
        }

        var contentStart = EndOfPartHeaders(body, start + marker.Length);
        if (contentStart < 0)
        {
            return null;
        }

        var next = IndexOf(body, marker, contentStart);
        if (next < 0)
        {
            return null;
        }

        var contentEnd = next;
        while (contentEnd > contentStart && body[contentEnd - 1] is (byte)'\r' or (byte)'\n')
        {
            contentEnd--;
        }

        return body[contentStart..contentEnd];
    }

    /// <summary>Finds the end of the part headers (first blank line) after the boundary marker.</summary>
    private static int EndOfPartHeaders(byte[] body, int from)
    {
        var i = from;
        // Skip transport padding and the boundary delimiter's own line ending.
        while (i < body.Length && body[i] is (byte)' ' or (byte)'\t')
        {
            i++;
        }

        if (i < body.Length && body[i] == (byte)'\r')
        {
            i++;
        }

        if (i < body.Length && body[i] == (byte)'\n')
        {
            i++;
        }

        // The boundary delimiter line ends with CRLF or LF; headers follow,
        // terminated by an empty line. Scan for the first blank line.
        while (i < body.Length)
        {
            // find end of current line
            var lineEnd = i;
            while (lineEnd < body.Length && body[lineEnd] is not ((byte)'\r' or (byte)'\n'))
            {
                lineEnd++;
            }

            var lineLength = lineEnd - i;
            if (lineLength == 0)
            {
                // blank line found — content starts after its line ending
                var content = lineEnd;
                if (content < body.Length && body[content] == (byte)'\r')
                {
                    content++;
                }

                if (content < body.Length && body[content] == (byte)'\n')
                {
                    content++;
                }

                return content <= body.Length ? content : -1;
            }

            // skip the line ending
            i = lineEnd;
            if (i < body.Length && body[i] == (byte)'\r')
            {
                i++;
            }

            if (i < body.Length && body[i] == (byte)'\n')
            {
                i++;
            }
        }

        return -1;
    }

    private static int IndexOf(byte[] haystack, byte[] needle, int start)
    {
        for (var i = start; i <= haystack.Length - needle.Length; i++)
        {
            var match = true;
            for (var j = 0; j < needle.Length; j++)
            {
                if (haystack[i + j] != needle[j])
                {
                    match = false;
                    break;
                }
            }

            if (match)
            {
                return i;
            }
        }

        return -1;
    }
}
