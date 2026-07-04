using Microsoft.AspNetCore.Authentication;

namespace ACBookSync.Server.Auth;

/// <summary>Nessuna opzione aggiuntiva necessaria: lo schema legge solo l'header Authorization.</summary>
public class BearerTokenAuthenticationSchemeOptions : AuthenticationSchemeOptions
{
}
