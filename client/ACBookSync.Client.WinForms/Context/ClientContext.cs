using ACBookSync.Client.WinForms.Api;
using ACBookSync.Client.WinForms.Config;

namespace ACBookSync.Client.WinForms.Context;

/// <summary>
/// Stato condiviso tra i pannelli della UI: impostazioni correnti e client HTTP attivo (null
/// finché non c'è stata una connessione riuscita). ConnectionChanged notifica gli altri
/// pannelli quando il client cambia, cosicché possano ricaricare i propri dati.
/// </summary>
public class ClientContext
{
    public ClientSettings Settings { get; private set; } = ClientSettings.Load();

    public AcBookSyncApiClient? Client { get; private set; }

    public event Action? ConnectionChanged;

    public void SetConnected(AcBookSyncApiClient client, string serverUrl, string adminToken)
    {
        Client?.Dispose();
        Client = client;
        Settings.ServerUrl = serverUrl;
        Settings.AdminToken = adminToken;
        Settings.Save();
        ConnectionChanged?.Invoke();
    }

    /// <summary>
    /// Da chiamare dopo una rotazione del token: il client HTTP corrente incapsula il token
    /// vecchio (ormai invalido), va quindi ricreato con lo stesso URL server e il nuovo token.
    /// </summary>
    public void UpdateToken(string newToken)
    {
        Settings.AdminToken = newToken;
        Settings.Save();
        Client?.Dispose();
        Client = new AcBookSyncApiClient(Settings.ServerUrl, newToken);
    }
}
