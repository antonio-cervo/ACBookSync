using System.Windows;

namespace ACBookSync.Client.Desktop.Dialogs;

/// <summary>
/// Helper per i dialoghi più semplici (conferma/errore/input/token): stesso pattern di
/// ACMyPass.Wpf. Nome "DialogService" (non "Dialogs") per evitare l'ambiguità fra il tipo e il
/// namespace omonimo <see cref="ACBookSync.Client.Desktop.Dialogs"/> quando entrambi sono in scope.
/// </summary>
public static class DialogService
{
    public static bool Confirm(string message, string title = "Conferma") =>
        MessageBox.Show(Application.Current.MainWindow, message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;

    public static void ShowError(string message) =>
        MessageBox.Show(Application.Current.MainWindow, message, "Errore", MessageBoxButton.OK, MessageBoxImage.Error);

    public static string? ShowTextInput(string title, string label) =>
        TextInputDialog.Show(Application.Current.MainWindow, title, label);

    public static void ShowTokenOnce(string title, string message, string token) =>
        TokenDisplayDialog.Show(Application.Current.MainWindow, title, message, token);
}
