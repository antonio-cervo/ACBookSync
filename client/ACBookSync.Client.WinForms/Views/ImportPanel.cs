using ACBookSync.Client.WinForms.Api;
using ACBookSync.Client.WinForms.Context;
using ACBookSync.Client.WinForms.Import;
using ACBookSync.Core.Data;

namespace ACBookSync.Client.WinForms.Views;

/// <summary>
/// Area di lavoro locale per preferiti importati da file HTML (formato Netscape Bookmark File):
/// nessuna chiamata al server finché non si sceglie esplicitamente "Unisci" o "Sostituisci" su
/// una delle 3 radici canoniche. TreeView con checkbox per multi-selezione (WinForms non supporta
/// ctrl/shift+click nativamente su un TreeView), drag&amp;drop per riorganizzare, stessa semantica
/// semplificata del tab Preferiti (rilascio su cartella = aggiunge come figlio, su preferito =
/// inserisce come fratello subito dopo) ma senza alcuna chiamata HTTP fino al merge/replace finale.
/// </summary>
public class ImportPanel : UserControl
{
    private readonly Dictionary<Guid, StagedNode> roots = new()
    {
        [WellKnownGuids.Toolbar] = new StagedNode("Barra dei preferiti"),
        [WellKnownGuids.Other] = new StagedNode("Altri preferiti"),
        [WellKnownGuids.Mobile] = new StagedNode("Preferiti da mobile"),
    };

    private readonly ClientContext context;
    private readonly BookmarksPanel bookmarksPanel;
    private readonly TreeView tree;
    private readonly Label statusLabel;

