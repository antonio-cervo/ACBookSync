using System.Windows;

namespace ACBookSync.Client.Desktop.Dialogs;

/// <summary>Mostra un token una tantum (es. dopo la creazione o rigenerazione di un device) con un pulsante per copiarlo.</summary>
public partial class TokenDisplayDialog : Window
{
    public TokenDisplayDialog(string title, string message, string token)
    {
        InitializeComponent();
        Title = title;
        MessageText.Text = message;
        TokenBox.Text = token;
    }

    public static void Show(Window owner, string title, string message, string token)
    {
        new TokenDisplayDialog(title, message, token) { Owner = owner }.ShowDialog();
    }

    private void Copy_Click(object sender, RoutedEventArgs e) => Clipboard.SetText(TokenBox.Text);

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
