using ACBookSync.Client.WinForms.Import;

namespace ACBookSync.Client.WinForms.Tests;

public class HtmlBookmarkParserTests
{
    [Fact]
    public void ParsesToolbarFolderWithFlatBookmarks()
    {
        const string html = """
            <!DOCTYPE NETSCAPE-Bookmark-file-1>
            <DL><p>
                <DT><H3 PERSONAL_TOOLBAR_FOLDER="true">Barra dei preferiti</H3>
                <DL><p>
                    <DT><A HREF="https://example.com">Esempio</A>
                    <DT><A HREF="https://another.com">Un altro</A>
                </DL><p>
            </DL><p>
            """;

        var root = HtmlBookmarkParser.Parse(html);

        Assert.Single(root.Children);
        var toolbar = root.Children[0];
        Assert.True(toolbar.IsPersonalToolbarFolder);
        Assert.Equal("Barra dei preferiti", toolbar.Title);
        Assert.Equal(2, toolbar.Children.Count);
        Assert.Equal("Esempio", toolbar.Children[0].Title);
        Assert.Equal("https://example.com", toolbar.Children[0].Url);
        Assert.False(toolbar.Children[0].IsFolder);
    }

    [Fact]
    public void ParsesNestedFoldersAtArbitraryDepth()
    {
        const string html = """
            <DL><p>
                <DT><H3>Cartella A</H3>
                <DL><p>
                    <DT><H3>Sottocartella</H3>
                    <DL><p>
                        <DT><A HREF="https://deep.example.com">Profondo</A>
                    </DL><p>
                    <DT><A HREF="https://sibling.example.com">Fratello</A>
                </DL><p>
            </DL><p>
            """;

        var root = HtmlBookmarkParser.Parse(html);

        var folderA = root.Children[0];
        Assert.Equal("Cartella A", folderA.Title);
        Assert.Equal(2, folderA.Children.Count);

        var sub = folderA.Children[0];
        Assert.True(sub.IsFolder);
        Assert.Equal("Sottocartella", sub.Title);
        Assert.Single(sub.Children);
        Assert.Equal("https://deep.example.com", sub.Children[0].Url);

        var sibling = folderA.Children[1];
        Assert.False(sibling.IsFolder);
        Assert.Equal("Fratello", sibling.Title);
    }

    [Fact]
    public void DecodesHtmlEntitiesInTitlesAndUrls()
    {
        const string html = """
            <DL><p>
                <DT><A HREF="https://example.com/?a=1&amp;b=2">Tom &amp; Jerry&#39;s</A>
            </DL><p>
            """;

        var root = HtmlBookmarkParser.Parse(html);

        var bookmark = root.Children[0];
        Assert.Equal("Tom & Jerry's", bookmark.Title);
        Assert.Equal("https://example.com/?a=1&b=2", bookmark.Url);
    }

    [Fact]
    public void IgnoresIconAttributeContentWithoutBreakingParsing()
    {
        const string html = """
            <DL><p>
                <DT><A HREF="https://example.com" ICON="data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAABAAAAAQCAYAAAAf8/9h">Con icona</A>
                <DT><A HREF="https://after-icon.example.com">Dopo</A>
            </DL><p>
            """;

        var root = HtmlBookmarkParser.Parse(html);

        Assert.Equal(2, root.Children.Count);
        Assert.Equal("Con icona", root.Children[0].Title);
        Assert.Equal("https://example.com", root.Children[0].Url);
        Assert.Equal("Dopo", root.Children[1].Title);
    }
}
