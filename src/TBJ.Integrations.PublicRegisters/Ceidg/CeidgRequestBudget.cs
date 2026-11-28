using Microsoft.Extensions.Options;
using TBJ.Integrations.PublicRegisters.Diagnostics;
using TBJ.Integrations.PublicRegisters.Internal;

namespace TBJ.Integrations.PublicRegisters.Ceidg;

/// <summary>
/// Local sliding-window request budget for CEIDG (two windows: 3 minutes and
/// 1 hour). The API enforces 50 requests/3 min and 1000/hour server-side with a
/// 180-second lockout; defaults stay below the limits.
/// </summary>
internal sealed class CeidgRequestBudget : IBudgetSnapshotSource
{
    private static readonly TimeSpan ShortWindow = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan LongWindow = TimeSpan.FromHours(1);

    private readonly IOptionsMonitor<CeidgOptions> _options;
    private readonly TimeProvider _time;
    private readonly object _gate = new();
    private readonly Queue<DateTimeOffset> _short = new();
    private readonly Queue<DateTimeOffset> _long = new();

    public CeidgRequestBudget(IOptionsMonitor<CeidgOptions> options, TimeProvider timeProvider)
    {
        _options = options;
        _time = timeProvider;
        PublicRegistersBudgets.Register(this);
    }

    /// <summary>Tries to consume one request slot in both windows.</summary>
    internal bool TryConsume()
    {
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            var options = _options.CurrentValue;
            Prune(_short, now, ShortWindow);
            Prune(_long, now, LongWindow);
            if (options.RequestsPer3Minutes > 0 && _short.Count >= options.RequestsPer3Minutes)
            {
                return false;
            }

            if (options.RequestsPerHour > 0 && _long.Count >= options.RequestsPerHour)
            {
                return false;
            }

            _short.Enqueue(now);
            _long.Enqueue(now);
            return true;
        }
    }

    /// <inheritdoc />
    public IEnumerable<PublicRegistersMetrics.BudgetSnapshot> GetSnapshots()
    {
        var options = _options.CurrentValue;
        lock (_gate)
        {
            yield return new PublicRegistersMetrics.BudgetSnapshot(
                Math.Max(0, options.RequestsPer3Minutes - _short.Count),
                PublicRegistersMetrics.Sources.Ceidg, "3m");
            yield return new PublicRegistersMetrics.BudgetSnapshot(
                Math.Max(0, options.RequestsPerHour - _long.Count),
                PublicRegistersMetrics.Sources.Ceidg, "1h");
        }
    }

    private static void Prune(Queue<DateTimeOffset> window, DateTimeOffset now, TimeSpan span)
    {
        var cutoff = now - span;
        while (window.Count > 0 && window.Peek() <= cutoff)
        {
            window.Dequeue();
        }
    }
}
