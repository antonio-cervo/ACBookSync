using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using ACBookSync.Client.Desktop.Api;
using ACBookSync.Client.Desktop.Context;
using ACBookSync.Client.Desktop.Dialogs;
using ACBookSync.Client.Desktop.Import;
using ACBookSync.Core.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;

namespace ACBookSync.Client.Desktop.ViewModels;

/// <summary>
/// Area di lavoro locale per preferiti importati da file HTML (formato Netscape Bookmark File):
/// nessuna chiamata al server finché non si sceglie esplicitamente "Unisci" o "Sostituisci" su
/// una delle 3 radici canoniche.
/// </summary>
public partial class ImportViewModel : ObservableObject
{
    private readonly Dictionary<Guid, StagedNode> roots = new()
    {
        [WellKnownGuids.Toolbar] = new StagedNode("Barra dei preferiti"),
        [WellKnownGuids.Other] = new StagedNode("Altri preferiti"),
        [WellKnownGuids.Mobile] = new StagedNode("Preferiti da mobile"),
    };

    private readonly ClientContext context;
    private readonly BookmarksViewModel bookmarksViewModel;

    public ObservableCollection<ImportNodeViewModel> Roots { get; } = [];

    [ObservableProperty]
    private ImportNodeViewModel? selectedNode;

    [ObservableProperty]
    private string statusMessage = "";

    public ImportViewModel(ClientContext context, BookmarksViewModel bookmarksViewModel)
    {
        this.context = context;
        this.bookmarksViewModel = bookmarksViewModel;
        RebuildTree();
    }

    private void RebuildTree()
    {
        Roots.Clear();
        foreach (var (guid, root) in roots)
        {
            Roots.Add(new ImportNodeViewModel(root, guid));
        }
        SetStatus($"{roots.Values.Sum(CountNodes)} nodi nell'area di lavoro.", error: false);
    }

    private static int CountNodes(StagedNode node) => 1 + node.Children.Sum(CountNodes);

    [RelayCommand]
    private void LoadFromFile()
    {
        var dialog = new OpenFileDialog { Filter = "File HTML (*.html;*.htm)|*.html;*.htm|Tutti i file (*.*)|*.*" };
        if (dialog.ShowDialog(Application.Current.MainWindow) != true)
        {
            return;
        }

        ImportedNode imported;
        try
        {
            var html = File.ReadAllText(dialog.FileName);
            imported = HtmlBookmarkParser.Parse(html);
        }
        catch (Exception ex)
        {
            DialogService.ShowError($"Impossibile leggere/interpretare il file: {ex.Message}");
            return;
        }

        var defaultRoot = imported.Children.Any(c => c.IsPersonalToolbarFolder) ? WellKnownGuids.Toolbar : WellKnownGuids.Other;
        var options = roots.Select(kv => new RootPickerDialog.Option(kv.Key, kv.Value.Title)).ToList();
        var chosen = RootPickerDialog.Show(Application.Current.MainWindow, options, defaultRoot);
        if (chosen is not { } chosenRootGuid)
        {
            return;
        }

        var targetChildren = roots[chosenRootGuid].Children;
        var targetVm = Roots.First(r => r.RootGuid == chosenRootGuid);
        var addedCount = 0;

        foreach (var topLevel in imported.Children)
        {
            if (topLevel.IsFolder && topLevel.IsPersonalToolbarFolder)
            {
                // Il contenuto marcato "barra" nel file va direttamente nella radice scelta,
                // non annidato in un'ulteriore cartella "Barra dei preferiti" dentro la radice.
                foreach (var grandChild in topLevel.Children)
                {
                    var node = StagedNode.FromImported(grandChild);
                    targetChildren.Add(node);
                    targetVm.Children.Add(new ImportNodeViewModel(node));
                    addedCount++;
                }
            }
            else
            {
                var node = StagedNode.FromImported(topLevel);
                targetChildren.Add(node);
                targetVm.Children.Add(new ImportNodeViewModel(node));
                addedCount++;
            }
        }

        targetVm.IsExpanded = true;
        SetStatus($"Importati {addedCount} elementi di primo livello sotto \"{roots[chosenRootGuid].Title}\".", error: false);
    }

    [RelayCommand]
    private void CreateFolder() => CreateNode(isFolder: true);

    [RelayCommand]
    private void CreateBookmark() => CreateNode(isFolder: false);

