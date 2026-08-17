using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ACBookSync.Client.Desktop.Resources;
using ACBookSync.Core.Dtos;

namespace ACBookSync.Client.Desktop.Api;

public enum ApiErrorKind
{
    Network,
    Unauthorized,
    Http,
}

public class ApiClientException(string message, ApiErrorKind kind, int? status = null) : Exception(message)
{
    public ApiErrorKind Kind { get; } = kind;

    public int? Status { get; } = status;
}

public record DeviceInfo(Guid Id, string Name, DateTimeOffset CreatedAt, DateTimeOffset? LastSyncAt, bool IsRevoked, bool IsAdmin);

public record CreatedDevice(Guid Id, string Name, string Token, DateTimeOffset CreatedAt);

/// <summary>
/// Client HTTP verso il server ACBookSync: usa un solo token admin sia per gli endpoint
/// /api/admin/* sia per /api/sync/* e /api/conflicts (l'admin è un device autenticato come
/// tutti gli altri, vedi BearerTokenAuthenticationHandler — nessuna restrizione aggiuntiva).
/// </summary>
public class AcBookSyncApiClient(string serverUrl, string adminToken) : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly HttpClient http = new() { BaseAddress = new Uri(TrimTrailingSlash(serverUrl) + "/") };

    private static string TrimTrailingSlash(string url) => url.EndsWith('/') ? url[..^1] : url;

    private HttpRequestMessage NewRequest(HttpMethod method, string relativeUrl)
    {
        var request = new HttpRequestMessage(method, relativeUrl);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", adminToken);
        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (HttpRequestException)
        {
            throw new ApiClientException(Strings.Get("ApiErrorNetwork"), ApiErrorKind.Network);
        }

        if (response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
        {
            throw new ApiClientException(Strings.Get("ApiErrorUnauthorized"), ApiErrorKind.Unauthorized, (int)response.StatusCode);
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new ApiClientException(Strings.Format("ApiErrorHttpFormat", (int)response.StatusCode), ApiErrorKind.Http, (int)response.StatusCode);
        }

        return response;
    }

    /// <summary>GET /health — nessuna autenticazione.</summary>
    public async Task<bool> CheckHealthAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await http.GetAsync("health", ct);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    public async Task<List<DeviceInfo>> ListDevicesAsync(CancellationToken ct = default)
    {
        var response = await SendAsync(NewRequest(HttpMethod.Get, "api/admin/devices"), ct);
        return await response.Content.ReadFromJsonAsync<List<DeviceInfo>>(JsonOptions, ct) ?? [];
    }

    public async Task<CreatedDevice> CreateDeviceAsync(string name, CancellationToken ct = default)
    {
        var request = NewRequest(HttpMethod.Post, "api/admin/devices");
        request.Content = JsonContent.Create(new { name }, options: JsonOptions);
        var response = await SendAsync(request, ct);
        return await response.Content.ReadFromJsonAsync<CreatedDevice>(JsonOptions, ct)
            ?? throw new ApiClientException(Strings.Get("ApiErrorInvalidResponse"), ApiErrorKind.Http);
    }

    public async Task RevokeDeviceAsync(Guid id, CancellationToken ct = default)
    {
        await SendAsync(NewRequest(HttpMethod.Post, $"api/admin/devices/{id}/revoke"), ct);
    }

    /// <summary>Rigenera il token dell'admin corrente. Il chiamante deve salvare subito il nuovo token.</summary>
    public async Task<string> RotateMyTokenAsync(CancellationToken ct = default) =>
        await RotateTokenAsync("api/admin/devices/me/rotate-token", ct);

    /// <summary>
    /// Rigenera il token di un device qualsiasi (non necessariamente quello con cui si è
    /// autenticati): non "recupera" il vecchio token, ne assegna uno nuovo invalidando il
    /// precedente. Se il device rigenerato è quello con cui questo stesso client è connesso,
    /// il chiamante deve aggiornare subito il proprio token salvato (vedi ClientContext.UpdateToken).
    /// </summary>
    public async Task<string> RotateDeviceTokenAsync(Guid deviceId, CancellationToken ct = default) =>
        await RotateTokenAsync($"api/admin/devices/{deviceId}/rotate-token", ct);

    private async Task<string> RotateTokenAsync(string relativeUrl, CancellationToken ct)
    {
        var response = await SendAsync(NewRequest(HttpMethod.Post, relativeUrl), ct);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, ct);
        return body.GetProperty("token").GetString()
            ?? throw new ApiClientException(Strings.Get("ApiErrorInvalidResponse"), ApiErrorKind.Http);
    }

    /// <summary>GET /api/sync/changes?since=&take=</summary>
    public async Task<SyncPullResponseDto> PullChangesAsync(long since, int? take = null, CancellationToken ct = default)
    {
        var query = take.HasValue ? $"api/sync/changes?since={since}&take={take}" : $"api/sync/changes?since={since}";
        var response = await SendAsync(NewRequest(HttpMethod.Get, query), ct);
        return await response.Content.ReadFromJsonAsync<SyncPullResponseDto>(JsonOptions, ct)
            ?? throw new ApiClientException(Strings.Get("ApiErrorInvalidResponse"), ApiErrorKind.Http);
    }

    /// <summary>
    /// Pull completo dell'intero changelog a partire da 0, pagina per pagina finché il cursore
    /// smette di avanzare — stessa logica di fetchAllChangesSince lato estensione.
    /// </summary>
    public async Task<List<NodeChangeDto>> PullAllChangesAsync(CancellationToken ct = default)
    {
        var all = new List<NodeChangeDto>();
        long cursor = 0;

        while (true)
        {
            var page = await PullChangesAsync(cursor, ct: ct);
            all.AddRange(page.Changes);

            if (page.Changes.Count == 0 || page.NewCursor == cursor)
            {
                break;
            }

            cursor = page.NewCursor;
        }

        return all;
    }

    /// <summary>POST /api/sync/changes — un singolo change, per le azioni immediate della UI.</summary>
    public async Task<NodeAckDto> PushChangeAsync(NodeChangeDto change, CancellationToken ct = default)
    {
        var result = await PushChangesAsync([change], ct);
        return result.Acks[0];
    }

    public async Task<SyncPushResponseDto> PushChangesAsync(IReadOnlyList<NodeChangeDto> changes, CancellationToken ct = default)
    {
        var request = NewRequest(HttpMethod.Post, "api/sync/changes");
        request.Content = JsonContent.Create(new SyncPushRequestDto { Changes = [.. changes] }, options: JsonOptions);
        var response = await SendAsync(request, ct);
        return await response.Content.ReadFromJsonAsync<SyncPushResponseDto>(JsonOptions, ct)
            ?? throw new ApiClientException(Strings.Get("ApiErrorInvalidResponse"), ApiErrorKind.Http);
    }

    public async Task<List<ConflictDto>> GetConflictsAsync(CancellationToken ct = default)
    {
        var response = await SendAsync(NewRequest(HttpMethod.Get, "api/conflicts?take=500"), ct);
        return await response.Content.ReadFromJsonAsync<List<ConflictDto>>(JsonOptions, ct) ?? [];
    }

    public void Dispose() => http.Dispose();
}
