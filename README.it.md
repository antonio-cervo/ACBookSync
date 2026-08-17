*[Read this README in English](README.md)*

# ACBookSync

Sistema di sincronizzazione bidirezionale dei preferiti (bookmark) tra browser, self-hosted.

Monorepo composto da 3 componenti:

- **server/** — ASP.NET Core (.NET 8), API minimal, EF Core + SQLite, deployabile via Docker.
- **extension/** — WebExtension Chrome/Brave/Firefox.
- **client/** — Client desktop WPF (WPF-UI + MVVM) per amministrazione completa (device, token, preferiti).

Stato attuale: **Fasi 1-4 completate** (server, estensioni Chrome/Brave/Firefox, client WPF).

## Struttura

```
ACBookSync.slnx
server/
  ACBookSync.Core/            entità EF Core, DbContext, migrazioni, servizi di dominio
  ACBookSync.Server/          host ASP.NET Core (minimal API, auth bearer, Dockerfile, wwwroot/admin.html)
  ACBookSync.Server.Tests/    test xUnit sulla logica di merge/conflitti
extension/                    WebExtension Chrome/Brave/Firefox (TypeScript + esbuild)
client/
  ACBookSync.Client.Wpf/        client desktop di amministrazione (WPF-UI + MVVM)
  ACBookSync.Client.Wpf.Tests/  test xUnit sulla logica pura (fold del changelog)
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

Il server sarà raggiungibile su `http://localhost:5580`. Il DB SQLite persiste nel percorso indicato
nel volume di `docker-compose.yml` (volume montato), quindi sopravvive alla ricreazione del
container. Per il deployment su NAS Synology tramite Portainer, importare `docker-compose.yml`
(build method "Repository", vedi `docs/Manuale-ACBookSync.docx`) e valorizzare la variabile
d'ambiente `ACBOOKSYNC_ADMIN_SEED_TOKEN` nello stack.

> **Installazione senza compilare nulla:** ad ogni push su `server/` viene pubblicata
> un'immagine pronta su GHCR (`ghcr.io/antonio-cervo/acbooksync-server:latest`, vedi
> `.github/workflows/docker-publish.yml`). Per un'installazione guidata su Synology con
> Container Manager, senza build locale, segui **[docs/synology-install.md](docs/synology-install.md)**
> (usa `deploy/synology/docker-compose.yml`, che punta all'immagine GHCR invece di compilarla).

> Nota: il volume è configurato con un percorso assoluto (`/volume1/docker/acbooksync/data`)
> specifico per il NAS di destinazione — un bind mount relativo (`./data`) non viene creato
> automaticamente da Docker quando lo stack è distribuito da Portainer tramite build method
> "Repository" (fallisce con "Bind mount failed: ... does not exist"). Per testare in locale con
> `docker compose up --build` su una macchina diversa, creare prima quella stessa cartella assoluta
> oppure modificare temporaneamente il percorso nel proprio ambiente.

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

## Fase 2 — Estensione browser Chrome/Brave (Manifest V3)

Codice in `extension/` (TypeScript + esbuild + vitest, `webextension-polyfill`). Stato: **completa e
verificata**, sia a livello di logica pura (42 test vitest, typecheck pulito) sia end-to-end in browser
reale (tutti i passi della sequenza di test manuale sotto, incluso conflitto di move, alarm periodico,
revoca permesso host e riavvio service worker con coda pendente).

### Build

```bash
cd extension
npm install
npm run build          # entrambi i target: produce extension/dist-chrome/ e extension/dist-firefox/
npm run build:chrome   # solo Chrome/Brave -> extension/dist-chrome/
npm run build:firefox  # solo Firefox -> extension/dist-firefox/
npm run typecheck      # tsc --noEmit
npm test               # vitest run
npm run watch:chrome   # build in watch mode (Chrome) durante lo sviluppo
npm run watch:firefox  # build in watch mode (Firefox) durante lo sviluppo
```

### Caricamento in Chrome/Brave (modalità sviluppatore)

1. `npm run build:chrome` in `extension/`.
2. Apri `chrome://extensions` (o `brave://extensions`).
3. Attiva "Modalità sviluppatore" (in alto a destra).
4. Clicca "Carica estensione non pacchettizzata" e seleziona la cartella `extension/dist-chrome/`.
5. Verifica che il service worker compaia come "attivo" senza errori (clicca su "service worker"
   per aprirne la console).

### Sequenza di test manuale

Prerequisito: server Fase 1 in esecuzione con un device già creato (vedi sezione sopra). Esempio con
token admin `phase2-admin-token-abcde` su `http://localhost:5299` e un device `chrome-dev-test` già
generato con il suo token.

1. **Opzioni — connessione**: apri la pagina opzioni dell'estensione (tasto destro sull'icona →
   Opzioni, oppure `chrome://extensions` → dettagli → "Opzioni estensione"). Inserisci l'URL del
   server e il token del device, premi "Testa connessione". Atteso: prompt nativo di permesso host
   (accettalo), poi "Connesso". Prova un token sbagliato: atteso "Token non valido o revocato"
   (distinto da "Server irraggiungibile").
2. **First-sync**: se il profilo Chrome ha già dei preferiti, dovrebbe comparire il pannello
   "Configurazione iniziale" con le 3 scelte. Scegli quella adatta al tuo scenario di test:
   - *Carica locale sul server*: più sicura per un primo test, non tocca nulla in locale.
   - *Unisci*: utile con un server che ha già qualche nodo (verifica dedup: nessun duplicato creato).
   - *Sovrascrivi locale*: distruttiva, richiede la checkbox di conferma — usala solo su un profilo
     di prova.
3. **Sync locale → server**: crea un bookmark manualmente nel browser, attendi qualche secondo
   (debounce), premi "Sync ora". Verifica via curl (`GET /api/sync/changes?since=<cursore>` con il
   token del device) che sia arrivato un `Create`.
4. **Sync server → locale**: crea un nodo via curl con un secondo device (come nella sequenza Fase 1),
   premi "Sync ora" nel browser. Atteso: il bookmark compare nell'albero nativo, senza reinvii
   spuri (controllabile nella console del service worker).
5. **Prevenzione loop**: dopo il passo 4, controlla che non compaiano tentativi ripetuti di rinviare
   al server la modifica appena ricevuta.
6. **Riavvio service worker**: `chrome://extensions` → ricarica l'estensione mentre c'è una modifica
   locale non ancora sincronizzata. Verifica che venga inviata al ciclo di sync successivo.
7. **Alarm periodico**: imposta l'intervallo di polling a 1 minuto, fai una modifica esterna via curl,
   attendi senza toccare il browser: entro ~1 minuto dovrebbe sincronizzarsi da sola.
8. **Revoca permesso host**: rimuovi il permesso host concesso (da `chrome://extensions` → dettagli,
   oppure disattivando e riattivando), premi "Sync ora": atteso un errore chiaro, nessun crash.

Se qualche passo si comporta diversamente da quanto atteso, condividi l'errore (in particolare i log
della console del service worker) per il debug.

## Fase 3 — Adattamento Firefox

Stessa base di codice della Fase 2 (`extension/`), nessun modulo di logica duplicato: solo un manifest
dedicato (`public/manifest.firefox.json`) e l'estensione della mappa delle radici native
(`src/rootMapping/rootMapper.ts`) per riconoscere anche gli id di Firefox. Differenze principali
rispetto a Chrome/Brave:

- **Id radici**: Firefox usa `toolbar_____`/`unfiled_____`/`mobile______` invece di `1`/`2`/`3`. Il
  "Menu dei segnalibri" di Firefox (`menu________`, senza equivalente su Chrome) **non viene
  sincronizzato** in questa fase: resta locale a Firefox, nessuna modifica al server.
- **Background**: Firefox MV3 usa `background.scripts` (event page non persistente) invece di
  `background.service_worker` — stesso bundle IIFE, chiave manifest diversa.
- **Identità**: Firefox richiede `browser_specific_settings.gecko.id` (`acbooksync@local.dev`, valore
  arbitrario per uso locale, modificabile se in futuro si distribuisce firmato tramite AMO).

### Caricamento in Firefox (componente aggiuntivo temporaneo)

1. `npm run build:firefox` in `extension/`.
2. Apri `about:debugging#/runtime/this-firefox`.
3. Clicca "Carica componente aggiuntivo temporaneo…" e seleziona il file
   `extension/dist-firefox/manifest.json` (non la cartella).
4. Verifica in console che non compaiano errori di validazione manifest. L'add-on temporaneo si perde
   al riavvio del browser: va ricaricato a ogni sessione di test.

### Sequenza di test manuale

Stessa sequenza già validata per Chrome nella Fase 2 (connessione, first-sync, sync locale→server,
sync server→locale, prevenzione loop, riavvio con coda pendente, alarm periodico, revoca permesso
host), ripetuta in Firefox. In più:

- **Test incrociato Chrome↔Firefox**: con `dist-chrome` e `dist-firefox` caricati contemporaneamente
  in due browser diversi puntati allo stesso server, crea un segnalibro in uno e verifica che compaia
  nell'altro dopo "Sync ora" — il collaudo end-to-end multi-browser previsto dalla spec originale.
- Verifica che il "Menu dei segnalibri" di Firefox resti effettivamente ignorato (nessun tentativo di
  sync, nessun errore in console).

Nessuno strumento di automazione browser è disponibile per Firefox: questa verifica è interamente
manuale.

## Fase 4 — Client desktop WPF

Codice in `client/ACBookSync.Client.Wpf/` (.NET 8, WPF con WPF-UI + MVVM), con test di logica pura
in `client/ACBookSync.Client.Wpf.Tests/`. Riusa direttamente `ACBookSync.Core` (DTOs, enum,
`FractionalIndexService`) tramite project reference: nessuna logica di dominio duplicata.

Usa un solo token — l'admin token — sia per la gestione device sia per la modifica dei preferiti:
l'admin è un device autenticato come tutti gli altri (`BearerTokenAuthenticationHandler`), senza
restrizioni aggiuntive sugli endpoint di sync. Le modifiche fatte dal client compaiono nel changelog
attribuite al device admin.

### Build e avvio

```bash
dotnet build ACBookSync.slnx
dotnet test client/ACBookSync.Client.Wpf.Tests/ACBookSync.Client.Wpf.Tests.csproj
cd client/ACBookSync.Client.Wpf
dotnet run
```

Le impostazioni di connessione (URL server, admin token) sono salvate in chiaro in
`%AppData%\ACBookSync\client-settings.json` — stesso trust model del token salvato dalle estensioni
browser, nessuna cifratura aggiuntiva: coerente per un tool self-hosted a uso personale.

### Interfaccia (5 tab)

1. **Connessione** — URL server + admin token, "Testa connessione" (verifica `/health` e
   l'autorizzazione admin), riconnessione automatica all'avvio se le impostazioni sono già salvate.
2. **Device** — elenco (nome, creato, ultimo sync, stato), crea nuovo device (token mostrato una
   sola volta), revoca, **rigenera token** per qualsiasi device selezionato (endpoint
   `POST /api/admin/devices/{id}/rotate-token`, admin-only): non "recupera" un token perso
   (impossibile, se ne salva solo l'hash SHA-256) ma ne assegna uno nuovo invalidando il precedente,
   senza dover cancellare e ricreare il device. Se il device rigenerato è l'admin stesso, il client
   aggiorna subito il proprio token salvato, senza disconnettersi. La stessa azione è disponibile
   anche da `wwwroot/admin.html` (pagina web equivalente, utile senza il client installato).
3. **Preferiti** — `TreeView` dell'intero albero canonico (le 3 radici fisse Barra/Altri/Mobile, mai
   presenti nel changelog per costruzione — vedi sotto — quindi cablate lato client). Nuovo
   preferito/cartella, rinomina, elimina (con conferma se la cartella non è vuota: il server esegue
   comunque il cascade tombstone sui figli), sposta via drag&drop (rilasciare su una cartella la
   aggiunge come ultimo figlio; rilasciare su un preferito lo inserisce subito dopo come fratello).
   Ogni azione invia subito un singolo `NodeChangeDto` e aggiorna solo il sottoalbero interessato,
   nessun reload completo automatico (pulsante "Aggiorna tutto" per un refresh forzato). Nessun
   polling in background: è uno strumento di amministrazione on-demand, non un device sincronizzato
   di continuo.
4. **Importati** — area di lavoro locale per un file di export bookmark in formato "Netscape
   Bookmark File" (lo standard usato da Chrome/Firefox/Edge per "Esporta preferiti"), parsato con il
   pacchetto NuGet `BookmarksManager`. Nessuna chiamata al server finché non lo decidi tu:
   - **Carica da file HTML...** legge il file e chiede sotto quale delle 3 radici canoniche
     importarlo. La cartella marcata dal browser come barra (`PERSONAL_TOOLBAR_FOLDER`) viene
     "spacchettata": il suo contenuto va direttamente nella radice scelta, non annidato in
     un'ulteriore cartella "Barra dei preferiti" dentro la radice.
   - `TreeView` con **checkbox** per multi-selezione (un `TreeView` WPF non supporta
     ctrl/shift+click nativamente): "Elimina selezionati" agisce su tutti i nodi spuntati in una
     volta. Drag&drop per riorganizzare, stessa semantica semplificata del tab Preferiti.
   - **Elimina duplicati** rimuove i preferiti (non le cartelle) con stesso titolo+url già presenti
     nella stessa cartella dell'area di lavoro — utile perché il merge verso il server confronta solo
     contro ciò che è già sul server, non contro sé stesso all'interno dello stesso import: un export
     accumulato nel tempo, con lo stesso link salvato più volte, li porterebbe altrimenti tutti sul
     server così com'è.
   - **Unisci radice selezionata col server** carica solo ciò che non esiste già (per titolo+url,
     stessa logica di `dedupMatcher.ts` dell'estensione — porting in `ImportSyncService`), ricorsivo
     sulle cartelle già presenti. **Sostituisci sul server radice selezionata** cancella tutto il
     contenuto attuale della radice sul server e lo rimpiazza con quello dell'area di lavoro:
     richiede doppia conferma (dialogo + testo "SOSTITUISCI" digitato a mano), operazione
     irreversibile dall'interfaccia.
5. **Conflitti** (sola lettura) — elenco da `GET /api/conflicts`, utile per diagnosi.

> Nota tecnica: le 3 cartelle radice canoniche (`WellKnownGuids.Toolbar/Other/Mobile`) sono create
> da `DbInitializer` scrivendo direttamente su `Nodes` **senza** una entry di changelog — per questo
> non compaiono mai in un pull (`GET /api/sync/changes`), né per le estensioni né per questo client:
> entrambi le trattano come radici implicite, note a priori.

### Recovery vs rotazione dell'admin token

Due meccanismi distinti, non intercambiabili:
- **Rotazione** (`POST /api/admin/devices/{id}/rotate-token`, incluso `/me/rotate-token`): richiede
  di essere già autenticati come admin. Utile per igiene delle credenziali o se si sospetta
  un'esposizione accidentale del token.
- **Recovery da token perso** (`ACBOOKSYNC_ADMIN_RESET_TOKEN` + riavvio del server, vedi
  `DbInitializer.ApplyAdminResetTokenAsync`): per quando non ci si può più autenticare affatto.
  Richiede accesso diretto alla macchina del server — deliberatamente non esposto via API, altrimenti
  chiunque potrebbe "recuperare" un admin token allo stesso modo.

### Sequenza di test manuale

Verificato end-to-end in sessione: connessione, creazione/revoca/rigenerazione device (incluso
l'admin stesso, senza disconnessione), creazione/rinomina/spostamento/eliminazione di preferiti dal
client con verifica lato DB/server, e propagazione delle modifiche fatte dal client verso Chrome/
Firefox già configurati ("Sync ora" nei browser dopo una modifica fatta dal client). Verificato anche
l'import da un file HTML reale (centinaia di preferiti, cartelle annidate a profondità arbitraria):
parsing corretto, multi-selezione con checkbox, drag&drop, eliminazione duplicati, merge verso il
server con conferma via Chrome dopo "Sync ora".

### Pubblicazione (eseguibile standalone)

Uso personale su un solo PC alla volta: niente installer, un eseguibile self-contained a file
singolo (include il runtime .NET, non richiede nulla installato sulla macchina di destinazione).

```bash
dotnet publish client/ACBookSync.Client.Wpf/ACBookSync.Client.Wpf.csproj \
  -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -o client/publish/win-x64
```

Produce `client/publish/win-x64/ACBookSync.Client.Wpf.exe` (~160 MB, include il runtime).
Le impostazioni restano in `%AppData%\ACBookSync\client-settings.json`: sostituire l'exe con una
versione più recente non richiede riconfigurare nulla. Cartella non versionata (`.gitignore`).

> Nota: il client è localizzato (inglese/italiano, rilevato automaticamente dalla regione di
> Windows al primo avvio, sovrascrivibile dal selettore di lingua nell'app). I satellite assembly
> non vengono inclusi nel bundle single-file per default, quindi l'exe è accompagnato da una
> sottocartella `it\` (`ACBookSync.Client.Wpf.resources.dll`) — copiala insieme all'exe quando
> distribuisci il client.

## Prossimi passi

Pubblicazione/distribuzione delle estensioni (Chrome Web Store, Firefox AMO) resta fuori scope per
ora. Un vero installer (MSI/WiX) per il client, con collegamento nel menu Start e disinstallazione
pulita, resta un'opzione futura se servisse distribuzione a più utenti.

## Licenza

Rilasciato con licenza [MIT](LICENSE) — © Antonio Cervo.
