namespace ACBookSync.Client.WinForms.Import;

/// <summary>
/// Rimuove i preferiti (non le cartelle) con stesso titolo+url già presenti nella stessa cartella
/// di un albero di lavoro: tipico di export accumulati nel tempo, dove lo stesso link finisce
/// salvato più volte. Il dedup verso il server (ImportSyncService.MergeIntoServerAsync) confronta
/// solo contro ciò che è già sul server, non contro sé stesso all'interno dello stesso import —
/// da qui l'utilità di un passaggio esplicito qui prima di mergiare.
/// </summary>
public static class StagedTreeDedup
{
    /// <summary>Applica la dedup ricorsivamente su una lista di radici (o di figli), ritorna il numero di preferiti rimossi.</summary>
    public static int RemoveDuplicates(IEnumerable<StagedNode> roots) => roots.Sum(root => DedupChildren(root.Children));

    private static int DedupChildren(List<StagedNode> children)
    {
        var seen = new HashSet<(string Title, string? Url)>();
        var toRemove = new List<StagedNode>();
        var removed = 0;

        foreach (var child in children)
        {
            if (child.IsFolder)
            {
                // Le cartelle con lo stesso nome non vengono unite automaticamente (potrebbero
                // avere contenuto diverso): si va solo in ricorsione sui loro figli.
                removed += DedupChildren(child.Children);
            }
            else if (!seen.Add((child.Title, child.Url)))
            {
                toRemove.Add(child);
            }
        }

        foreach (var duplicate in toRemove)
        {
            children.Remove(duplicate);
            removed++;
        }

        return removed;
    }
}
