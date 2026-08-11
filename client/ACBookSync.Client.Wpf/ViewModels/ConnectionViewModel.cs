using ACBookSync.Client.Desktop.Api;
using ACBookSync.Client.Desktop.Context;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ACBookSync.Client.Desktop.ViewModels;

public partial class ConnectionViewModel : ObservableObject
{
    private readonly ClientContext context;

    [ObservableProperty]
    private string serverUrl;

    [ObservableProperty]
    private string adminToken;

    [ObservableProperty]
    private string statusMessage = "";

    [ObservableProperty]
    private bool isStatusError;

    [ObservableProperty]
    private bool isBusy;

    public ConnectionViewModel(ClientContext context)
    {
        this.context = context;
        serverUrl = context.Settings.ServerUrl;
        adminToken = context.Settings.AdminToken;
    }

    /// <summary>Se le impostazioni salvate sono già valorizzate, prova a riconnettersi subito all'avvio.</summary>
    public async Task TryAutoConnectAsync()
    {
        if (!string.IsNullOrWhiteSpace(context.Settings.ServerUrl) && !string.IsNullOrWhiteSpace(context.Settings.AdminToken))
        {
            await TestConnectionAsync();
        }
    }

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        var url = ServerUrl.Trim();
        var token = AdminToken.Trim();

        if (string.IsNullOrEmpty(url))
        {
            SetStatus("Inserisci l'URL del server", error: true);
            return;
        }

        IsBusy = true;
        SetStatus("Verifica in corso...", error: false);

        var candidate = new AcBookSyncApiClient(url, token);
        try
        {
            if (!await candidate.CheckHealthAsync())
            {
                SetStatus("Server irraggiungibile: controlla l'URL", error: true);
                candidate.Dispose();
                return;
            }

            if (string.IsNullOrEmpty(token))
            {
                SetStatus("Server raggiungibile. Inserisci un admin token per completare il test", error: true);
                candidate.Dispose();
                return;
            }

            await candidate.ListDevicesAsync();

            context.SetConnected(candidate, url, token);
            SetStatus("Connesso", error: false);
        }
        catch (ApiClientException ex) when (ex.Kind == ApiErrorKind.Unauthorized)
        {
            SetStatus("Token non valido, revocato o non admin", error: true);
            candidate.Dispose();
        }
        catch (ApiClientException ex)
        {
            SetStatus($"Errore di connessione: {ex.Message}", error: true);
            candidate.Dispose();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SetStatus(string message, bool error)
    {
        StatusMessage = message;
        IsStatusError = error;
    }
}
