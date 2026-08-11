using System.Windows;
using System.Windows.Input;

namespace ACBookSync.Client.Desktop.Dialogs;

/// <summary>Piccola finestra di dialogo per un singolo input di testo: non serve un progetto a parte per questo.</summary>
public partial class TextInputDialog : Window
{
    public string? Result { get; private set; }

    public TextInputDialog(string title, string label)
    {
        InitializeComponent();
        Title = title;
        LabelText.Text = label;
        Loaded += (_, _) => InputBox.Focus();
    }

    /// <summary>Mostra il dialogo modale; ritorna il testo inserito (trimmato) o null se annullato/vuoto.</summary>
    public static string? Show(Window owner, string title, string label)
    {
        var dialog = new TextInputDialog(title, label) { Owner = owner };
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }

    private void InputBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Accept();
        }
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => Accept();

    private void Accept()
    {
        Result = InputBox.Text.Trim();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