    public ImportPanel(ClientContext context, BookmarksPanel bookmarksPanel)
    {
        this.context = context;
        this.bookmarksPanel = bookmarksPanel;

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8) };

        var loadButton = new Button { Text = "Carica da file HTML...", AutoSize = true };
        loadButton.Click += (_, _) => LoadFromFile();

        var newFolderButton = new Button { Text = "Nuova cartella...", AutoSize = true };
        newFolderButton.Click += (_, _) => CreateNode(isFolder: true);

        var newBookmarkButton = new Button { Text = "Nuovo preferito...", AutoSize = true };
        newBookmarkButton.Click += (_, _) => CreateNode(isFolder: false);

        var renameButton = new Button { Text = "Rinomina...", AutoSize = true };
        renameButton.Click += (_, _) => Rename();

        var deleteSelectedButton = new Button { Text = "Elimina selezionati (checkbox)", AutoSize = true };
        deleteSelectedButton.Click += (_, _) => DeleteChecked();

        var clearButton = new Button { Text = "Svuota area di lavoro", AutoSize = true };
        clearButton.Click += (_, _) => ClearWorkspace();

        var dedupButton = new Button { Text = "Elimina duplicati", AutoSize = true };
        dedupButton.Click += (_, _) => RemoveDuplicates();

        var mergeButton = new Button { Text = "Unisci radice selezionata col server", AutoSize = true };
        mergeButton.Click += (_, _) => _ = MergeSelectedRootAsync();

        var replaceButton = new Button { Text = "Sostituisci sul server radice selezionata", AutoSize = true };
        replaceButton.Click += (_, _) => _ = ReplaceSelectedRootAsync();

        toolbar.Controls.AddRange([loadButton, newFolderButton, newBookmarkButton, renameButton, deleteSelectedButton, clearButton, dedupButton, mergeButton, replaceButton]);

        statusLabel = new Label { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 0, 8, 8) };

        tree = new TreeView
        {
            Dock = DockStyle.Fill,
            CheckBoxes = true,
            AllowDrop = true,
            HideSelection = false,
        };
        tree.BeforeCheck += (_, e) =>
        {
            if (e.Node?.Tag is Guid)
            {
                e.Cancel = true; // le 3 radici non sono selezionabili/eliminabili
            }
        };
        tree.ItemDrag += (_, e) =>
        {
            if (e.Item is not null)
            {
                tree.DoDragDrop(e.Item, DragDropEffects.Move);
            }
        };
        tree.DragEnter += (_, e) => e.Effect = e.Data?.GetDataPresent(typeof(TreeNode)) == true ? DragDropEffects.Move : DragDropEffects.None;
        tree.DragOver += (_, e) =>
        {
            var target = tree.GetNodeAt(tree.PointToClient(new Point(e.X, e.Y)));
            e.Effect = target is not null && e.Data?.GetDataPresent(typeof(TreeNode)) == true ? DragDropEffects.Move : DragDropEffects.None;
        };
        tree.DragDrop += (_, e) => HandleDragDrop(e);

        Controls.Add(tree);
        Controls.Add(statusLabel);
        Controls.Add(toolbar);

        RebuildTree();
    }

    private void RebuildTree()
    {
        tree.BeginUpdate();
        tree.Nodes.Clear();

        foreach (var (guid, root) in roots)
        {
            var rootTreeNode = new TreeNode(root.Title) { Tag = guid };
            tree.Nodes.Add(rootTreeNode);
            AddChildren(rootTreeNode, root.Children);
            rootTreeNode.Expand();
        }

        tree.EndUpdate();
        SetStatus($"{roots.Values.Sum(CountNodes)} nodi nell'area di lavoro.", "");
    }

    private static int CountNodes(StagedNode node) => 1 + node.Children.Sum(CountNodes);

    private void AddChildren(TreeNode parentTreeNode, List<StagedNode> children)
    {
        foreach (var child in children)
        {
            var label = child.IsFolder ? child.Title : $"{child.Title} ({child.Url})";
            var childTreeNode = new TreeNode(label) { Tag = child };
            parentTreeNode.Nodes.Add(childTreeNode);

            if (child.IsFolder)
            {
                AddChildren(childTreeNode, child.Children);
            }
        }
    }

    private List<StagedNode> ChildrenListFor(TreeNode containerTreeNode) => containerTreeNode.Tag switch
    {
        Guid g => roots[g].Children,
        StagedNode s => s.Children,
        _ => throw new InvalidOperationException("Tag del nodo non riconosciuto"),
    };

    private void LoadFromFile()
    {
        using var dialog = new OpenFileDialog { Filter = "File HTML (*.html;*.htm)|*.html;*.htm|Tutti i file (*.*)|*.*" };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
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
            Dialogs.ShowError(FindForm()!, $"Impossibile leggere/interpretare il file: {ex.Message}");
            return;
        }

        var defaultRoot = imported.Children.Any(c => c.IsPersonalToolbarFolder) ? WellKnownGuids.Toolbar : WellKnownGuids.Other;
        var targetRoot = PromptForRoot(defaultRoot);
        if (targetRoot is not { } chosenRootGuid)
        {
            return;
        }

        var targetChildren = roots[chosenRootGuid].Children;
        var addedCount = 0;

        foreach (var topLevel in imported.Children)
        {
            if (topLevel.IsFolder && topLevel.IsPersonalToolbarFolder)
            {
                // Il contenuto marcato "barra" nel file va direttamente nella radice scelta,
                // non annidato in un'ulteriore cartella "Barra dei preferiti" dentro la radice.
                foreach (var grandChild in topLevel.Children)
                {
                    targetChildren.Add(StagedNode.FromImported(grandChild));
                    addedCount++;
                }
            }
            else
            {
                targetChildren.Add(StagedNode.FromImported(topLevel));
                addedCount++;
            }
        }

        RebuildTree();
        SetStatus($"Importati {addedCount} elementi di primo livello sotto \"{roots[chosenRootGuid].Title}\".", "ok");
    }

    private Guid? PromptForRoot(Guid defaultRoot)
    {
        using var form = new Form
        {
            Text = "Radice di destinazione",
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ClientSize = new Size(360, 120),
        };

        var label = new Label { Text = "Importa il contenuto del file sotto:", AutoSize = true, Location = new Point(12, 12) };
        var combo = new ComboBox { Location = new Point(12, 36), Width = 336, DropDownStyle = ComboBoxStyle.DropDownList };
        var options = roots.Keys.ToList();
        foreach (var guid in options)
        {
            combo.Items.Add(roots[guid].Title);
        }
        combo.SelectedIndex = options.IndexOf(defaultRoot);

        var okButton = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(192, 70) };
        var cancelButton = new Button { Text = "Annulla", DialogResult = DialogResult.Cancel, Location = new Point(273, 70) };

        form.Controls.AddRange([label, combo, okButton, cancelButton]);
        form.AcceptButton = okButton;
        form.CancelButton = cancelButton;

        return form.ShowDialog(FindForm()) == DialogResult.OK ? options[combo.SelectedIndex] : null;
    }

    private void CreateNode(bool isFolder)
    {
        var target = tree.SelectedNode;
        if (target is null || target.Tag is not (Guid or StagedNode { IsFolder: true }))
        {
            Dialogs.ShowError(FindForm()!, "Seleziona prima una cartella (o una delle 3 radici).");
            return;
        }

        var title = Dialogs.ShowTextInput(FindForm()!, isFolder ? "Nuova cartella" : "Nuovo preferito", "Titolo:");
        if (string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        string? url = null;
        if (!isFolder)
        {
            url = Dialogs.ShowTextInput(FindForm()!, "Nuovo preferito", "URL:");
            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }
        }

        var newNode = new StagedNode(title, url);
        var containerChildren = target.Tag switch
        {
            Guid g => roots[g].Children,
            StagedNode s => s.Children,
            _ => throw new InvalidOperationException(),
        };
        containerChildren.Add(newNode);

        var label = isFolder ? title : $"{title} ({url})";
        target.Nodes.Add(new TreeNode(label) { Tag = newNode });
        target.Expand();
    }

    private void Rename()
    {
        if (tree.SelectedNode is not { Tag: StagedNode node } selectedTreeNode)
        {
            return;
        }

        var newTitle = Dialogs.ShowTextInput(FindForm()!, "Rinomina", "Nuovo titolo:");
        if (string.IsNullOrWhiteSpace(newTitle))
        {
            return;
        }

        node.Title = newTitle;
        selectedTreeNode.Text = node.IsFolder ? newTitle : $"{newTitle} ({node.Url})";
    }

    private void DeleteChecked()
    {
        var checkedNodes = new List<TreeNode>();
        CollectChecked(tree.Nodes, checkedNodes);

        // Tiene solo i nodi "più in alto" tra quelli selezionati: rimuovere un antenato rimuove
        // già l'intero sottoalbero, riprocessare un discendente causerebbe un errore su un nodo
        // già staccato dall'albero.
        var topMost = checkedNodes.Where(n => !checkedNodes.Any(other => other != n && IsAncestorOf(other, n))).ToList();

        if (topMost.Count == 0)
        {
            Dialogs.ShowError(FindForm()!, "Nessun elemento selezionato (spunta le checkbox dei nodi da eliminare).");
            return;
        }

        if (!Dialogs.Confirm(FindForm()!, $"Eliminare {topMost.Count} elemento/i selezionato/i (e il loro eventuale contenuto) dall'area di lavoro?"))
        {
            return;
        }

        foreach (var node in topMost)
        {
            if (node.Tag is StagedNode staged && node.Parent is not null)
            {
                ChildrenListFor(node.Parent).Remove(staged);
                node.Remove();
            }
        }

        SetStatus($"{topMost.Count} elemento/i eliminato/i.", "ok");
    }

    private static void CollectChecked(TreeNodeCollection nodes, List<TreeNode> result)
    {
        foreach (TreeNode node in nodes)
        {
            if (node.Checked)
            {
                result.Add(node);
            }
            CollectChecked(node.Nodes, result);
        }
    }

    private static bool IsAncestorOf(TreeNode candidateAncestor, TreeNode node)
    {
        for (var current = node.Parent; current is not null; current = current.Parent)
        {
            if (current == candidateAncestor)
            {
                return true;
            }
        }
        return false;
    }

    private void ClearWorkspace()
    {
        if (!Dialogs.Confirm(FindForm()!, "Svuotare l'intera area di lavoro? Le modifiche non ancora unite/sostituite sul server andranno perse."))
        {
            return;
        }

        foreach (var root in roots.Values)
        {
            root.Children.Clear();
        }
        RebuildTree();
    }

    private void RemoveDuplicates()
    {
        var removedCount = StagedTreeDedup.RemoveDuplicates(roots.Values);
        RebuildTree();
        SetStatus(
            removedCount > 0 ? $"Rimossi {removedCount} preferiti duplicati (stesso titolo+url nella stessa cartella)." : "Nessun duplicato trovato.",
            removedCount > 0 ? "ok" : "");
    }

    private void HandleDragDrop(DragEventArgs e)
    {
        if (e.Data?.GetData(typeof(TreeNode)) is not TreeNode draggedTreeNode || draggedTreeNode.Tag is not StagedNode draggedNode)
        {
            return; // le radici non si trascinano
        }

        var targetTreeNode = tree.GetNodeAt(tree.PointToClient(new Point(e.X, e.Y)));
        if (targetTreeNode is null || targetTreeNode == draggedTreeNode)
        {
            return;
        }

        var targetIsContainer = targetTreeNode.Tag is Guid || (targetTreeNode.Tag is StagedNode s && s.IsFolder);

        if (targetIsContainer)
        {
            if (IsAncestorOf(draggedTreeNode, targetTreeNode))
            {
                Dialogs.ShowError(FindForm()!, "Non puoi spostare una cartella dentro se stessa o un suo discendente.");
                return;
            }

            ChildrenListFor(draggedTreeNode.Parent!).Remove(draggedNode);
            draggedTreeNode.Remove();

            ChildrenListFor(targetTreeNode).Add(draggedNode);
            targetTreeNode.Nodes.Add(draggedTreeNode);
            targetTreeNode.Expand();
        }
        else
        {
            // Rilasciato su un preferito: inserito come fratello subito dopo, stesso parent del target.
            var targetParentTreeNode = targetTreeNode.Parent!;
            ChildrenListFor(draggedTreeNode.Parent!).Remove(draggedNode);
            draggedTreeNode.Remove();

            var siblings = ChildrenListFor(targetParentTreeNode);
            var insertAt = siblings.IndexOf((StagedNode)targetTreeNode.Tag) + 1;
            siblings.Insert(insertAt, draggedNode);
            targetParentTreeNode.Nodes.Insert(targetTreeNode.Index + 1, draggedTreeNode);
        }
    }

    private Guid? GetSelectedRootGuid()
    {
        if (tree.SelectedNode?.Tag is Guid g)
        {
            return g;
        }
        Dialogs.ShowError(
            FindForm()!,
            "Clicca sul testo di una delle 3 radici (Barra dei preferiti / Altri preferiti / "
            + "Preferiti da mobile) per selezionarla, non sulla checkbox: la checkbox serve solo "
            + "per \"Elimina selezionati\", è un'azione diversa dalla selezione.");
        return null;
    }

    private async Task MergeSelectedRootAsync()
    {
        if (context.Client is not { } client || GetSelectedRootGuid() is not { } rootGuid)
        {
            return;
        }

        var stagedChildren = roots[rootGuid].Children;
        if (stagedChildren.Count == 0)
        {
            Dialogs.ShowError(FindForm()!, "L'area di lavoro per questa radice è vuota.");
            return;
        }

        if (!Dialogs.Confirm(FindForm()!, $"Caricare sul server, sotto \"{roots[rootGuid].Title}\", tutti gli elementi dell'area di lavoro non già presenti (per titolo e url)? Nessun elemento esistente sul server verrà toccato."))
        {
            return;
        }

        SetStatus("Merge in corso...", "");
        try
        {
            await ImportSyncService.MergeIntoServerAsync(client, rootGuid, stagedChildren);
            SetStatus("Merge completato.", "ok");
            await bookmarksPanel.ReloadAsync();
        }
        catch (ApiClientException ex)
        {
            SetStatus($"Errore: {ex.Message}", "");
            Dialogs.ShowError(FindForm()!, ex.Message);
        }
    }

    private async Task ReplaceSelectedRootAsync()
    {
        if (context.Client is not { } client || GetSelectedRootGuid() is not { } rootGuid)
        {
            return;
        }

        var stagedChildren = roots[rootGuid].Children;
        var rootTitle = roots[rootGuid].Title;

        if (!Dialogs.Confirm(FindForm()!, $"ATTENZIONE: tutti i preferiti attualmente sul server sotto \"{rootTitle}\" verranno CANCELLATI e sostituiti con il contenuto di quest'area di lavoro ({stagedChildren.Count} elementi di primo livello). L'operazione non è annullabile dall'interfaccia. Continuare?"))
        {
            return;
        }

        var confirmation = Dialogs.ShowTextInput(FindForm()!, "Conferma sostituzione", "Digita SOSTITUISCI per confermare:");
        if (confirmation != "SOSTITUISCI")
        {
            SetStatus("Sostituzione annullata (conferma non corrispondente).", "");
            return;
        }

        SetStatus("Sostituzione in corso...", "");
        try
        {
            await ImportSyncService.ReplaceRootAsync(client, rootGuid, stagedChildren);
            SetStatus("Sostituzione completata.", "ok");
            await bookmarksPanel.ReloadAsync();
        }
        catch (ApiClientException ex)
        {
            SetStatus($"Errore: {ex.Message}", "");
            Dialogs.ShowError(FindForm()!, ex.Message);
        }
    }

    private void SetStatus(string message, string kind)
    {
        statusLabel.Text = message;
        statusLabel.ForeColor = kind switch
        {
            "ok" => Color.DarkGreen,
            "error" => Color.DarkRed,
            _ => SystemColors.ControlText,
        };
    }
}
