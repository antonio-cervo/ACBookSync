using ACBookSync.Client.Desktop.Api;
using ACBookSync.Client.Desktop.Resources;

namespace ACBookSync.Client.Desktop.ViewModels;

/// <summary>Riga sola-lettura per la lista device, già formattata per la UI.</summary>
public class DeviceRowViewModel(DeviceInfo info)
{
    public Guid Id { get; } = info.Id;

    public string Name { get; } = info.Name;

    public bool IsAdmin { get; } = info.IsAdmin;

    public string CreatedAtDisplay { get; } = Strings.Format("DeviceCreatedFormat", info.CreatedAt.LocalDateTime.ToString("g"));

    public string LastSyncAt { get; } = info.LastSyncAt?.LocalDateTime.ToString("g") ?? Strings.Get("DeviceLastSyncNever");

    public string Status { get; } =
        info.IsRevoked ? Strings.Get("DeviceStatusRevoked") : info.IsAdmin ? Strings.Get("DeviceStatusAdmin") : Strings.Get("DeviceStatusActive");
}
