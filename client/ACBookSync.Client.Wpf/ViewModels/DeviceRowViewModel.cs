using ACBookSync.Client.Desktop.Api;

namespace ACBookSync.Client.Desktop.ViewModels;

/// <summary>Riga sola-lettura per la lista device, già formattata per la UI.</summary>
public class DeviceRowViewModel(DeviceInfo info)
{
    public Guid Id { get; } = info.Id;

    public string Name { get; } = info.Name;

    public bool IsAdmin { get; } = info.IsAdmin;

    public string CreatedAt { get; } = info.CreatedAt.LocalDateTime.ToString("g");

    public string LastSyncAt { get; } = info.LastSyncAt?.LocalDateTime.ToString("g") ?? "mai";

    public string Status { get; } = info.IsRevoked ? "revocato" : info.IsAdmin ? "admin" : "attivo";
}
