namespace ACBookSync.Core.Services;

/// <summary>
/// Calcola posizioni frazionarie per l'ordinamento dei fratelli senza dover
/// riscrivere gli indici di tutti gli altri nodi ad ogni inserimento/spostamento.
/// </summary>
public static class FractionalIndexService
{
    /// <summary>Gap di default tra due posizioni consecutive: lascia ampio spazio per inserimenti futuri.</summary>
    public const double DefaultGap = 65536.0;

    /// <summary>Soglia sotto la quale due posizioni sono considerate "attaccate" e serve un ribilanciamento.</summary>
    private const double RebalanceThreshold = 1e-9;

    /// <summary>Posizione per un nodo aggiunto in coda, dato il massimo attuale tra i fratelli (null se lista vuota).</summary>
    public static double GetPositionForAppend(double? currentMax)
    {
        return currentMax.HasValue ? currentMax.Value + DefaultGap : DefaultGap;
    }

    /// <summary>Posizione intermedia tra due fratelli (before/after possono essere null se in testa/coda alla lista).</summary>
    public static double GetPositionBetween(double? before, double? after)
    {
        if (before is null && after is null)
        {
            return DefaultGap;
        }

        if (before is null)
        {
            return after!.Value - DefaultGap;
        }

        if (after is null)
        {
            return before.Value + DefaultGap;
        }

        return (before.Value + after.Value) / 2.0;
    }

    /// <summary>Indica se il gap tra due posizioni consecutive è ormai troppo piccolo per inserire ancora in mezzo.</summary>
    public static bool NeedsRebalance(double before, double after)
    {
        return after - before < RebalanceThreshold;
    }

    /// <summary>
    /// Riassegna le posizioni di una lista di fratelli già ordinati, con uno step fisso ampio.
    /// Operazione rara, da eseguire solo quando <see cref="NeedsRebalance"/> lo richiede.
    /// </summary>
    public static IReadOnlyDictionary<Guid, double> RebalanceSiblings(IReadOnlyList<Guid> orderedNodeGuids)
    {
        var result = new Dictionary<Guid, double>();
        for (var i = 0; i < orderedNodeGuids.Count; i++)
        {
            result[orderedNodeGuids[i]] = (i + 1) * DefaultGap;
        }

        return result;
    }
}
