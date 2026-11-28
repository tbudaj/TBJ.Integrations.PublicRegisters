namespace TBJ.Integrations.PublicRegisters.Diagnostics;

/// <summary>
/// Registry of live request budgets feeding the
/// <c>publicregisters.budget.remaining</c> observable gauge. Budget instances
/// self-register on construction; <see cref="Reset"/> exists for test isolation
/// (tests run sequentially).
/// </summary>
internal static class PublicRegistersBudgets
{
    private static readonly object Gate = new();
    private static readonly List<IBudgetSnapshotSource> Sources = [];

    static PublicRegistersBudgets()
        => PublicRegistersMetrics.BudgetRemainingProvider = Snapshots;

    /// <summary>Registers a budget instance.</summary>
    internal static void Register(IBudgetSnapshotSource source)
    {
        lock (Gate)
        {
            Sources.Add(source);
        }
    }

    /// <summary>Removes all registrations (test isolation).</summary>
    internal static void Reset()
    {
        lock (Gate)
        {
            Sources.Clear();
        }
    }

    private static IEnumerable<PublicRegistersMetrics.BudgetSnapshot> Snapshots()
    {
        lock (Gate)
        {
            return Sources.SelectMany(s => s.GetSnapshots()).ToList();
        }
    }
}

/// <summary>A budget that can report remaining requests per window for metrics.</summary>
internal interface IBudgetSnapshotSource
{
    /// <summary>Current remaining-request snapshots.</summary>
    IEnumerable<PublicRegistersMetrics.BudgetSnapshot> GetSnapshots();
}
