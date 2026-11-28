using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace TBJ.Integrations.PublicRegisters.Tests.Helpers;

/// <summary>Null logger factory (avoids pulling a logging provider into tests).</summary>
internal sealed class NullLoggerFactory : ILoggerFactory
{
    public void AddProvider(ILoggerProvider provider)
    {
    }

    public ILogger CreateLogger(string categoryName) => NullLogger.Instance;

    public void Dispose()
    {
    }
}
