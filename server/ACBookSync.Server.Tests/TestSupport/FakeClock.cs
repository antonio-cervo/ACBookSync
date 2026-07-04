using ACBookSync.Core.Abstractions;

namespace ACBookSync.Server.Tests.TestSupport;

/// <summary>Orologio controllabile dai test, per timestamp deterministici e per simulare il passare del tempo.</summary>
public class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public void Advance(TimeSpan duration) => UtcNow += duration;
}
