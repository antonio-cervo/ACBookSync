using ACBookSync.Core.Dtos;

namespace ACBookSync.Core.Services;

public interface ISyncService
{
    /// <summary>Restituisce la pagina di modifiche successive al cursore dato (per polling incrementale).</summary>
    Task<SyncPullResponseDto> GetChangesSinceAsync(long since, int take, CancellationToken ct = default);

    /// <summary>Applica un batch di modifiche locali inviate da un device, con risoluzione conflitti e idempotenza.</summary>
    Task<SyncPushResponseDto> ApplyChangesAsync(Guid deviceId, IReadOnlyList<NodeChangeDto> changes, CancellationToken ct = default);
}
