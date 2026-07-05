using ACBookSync.Core.Abstractions;
using ACBookSync.Core.Data;
using ACBookSync.Core.Entities;
using ACBookSync.Core.Security;
using ACBookSync.Server.Auth;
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

        // Rotazione volontaria del proprio token mentre si è ancora autenticati come admin:
        // diversa dal recovery da token perso (ACBOOKSYNC_ADMIN_RESET_TOKEN, richiede accesso
        // diretto al server), qui basta essere già in possesso di un admin token valido.
        group.MapPost("/me/rotate-token", async (HttpContext http, AcBookSyncDbContext db, CancellationToken ct) =>
        {
            var result = await RotateTokenAsync(http.User.GetDeviceId(), db, ct);
            return result is null ? Results.NotFound() : Results.Ok(new RotateTokenResponse(result));
        });

        // Rigenera il token di un device QUALSIASI (non solo l'admin stesso): non è un modo per
        // "recuperare" il vecchio token (impossibile, se ne salva solo l'hash) ma per assegnarne
        // uno nuovo quando quello esistente è andato perso, senza dover cancellare e ricreare il
        // device (che perderebbe id/storico).
        group.MapPost("/{id:guid}/rotate-token", async (Guid id, AcBookSyncDbContext db, CancellationToken ct) =>
        {
            var result = await RotateTokenAsync(id, db, ct);
            return result is null ? Results.NotFound() : Results.Ok(new RotateTokenResponse(result));
        });
    }

    private static async Task<string?> RotateTokenAsync(Guid deviceId, AcBookSyncDbContext db, CancellationToken ct)
    {
        var device = await db.Devices.FindAsync([deviceId], ct);
        if (device is null)
        {
            return null;
        }

        var plainToken = TokenGenerator.GenerateToken();
        device.TokenHash = TokenHasher.Hash(plainToken);
        await db.SaveChangesAsync(ct);

        return plainToken;
    }

    public record CreateDeviceRequest(string Name);

    public record CreateDeviceResponse(Guid Id, string Name, string Token, DateTimeOffset CreatedAt);

    public record DeviceInfoResponse(Guid Id, string Name, DateTimeOffset CreatedAt, DateTimeOffset? LastSyncAt, bool IsRevoked, bool IsAdmin);

    public record RotateTokenResponse(string Token);
}
