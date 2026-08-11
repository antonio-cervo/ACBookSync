using CommunityToolkit.Mvvm.ComponentModel;
using Wpf.Ui.Controls;

namespace ACBookSync.Client.Desktop.ViewModels;

/// <summary>Una voce della sidebar di navigazione: nome, icona Fluent e il view model della sezione che rappresenta.</summary>
public partial class NavItem(string title, SymbolRegular icon, ObservableObject viewModel) : ObservableObject
{
    public string Title { get; } = title;

    public SymbolRegular Icon { get; } = icon;

    public ObservableObject ViewModel { get; } = viewModel;
}
