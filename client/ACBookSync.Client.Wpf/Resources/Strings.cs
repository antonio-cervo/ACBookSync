using System.Globalization;
using System.Resources;

namespace ACBookSync.Client.Desktop.Resources;

/// <summary>
/// Legge le stringhe UI da Strings.resx (inglese, neutro/default) / Strings.it.resx (italiano) via
/// ResourceManager, in base alla CurrentUICulture del thread — impostata una sola volta all'avvio
/// (vedi App.xaml.cs). Wrapper scritto a mano invece della classe "Designer.cs" generata da Visual
/// Studio, così l'intera pipeline di localizzazione compila con "dotnet build" da riga di comando.
/// </summary>
public static class Strings
{
    private static readonly ResourceManager Manager =
        new("ACBookSync.Client.Desktop.Resources.Strings", typeof(Strings).Assembly);

    public static string Get(string key) => Manager.GetString(key, CultureInfo.CurrentUICulture) ?? key;

    public static string Format(string key, params object?[] args) => string.Format(Get(key), args);
}
