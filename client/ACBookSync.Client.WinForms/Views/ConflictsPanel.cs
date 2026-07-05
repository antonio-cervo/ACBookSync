using ACBookSync.Client.WinForms.Api;
using ACBookSync.Client.WinForms.Context;

namespace ACBookSync.Client.WinForms.Views;

/// <summary>Sola lettura: mostra il log dei conflitti già risolti automaticamente dal server (last-write-wins).</summary>
public class ConflictsPanel : UserControl
{
    private readonly ClientContext context;
    private readonly DataGridView grid;
    private readonly Label statusLabel;

    public ConflictsPanel(ClientContext context)
    {
        this.context = context;
        context.ConnectionChanged += () => _ = LoadConflictsAsync();

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8) };
        var refreshButton = new Button { Text = "Aggiorna", AutoSize = true };
        refreshButton.Click += (_, _) => _ = LoadConflictsAsync();
        toolbar.Controls.Add(refreshButton);

        statusLabel = new Label { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 0, 8, 8) };

        grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoGenerateColumns = false,
            ReadOnly = true,
            AllowUserToAddRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        };
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "NodeGuid", HeaderText = "Nodo", DataPropertyName = "NodeGuid", FillWeight = 30 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ConflictType", HeaderText = "Tipo", DataPropertyName = "ConflictType", FillWeight = 15 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "CompetingParentGuidA", HeaderText = "Parent A", DataPropertyName = "CompetingParentGuidA", FillWeight = 20 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "CompetingParentGuidB", HeaderText = "Parent B", DataPropertyName = "CompetingParentGuidB", FillWeight = 20 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "WinningParentGuid", HeaderText = "Vincitore", DataPropertyName = "WinningParentGuid", FillWeight = 20 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "DetectedAt", HeaderText = "Rilevato", DataPropertyName = "DetectedAt", FillWeight = 20 });

        Controls.Add(grid);
        Controls.Add(statusLabel);
        Controls.Add(toolbar);
    }

    private async Task LoadConflictsAsync()
    {
        if (context.Client is not { } client)
        {
            return;
        }

        try
        {
            var conflicts = await client.GetConflictsAsync();
            grid.DataSource = conflicts
                .Select(c => new
                {
                    c.NodeGuid,
                    c.ConflictType,
                    c.CompetingParentGuidA,
                    c.CompetingParentGuidB,
                    c.WinningParentGuid,
                    DetectedAt = c.DetectedAt.LocalDateTime.ToString("g"),
                })
                .ToList();
            statusLabel.Text = $"{conflicts.Count} conflitti registrati.";
        }
        catch (ApiClientException ex)
        {
            statusLabel.Text = $"Errore: {ex.Message}";
        }
    }
}
