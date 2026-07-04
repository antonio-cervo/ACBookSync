namespace ACBookSync.Core.Abstractions;

/// <summary>
/// Astrae l'orologio di sistema: permette timestamp deterministici nei test
/// e garantisce che tutti i timestamp autoritativi vengano dal server.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
