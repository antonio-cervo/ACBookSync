using System.Security.Claims;

namespace ACBookSync.Server.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>Estrae il deviceId dal claim impostato da <see cref="BearerTokenAuthenticationHandler"/>.</summary>
    public static Guid GetDeviceId(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue("deviceId");
        return Guid.Parse(value ?? throw new InvalidOperationException("Claim deviceId assente: endpoint non protetto correttamente"));
    }
}
