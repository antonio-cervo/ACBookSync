using System.Collections.ObjectModel;
using ACBookSync.Client.Desktop.Api;
using ACBookSync.Client.Desktop.Context;
using ACBookSync.Client.Desktop.Dialogs;
using ACBookSync.Client.Desktop.Resources;
using ACBookSync.Client.Desktop.Sync;
using ACBookSync.Core.Data;
using ACBookSync.Core.Dtos;
using ACBookSync.Core.Enums;
using ACBookSync.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ACBookSync.Client.Desktop.ViewModels;

/// <summary>
/// Editor dell'intero albero canonico dei preferiti: pull completo, TreeView, azioni immediate
/// (ogni modifica invia subito un singolo NodeChangeDto e aggiorna solo il sottoalbero
/// interessato, niente reload completo salvo richiesta esplicita). Drag&amp;drop semplificato:
/// rilasciare su una cartella la aggiunge come ultimo figlio; rilasciare su un preferito lo
/// inserisce subito dopo, come fratello.
/// </summary>
public partial class BookmarksViewModel : ObservableObject
{
    private static readonly (Guid Guid, string Title)[] RootDefs =
    [
        (WellKnownGuids.Toolbar, Strings.Get("RootToolbar")),
        (WellKnownGuids.Other, Strings.Get("RootOther")),
        (WellKnownGuids.Mobile, Strings.Get("RootMobile")),
    ];

    private readonly ClientContext context;
    private Dictionary<Guid, LiveNode> snapshot = new();

    public ObservableCollection<BookmarkNodeViewModel> Roots { get; } = [];

    [ObservableProperty]
    private BookmarkNodeViewModel? selectedNode;

    [ObservableProperty]
    private string statusMessage = "";

    public BookmarksViewModel(ClientContext context)
    {
        this.context = context;
        context.ConnectionChanged += () => _ = ReloadAsync();
    }

    [RelayCommand]
    public async Task ReloadAsync()
    {
        if (context.Client is not { } client)
        {
            return;
        }

        StatusMessage = Strings.Get("LoadingStatus");
        try
        {
            var changes = await client.PullAllChangesAsync();
            snapshot = ChangelogFold.FoldToSnapshot(changes);
            RebuildTree();
            StatusMessage = Strings.Format("NodesLoadedFormat", snapshot.Count);
        }
        catch (ApiClientException ex)
        {
            StatusMessage = Strings.Format("GenericErrorFormat", ex.Message);
        }
    }

    private void RebuildTree()
    {
        Roots.Clear();
        foreach (var (guid, title) in RootDefs)
        {
            var rootNode = new BookmarkNodeViewModel(guid, title, isFolder: true, url: null, isWellKnownRoot: true);
            AddChildren(rootNode, guid);
            Roots.Add(rootNode);
        }
    }

    private void AddChildren(BookmarkNodeViewModel parent, Guid parentGuid)
    {
        var children = snapshot.Values.Where(n => n.ParentGuid == parentGuid).OrderBy(n => n.Position);
        foreach (var child in children)
        {
            var childVm = new BookmarkNodeViewModel(child.Guid, child.Title, child.NodeType == NodeType.Folder, child.Url, isWellKnownRoot: false);
            parent.Children.Add(childVm);
            if (child.NodeType == NodeType.Folder)
            {
                AddChildren(childVm, child.Guid);
            }
        }
    }

    private static bool IsWellKnownRoot(Guid guid) => WellKnownGuids.All.Contains(guid);

    public bool CanModify(BookmarkNodeViewModel? node) => node is not null && !node.IsWellKnownRoot;

    [RelayCommand]
    private async Task CreateBookmarkAsync() => await CreateAsync(NodeType.Bookmark);

    [RelayCommand]
    private async Task CreateFolderAsync() => await CreateAsync(NodeType.Folder);

    private async Task CreateAsync(NodeType nodeType)
    {
        if (context.Client is not { } client || SelectedNode is not { } parentVm)
        {
            DialogService.ShowError(Strings.Get("SelectFolderFirstError"));
            return;
        }

        if (!parentVm.IsWellKnownRoot && !parentVm.IsFolder)
        {
            DialogService.ShowError(Strings.Get("OnlyInsideFolderError"));
            return;
        }

        var title = DialogService.ShowTextInput(
            Strings.Get(nodeType == NodeType.Folder ? "NewFolderDialogTitle" : "NewBookmarkDialogTitle"), Strings.Get("TitleLabel"));
        if (string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        string? url = null;
        if (nodeType == NodeType.Bookmark)
        {
            url = DialogService.ShowTextInput(Strings.Get("NewBookmarkDialogTitle"), Strings.Get("UrlLabel"));
            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }
        }

        var parentGuid = parentVm.Guid;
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
                DialogService.ShowError(Strings.Format("CreateRejectedFormat", ack.RejectReason ?? Strings.Get("UnknownReason")));
                return;
            }

            snapshot[assignedGuid] = new LiveNode(assignedGuid, parentGuid, nodeType, title, url, position);