    private void CreateNode(bool isFolder)
    {
        if (SelectedNode is not { } target || !target.IsFolder)
        {
            DialogService.ShowError("Seleziona prima una cartella (o una delle 3 radici).");
            return;
        }

        var title = DialogService.ShowTextInput(isFolder ? "Nuova cartella" : "Nuovo preferito", "Titolo:");
        if (string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        string? url = null;
        if (!isFolder)
        {
            url = DialogService.ShowTextInput("Nuovo preferito", "URL:");
            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }
        }

        var newNode = new StagedNode(title, url);
        target.Node.Children.Add(newNode);
        target.Children.Add(new ImportNodeViewModel(newNode));
        target.IsExpanded = true;
    }

    [RelayCommand]
    private void Rename()
    {
        if (SelectedNode is not { } nodeVm || nodeVm.IsRoot)
        {
            return;
        }

        var newTitle = DialogService.ShowTextInput("Rinomina", "Nuovo titolo:");
        if (string.IsNullOrWhiteSpace(newTitle))
        {
            return;
        }

        nodeVm.Title = newTitle;
    }

    [RelayCommand]
    private void DeleteChecked()
    {
        var checkedNodes = new List<ImportNodeViewModel>();
        CollectChecked(Roots, checkedNodes);

        // Tiene solo i nodi "più in alto" tra quelli selezionati: rimuovere un antenato rimuove
        // già l'intero sottoalbero, riprocessare un discendente causerebbe una rimozione doppia.
        var topMost = checkedNodes.Where(n => !checkedNodes.Any(other => other != n && IsAncestorOf(other, n))).ToList();

        if (topMost.Count == 0)
        {
            DialogService.ShowError("Nessun elemento selezionato (spunta le checkbox dei nodi da eliminare).");
            return;
        }

        if (!DialogService.Confirm($"Eliminare {topMost.Count} elemento/i selezionato/i (e il loro eventuale contenuto) dall'area di lavoro?"))
        {
            return;
        }

        foreach (var nodeVm in topMost)
        {
            var parentVm = FindParent(Roots, nodeVm);
            if (parentVm is null)
            {
                continue;
            }

            parentVm.Node.Children.Remove(nodeVm.Node);
            parentVm.Children.Remove(nodeVm);
        }

        SetStatus($"{topMost.Count} elemento/i eliminato/i.", error: false);
    }

    private static void CollectChecked(IEnumerable<ImportNodeViewModel> nodes, List<ImportNodeViewModel> result)
    {
        foreach (var node in nodes)
        {
            if (node.IsChecked)
            {
                result.Add(node);
            }
            CollectChecked(node.Children, result);
        }
    }

    private static bool IsAncestorOf(ImportNodeViewModel candidateAncestor, ImportNodeViewModel node) =>
        candidateAncestor.Children.Contains(node) || candidateAncestor.Children.Any(c => IsAncestorOf(c, node));

    [RelayCommand]
    private void ClearWorkspace()
    {
        if (!DialogService.Confirm("Svuotare l'intera area di lavoro? Le modifiche non ancora unite/sostituite sul server andranno perse."))
        {
            return;
        }

        foreach (var root in roots.Values)
        {
            root.Children.Clear();
        }
        RebuildTree();
    }

    [RelayCommand]
    private void RemoveDuplicates()
    {
        var removedCount = StagedTreeDedup.RemoveDuplicates(roots.Values);
        RebuildTree();
        SetStatus(
            removedCount > 0 ? $"Rimossi {removedCount} preferiti duplicati (stesso titolo+url nella stessa cartella)." : "Nessun duplicato trovato.",
            error: false);
    }

    /// <summary>
    /// Trascinamento di <paramref name="draggedVm"/> su <paramref name="targetVm"/>: se il target è
    /// una cartella (o radice), il nodo diventa il suo ultimo figlio; altrimenti diventa fratello
    /// del target, inserito subito dopo.
    /// </summary>
    public void MoveNode(ImportNodeViewModel draggedVm, ImportNodeViewModel targetVm)
    {
        if (draggedVm.IsRoot || draggedVm == targetVm)
        {
            return; // le radici non si trascinano
        }

        if (IsAncestorOf(draggedVm, targetVm))
        {
            DialogService.ShowError("Non puoi spostare una cartella dentro se stessa o un suo discendente.");
            return;
        }

        var oldParentVm = FindParent(Roots, draggedVm);
        if (oldParentVm is null)
        {
            return;
        }

        if (targetVm.IsFolder)
        {
            oldParentVm.Node.Children.Remove(draggedVm.Node);
            oldParentVm.Children.Remove(draggedVm);

            targetVm.Node.Children.Add(draggedVm.Node);
            targetVm.Children.Add(draggedVm);
            targetVm.IsExpanded = true;
        }
        else
        {
            var targetParentVm = FindParent(Roots, targetVm);
            if (targetParentVm is null)
            {
                return;
            }

            oldParentVm.Node.Children.Remove(draggedVm.Node);
            oldParentVm.Children.Remove(draggedVm);

            var insertAt = targetParentVm.Node.Children.IndexOf(targetVm.Node) + 1;
            targetParentVm.Node.Children.Insert(insertAt, draggedVm.Node);

            var vmInsertAt = targetParentVm.Children.IndexOf(targetVm) + 1;
            targetParentVm.Children.Insert(vmInsertAt, draggedVm);
        }
    }

