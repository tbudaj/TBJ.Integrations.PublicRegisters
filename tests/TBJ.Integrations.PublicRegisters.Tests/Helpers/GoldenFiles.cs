using System.Text;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests.Helpers;

/// <summary>
/// Golden-file helper: reads expected request/response payloads from
/// <c>Golden/{source}/{kind}/</c>. Regenerate with <c>TBJ_UPDATE_GOLDEN=1</c>
/// only for an intended contract change.
/// </summary>
internal static class GoldenFiles
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "Golden");

    internal static bool UpdateEnabled
        => string.Equals(Environment.GetEnvironmentVariable("TBJ_UPDATE_GOLDEN"), "1", StringComparison.Ordinal);

    /// <summary>Reads a golden file; in update mode writes <paramref name="actual"/> instead and returns it.</summary>
    internal static string ReadOrUpdate(string source, string kind, string name, string actual)
    {
        var path = PathFor(source, kind, name);
        if (UpdateEnabled)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, actual, new UTF8Encoding(false));
            return actual;
        }

        Assert.True(File.Exists(path), $"Missing golden file: {path}");
        return File.ReadAllText(path);
    }

    /// <summary>Reads a golden file as bytes (MTOM/binary payloads).</summary>
    internal static byte[] ReadBytes(string source, string kind, string name)
    {
        var path = PathFor(source, kind, name);
        Assert.True(File.Exists(path), $"Missing golden file: {path}");
        return File.ReadAllBytes(path);
    }

    /// <summary>Reads a golden file as text.</summary>
    internal static string Read(string source, string kind, string name)
    {
        var path = PathFor(source, kind, name);
        Assert.True(File.Exists(path), $"Missing golden file: {path}");
        return File.ReadAllText(path);
    }

    private static string PathFor(string source, string kind, string name)
        => Path.Combine(Root, source, kind, name);
}
