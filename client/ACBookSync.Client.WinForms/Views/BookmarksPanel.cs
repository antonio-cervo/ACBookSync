using ACBookSync.Client.WinForms.Api;
using ACBookSync.Client.WinForms.Context;
using ACBookSync.Client.WinForms.Sync;
using ACBookSync.Core.Data;
using ACBookSync.Core.Dtos;
using ACBookSync.Core.Enums;
using ACBookSync.Core.Services;

namespace ACBookSync.Client.WinForms.Views;

/// <summary>
/// Editor dell'intero albero canonico dei preferiti: pull completo, TreeView, azioni immediate
/// (ogni modifica invia subito un singolo NodeChangeDto e aggiorna solo il sottoalbero
/// interessato, niente reload completo salvo richiesta esplicita). Drag&amp;drop semplificato:
/// rilasciare su una cartella la aggiunge come ultimo figlio; rilasciare su un preferito lo
/// inserisce subito dopo, come fratello.
/// </summary>
public class BookmarksPanel : UserControl
{
    private static readonly (Guid Guid, string Title)[] Roots =
    [
        (WellKnownGuids.Toolbar, "Barra dei preferiti"),
        (WellKnownGuids.Other, "Altri preferiti"),
        (WellKnownGuids.Mobile, "Preferiti da mobile"),
    ];

    private readonly ClientContext context;
    private readonly TreeView tree;
    private readonly Label statusLabel;
    private readonly ContextMenuStrip menu;
    private Dictionary<Guid, LiveNode> snapshot = new();

