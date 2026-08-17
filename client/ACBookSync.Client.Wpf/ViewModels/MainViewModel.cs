using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using ACBookSync.Client.Desktop.Context;
using ACBookSync.Client.Desktop.Resources;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wpf.Ui.Controls;

namespace ACBookSync.Client.Desktop.ViewModels;

public partial class MainViewModel : ObservableObject
{
    public ClientContext Context { get; } = new();

    public ConnectionViewModel ConnectionViewModel { get; }

    public DevicesViewModel DevicesViewModel { get; }

    public BookmarksViewModel BookmarksViewModel { get; }

    public ImportViewModel ImportViewModel { get; }

    public ConflictsViewModel ConflictsViewModel { get; }

    public ObservableCollection<NavItem> NavItems { get; }

    [ObservableProperty]
    private NavItem selectedNav;

    /// <summary>Codice a due lettere della lingua attiva in questo avvio del processo (es. "en"/"it").</summary>
    public string CurrentLanguageCode => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    public MainViewModel()
    {
        ConnectionViewModel = new ConnectionViewModel(Context);
        DevicesViewModel = new DevicesViewModel(Context);
        BookmarksViewModel = new BookmarksViewModel(Context);
        ImportViewModel = new ImportViewModel(Context, BookmarksViewModel);
        ConflictsViewModel = new ConflictsViewModel(Context);

        NavItems =
        [
            new NavItem(Strings.Get("NavConnection"), SymbolRegular.PlugConnected24, ConnectionViewModel),
            new NavItem(Strings.Get("NavDevices"), SymbolRegular.Desktop24, DevicesViewModel),
            new NavItem(Strings.Get("NavBookmarks"), SymbolRegular.Bookmark24, BookmarksViewModel),
            new NavItem(Strings.Get("NavImported"), SymbolRegular.ArrowImport24, ImportViewModel),
            new NavItem(Strings.Get("NavConflicts"), SymbolRegular.Warning24, ConflictsViewModel),
        ];

        selectedNav = NavItems[0];
    }

    public async Task InitializeAsync() => await ConnectionViewModel.TryAutoConnectAsync();

    /// <summary>Salva la lingua scelta e riavvia il processo: la cultura si applica una sola volta
    /// all'avvio (App.xaml.cs), non esiste un percorso di aggiornamento "a caldo" della UI già costruita.</summary>
    [RelayCommand]
    private void SwitchLanguage(string code)
    {
        if (code == CurrentLanguageCode)
        {
            return;
        }

        Context.Settings.Language = code;
        Context.Settings.Save();

        Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true });
        Application.Current.Shutdown();
    }
}