            var newVm = new BookmarkNodeViewModel(assignedGuid, title, nodeType == NodeType.Folder, url, isWellKnownRoot: false);
            parentVm.Children.Add(newVm);
            parentVm.IsExpanded = true;
        }
        catch (ApiClientException ex)
        {
            DialogService.ShowError(ex.Message);
        }
    }

    [RelayCommand]
    private async Task RenameAsync()
    {
        if (context.Client is not { } client || SelectedNode is not { } nodeVm || nodeVm.IsWellKnownRoot)
        {
            return;
        }

        if (!snapshot.TryGetValue(nodeVm.Guid, out var node))
        {
            return;
        }

        var newTitle = DialogService.ShowTextInput(Strings.Get("RenameDialogTitle"), Strings.Get("NewTitleLabel"));
        if (string.IsNullOrWhiteSpace(newTitle))
        {
            return;
        }

        var change = new NodeChangeDto
        {
            Operation = ChangeOperation.Update,
            ClientChangeId = Guid.NewGuid(),
            NodeGuid = nodeVm.Guid,
            Title = newTitle,
        };

        try
        {
            var ack = await client.PushChangeAsync(change);
            if (ack.Status == AckStatus.Rejected)
            {
                DialogService.ShowError(Strings.Format("UpdateRejectedFormat", ack.RejectReason ?? Strings.Get("UnknownReason")));
                return;
            }

            snapshot[nodeVm.Guid] = node with { Title = newTitle };
            nodeVm.Title = newTitle;
        }
        catch (ApiClientException ex)
        {
            DialogService.ShowError(ex.Message);
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (context.Client is not { } client || SelectedNode is not { } nodeVm || nodeVm.IsWellKnownRoot)
        {
            return;
        }

        if (!snapshot.TryGetValue(nodeVm.Guid, out var node))
        {
            return;
        }

        var hasChildren = snapshot.Values.Any(n => n.ParentGuid == nodeVm.Guid);
        var message = hasChildren
            ? Strings.Format("DeleteWithChildrenConfirmFormat", node.Title)
            : Strings.Format("DeleteConfirmFormat", node.Title);

        if (!DialogService.Confirm(message))
        {
            return;
        }

        var change = new NodeChangeDto
        {
            Operation = ChangeOperation.Delete,
            ClientChangeId = Guid.NewGuid(),
            NodeGuid = nodeVm.Guid,
        };

        try
        {
            var ack = await client.PushChangeAsync(change);
            if (ack.Status == AckStatus.Rejected)
            {
                DialogService.ShowError(Strings.Format("DeleteRejectedFormat", ack.RejectReason ?? Strings.Get("UnknownReason")));
                return;
            }

            RemoveFromSnapshotRecursive(nodeVm.Guid);
            var parent = FindParent(Roots, nodeVm);
            parent?.Children.Remove(nodeVm);
            SelectedNode = null;
        }
        catch (ApiClientException ex)
        {
            DialogService.ShowError(ex.Message);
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

    private static BookmarkNodeViewModel? FindParent(IEnumerable<BookmarkNodeViewModel> nodes, BookmarkNodeViewModel target)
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

    /// <summary>
    /// Trascinamento di <paramref name="draggedVm"/> su <paramref name="targetVm"/>: se il target è
    /// una cartella (o radice), il nodo diventa il suo ultimo figlio; altrimenti diventa fratello
    /// del target, inserito subito dopo.
    /// </summary>
    public async Task MoveNodeAsync(BookmarkNodeViewModel draggedVm, BookmarkNodeViewModel targetVm)
    {
        if (context.Client is not { } client || draggedVm == targetVm)
        {
            return;
        }

        if (draggedVm.IsWellKnownRoot)
        {
            DialogService.ShowError(Strings.Get("RootsCannotMoveError"));
            return;
        }

        if (!snapshot.TryGetValue(draggedVm.Guid, out var draggedNode))
        {
            return;
        }

        if (targetVm.IsFolder)
        {
            if (IsDescendantOf(targetVm.Guid, draggedVm.Guid))
            {
                DialogService.ShowError(Strings.Get("CannotMoveIntoDescendantError"));
                return;
            }
        }

        Guid newParentGuid;
        double newPosition;

        if (targetVm.IsFolder)
        {
            newParentGuid = targetVm.Guid;
            var currentMax = snapshot.Values.Where(n => n.ParentGuid == newParentGuid).Select(n => (double?)n.Position).Max();
            newPosition = FractionalIndexService.GetPositionForAppend(currentMax);
        }
        else
        {
            var target = snapshot[targetVm.Guid];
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
            NodeGuid = draggedVm.Guid,
            ParentGuid = newParentGuid,
            ClientKnownParentGuid = draggedNode.ParentGuid,
            Position = newPosition,
        };

        try
        {
            var ack = await client.PushChangeAsync(change);
            if (ack.Status == AckStatus.Rejected)
            {
                DialogService.ShowError(Strings.Format("MoveRejectedFormat", ack.RejectReason ?? Strings.Get("UnknownReason")));
                return;
            }

            snapshot[draggedVm.Guid] = draggedNode with { ParentGuid = newParentGuid, Position = newPosition };

            var oldParent = FindParent(Roots, draggedVm);
            oldParent?.Children.Remove(draggedVm);

            var newParentVm = targetVm.IsFolder ? targetVm : FindNode(Roots, newParentGuid);
            newParentVm?.Children.Add(draggedVm);
            if (newParentVm is not null)
            {
                newParentVm.IsExpanded = true;
            }
        }
        catch (ApiClientException ex)
        {
            DialogService.ShowError(ex.Message);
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

    private static BookmarkNodeViewModel? FindNode(IEnumerable<BookmarkNodeViewModel> nodes, Guid guid)
    {
        foreach (var node in nodes)
        {
            if (node.Guid == guid)
            {
                return node;
            }
            if (FindNode(node.Children, guid) is { } found)
            {
                return found;
            }
        }
        return null;
    }
}
