using System.Windows;
using Wpf.Ui.Appearance;

namespace ACBookSync.Client.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Tema scuro forzato a prescindere dal tema di sistema, applicato prima di mostrare la
        // finestra principale.
        ApplicationThemeManager.Apply(ApplicationTheme.Dark);

        new MainWindow().Show();
    }
}
