# ACBookSync

Sistema di sincronizzazione bidirezionale dei preferiti (bookmark) tra browser, self-hosted.

Monorepo composto da 3 componenti:

- **server/** — ASP.NET Core (.NET 8), API minimal, EF Core + SQLite, deployabile via Docker.
- **extension/** — WebExtension Chrome/Brave/Firefox (fasi successive).
- **client/** — Client desktop WinForms per amministrazione (fasi successive).

Stato attuale: **Fase 1 completata** (server, modello dati, protocollo di sync, sicurezza, Docker, test unitari).

## Struttura

```
ACBookSync.slnx
server/
  ACBookSync.Core/            entità EF Core, DbContext, migrazioni, servizi di dominio
  ACBookSync.Server/          host ASP.NET Core (minimal API, auth bearer, Dockerfile)
  ACBookSync.Server.Tests/    test xUnit sulla logica di merge/conflitti
docker-compose.yml
```

> Nota: il file di solution è `ACBookSync.slnx` (nuovo formato XML supportato da .NET SDK 9/10 e
> Visual Studio 2022 17.10+), non `.sln` classico. Funziona in modo identico con `dotnet build`,
> `dotnet test` e nell'IDE.

## Build e test locali

```bash
dotnet build ACBookSync.slnx
dotnet test server/ACBookSync.Server.Tests/ACBookSync.Server.Tests.csproj
```

20 test coprono: last-write-wins, conflitto update-vs-delete (resuscita), conflitto di move tra due
device (con log conflitti), auto-restore di una cartella eliminata quando le si aggiungono nuovi
figli altrove, idempotenza su `ClientChangeId` ripetuto, indice frazionario senza update a cascata
sui fratelli.

## Esecuzione locale (senza Docker)

```bash
cd server/ACBookSync.Server
ACBOOKSYNC_ADMIN_SEED_TOKEN="scegli-un-token-admin-lungo-e-casuale" dotnet run
```

Al primo avvio viene creato il device admin con il token indicato nella variabile d'ambiente
(solo se non esiste già un admin — riavvii successivi non lo sovrascrivono). Il DB SQLite viene
creato come `acbooksync.db` nella cartella corrente (vedi `ConnectionStrings:Default` in
`appsettings.json`).

## Esecuzione con Docker Compose

```bash
export ACBOOKSYNC_ADMIN_SEED_TOKEN="scegli-un-token-admin-lungo-e-casuale"
docker compose up --build
```

> Verificato: build dell'immagine, avvio del container, healthcheck (`docker ps` → stato
> `healthy`), creazione device tramite l'API containerizzata e persistenza del DB SQLite dopo
> un `docker compose down && docker compose up` (ricreazione completa del container).
> Nota tecnica: il `.dockerignore` che esclude `bin/`/`obj/` dev'essere dentro `server/`, perché
> il contesto di build è `./server` (non la root del repo) — Docker cerca il `.dockerignore`
> relativo al contesto, non al Dockerfile.

Il server sarà raggiungibile su `http://localhost:5580`. Il DB SQLite persiste in `./data/booksync.db`
(volume montato), quindi sopravvive alla ricreazione del container. Per il deployment su NAS
Synology tramite Portainer, importare `docker-compose.yml` e valorizzare la variabile d'ambiente
`ACBOOKSYNC_ADMIN_SEED_TOKEN` nello stack.

## Sequenza di test manuale (curl)

Sostituire l'host/porta (`http://localhost:5580` per Docker, `http://localhost:5199` o quanto
stampato da `dotnet run` per l'esecuzione locale) e il token admin scelto sopra.

```bash
ADMIN="scegli-un-token-admin-lungo-e-casuale"
BASE="http://localhost:5580"

# 1. Health check pubblico (nessuna autenticazione)
curl -i "$BASE/health"

# 2. Endpoint protetto senza token -> atteso 401
curl -i "$BASE/api/sync/changes?since=0"

# 3. Creazione di un device (admin only) -> il token in chiaro è restituito solo qui
curl -s -X POST "$BASE/api/admin/devices" \
  -H "Authorization: Bearer $ADMIN" -H "Content-Type: application/json" \
  -d '{"name":"test-device-1"}'
# -> annotare "token" nella risposta come $DEVICE1_TOKEN

# 4. Pull iniziale: le 3 radici canoniche (toolbar/other/mobile) NON compaiono qui, perché hanno
#    Guid fissi e noti sia al server che ai client (WellKnownGuids), condivisi fuori banda.
curl -s "$BASE/api/sync/changes?since=0" -H "Authorization: Bearer $DEVICE1_TOKEN"

# 5. Push: crea un bookmark sotto "toolbar" (guid fisso 00000000-0000-0000-0000-000000000001)
curl -s -X POST "$BASE/api/sync/changes" \
  -H "Authorization: Bearer $DEVICE1_TOKEN" -H "Content-Type: application/json" \
  -d '{"changes":[{"operation":"Create","clientProvisionalId":"prov-1","parentGuid":"00000000-0000-0000-0000-000000000001","nodeType":"Bookmark","title":"Esempio","url":"https://example.com","clientChangeId":"11111111-1111-1111-1111-111111111111"}]}'
# -> annotare "assignedGuid" come $NODE_GUID e "newCursor"

# 6. Pull incrementale con il nuovo cursore
curl -s "$BASE/api/sync/changes?since=1" -H "Authorization: Bearer $DEVICE1_TOKEN"

# 7. Idempotenza: rispedire ESATTAMENTE lo stesso payload del punto 5
#    -> atteso: status "AlreadyApplied", nessun nuovo nodo creato
curl -s -X POST "$BASE/api/sync/changes" \
  -H "Authorization: Bearer $DEVICE1_TOKEN" -H "Content-Type: application/json" \
  -d '{"changes":[{"operation":"Create","clientProvisionalId":"prov-1","parentGuid":"00000000-0000-0000-0000-000000000001","nodeType":"Bookmark","title":"Esempio","url":"https://example.com","clientChangeId":"11111111-1111-1111-1111-111111111111"}]}'

# 8. Secondo device, per simulare un conflitto di move
curl -s -X POST "$BASE/api/admin/devices" -H "Authorization: Bearer $ADMIN" -d '{"name":"test-device-2"}'
# -> $DEVICE2_TOKEN

# 9. Device2 sposta il nodo in "other" (00...02), sapendo correttamente che era in "toolbar"
curl -s -X POST "$BASE/api/sync/changes" -H "Authorization: Bearer $DEVICE2_TOKEN" \
  -d "{\"changes\":[{\"operation\":\"Move\",\"nodeGuid\":\"$NODE_GUID\",\"parentGuid\":\"00000000-0000-0000-0000-000000000002\",\"clientKnownParentGuid\":\"00000000-0000-0000-0000-000000000001\",\"clientChangeId\":\"22222222-2222-2222-2222-222222222222\"}]}"

# 10. Device1, ignaro dello spostamento, prova a spostare lo stesso nodo in "mobile" (00...03)
#     dichiarando ancora "toolbar" come parent conosciuto -> atteso: conflitto rilevato e loggato,
#     vince "mobile" (l'operazione più recente in ordine di arrivo sul server)
curl -s -X POST "$BASE/api/sync/changes" -H "Authorization: Bearer $DEVICE1_TOKEN" \
  -d "{\"changes\":[{\"operation\":\"Move\",\"nodeGuid\":\"$NODE_GUID\",\"parentGuid\":\"00000000-0000-0000-0000-000000000003\",\"clientKnownParentGuid\":\"00000000-0000-0000-0000-000000000001\",\"clientChangeId\":\"33333333-3333-3333-3333-333333333333\"}]}"

# 11. Verifica del log conflitti
curl -s "$BASE/api/conflicts" -H "Authorization: Bearer $DEVICE1_TOKEN"

# 12. Update-vs-delete: elimina il nodo, poi aggiornalo -> atteso: nodo resuscitato (isDeleted=false)
curl -s -X POST "$BASE/api/sync/changes" -H "Authorization: Bearer $DEVICE1_TOKEN" \
  -d "{\"changes\":[{\"operation\":\"Delete\",\"nodeGuid\":\"$NODE_GUID\",\"clientChangeId\":\"44444444-4444-4444-4444-444444444444\"}]}"
curl -s -X POST "$BASE/api/sync/changes" -H "Authorization: Bearer $DEVICE1_TOKEN" \
  -d "{\"changes\":[{\"operation\":\"Update\",\"nodeGuid\":\"$NODE_GUID\",\"title\":\"Titolo modificato\",\"clientChangeId\":\"55555555-5555-5555-5555-555555555555\"}]}"

# 13. Lista device registrati (admin only)
curl -s "$BASE/api/admin/devices" -H "Authorization: Bearer $ADMIN"

# 14. Purge tombstone (admin only) — con soglia 0 giorni il nodo appena eliminato/resuscitato
#     non c'è più (è stato ripristinato), quindi non verrà purgato; provare su un nodo eliminato
#     e MAI più aggiornato per vedere purgedCount > 0
curl -s -X POST "$BASE/api/maintenance/purge-tombstones?olderThanDays=90" -H "Authorization: Bearer $ADMIN"

# 15. Revoca di un device e verifica che non possa più autenticarsi (atteso 401)
curl -s -X POST "$BASE/api/admin/devices/<device2-id>/revoke" -H "Authorization: Bearer $ADMIN"
curl -i "$BASE/api/sync/changes?since=0" -H "Authorization: Bearer $DEVICE2_TOKEN"
```

Tutti gli scenari sopra sono stati verificati manualmente end-to-end durante lo sviluppo, sia in
esecuzione locale (`dotnet run`) sia — se disponibile Docker Desktop — tramite `docker compose up`.

## Sicurezza

- Autenticazione bearer custom: token da 256 bit generati casualmente, di cui viene persistito solo
  l'hash SHA-256 (mai in chiaro). Il token in chiaro è visibile una sola volta, nella risposta di
  creazione del device.
- `/health` è l'unico endpoint pubblico; tutto il resto richiede un device autenticato
  (`FallbackPolicy = RequireAuthenticatedUser()`), gli endpoint `/api/admin/*` e
  `/api/maintenance/*` richiedono inoltre la policy `AdminOnly`.
- Rate limiting nativo ASP.NET Core: 100 richieste/minuto per device (o IP) sugli endpoint di sync,
  20/minuto sugli endpoint di gestione device.
- Gli URL dei bookmark non vengono mai loggati a livello `Information`, solo a `Debug`.
- CORS configurabile via `Cors:AllowedOrigins` in `appsettings.json` (da popolare con gli id delle
  estensioni `chrome-extension://...` / `moz-extension://...` nella Fase 2).

## Prossimi passi

Fase 2: estensione browser Chrome/Brave (Manifest V3) con sync completo, mapping delle radici
native, prevenzione loop di eventi, first-sync con merge/dedup.
