using System.Reflection;
using ACBookSync.Client.WinForms.Context;
using ACBookSync.Client.WinForms.Views;

namespace ACBookSync.Client.WinForms;

public class MainForm : Form
{
    private readonly ClientContext context = new();
    private readonly ConnectionPanel connectionPanel;

    public MainForm()
    {
        Text = "ACBookSync — Amministrazione";
        Width = 900;
        Height = 650;
        StartPosition = FormStartPosition.CenterScreen;
        Icon = LoadEmbeddedIcon();

        connectionPanel = new ConnectionPanel(context) { Dock = DockStyle.Fill };
        var devicesPanel = new DevicesPanel(context) { Dock = DockStyle.Fill };
        var bookmarksPanel = new BookmarksPanel(context) { Dock = DockStyle.Fill };
        var importPanel = new ImportPanel(context, bookmarksPanel) { Dock = DockStyle.Fill };
        var conflictsPanel = new ConflictsPanel(context) { Dock = DockStyle.Fill };

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(new TabPage("Connessione") { Controls = { connectionPanel } });
        tabs.TabPages.Add(new TabPage("Device") { Controls = { devicesPanel } });
        tabs.TabPages.Add(new TabPage("Preferiti") { Controls = { bookmarksPanel } });
        tabs.TabPages.Add(new TabPage("Importati") { Controls = { importPanel } });
        tabs.TabPages.Add(new TabPage("Conflitti") { Controls = { conflictsPanel } });

        Controls.Add(tabs);

        Load += async (_, _) => await connectionPanel.TryAutoConnectAsync();
    }

    private static Icon? LoadEmbeddedIcon()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("AcBookSyncIcon.ico");
        return stream is null ? null : new Icon(stream);
    }
}
