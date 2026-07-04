// Client HTTP puro (nessuna dipendenza da browser.*/chrome.*): un unico punto che parla
// con il protocollo di sync del server (vedi server/ACBookSync.Server/Endpoints/SyncEndpoints.cs).
import type { NodeChangeDto, SyncPullResponseDto, SyncPushResponseDto } from "./types";

export type ApiErrorKind = "network" | "unauthorized" | "http";

export class ApiClientError extends Error {
  constructor(
    message: string,
    public readonly kind: ApiErrorKind,
    public readonly status?: number,
  ) {
    super(message);
    this.name = "ApiClientError";
  }
}

function trimTrailingSlash(url: string): string {
  return url.endsWith("/") ? url.slice(0, -1) : url;
}

async function fetchRaw(url: string, token: string | null, init?: RequestInit): Promise<Response> {
  let response: Response;
  try {
    response = await fetch(url, {
      ...init,
      headers: {
        ...(init?.headers ?? {}),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
      },
    });
  } catch {
    throw new ApiClientError("Impossibile raggiungere il server", "network");
  }

  if (response.status === 401) {
    throw new ApiClientError("Token non valido o revocato", "unauthorized", 401);
  }

  if (!response.ok) {
    throw new ApiClientError(`Errore HTTP ${response.status}`, "http", response.status);
  }

  return response;
}

async function requestJson<T>(url: string, token: string | null, init?: RequestInit): Promise<T> {
  const response = await fetchRaw(url, token, init);
  return (await response.json()) as T;
}

/** GET /health — nessuna autenticazione, risposta testuale semplice ("Healthy"). */
export async function checkHealth(serverUrl: string): Promise<void> {
  await fetchRaw(`${trimTrailingSlash(serverUrl)}/health`, null);
}

/** GET /api/sync/changes?since=&take= */
export async function pullChanges(
  serverUrl: string,
  token: string,
  since: number,
  take?: number,
): Promise<SyncPullResponseDto> {
  const params = new URLSearchParams({ since: String(since) });
  if (take !== undefined) {
    params.set("take", String(take));
  }
  return requestJson<SyncPullResponseDto>(`${trimTrailingSlash(serverUrl)}/api/sync/changes?${params.toString()}`, token);
}

/** POST /api/sync/changes */
export async function pushChanges(
  serverUrl: string,
  token: string,
  changes: NodeChangeDto[],
): Promise<SyncPushResponseDto> {
  return requestJson<SyncPushResponseDto>(`${trimTrailingSlash(serverUrl)}/api/sync/changes`, token, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ changes }),
  });
}
