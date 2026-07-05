namespace ACBookSync.Client.WinForms.Views;

/// <summary>Piccole finestre di dialogo riusabili: non serve un progetto a parte per un input di testo o un token da mostrare una volta.</summary>
public static class Dialogs
{
    public static string? ShowTextInput(IWin32Window owner, string title, string label)
    {
        using var form = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ClientSize = new Size(360, 120),
        };

        var labelControl = new Label { Text = label, AutoSize = true, Location = new Point(12, 12) };
        var textBox = new TextBox { Location = new Point(12, 36), Width = 336 };
        var okButton = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(192, 70) };
        var cancelButton = new Button { Text = "Annulla", DialogResult = DialogResult.Cancel, Location = new Point(273, 70) };

        form.Controls.AddRange([labelControl, textBox, okButton, cancelButton]);
        form.AcceptButton = okButton;
        form.CancelButton = cancelButton;

        return form.ShowDialog(owner) == DialogResult.OK ? textBox.Text.Trim() : null;
    }

    public static void ShowTokenOnce(IWin32Window owner, string title, string message, string token)
    {
        using var form = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ClientSize = new Size(440, 160),
        };

        var messageLabel = new Label { Text = message, AutoSize = true, Location = new Point(12, 12), MaximumSize = new Size(410, 0) };
        var tokenBox = new TextBox
        {
            Text = token,
            ReadOnly = true,
            Location = new Point(12, 60),
            Width = 410,
            Font = new Font(FontFamily.GenericMonospace, 9),
        };
        var okButton = new Button { Text = "Chiudi", DialogResult = DialogResult.OK, Location = new Point(347, 100) };

        form.Controls.AddRange([messageLabel, tokenBox, okButton]);
        form.AcceptButton = okButton;

        form.ShowDialog(owner);
    }

    public static bool Confirm(IWin32Window owner, string message) =>
        MessageBox.Show(owner, message, "Conferma", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;

    public static void ShowError(IWin32Window owner, string message) =>
        MessageBox.Show(owner, message, "Errore", MessageBoxButtons.OK, MessageBoxIcon.Error);
}
