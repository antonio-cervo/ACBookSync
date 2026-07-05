namespace ACBookSync.Client.WinForms.Import;

/// <summary>
/// Nodo dell'area di lavoro locale: preferiti importati da file (o creati a mano nella tab
/// Importati), lavorabili liberamente (rinomina, sposta, elimina) senza toccare il server finché
/// non si sceglie esplicitamente "Unisci" o "Sostituisci".
/// </summary>
public class StagedNode(string title, string? url = null)
{
    public string Title { get; set; } = title;

    /// <summary>Null per una cartella, valorizzato per un preferito.</summary>
    public string? Url { get; set; } = url;

    public List<StagedNode> Children { get; } = [];

    public bool IsFolder => Url is null;

    public static StagedNode FromImported(ImportedNode imported)
    {
        var node = new StagedNode(imported.Title, imported.Url);
        foreach (var child in imported.Children)
        {
            node.Children.Add(FromImported(child));
        }
        return node;
    }
}
