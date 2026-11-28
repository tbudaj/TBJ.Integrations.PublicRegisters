using Microsoft.Extensions.Options;
using TBJ.Integrations.PublicRegisters.Diagnostics;
using TBJ.Integrations.PublicRegisters.Internal;

namespace TBJ.Integrations.PublicRegisters.VatWhitelist;

/// <summary>
/// Local daily budget of MF whitelist <em>search</em> queries, reset at
/// midnight Europe/Warsaw. The production API allows roughly 100 search
/// queries per day per IP address; check and WL2 status calls do not count.
/// </summary>
internal sealed class VatWhitelistRequestBudget : IBudgetSnapshotSource
{
    private readonly IOptionsMonitor<VatWhitelistOptions> _options;
    private readonly TimeProvider _time;
    private readonly object _gate = new();
    private int _count;
    private DateOnly _windowDate;

    public VatWhitelistRequestBudget(
        IOptionsMonitor<VatWhitelistOptions> options, TimeProvider timeProvider)
    {
        _options = options;
        _time = timeProvider;
        _windowDate = RegistryTimeZones.Today(timeProvider);
        PublicRegistersBudgets.Register(this);
    }

    /// <summary>Tries to consume one search query; false when today's budget is exhausted.</summary>
    internal bool TryConsume()
    {
        lock (_gate)
        {
            var today = RegistryTimeZones.Today(_time);
            if (today != _windowDate)
            {
                _windowDate = today;
                _count = 0;
            }

            var limit = _options.CurrentValue.SearchRequestsPerDay;
            if (limit <= 0 || _count >= limit)
            {
                return false;
            }

            _count++;
            return true;
        }
    }

    /// <inheritdoc />
    public IEnumerable<PublicRegistersMetrics.BudgetSnapshot> GetSnapshots()
    {
        var limit = _options.CurrentValue.SearchRequestsPerDay;
        int remaining;
        lock (_gate)
        {
            var today = RegistryTimeZones.Today(_time);
            var used = today == _windowDate ? _count : 0;
            remaining = Math.Max(0, limit - used);
        }

        yield return new PublicRegistersMetrics.BudgetSnapshot(
            remaining, PublicRegistersMetrics.Sources.VatWhitelist, "1d");
    }
}
