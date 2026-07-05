using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using ACBookSync.Core.Abstractions;
using ACBookSync.Core.Data;
using ACBookSync.Core.Services;
using ACBookSync.Server.Auth;
using ACBookSync.Server.Endpoints;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// --- Configurazione ---
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? "Data Source=acbooksync.db";

var allowedCorsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

// --- Servizi ---
builder.Services.AddDbContext<AcBookSyncDbContext>(options => options.UseSqlite(connectionString));

// Gli enum viaggiano come stringhe (es. "Create", "Folder") sia in request che in response:
// più leggibile nei test manuali e indispensabile per il client JS dell'estensione (fasi successive).
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<IConflictResolver, ConflictResolver>();
builder.Services.AddScoped<ISyncService, SyncService>();

builder.Services
    .AddAuthentication(BearerTokenAuthenticationHandler.SchemeName)
    .AddScheme<BearerTokenAuthenticationSchemeOptions, BearerTokenAuthenticationHandler>(
        BearerTokenAuthenticationHandler.SchemeName, _ => { });

builder.Services.AddAuthorization(options =>
{
    // Protetto di default: ogni endpoint richiede un device autenticato salvo AllowAnonymous esplicito.
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    options.AddPolicy("AdminOnly", policy => policy.RequireClaim("admin", "true"));
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Policy generica: partizionata per device autenticato (o IP se anonimo), finestra fissa.
    options.AddPolicy("default", context =>
    {
        var partitionKey = context.User.FindFirst("deviceId")?.Value
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(1),
            PermitLimit = 100,
            QueueLimit = 0
        });
    });

    // Policy più restrittiva per la gestione device (creazione/revoca token).
    options.AddPolicy("admin-devices", context =>
    {
        var partitionKey = context.User.FindFirst("deviceId")?.Value
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(1),
            PermitLimit = 20,
            QueueLimit = 0
        });
    });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("ExtensionOrigins", policy =>
    {
        if (allowedCorsOrigins.Length > 0)
        {
            policy.WithOrigins(allowedCorsOrigins).AllowAnyHeader().AllowAnyMethod();
        }
    });
});

builder.Services.AddHealthChecks().AddDbContextCheck<AcBookSyncDbContext>();

var app = builder.Build();

// --- Migrazione + seed all'avvio ---
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AcBookSyncDbContext>();
    var clock = scope.ServiceProvider.GetRequiredService<IClock>();
    var startupLogger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    db.Database.Migrate();

    var adminSeedToken = Environment.GetEnvironmentVariable("ACBOOKSYNC_ADMIN_SEED_TOKEN");
    // Recovery per un admin token perso: se impostata, sovrascrive quello esistente ad ogni avvio.
    // Va rimossa dall'ambiente subito dopo l'uso, altrimenti il token verrebbe rigenerato ad ogni riavvio.
    var adminResetToken = Environment.GetEnvironmentVariable("ACBOOKSYNC_ADMIN_RESET_TOKEN");
    await DbInitializer.InitializeAsync(db, clock, adminSeedToken, adminResetToken, startupLogger);
}

// --- Pipeline ---
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseCors("ExtensionOrigins");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();

app.MapSyncEndpoints();
app.MapConflictEndpoints();
app.MapAdminDeviceEndpoints();
app.MapMaintenanceEndpoints();

app.Run();

// Necessario per rendere Program visibile a WebApplicationFactory nei test di integrazione futuri.
public partial class Program;
