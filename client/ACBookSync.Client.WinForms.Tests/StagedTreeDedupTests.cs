using ACBookSync.Client.WinForms.Import;

namespace ACBookSync.Client.WinForms.Tests;

public class StagedTreeDedupTests
{
    [Fact]
    public void RemovesExactDuplicateBookmarksInSameFolder()
    {
        var folder = new StagedNode("Cartella");
        folder.Children.Add(new StagedNode("LDLC", "https://ldlc.com"));
        folder.Children.Add(new StagedNode("LDLC", "https://ldlc.com"));
        folder.Children.Add(new StagedNode("Altro", "https://altro.com"));

        var removed = StagedTreeDedup.RemoveDuplicates([folder]);

        Assert.Equal(1, removed);
        Assert.Equal(2, folder.Children.Count);
        Assert.Single(folder.Children, c => c.Title == "LDLC");
    }

    [Fact]
    public void KeepsSameTitleInDifferentFoldersUntouched()
    {
        var folderA = new StagedNode("A");
        folderA.Children.Add(new StagedNode("Link", "https://example.com"));
        var folderB = new StagedNode("B");
        folderB.Children.Add(new StagedNode("Link", "https://example.com"));
        var root = new StagedNode("Radice");
        root.Children.Add(folderA);
        root.Children.Add(folderB);

        var removed = StagedTreeDedup.RemoveDuplicates([root]);

        Assert.Equal(0, removed);
        Assert.Single(folderA.Children);
        Assert.Single(folderB.Children);
    }

    [Fact]
    public void DoesNotMergeFoldersWithSameTitle()
    {
        var root = new StagedNode("Radice");
        var folder1 = new StagedNode("Duplicata");
        folder1.Children.Add(new StagedNode("X", "https://x.com"));
        var folder2 = new StagedNode("Duplicata");
        folder2.Children.Add(new StagedNode("Y", "https://y.com"));
        root.Children.Add(folder1);
        root.Children.Add(folder2);

        var removed = StagedTreeDedup.RemoveDuplicates([root]);

        Assert.Equal(0, removed);
        Assert.Equal(2, root.Children.Count);
    }

    [Fact]
    public void RecursesIntoNestedFolders()
    {
        var root = new StagedNode("Radice");
        var sub = new StagedNode("Sub");
        sub.Children.Add(new StagedNode("Dup", "https://dup.com"));
        sub.Children.Add(new StagedNode("Dup", "https://dup.com"));
        root.Children.Add(sub);

        var removed = StagedTreeDedup.RemoveDuplicates([root]);

        Assert.Equal(1, removed);
        Assert.Single(sub.Children);
    }
}
