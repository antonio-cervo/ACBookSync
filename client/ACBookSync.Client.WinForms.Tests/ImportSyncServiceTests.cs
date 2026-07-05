using ACBookSync.Client.WinForms.Import;
using ACBookSync.Client.WinForms.Sync;
using ACBookSync.Core.Enums;

namespace ACBookSync.Client.WinForms.Tests;

public class ImportSyncServiceTests
{
    private static LiveNode ServerNode(Guid guid, NodeType nodeType, string title, string? url = null) =>
        new(guid, Guid.NewGuid(), nodeType, title, url, 0);

    [Fact]
    public void MatchBookmark_SameUrlAndTitle_ReturnsMatch()
    {
        var serverGuid = Guid.NewGuid();
        var siblings = new[] { ServerNode(serverGuid, NodeType.Bookmark, "Esempio", "https://example.com") };
        var staged = new StagedNode("Esempio", "https://example.com");

        var match = ImportSyncService.MatchBookmark(staged, siblings);

        Assert.NotNull(match);
        Assert.Equal(serverGuid, match.Guid);
    }

    [Fact]
    public void MatchBookmark_DifferentUrl_ReturnsNull()
    {
        var siblings = new[] { ServerNode(Guid.NewGuid(), NodeType.Bookmark, "Esempio", "https://example.com") };
        var staged = new StagedNode("Esempio", "https://other.com");

        Assert.Null(ImportSyncService.MatchBookmark(staged, siblings));
    }

    [Fact]
    public void MatchBookmark_DifferentTitleSameUrl_ReturnsNull()
    {
        var siblings = new[] { ServerNode(Guid.NewGuid(), NodeType.Bookmark, "Esempio", "https://example.com") };
        var staged = new StagedNode("Titolo diverso", "https://example.com");

        Assert.Null(ImportSyncService.MatchBookmark(staged, siblings));
    }

    [Fact]
    public void MatchFolder_SameTitle_ReturnsMatch()
    {
        var serverGuid = Guid.NewGuid();
        var siblings = new[] { ServerNode(serverGuid, NodeType.Folder, "Lavoro") };
        var staged = new StagedNode("Lavoro");

        var match = ImportSyncService.MatchFolder(staged, siblings);

        Assert.NotNull(match);
        Assert.Equal(serverGuid, match.Guid);
    }

    [Fact]
    public void MatchFolder_IgnoresBookmarksWithSameTitle()
    {
        var siblings = new[] { ServerNode(Guid.NewGuid(), NodeType.Bookmark, "Lavoro", "https://example.com") };
        var staged = new StagedNode("Lavoro");

        Assert.Null(ImportSyncService.MatchFolder(staged, siblings));
    }
}
