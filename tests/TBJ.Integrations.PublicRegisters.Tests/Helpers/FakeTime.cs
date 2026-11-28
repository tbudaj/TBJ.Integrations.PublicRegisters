namespace TBJ.Integrations.PublicRegisters.Tests.Helpers;

/// <summary>Deterministic <see cref="TimeProvider"/> for budget/throttle tests.</summary>
internal sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _now = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;

    public void Set(DateTimeOffset value) => _now = value;
}
