using ACBookSync.Core.Data;
using ACBookSync.Core.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ACBookSync.Server.Endpoints;

public static class ConflictEndpoints
{
    public static void MapConflictEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/conflicts", async (long? since, int? take, AcBookSyncDbContext db, CancellationToken ct) =>
        {
            var pageSize = Math.Min(take ?? 200, 500);

            var query = db.ConflictLog.AsQueryable();
            if (since.HasValue)
            {
                query = query.Where(c => c.Id > since.Value);
            }

            var entries = await query.OrderBy(c => c.Id).Take(pageSize).ToListAsync(ct);

            var dtos = entries.Select(e => new ConflictDto
            {
                Id = e.Id,
                NodeGuid = e.NodeGuid,
                CompetingParentGuidA = e.CompetingParentGuidA,
                CompetingParentGuidB = e.CompetingParentGuidB,
                WinningParentGuid = e.WinningParentGuid,
                ConflictType = e.ConflictType,
                DetectedAt = e.DetectedAt
            }).ToList();

            return Results.Ok(dtos);
        }).RequireAuthorization();
    }
}
