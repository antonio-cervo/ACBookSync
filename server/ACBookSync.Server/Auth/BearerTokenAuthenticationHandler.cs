using System.Security.Claims;
using System.Text.Encodings.Web;
using ACBookSync.Core.Data;
using ACBookSync.Core.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ACBookSync.Server.Auth;

/// <summary>
/// Schema di autenticazione bearer custom: token lunghi generati casualmente, di cui viene
/// persistito solo l'hash SHA-256. Nessun OAuth/Identity Server, autenticazione interna
/// device-to-server pensata per un piccolo numero di client fidati.
/// </summary>
public class BearerTokenAuthenticationHandler(
    IOptionsMonitor<BearerTokenAuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    AcBookSyncDbContext db)
    : AuthenticationHandler<BearerTokenAuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "DeviceBearer";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var authHeaderValues))
        {
            return AuthenticateResult.NoResult();
        }

        var headerValue = authHeaderValues.ToString();
        if (!headerValue.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var token = headerValue["Bearer ".Length..].Trim();
        if (string.IsNullOrEmpty(token))
        {
            return AuthenticateResult.Fail("Token mancante");
        }

        var tokenHash = TokenHasher.Hash(token);

        // Lookup indicizzato sull'hash, poi confronto in tempo costante come ulteriore difesa.
        var device = await db.Devices.FirstOrDefaultAsync(d => d.TokenHash == tokenHash);

        if (device is null || device.IsRevoked || !TokenHasher.Matches(token, device.TokenHash))
        {
            return AuthenticateResult.Fail("Token non valido o revocato");
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, device.Id.ToString()),
            new("deviceId", device.Id.ToString())
        };

        if (device.IsAdmin)
        {
            claims.Add(new Claim("admin", "true"));
        }

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);

        return AuthenticateResult.Success(ticket);
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }
}
