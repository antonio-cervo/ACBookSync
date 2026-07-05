using ACBookSync.Client.WinForms.Api;
using ACBookSync.Client.WinForms.Context;

namespace ACBookSync.Client.WinForms.Views;

public class DevicesPanel : UserControl
{
    private readonly ClientContext context;
    private readonly DataGridView grid;
    private readonly Label statusLabel;

    public DevicesPanel(ClientContext context)
    {
        this.context = context;
        context.ConnectionChanged += () => _ = LoadDevicesAsync();

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8) };

        var newButton = new Button { Text = "Nuovo device", AutoSize = true };
        newButton.Click += (_, _) => _ = CreateDeviceAsync();

        var revokeButton = new Button { Text = "Revoca selezionato", AutoSize = true };
        revokeButton.Click += (_, _) => _ = RevokeSelectedAsync();

        var refreshButton = new Button { Text = "Aggiorna", AutoSize = true };
        refreshButton.Click += (_, _) => _ = LoadDevicesAsync();

        var rotateButton = new Button { Text = "Rigenera token selezionato", AutoSize = true };
        rotateButton.Click += (_, _) => _ = RotateSelectedTokenAsync();

        toolbar.Controls.AddRange([newButton, revokeButton, refreshButton, rotateButton]);

        statusLabel = new Label { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 0, 8, 8) };

        grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoGenerateColumns = false,
            ReadOnly = true,
            AllowUserToAddRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
        };
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Nome", DataPropertyName = "Name", FillWeight = 30 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "CreatedAt", HeaderText = "Creato", DataPropertyName = "CreatedAt", FillWeight = 25 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "LastSyncAt", HeaderText = "Ultimo sync", DataPropertyName = "LastSyncAt", FillWeight = 25 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Stato", DataPropertyName = "Status", FillWeight = 20 });

        Controls.Add(grid);
        Controls.Add(statusLabel);
        Controls.Add(toolbar);
    }

    private async Task LoadDevicesAsync()
    {
        if (context.Client is not { } client)
        {
            return;
        }

        try
        {
            var devices = await client.ListDevicesAsync();
            grid.DataSource = devices
                .Select(d => new
                {
                    d.Id,
                    d.Name,
                    d.IsAdmin,
                    CreatedAt = d.CreatedAt.LocalDateTime.ToString("g"),
                    LastSyncAt = d.LastSyncAt?.LocalDateTime.ToString("g") ?? "mai",
                    Status = d.IsRevoked ? "revocato" : d.IsAdmin ? "admin" : "attivo",
                })
                .ToList();
            statusLabel.Text = $"{devices.Count} device totali.";
        }
        catch (ApiClientException ex)
        {
            statusLabel.Text = $"Errore: {ex.Message}";
        }
    }

    private async Task CreateDeviceAsync()
    {
        if (context.Client is not { } client)
        {
            return;
        }

        var name = Dialogs.ShowTextInput(FindForm()!, "Nuovo device", "Nome device (es. laptop-lavoro-chrome):");
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        try
        {
            var created = await client.CreateDeviceAsync(name);
            Dialogs.ShowTokenOnce(
                FindForm()!,
                "Device creato",
                $"Token per \"{created.Name}\" (salvalo ora, non sarà più recuperabile):",
                created.Token);
            await LoadDevicesAsync();
        }
        catch (ApiClientException ex)
        {
            Dialogs.ShowError(FindForm()!, ex.Message);
        }
    }

    private async Task RevokeSelectedAsync()
    {
        if (context.Client is not { } client || grid.CurrentRow is null)
        {
            return;
        }

        var row = (dynamic)grid.CurrentRow.DataBoundItem;
        Guid id = row.Id;
        string name = row.Name;

        if (!Dialogs.Confirm(FindForm()!, $"Revocare l'accesso del device \"{name}\"? Non potrà più sincronizzare finché non gli assegni un nuovo token."))
        {
            return;
        }

        try
        {
            await client.RevokeDeviceAsync(id);
            await LoadDevicesAsync();
        }
        catch (ApiClientException ex)
        {
            Dialogs.ShowError(FindForm()!, ex.Message);
        }
    }

    private async Task RotateSelectedTokenAsync()
    {
        if (context.Client is not { } client || grid.CurrentRow is null)
        {
            return;
        }

        var row = (dynamic)grid.CurrentRow.DataBoundItem;
        Guid id = row.Id;
        string name = row.Name;
        bool isAdmin = row.IsAdmin;

        // Un solo device admin esiste per costruzione (DbInitializer/CreateDeviceAsync non ne
        // creano mai un secondo): rigenerare la riga admin equivale sempre a rigenerare il
        // token con cui questo stesso client è connesso in questo momento.
        var isSelf = isAdmin;

        if (!Dialogs.Confirm(FindForm()!, $"Il token attuale di \"{name}\" smetterà di funzionare immediatamente. Continuare?"))
        {
            return;
        }

        try
        {
            var newToken = await client.RotateDeviceTokenAsync(id);

            if (isSelf)
            {
                context.UpdateToken(newToken);
            }

            Dialogs.ShowTokenOnce(FindForm()!, "Token rigenerato", $"Nuovo token per \"{name}\" (salvalo ora, non sarà più recuperabile):", newToken);
            await LoadDevicesAsync();
        }
        catch (ApiClientException ex)
        {
            Dialogs.ShowError(FindForm()!, ex.Message);
        }
    }
}
