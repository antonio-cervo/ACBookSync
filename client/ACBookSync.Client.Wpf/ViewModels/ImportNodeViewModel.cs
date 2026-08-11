using System.Collections.ObjectModel;
using ACBookSync.Client.Desktop.Import;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ACBookSync.Client.Desktop.ViewModels;

/// <summary>Nodo dell'albero WPF per la tab Importati: wrapper osservabile sopra un <see cref="StagedNode"/> mutabile.</summary>
public partial class ImportNodeViewModel : ObservableObject
{
    public StagedNode Node { get; }

    /// <summary>Valorizzato solo per le 3 radici canoniche.</summary>
    public Guid? RootGuid { get; }

    [ObservableProperty]
    private bool isChecked;

    [ObservableProperty]
    private bool isExpanded = true;

    public ObservableCollection<ImportNodeViewModel> Children { get; } = [];

    public bool IsFolder => Node.IsFolder;

    public bool IsRoot => RootGuid.HasValue;

    public string Title
    {
        get => Node.Title;
        set
        {
            Node.Title = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayLabel));
        }
    }

    public string DisplayLabel => IsFolder ? Node.Title : $"{Node.Title} ({Node.Url})";

    public ImportNodeViewModel(StagedNode node, Guid? rootGuid = null)
    {
        Node = node;
        RootGuid = rootGuid;
        foreach (var child in node.Children)
        {
            Children.Add(new ImportNodeViewModel(child));
        }
    }
}
