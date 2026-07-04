using ACBookSync.Core.Dtos;
using ACBookSync.Core.Services;
using ACBookSync.Server.Auth;
using Microsoft.AspNetCore.RateLimiting;

namespace ACBookSync.Server.Endpoints;

public static class SyncEndpoints
{
    public static void MapSyncEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sync").RequireAuthorization().RequireRateLimiting("default");

        group.MapGet("/changes", async (long since, int? take, ISyncService syncService, CancellationToken ct) =>
        {
            var result = await syncService.GetChangesSinceAsync(since, take ?? 0, ct);
            return Results.Ok(result);
        });

        group.MapPost("/changes", async (SyncPushRequestDto request, HttpContext http, ISyncService syncService, CancellationToken ct) =>
        {
            var deviceId = http.User.GetDeviceId();
            var result = await syncService.ApplyChangesAsync(deviceId, request.Changes, ct);
            return Results.Ok(result);
        });
    }
}
