using System.Collections.ObjectModel;
using ACBookSync.Client.Desktop.Context;
using CommunityToolkit.Mvvm.ComponentModel;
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

    public MainViewModel()
    {
        ConnectionViewModel = new ConnectionViewModel(Context);
        DevicesViewModel = new DevicesViewModel(Context);
        BookmarksViewModel = new BookmarksViewModel(Context);
        ImportViewModel = new ImportViewModel(Context, BookmarksViewModel);
        ConflictsViewModel = new ConflictsViewModel(Context);

        NavItems =
        [
            new NavItem("Connessione", SymbolRegular.PlugConnected24, ConnectionViewModel),
            new NavItem("Device", SymbolRegular.Desktop24, DevicesViewModel),
            new NavItem("Preferiti", SymbolRegular.Bookmark24, BookmarksViewModel),
            new NavItem("Importati", SymbolRegular.ArrowImport24, ImportViewModel),
            new NavItem("Conflitti", SymbolRegular.Warning24, ConflictsViewModel),
        ];

        selectedNav = NavItems[0];
    }

    public async Task InitializeAsync() => await ConnectionViewModel.TryAutoConnectAsync();
}
