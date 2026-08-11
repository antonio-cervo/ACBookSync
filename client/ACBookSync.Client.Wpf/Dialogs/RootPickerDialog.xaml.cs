using System.Windows;

namespace ACBookSync.Client.Desktop.Dialogs;

public partial class RootPickerDialog : Window
{
    public record Option(Guid Guid, string Title);

    public Guid? Result { get; private set; }

    public RootPickerDialog(IReadOnlyList<Option> options, Guid defaultGuid)
    {
        InitializeComponent();
        RootCombo.ItemsSource = options;
        RootCombo.SelectedItem = options.FirstOrDefault(o => o.Guid == defaultGuid) ?? options.FirstOrDefault();
    }

    public static Guid? Show(Window owner, IReadOnlyList<Option> options, Guid defaultGuid)
    {
        var dialog = new RootPickerDialog(options, defaultGuid) { Owner = owner };
        return dialog.ShowDialog() == true ? dialog.Result : null;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        Result = (RootCombo.SelectedItem as Option)?.Guid;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
