using System.Collections.ObjectModel;
using ACBookSync.Client.Desktop.Api;
using ACBookSync.Client.Desktop.Context;
using ACBookSync.Client.Desktop.Dialogs;
using ACBookSync.Client.Desktop.Resources;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ACBookSync.Client.Desktop.ViewModels;

public partial class DevicesViewModel : ObservableObject
{
    private readonly ClientContext context;

    public ObservableCollection<DeviceRowViewModel> Devices { get; } = [];

    [ObservableProperty]
    private DeviceRowViewModel? selectedDevice;

    [ObservableProperty]
    private string statusMessage = "";

    public DevicesViewModel(ClientContext context)
    {
        this.context = context;
        context.ConnectionChanged += () => _ = LoadDevicesAsync();
    }

    [RelayCommand]
    private async Task LoadDevicesAsync()
    {
        if (context.Client is not { } client)
        {
            return;
        }

        try
        {
            var devices = await client.ListDevicesAsync();
            Devices.Clear();
            foreach (var device in devices)
            {
                Devices.Add(new DeviceRowViewModel(device));
            }
            StatusMessage = Strings.Format("DevicesCountFormat", devices.Count);
        }
        catch (ApiClientException ex)
        {
            StatusMessage = Strings.Format("GenericErrorFormat", ex.Message);
        }
    }

    [RelayCommand]
    private async Task CreateDeviceAsync()
    {
        if (context.Client is not { } client)
        {
            return;
        }

        var name = DialogService.ShowTextInput(Strings.Get("NewDeviceDialogTitle"), Strings.Get("NewDeviceNameLabel"));
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        try
        {
            var created = await client.CreateDeviceAsync(name);
            DialogService.ShowTokenOnce(
                Strings.Get("DeviceCreatedDialogTitle"),
                Strings.Format("TokenForDeviceFormat", created.Name),
                created.Token);
            await LoadDevicesAsync();
        }
        catch (ApiClientException ex)
        {
            DialogService.ShowError(ex.Message);
        }
    }

    [RelayCommand]
    private async Task RevokeSelectedAsync()
    {
        if (context.Client is not { } client || SelectedDevice is not { } row)
        {
            return;
        }

        if (!DialogService.Confirm(Strings.Format("RevokeConfirmFormat", row.Name)))
        {
            return;
        }

        try
        {
            await client.RevokeDeviceAsync(row.Id);
            await LoadDevicesAsync();
        }
        catch (ApiClientException ex)
        {
            DialogService.ShowError(ex.Message);
        }
    }

    [RelayCommand]
    private async Task RotateSelectedTokenAsync()
    {
        if (context.Client is not { } client || SelectedDevice is not { } row)
        {
            return;
        }

        // Un solo device admin esiste per costruzione (DbInitializer/CreateDeviceAsync non ne
        // creano mai un secondo): rigenerare la riga admin equivale sempre a rigenerare il
        // token con cui questo stesso client è connesso in questo momento.
        var isSelf = row.IsAdmin;

        if (!DialogService.Confirm(Strings.Format("RotateConfirmFormat", row.Name)))
        {
            return;
        }

        try
        {
            var newToken = await client.RotateDeviceTokenAsync(row.Id);

            if (isSelf)
            {
                context.UpdateToken(newToken);
            }

            DialogService.ShowTokenOnce(Strings.Get("TokenRotatedDialogTitle"), Strings.Format("NewTokenForDeviceFormat", row.Name), newToken);
            await LoadDevicesAsync();
        }
        catch (ApiClientException ex)
        {
            DialogService.ShowError(ex.Message);
        }
    }
}