    private static ImportNodeViewModel? FindParent(IEnumerable<ImportNodeViewModel> nodes, ImportNodeViewModel target)
    {
        foreach (var node in nodes)
        {
            if (node.Children.Contains(target))
            {
                return node;
            }
            if (FindParent(node.Children, target) is { } found)
            {
                return found;
            }
        }
        return null;
    }

    private Guid? GetSelectedRootGuid()
    {
        if (SelectedNode?.RootGuid is { } guid)
        {
            return guid;
        }
        DialogService.ShowError(
            "Seleziona una delle 3 radici (Barra dei preferiti / Altri preferiti / Preferiti da "
            + "mobile), non un suo contenuto: la checkbox serve solo per \"Elimina selezionati\", "
            + "è un'azione diversa dalla selezione.");
        return null;
    }

    [RelayCommand]
    private async Task MergeSelectedRootAsync()
    {
        if (context.Client is not { } client || GetSelectedRootGuid() is not { } rootGuid)
        {
            return;
        }

        var stagedChildren = roots[rootGuid].Children;
        if (stagedChildren.Count == 0)
        {
            DialogService.ShowError("L'area di lavoro per questa radice è vuota.");
            return;
        }

        if (!DialogService.Confirm($"Caricare sul server, sotto \"{roots[rootGuid].Title}\", tutti gli elementi dell'area di lavoro non già presenti (per titolo e url)? Nessun elemento esistente sul server verrà toccato."))
        {
            return;
        }

        SetStatus("Merge in corso...", error: false);
        try
        {
            await ImportSyncService.MergeIntoServerAsync(client, rootGuid, stagedChildren);
            SetStatus("Merge completato.", error: false);
            await bookmarksViewModel.ReloadAsync();
        }
        catch (ApiClientException ex)
        {
            SetStatus($"Errore: {ex.Message}", error: true);
            DialogService.ShowError(ex.Message);
        }
    }

    [RelayCommand]
    private async Task ReplaceSelectedRootAsync()
    {
        if (context.Client is not { } client || GetSelectedRootGuid() is not { } rootGuid)
        {
            return;
        }

        var stagedChildren = roots[rootGuid].Children;
        var rootTitle = roots[rootGuid].Title;

        if (!DialogService.Confirm($"ATTENZIONE: tutti i preferiti attualmente sul server sotto \"{rootTitle}\" verranno CANCELLATI e sostituiti con il contenuto di quest'area di lavoro ({stagedChildren.Count} elementi di primo livello). L'operazione non è annullabile dall'interfaccia. Continuare?"))
        {
            return;
        }

        var confirmation = DialogService.ShowTextInput("Conferma sostituzione", "Digita SOSTITUISCI per confermare:");
        if (confirmation != "SOSTITUISCI")
        {
            SetStatus("Sostituzione annullata (conferma non corrispondente).", error: false);
            return;
        }

        SetStatus("Sostituzione in corso...", error: false);
        try
        {
            await ImportSyncService.ReplaceRootAsync(client, rootGuid, stagedChildren);
            SetStatus("Sostituzione completata.", error: false);
            await bookmarksViewModel.ReloadAsync();
        }
        catch (ApiClientException ex)
        {
            SetStatus($"Errore: {ex.Message}", error: true);
            DialogService.ShowError(ex.Message);
        }
    }

    private void SetStatus(string message, bool error)
    {
        StatusMessage = message;
        // Lo status non distingue oggi errore/ok con un colore diverso in questa view semplice;
        // la view può leggere questa proprietà per farlo in futuro se serve.
        _ = error;
    }
}
