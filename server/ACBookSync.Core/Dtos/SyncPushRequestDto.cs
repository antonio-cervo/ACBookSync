namespace ACBookSync.Core.Dtos;

/// <summary>Corpo della richiesta POST /api/sync/changes: batch di modifiche locali di un device.</summary>
public class SyncPushRequestDto
{
    public List<NodeChangeDto> Changes { get; set; } = [];
}