    public BookmarksPanel(ClientContext context)
    {
        this.context = context;
        context.ConnectionChanged += () => _ = ReloadAsync();

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8) };
        var refreshButton = new Button { Text = "Aggiorna tutto", AutoSize = true };
        refreshButton.Click += (_, _) => _ = ReloadAsync();
        toolbar.Controls.Add(refreshButton);

        statusLabel = new Label { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 0, 8, 8) };

        tree = new TreeView
        {
            Dock = DockStyle.Fill,
            AllowDrop = true,
            HideSelection = false,
        };
        tree.ItemDrag += (_, e) =>
        {
            if (e.Item is not null)
            {
                tree.DoDragDrop(e.Item, DragDropEffects.Move);
            }
        };
        tree.DragEnter += (_, e) => e.Effect = e.Data?.GetDataPresent(typeof(TreeNode)) == true ? DragDropEffects.Move : DragDropEffects.None;
        tree.DragOver += Tree_DragOver;
        tree.DragDrop += (_, e) => _ = Tree_DragDropAsync(e);
        tree.NodeMouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Right)
            {
                tree.SelectedNode = e.Node;
            }
        };

        menu = BuildContextMenu();
        tree.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Right && tree.SelectedNode is not null)
            {
                menu.Show(tree, e.Location);
            }
        };

        Controls.Add(tree);
        Controls.Add(statusLabel);
        Controls.Add(toolbar);
    }

    private ContextMenuStrip BuildContextMenu()
    {
        var newBookmark = new ToolStripMenuItem("Nuovo preferito...");
        newBookmark.Click += (_, _) => _ = CreateAsync(NodeType.Bookmark);

        var newFolder = new ToolStripMenuItem("Nuova cartella...");
        newFolder.Click += (_, _) => _ = CreateAsync(NodeType.Folder);

        var rename = new ToolStripMenuItem("Rinomina...");
        rename.Click += (_, _) => _ = RenameAsync();

        var delete = new ToolStripMenuItem("Elimina");
        delete.Click += (_, _) => _ = DeleteAsync();

        var strip = new ContextMenuStrip();
        strip.Items.AddRange([newBookmark, newFolder, new ToolStripSeparator(), rename, delete]);

        strip.Opening += (_, _) =>
        {
            var isRoot = tree.SelectedNode is { Tag: Guid g } && IsWellKnownRoot(g);
            rename.Enabled = !isRoot;
            delete.Enabled = !isRoot;
        };

        return strip;
    }

    private static bool IsWellKnownRoot(Guid guid) => WellKnownGuids.All.Contains(guid);

    public async Task ReloadAsync()
    {
        if (context.Client is not { } client)
        {
            return;
        }

        statusLabel.Text = "Caricamento...";
        try
        {
            var changes = await client.PullAllChangesAsync();
            snapshot = ChangelogFold.FoldToSnapshot(changes);
            RebuildTree();
            statusLabel.Text = $"{snapshot.Count} nodi caricati.";
        }
        catch (ApiClientException ex)
        {
            statusLabel.Text = $"Errore: {ex.Message}";
        }
    }

    private void RebuildTree()
    {
        tree.BeginUpdate();
        tree.Nodes.Clear();

        foreach (var (guid, title) in Roots)
        {
            var rootNode = new TreeNode(title) { Tag = guid };
            tree.Nodes.Add(rootNode);
            AddChildren(rootNode, guid);
            rootNode.Expand();
        }

        tree.EndUpdate();
    }

    private void AddChildren(TreeNode parentTreeNode, Guid parentGuid)
    {
        var children = snapshot.Values
            .Where(n => n.ParentGuid == parentGuid)
            .OrderBy(n => n.Position);

        foreach (var child in children)
        {
            var label = child.NodeType == NodeType.Folder ? child.Title : $"{child.Title} ({child.Url})";
            var childTreeNode = new TreeNode(label) { Tag = child.Guid };
            parentTreeNode.Nodes.Add(childTreeNode);

            if (child.NodeType == NodeType.Folder)
            {
                AddChildren(childTreeNode, child.Guid);
            }
        }
    }

    private async Task CreateAsync(NodeType nodeType)
    {
        if (context.Client is not { } client || tree.SelectedNode?.Tag is not Guid parentGuid)
        {
            Dialogs.ShowError(FindForm()!, "Seleziona prima una cartella (o una delle 3 radici).");
            return;
        }

        if (!IsWellKnownRoot(parentGuid) && snapshot.TryGetValue(parentGuid, out var parentNode) && parentNode.NodeType != NodeType.Folder)
        {
            Dialogs.ShowError(FindForm()!, "Puoi aggiungere elementi solo dentro una cartella.");
            return;
        }

        var title = Dialogs.ShowTextInput(FindForm()!, nodeType == NodeType.Folder ? "Nuova cartella" : "Nuovo preferito", "Titolo:");
        if (string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        string? url = null;
        if (nodeType == NodeType.Bookmark)
        {
            url = Dialogs.ShowTextInput(FindForm()!, "Nuovo preferito", "URL:");
            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }
        }

        var currentMax = snapshot.Values.Where(n => n.ParentGuid == parentGuid).Select(n => (double?)n.Position).Max();
        var position = FractionalIndexService.GetPositionForAppend(currentMax);

        var change = new NodeChangeDto
        {
            Operation = ChangeOperation.Create,
            ClientChangeId = Guid.NewGuid(),
            ParentGuid = parentGuid,
            NodeType = nodeType,
            Title = title,
            Url = url,
            Position = position,
        };

        try
        {
            var ack = await client.PushChangeAsync(change);
            if (ack.Status == AckStatus.Rejected || ack.AssignedGuid is not { } assignedGuid)
            {
                Dialogs.ShowError(FindForm()!, $"Creazione rifiutata dal server: {ack.RejectReason ?? "motivo sconosciuto"}");
                return;
            }

            snapshot[assignedGuid] = new LiveNode(assignedGuid, parentGuid, nodeType, title, url, position);

            var label = nodeType == NodeType.Folder ? title : $"{title} ({url})";
            var newTreeNode = new TreeNode(label) { Tag = assignedGuid };
            tree.SelectedNode.Nodes.Add(newTreeNode);
            tree.SelectedNode.Expand();
        }
        catch (ApiClientException ex)
        {
            Dialogs.ShowError(FindForm()!, ex.Message);
        }
    }

    private async Task RenameAsync()
    {
        if (context.Client is not { } client || tree.SelectedNode?.Tag is not Guid guid || IsWellKnownRoot(guid))
        {
            return;
        }

        if (!snapshot.TryGetValue(guid, out var node))
        {
            return;
        }

        var newTitle = Dialogs.ShowTextInput(FindForm()!, "Rinomina", "Nuovo titolo:");
        if (string.IsNullOrWhiteSpace(newTitle))
        {
            return;
        }

        var change = new NodeChangeDto
        {
            Operation = ChangeOperation.Update,
            ClientChangeId = Guid.NewGuid(),
            NodeGuid = guid,
            Title = newTitle,
        };

        try
        {
            var ack = await client.PushChangeAsync(change);
            if (ack.Status == AckStatus.Rejected)
            {
                Dialogs.ShowError(FindForm()!, $"Modifica rifiutata dal server: {ack.RejectReason ?? "motivo sconosciuto"}");
                return;
            }

            snapshot[guid] = node with { Title = newTitle };
            tree.SelectedNode.Text = node.NodeType == NodeType.Folder ? newTitle : $"{newTitle} ({node.Url})";
        }
        catch (ApiClientException ex)
        {
            Dialogs.ShowError(FindForm()!, ex.Message);
        }
    }

    private async Task DeleteAsync()
    {
        if (context.Client is not { } client || tree.SelectedNode?.Tag is not Guid guid || IsWellKnownRoot(guid))
        {
            return;
        }

        if (!snapshot.TryGetValue(guid, out var node))
        {
            return;
        }

        var hasChildren = snapshot.Values.Any(n => n.ParentGuid == guid);
        var message = hasChildren
            ? $"\"{node.Title}\" contiene altri elementi: verranno eliminati anch'essi. Continuare?"
            : $"Eliminare \"{node.Title}\"?";

        if (!Dialogs.Confirm(FindForm()!, message))
        {
            return;
        }

        var change = new NodeChangeDto
        {
            Operation = ChangeOperation.Delete,
            ClientChangeId = Guid.NewGuid(),
            NodeGuid = guid,
        };

        try
        {
            var ack = await client.PushChangeAsync(change);
            if (ack.Status == AckStatus.Rejected)
            {
                Dialogs.ShowError(FindForm()!, $"Eliminazione rifiutata dal server: {ack.RejectReason ?? "motivo sconosciuto"}");
                return;
            }

            RemoveFromSnapshotRecursive(guid);
            tree.SelectedNode.Remove();
        }
        catch (ApiClientException ex)
        {
            Dialogs.ShowError(FindForm()!, ex.Message);
        }
    }

    private void RemoveFromSnapshotRecursive(Guid guid)
    {
        var childGuids = snapshot.Values.Where(n => n.ParentGuid == guid).Select(n => n.Guid).ToList();
        foreach (var childGuid in childGuids)
        {
            RemoveFromSnapshotRecursive(childGuid);
        }
        snapshot.Remove(guid);
    }

    private void Tree_DragOver(object? sender, DragEventArgs e)
    {
        var targetPoint = tree.PointToClient(new Point(e.X, e.Y));
        var targetNode = tree.GetNodeAt(targetPoint);
        e.Effect = targetNode is not null && e.Data?.GetDataPresent(typeof(TreeNode)) == true
            ? DragDropEffects.Move
            : DragDropEffects.None;
    }

    private async Task Tree_DragDropAsync(DragEventArgs e)
    {
        if (context.Client is not { } client)
        {
            return;
        }

        if (e.Data?.GetData(typeof(TreeNode)) is not TreeNode draggedTreeNode || draggedTreeNode.Tag is not Guid draggedGuid)
        {
            return;
        }

        var targetPoint = tree.PointToClient(new Point(e.X, e.Y));
        var targetTreeNode = tree.GetNodeAt(targetPoint);
        if (targetTreeNode is null || targetTreeNode.Tag is not Guid targetGuid || targetGuid == draggedGuid)
        {
            return;
        }

        if (IsWellKnownRoot(draggedGuid))
        {
            Dialogs.ShowError(FindForm()!, "Le 3 radici non possono essere spostate.");
            return;
        }

        if (!snapshot.TryGetValue(draggedGuid, out var draggedNode))
        {
            return;
        }

        var targetIsFolder = IsWellKnownRoot(targetGuid) || (snapshot.TryGetValue(targetGuid, out var targetNode) && targetNode.NodeType == NodeType.Folder);

        Guid newParentGuid;
        double newPosition;

        if (targetIsFolder)
        {
            if (IsDescendantOf(targetGuid, draggedGuid))
            {
                Dialogs.ShowError(FindForm()!, "Non puoi spostare una cartella dentro se stessa o un suo discendente.");
                return;
            }

            newParentGuid = targetGuid;
            var currentMax = snapshot.Values.Where(n => n.ParentGuid == newParentGuid).Select(n => (double?)n.Position).Max();
            newPosition = FractionalIndexService.GetPositionForAppend(currentMax);
        }
        else
        {
            // Rilasciato su un preferito: inserito come fratello subito dopo, stesso parent del target.
            var target = snapshot[targetGuid];
            newParentGuid = target.ParentGuid ?? throw new InvalidOperationException("Un preferito non può essere privo di parent");

            var after = snapshot.Values
                .Where(n => n.ParentGuid == newParentGuid && n.Position > target.Position)
                .OrderBy(n => n.Position)
                .FirstOrDefault();

            newPosition = FractionalIndexService.GetPositionBetween(target.Position, after?.Position);
        }

        var change = new NodeChangeDto
        {
            Operation = ChangeOperation.Move,
            ClientChangeId = Guid.NewGuid(),
            NodeGuid = draggedGuid,
            ParentGuid = newParentGuid,
            ClientKnownParentGuid = draggedNode.ParentGuid,
            Position = newPosition,
        };

        try
        {
            var ack = await client.PushChangeAsync(change);
            if (ack.Status == AckStatus.Rejected)
            {
                Dialogs.ShowError(FindForm()!, $"Spostamento rifiutato dal server: {ack.RejectReason ?? "motivo sconosciuto"}");
                return;
            }

            snapshot[draggedGuid] = draggedNode with { ParentGuid = newParentGuid, Position = newPosition };

            draggedTreeNode.Remove();
            var newParentTreeNode = FindTreeNode(newParentGuid);
            newParentTreeNode?.Nodes.Add(draggedTreeNode);
            newParentTreeNode?.Expand();
        }
        catch (ApiClientException ex)
        {
            Dialogs.ShowError(FindForm()!, ex.Message);
        }
    }

    private bool IsDescendantOf(Guid candidateGuid, Guid ancestorGuid)
    {
        var current = candidateGuid;
        while (snapshot.TryGetValue(current, out var node))
        {
            if (node.ParentGuid == ancestorGuid)
            {
                return true;
            }
            if (node.ParentGuid is not { } parent)
            {
                return false;
            }
            current = parent;
        }
        return false;
    }

    private TreeNode? FindTreeNode(Guid guid)
    {
        TreeNode? Search(TreeNodeCollection nodes)
        {
            foreach (TreeNode node in nodes)
            {
                if (node.Tag is Guid g && g == guid)
                {
                    return node;
                }
                if (Search(node.Nodes) is { } found)
                {
                    return found;
                }
            }
            return null;
        }

        return Search(tree.Nodes);
    }
}
