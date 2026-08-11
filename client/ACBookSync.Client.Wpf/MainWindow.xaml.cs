using ACBookSync.Client.Desktop.ViewModels;
using Wpf.Ui.Controls;

namespace ACBookSync.Client.Desktop;

public partial class MainWindow : FluentWindow
{
    private readonly MainViewModel viewModel = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.InitializeAsync();
    }
}
