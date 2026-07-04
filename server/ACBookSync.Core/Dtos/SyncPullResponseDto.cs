namespace ACBookSync.Core.Dtos;

/// <summary>Risposta di GET /api/sync/changes: pagina di modifiche successive al cursore richiesto.</summary>
public class SyncPullResponseDto
{
    public long NewCursor { get; set; }

    public List<NodeChangeDto> Changes { get; set; } = [];
}
