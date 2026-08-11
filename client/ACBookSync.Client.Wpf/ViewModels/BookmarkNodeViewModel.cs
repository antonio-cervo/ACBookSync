using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ACBookSync.Client.Desktop.ViewModels;

/// <summary>Nodo dell'albero WPF per la tab Preferiti: rispecchia un <c>LiveNode</c> (o una delle 3 radici canoniche).</summary>
public partial class BookmarkNodeViewModel : ObservableObject
{
    public Guid Guid { get; }

    public bool IsWellKnownRoot { get; }

    [ObservableProperty]
    private string title;

    [ObservableProperty]
    private string? url;

    [ObservableProperty]
    private bool isFolder;

    [ObservableProperty]
    private bool isExpanded = true;

    public ObservableCollection<BookmarkNodeViewModel> Children { get; } = [];

    public BookmarkNodeViewModel(Guid guid, string title, bool isFolder, string? url, bool isWellKnownRoot)
    {
        Guid = guid;
        this.title = title;
        this.isFolder = isFolder;
        this.url = url;
        IsWellKnownRoot = isWellKnownRoot;
    }

    public string DisplayLabel => IsFolder ? Title : $"{Title} ({Url})";

    partial void OnTitleChanged(string value) => OnPropertyChanged(nameof(DisplayLabel));

    partial void OnUrlChanged(string? value) => OnPropertyChanged(nameof(DisplayLabel));
}
