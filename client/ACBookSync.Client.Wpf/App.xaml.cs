using System.Globalization;
using System.Windows;
using ACBookSync.Client.Desktop.Config;
using Wpf.Ui.Appearance;

namespace ACBookSync.Client.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Cultura risolta e impostata prima di costruire qualunque view: ogni {loc:Loc} e
        // Strings.Get (inclusi quelli nei costruttori dei ViewModel) deve vederla già corretta.
        var culture = LanguageResolver.ResolveCulture(ClientSettings.Load().Language);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;

        // Tema scuro forzato a prescindere dal tema di sistema, applicato prima di mostrare la
        // finestra principale.
        ApplicationThemeManager.Apply(ApplicationTheme.Dark);

        new MainWindow().Show();
    }
}
