namespace ACBookSync.Core.Entities;

/// <summary>
/// Device registrato (browser o client WinForms). Il token in chiaro non viene mai
/// persistito: solo il suo hash SHA-256.
/// </summary>
public class Device
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastSyncAt { get; set; }

    public bool IsRevoked { get; set; }

    /// <summary>Distingue il token admin (gestione device, manutenzione) da un device normale.</summary>
    public bool IsAdmin { get; set; }
}
