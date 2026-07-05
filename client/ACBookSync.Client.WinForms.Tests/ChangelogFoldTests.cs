using ACBookSync.Client.WinForms.Sync;
using ACBookSync.Core.Dtos;
using ACBookSync.Core.Enums;

namespace ACBookSync.Client.WinForms.Tests;

public class ChangelogFoldTests
{
    private static NodeChangeDto Change(
        ChangeOperation operation,
        Guid nodeGuid,
        Guid? parentGuid = null,
        NodeType? nodeType = null,
        string? title = null,
        string? url = null,
        double? position = null,
        bool? isDeleted = null) => new()
    {
        Operation = operation,
        NodeGuid = nodeGuid,
        ParentGuid = parentGuid,
        NodeType = nodeType,
        Title = title,
        Url = url,
        Position = position,
        IsDeleted = isDeleted,
    };

    [Fact]
    public void CreateUpdateMove_SameNodeGuid_ProducesOneStateWithLastEntryFields()
    {
        var guid = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var parentA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var parentB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        var changes = new[]
        {
            Change(ChangeOperation.Create, guid, parentA, NodeType.Bookmark, "Originale", "https://a.example.com", 1),
            Change(ChangeOperation.Update, guid, parentA, NodeType.Bookmark, "Aggiornato", "https://a.example.com", 1),
            Change(ChangeOperation.Move, guid, parentB, NodeType.Bookmark, "Aggiornato", "https://a.example.com", 2),
        };

        var snapshot = ChangelogFold.FoldToSnapshot(changes);

        Assert.Single(snapshot);
        var node = snapshot[guid];
        Assert.Equal(parentB, node.ParentGuid);
        Assert.Equal(NodeType.Bookmark, node.NodeType);
        Assert.Equal("Aggiornato", node.Title);
        Assert.Equal("https://a.example.com", node.Url);
        Assert.Equal(2, node.Position);
    }

    [Fact]
    public void SequenceEndingInDelete_NodeAbsentFromSnapshot()
    {
        var guid = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var parentA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

        var changes = new[]
        {
            Change(ChangeOperation.Create, guid, parentA, NodeType.Bookmark, "X", isDeleted: false),
            Change(ChangeOperation.Delete, guid, isDeleted: true),
        };

        var snapshot = ChangelogFold.FoldToSnapshot(changes);

        Assert.False(snapshot.ContainsKey(guid));
    }

    [Fact]
    public void NodeUntouchedAfterInitialCreate_KeepsCreateValues()
    {
        var guid = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var parentA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

        var changes = new[]
        {
            Change(ChangeOperation.Create, guid, parentA, NodeType.Folder, "Cartella", url: null, position: 5),
        };

        var snapshot = ChangelogFold.FoldToSnapshot(changes);

        var node = snapshot[guid];
        Assert.Equal(parentA, node.ParentGuid);
        Assert.Equal(NodeType.Folder, node.NodeType);
        Assert.Equal("Cartella", node.Title);
        Assert.Null(node.Url);
        Assert.Equal(5, node.Position);
    }
}
