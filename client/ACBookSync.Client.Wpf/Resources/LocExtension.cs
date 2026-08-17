using System.Windows.Markup;

namespace ACBookSync.Client.Desktop.Resources;

/// <summary>
/// Markup extension XAML per le stringhe localizzate: {loc:Loc SomeKey}. Risolta una volta sola
/// alla costruzione di ogni view — sufficiente perché la cultura del processo è fissa per tutta
/// la sua durata (cambiare lingua riavvia l'app, vedi MainViewModel.SwitchLanguageCommand).
/// </summary>
[MarkupExtensionReturnType(typeof(string))]
public class LocExtension(string key) : MarkupExtension
{
    public string Key { get; set; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) => Strings.Get(Key);
}
