using TBJ.Integrations.PublicRegisters.Results;
using Xunit;

namespace TBJ.Integrations.PublicRegisters.Tests;

public sealed class RegistryResultTests
{
    [Fact]
    public void Match_FoldsAllOutcomes()
    {
        RegistryResult<string> found = new RegistryResult<string>.Found("v");
        RegistryResult<string> notFound = RegistryResult<string>.NotFound.Instance;
        RegistryResult<string> failed = new RegistryResult<string>.Failed(
            new RegistryError(RegistryErrorKind.Timeout, "timeout"));

        Assert.Equal("F:v", found.Match(v => $"F:{v}", () => "NF", e => $"E:{e.Code}"));
        Assert.Equal("NF", notFound.Match(v => $"F:{v}", () => "NF", e => $"E:{e.Code}"));
        Assert.Equal("E:timeout", failed.Match(v => $"F:{v}", () => "NF", e => $"E:{e.Code}"));
    }

    [Fact]
    public void Flags_And_TryGetValue()
    {
        RegistryResult<int> found = new RegistryResult<int>.Found(42);
        Assert.True(found.IsFound);
        Assert.True(found.TryGetValue(out var v));
        Assert.Equal(42, v);

        RegistryResult<int> notFound = RegistryResult<int>.NotFound.Instance;
        Assert.True(notFound.IsNotFound);
        Assert.False(notFound.TryGetValue(out _));

        RegistryResult<int> failed = new RegistryResult<int>.Failed(
            new RegistryError(RegistryErrorKind.Network, "network_error"));
        Assert.True(failed.IsFailed);
        Assert.Equal(RegistryErrorKind.Network, ((RegistryResult<int>.Failed)failed).Error.Kind);
    }

    [Fact]
    public void RegistryResult_IsClosedToThreeSubtypes()
    {
        // The private ctor prevents consumer subtypes — verified by design;
        // here we assert the nested types are the only concrete ones.
        Assert.Equal(3, typeof(RegistryResult<>).GetNestedTypes(
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Length);
    }
}
