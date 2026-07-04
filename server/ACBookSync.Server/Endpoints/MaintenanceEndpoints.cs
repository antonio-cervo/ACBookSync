using ACBookSync.Core.Abstractions;
using ACBookSync.Core.Data;
using ACBookSync.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace ACBookSync.Server.Endpoints;

public static class MaintenanceEndpoints
{
    public static void MapMaintenanceEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/maintenance/purge-tombstones", async (int? olderThanDays, AcBookSyncDbContext db, IClock clock, ILogger<Program> logger, CancellationToken ct) =>
        {
            var threshold = clock.UtcNow.AddDays(-(olderThanDays ?? 90));

            // Sqlite non traduce il confronto "< threshold" su DateTimeOffset: si filtra lato client
            // dopo aver ristretto la query ai soli nodi tombstoned (IsDeleted, bool, traducibile).
            var candidates = (await db.Nodes
                    .Where(n => n.IsDeleted)
                    .ToListAsync(ct))
                .Where(n => n.DeletedAt is not null && n.DeletedAt < threshold)
                .ToList();

            // Un nodo tombstoned può essere cancellato fisicamente solo se non ha più alcun figlio
            // (eliminato o meno) che lo referenzi come parent, altrimenti si romperebbe il vincolo FK
            // self-referenziale o si lascerebbe un riferimento orfano. Si procede a round successivi
            // finché non si trovano più foglie eliminabili nel gruppo dei candidati.
            var purged = new List<BookmarkNode>();
            bool foundLeafThisRound;

            do
            {
                foundLeafThisRound = false;

                foreach (var candidate in candidates.Except(purged).ToList())
                {
                    var hasChildren = await db.Nodes.AnyAsync(n => n.ParentGuid == candidate.Guid, ct);
                    if (hasChildren)
                    {
                        continue;
                    }

                    purged.Add(candidate);
                    db.Nodes.Remove(candidate);
                    foundLeafThisRound = true;
                }
            } while (foundLeafThisRound);

            await db.SaveChangesAsync(ct);

            logger.LogInformation("Purge tombstone: {Count} nodi rimossi fisicamente (soglia {Threshold})", purged.Count, threshold);

            return Results.Ok(new { PurgedCount = purged.Count });
        }).RequireAuthorization("AdminOnly");
    }
}
