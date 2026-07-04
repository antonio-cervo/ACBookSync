namespace ACBookSync.Core.Dtos;

/// <summary>Risposta di POST /api/sync/changes: esito per ciascuna modifica e nuovo cursore.</summary>
public class SyncPushResponseDto
{
    public long NewCursor { get; set; }

    public List<NodeAckDto> Acks { get; set; } = [];
}
