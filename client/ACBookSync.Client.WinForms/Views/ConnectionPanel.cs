using ACBookSync.Client.WinForms.Api;
using ACBookSync.Client.WinForms.Context;

namespace ACBookSync.Client.WinForms.Views;

public class ConnectionPanel : UserControl
{
    private readonly ClientContext context;
    private readonly TextBox serverUrlBox;
    private readonly TextBox adminTokenBox;
    private readonly Button testButton;
    private readonly Label statusLabel;

    public ConnectionPanel(ClientContext context)
    {
        this.context = context;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Padding = new Padding(12),
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        layout.Controls.Add(new Label { Text = "URL del server", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        serverUrlBox = new TextBox { Dock = DockStyle.Fill, Text = context.Settings.ServerUrl };
        layout.Controls.Add(serverUrlBox, 1, 0);

        layout.Controls.Add(new Label { Text = "Admin token", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        adminTokenBox = new TextBox { Dock = DockStyle.Fill, Text = context.Settings.AdminToken, UseSystemPasswordChar = true };
        layout.Controls.Add(adminTokenBox, 1, 1);

        testButton = new Button { Text = "Testa connessione", AutoSize = true };
        testButton.Click += (_, _) => _ = TestConnectionAsync();
        layout.Controls.Add(testButton, 1, 2);

        statusLabel = new Label { AutoSize = true, Dock = DockStyle.Fill };
        layout.Controls.Add(statusLabel, 1, 3);

        Controls.Add(layout);
    }

    /// <summary>Se le impostazioni salvate sono già valorizzate, prova a riconnettersi subito all'avvio.</summary>
    public async Task TryAutoConnectAsync()
    {
        if (!string.IsNullOrWhiteSpace(context.Settings.ServerUrl) && !string.IsNullOrWhiteSpace(context.Settings.AdminToken))
        {
            await TestConnectionAsync();
        }
    }

    private async Task TestConnectionAsync()
    {
        var serverUrl = serverUrlBox.Text.Trim();
        var adminToken = adminTokenBox.Text.Trim();

        if (string.IsNullOrEmpty(serverUrl))
        {
            SetStatus("Inserisci l'URL del server", Color.DarkRed);
            return;
        }

        testButton.Enabled = false;
        SetStatus("Verifica in corso...", SystemColors.ControlText);

        var candidate = new AcBookSyncApiClient(serverUrl, adminToken);
        try
        {
            if (!await candidate.CheckHealthAsync())
            {
                SetStatus("Server irraggiungibile: controlla l'URL", Color.DarkRed);
                candidate.Dispose();
                return;
            }

            if (string.IsNullOrEmpty(adminToken))
            {
                SetStatus("Server raggiungibile. Inserisci un admin token per completare il test", Color.DarkRed);
                candidate.Dispose();
                return;
            }

            await candidate.ListDevicesAsync();

            context.SetConnected(candidate, serverUrl, adminToken);
            SetStatus("Connesso", Color.DarkGreen);
        }
        catch (ApiClientException ex) when (ex.Kind == ApiErrorKind.Unauthorized)
        {
            SetStatus("Token non valido, revocato o non admin", Color.DarkRed);
            candidate.Dispose();
        }
        catch (ApiClientException ex)
        {
            SetStatus($"Errore di connessione: {ex.Message}", Color.DarkRed);
            candidate.Dispose();
        }
        finally
        {
            testButton.Enabled = true;
        }
    }

    private void SetStatus(string message, Color color)
    {
        statusLabel.Text = message;
        statusLabel.ForeColor = color;
    }
}
