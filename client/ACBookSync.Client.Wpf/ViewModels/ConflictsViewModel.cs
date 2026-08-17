using System.Collections.ObjectModel;
using ACBookSync.Client.Desktop.Api;
using ACBookSync.Client.Desktop.Context;
using ACBookSync.Client.Desktop.Resources;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ACBookSync.Client.Desktop.ViewModels;

/// <summary>Sola lettura: mostra il log dei conflitti già risolti automaticamente dal server (last-write-wins).</summary>
public partial class ConflictsViewModel : ObservableObject
{
    private readonly ClientContext context;

    public ObservableCollection<ConflictRowViewModel> Conflicts { get; } = [];

    [ObservableProperty]
    private string statusMessage = "";

    public ConflictsViewModel(ClientContext context)
    {
        this.context = context;
        context.ConnectionChanged += () => _ = LoadConflictsAsync();
    }

    [RelayCommand]
    private async Task LoadConflictsAsync()
    {
        if (context.Client is not { } client)
        {
            return;
        }

        try
        {
            var conflicts = await client.GetConflictsAsync();
            Conflicts.Clear();
            foreach (var conflict in conflicts)
            {
                Conflicts.Add(new ConflictRowViewModel(conflict));
            }
            StatusMessage = Strings.Format("ConflictsCountFormat", conflicts.Count);
        }
        catch (ApiClientException ex)
        {
            StatusMessage = Strings.Format("GenericErrorFormat", ex.Message);
        }
    }
}
