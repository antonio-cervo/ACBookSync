namespace ACBookSync.Core.Abstractions;

/// <summary>Implementazione reale di <see cref="IClock"/>, usata a runtime (non nei test).</summary>
public class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
