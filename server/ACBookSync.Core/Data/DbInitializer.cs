using ACBookSync.Core.Abstractions;
using ACBookSync.Core.Entities;
using ACBookSync.Core.Enums;
using ACBookSync.Core.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ACBookSync.Core.Data;

/// <summary>
/// Inizializzazione idempotente del DB: crea le 3 radici canoniche se assenti e, alla
/// primissima esecuzione, il device admin a partire dal seed token letto da variabile d'ambiente.
/// </summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(
        AcBookSyncDbContext db,
        IClock clock,
        string? adminSeedToken,
        string? adminResetToken,
        ILogger logger,
        CancellationToken ct = default)
    {
        await EnsureRootsAsync(db, clock, ct);
        await EnsureAdminDeviceAsync(db, clock, adminSeedToken, logger, ct);
        await ApplyAdminResetTokenAsync(db, clock, adminResetToken, logger, ct);
    }

    private static async Task EnsureRootsAsync(AcBookSyncDbContext db, IClock clock, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var rootDefinitions = new (Guid Guid, string Title)[]
        {
            (WellKnownGuids.Toolbar, "Barra dei preferiti"),
            (WellKnownGuids.Other, "Altri preferiti"),
            (WellKnownGuids.Mobile, "Preferiti da mobile")
        };

        foreach (var (guid, title) in rootDefinitions)
        {
            var exists = await db.Nodes.AnyAsync(n => n.Guid == guid, ct);
            if (exists)
            {
                continue;
            }

            db.Nodes.Add(new BookmarkNode
            {
                Guid = guid,
                ParentGuid = null,
                NodeType = NodeType.Folder,
                Title = title,
                Url = null,
                Position = 0,
                DateAdded = now,
                LastModified = now,
                IsDeleted = false,
                DeviceOriginId = null
            });
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task EnsureAdminDeviceAsync(AcBookSyncDbContext db, IClock clock, string? adminSeedToken, ILogger logger, CancellationToken ct)
    {
        var adminExists = await db.Devices.AnyAsync(d => d.IsAdmin, ct);
        if (adminExists)
        {
            // Un riavvio successivo non deve ricreare/sovrascrivere l'admin: eviterebbe di
            // invalidare un token admin già in uso da un client WinForms.
            return;
        }

        if (string.IsNullOrWhiteSpace(adminSeedToken))
        {
            logger.LogWarning("Nessun device admin presente e ACBOOKSYNC_ADMIN_SEED_TOKEN non impostato: avvio senza token admin.");
            return;
        }

        db.Devices.Add(new Device
        {
            Id = Guid.NewGuid(),
            Name = "admin-seed",
            TokenHash = TokenHasher.Hash(adminSeedToken),
            CreatedAt = clock.UtcNow,
            LastSyncAt = null,
            IsRevoked = false,
            IsAdmin = true
        });

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Device admin creato a partire dal seed token di ambiente.");
    }

    /// <summary>
    /// Percorso di recovery per un admin token perso: a differenza del seed (solo se non esiste
    /// ancora nessun admin), questo sovrascrive il token dell'admin esistente ogni volta che la
    /// variabile d'ambiente è impostata all'avvio. Deliberatamente non esposto via API: chi può
    /// impostare variabili d'ambiente e riavviare il processo ha già accesso diretto alla macchina,
    /// che è l'unico confine di fiducia sensato per un sistema self-hosted a singolo utente.
    /// </summary>
    private static async Task ApplyAdminResetTokenAsync(AcBookSyncDbContext db, IClock clock, string? adminResetToken, ILogger logger, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(adminResetToken))
        {
            return;
        }

        var admin = await db.Devices.FirstOrDefaultAsync(d => d.IsAdmin, ct);
        if (admin is null)
        {
            db.Devices.Add(new Device
            {
                Id = Guid.NewGuid(),
                Name = "admin-seed",
                TokenHash = TokenHasher.Hash(adminResetToken),
                CreatedAt = clock.UtcNow,
                LastSyncAt = null,
                IsRevoked = false,
                IsAdmin = true
            });
            logger.LogWarning("Nessun device admin presente: creato da ACBOOKSYNC_ADMIN_RESET_TOKEN.");
        }
        else
        {
            admin.TokenHash = TokenHasher.Hash(adminResetToken);
            admin.IsRevoked = false;
            logger.LogWarning("Token admin rigenerato da ACBOOKSYNC_ADMIN_RESET_TOKEN.");
        }

        await db.SaveChangesAsync(ct);
    }
}
