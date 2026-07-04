using ACBookSync.Core.Abstractions;
using ACBookSync.Core.Data;
using ACBookSync.Core.Entities;
using ACBookSync.Core.Security;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace ACBookSync.Server.Endpoints;

public static class AdminDeviceEndpoints
{
    public static void MapAdminDeviceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/devices").RequireAuthorization("AdminOnly").RequireRateLimiting("admin-devices");

        group.MapPost("", async (CreateDeviceRequest request, AcBookSyncDbContext db, IClock clock, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return Results.BadRequest("Name obbligatorio");
            }

            // Il token in chiaro viene restituito solo in questa risposta: non verrà mai più recuperabile.
            var plainToken = TokenGenerator.GenerateToken();

            var device = new Device
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                TokenHash = TokenHasher.Hash(plainToken),
                CreatedAt = clock.UtcNow,
                LastSyncAt = null,
                IsRevoked = false,
                IsAdmin = false
            };

            db.Devices.Add(device);
            await db.SaveChangesAsync(ct);

            return Results.Ok(new CreateDeviceResponse(device.Id, device.Name, plainToken, device.CreatedAt));
        });

        group.MapGet("", async (AcBookSyncDbContext db, CancellationToken ct) =>
        {
            // Sqlite non sa tradurre un ORDER BY su DateTimeOffset lato server: si ordina lato client.
            var devices = (await db.Devices
                    .Select(d => new DeviceInfoResponse(d.Id, d.Name, d.CreatedAt, d.LastSyncAt, d.IsRevoked, d.IsAdmin))
                    .ToListAsync(ct))
                .OrderBy(d => d.CreatedAt)
                .ToList();

            return Results.Ok(devices);
        });

        group.MapPost("/{id:guid}/revoke", async (Guid id, AcBookSyncDbContext db, CancellationToken ct) =>
        {
            var device = await db.Devices.FindAsync([id], ct);
            if (device is null)
            {
                return Results.NotFound();
            }

            device.IsRevoked = true;
            await db.SaveChangesAsync(ct);

            return Results.NoContent();
        });
    }

    public record CreateDeviceRequest(string Name);

    public record CreateDeviceResponse(Guid Id, string Name, string Token, DateTimeOffset CreatedAt);

    public record DeviceInfoResponse(Guid Id, string Name, DateTimeOffset CreatedAt, DateTimeOffset? LastSyncAt, bool IsRevoked, bool IsAdmin);
}
