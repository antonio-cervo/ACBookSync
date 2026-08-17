using ACBookSync.Client.Desktop.Resources;
using BookmarksManager;

namespace ACBookSync.Client.Desktop.Import;

/// <summary>Nodo grezzo risultante dal parsing di un file di export (prima di qualunque mappatura sulle radici canoniche).</summary>
public class ImportedNode
{
    public required string Title { get; init; }

    /// <summary>Null per una cartella, valorizzato per un preferito.</summary>
    public string? Url { get; init; }

    public bool IsPersonalToolbarFolder { get; init; }

    public List<ImportedNode> Children { get; } = [];

    public bool IsFolder => Url is null;
}

/// <summary>
/// Parser per il formato "Netscape Bookmark File" (DOCTYPE NETSCAPE-Bookmark-file-1), lo standard
/// de facto usato da Chrome/Firefox/Edge per l'export dei preferiti. Thin wrapper sopra il pacchetto
/// NuGet BookmarksManager (MIT), che gestisce già il parsing HTML permissivo (DT/P mai chiusi),
/// il rilevamento encoding e gli attributi custom — qui si converte solo il suo BookmarkFolder/
/// BookmarkLink nel modello ImportedNode usato dal resto del client.
/// </summary>
public static class HtmlBookmarkParser
{
    /// <summary>Ritorna il nodo radice implicito del file (il DL più esterno): i suoi Children sono i folder/bookmark di primo livello.</summary>
    public static ImportedNode Parse(string html)
    {
        var reader = new NetscapeBookmarksReader();
        var root = reader.Read(html);
        return Convert(root);
    }

    private static ImportedNode Convert(BookmarkFolder folder)
    {
        var isToolbar = folder.Attributes.TryGetValue("personal_toolbar_folder", out var value)
            && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

        var node = new ImportedNode
        {
            Title = folder.Title ?? "",
            Url = null,
            IsPersonalToolbarFolder = isToolbar,
        };

        foreach (var item in folder)
        {
            node.Children.Add(item switch
            {
                BookmarkFolder subFolder => Convert(subFolder),
                BookmarkLink link => new ImportedNode { Title = link.Title ?? "", Url = link.Url ?? "" },
                _ => throw new NotSupportedException(Strings.Format("UnsupportedBookmarkTypeFormat", item.GetType())),
            });
        }

        return node;
    }
}
