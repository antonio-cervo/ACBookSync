*[Leggi questo README in italiano](README.it.md)*

# ACBookSync

Self-hosted, bidirectional bookmark sync system between browsers.

Monorepo made of 3 components:

- **server/** — ASP.NET Core (.NET 8), minimal API, EF Core + SQLite, deployable via Docker.
- **extension/** — WebExtension for Chrome/Brave/Firefox.
- **client/** — WPF (WPF-UI + MVVM) desktop client for full administration (devices, tokens, bookmarks).

Current status: **Phases 1-4 completed** (server, Chrome/Brave/Firefox extensions, WPF client).

## Structure

```
ACBookSync.slnx
server/
  ACBookSync.Core/            EF Core entities, DbContext, migrations, domain services
  ACBookSync.Server/          ASP.NET Core host (minimal API, bearer auth, Dockerfile, wwwroot/admin.html)
  ACBookSync.Server.Tests/    xUnit tests for merge/conflict logic
extension/                    WebExtension for Chrome/Brave/Firefox (TypeScript + esbuild)
client/
  ACBookSync.Client.Wpf/        desktop admin client (WPF-UI + MVVM)
  ACBookSync.Client.Wpf.Tests/  xUnit tests for pure logic (changelog fold)
docker-compose.yml
```

> Note: the solution file is `ACBookSync.slnx` (the new XML format supported by .NET SDK 9/10 and
> Visual Studio 2022 17.10+), not a classic `.sln`. Works identically with `dotnet build`,
> `dotnet test` and in the IDE.

## Local build and tests

```bash
dotnet build ACBookSync.slnx
dotnet test server/ACBookSync.Server.Tests/ACBookSync.Server.Tests.csproj
```

20 tests cover: last-write-wins, update-vs-delete conflict (resurrection), move conflict between two
devices (with conflict log), auto-restore of a deleted folder when new children are added to it
elsewhere, idempotency on a repeated `ClientChangeId`, fractional indexing without cascading updates
to siblings.

## Running locally (without Docker)

```bash
cd server/ACBookSync.Server
ACBOOKSYNC_ADMIN_SEED_TOKEN="pick-a-long-random-admin-token" dotnet run
```

On first startup the admin device is created with the token given in the environment variable
(only if an admin doesn't already exist — later restarts don't overwrite it). The SQLite DB is
created as `acbooksync.db` in the current folder (see `ConnectionStrings:Default` in
`appsettings.json`).

## Running with Docker Compose

```bash
export ACBOOKSYNC_ADMIN_SEED_TOKEN="pick-a-long-random-admin-token"
docker compose up --build
```

> Verified: image build, container startup, healthcheck (`docker ps` → `healthy` status),
> device creation via the containerized API, and SQLite DB persistence across a full
> `docker compose down && docker compose up` (full container recreation).
> Technical note: the `.dockerignore` excluding `bin/`/`obj/` must live inside `server/`, because
> the build context is `./server` (not the repo root) — Docker looks for the `.dockerignore`
> relative to the context, not the Dockerfile.

The server will be reachable at `http://localhost:5580`. The SQLite DB persists at the path set in
the `docker-compose.yml` volume (mounted volume), so it survives container recreation. For
deployment on a Synology NAS via Portainer, import `docker-compose.yml` (build method
"Repository", see `docs/Manuale-ACBookSync.docx`) and set the `ACBOOKSYNC_ADMIN_SEED_TOKEN`
environment variable on the stack.

> **Install without building anything:** every push to `server/` publishes a ready-to-use image
> to GHCR (`ghcr.io/antonio-cervo/acbooksync-server:latest`, see
> `.github/workflows/docker-publish.yml`). For a guided install on Synology with Container
> Manager, with no local build, follow **[docs/synology-install.md](docs/synology-install.md)**
> (uses `deploy/synology/docker-compose.yml`, which points at the GHCR image instead of building it).

> Note: the volume is configured with an absolute path (`/volume1/docker/acbooksync/data`)
> specific to the target NAS — a relative bind mount (`./data`) is not created automatically by
> Docker when the stack is deployed by Portainer via the "Repository" build method (fails with
> "Bind mount failed: ... does not exist"). To test locally with `docker compose up --build` on a
> different machine, either create that same absolute folder first or temporarily change the path
> for your environment.

## Manual test sequence (curl)

Replace the host/port (`http://localhost:5580` for Docker, `http://localhost:5199` or whatever
`dotnet run` prints for local execution) and the admin token chosen above.

```bash
ADMIN="pick-a-long-random-admin-token"
BASE="http://localhost:5580"

# 1. Public health check (no authentication)
curl -i "$BASE/health"

# 2. Protected endpoint with no token -> expected 401
curl -i "$BASE/api/sync/changes?since=0"

# 3. Create a device (admin only) -> the plaintext token is only ever returned here
curl -s -X POST "$BASE/api/admin/devices" \
  -H "Authorization: Bearer $ADMIN" -H "Content-Type: application/json" \
  -d '{"name":"test-device-1"}'
# -> note "token" from the response as $DEVICE1_TOKEN

# 4. Initial pull: the 3 canonical roots (toolbar/other/mobile) do NOT show up here, because they
#    have fixed Guids known to both server and clients (WellKnownGuids), shared out of band.
curl -s "$BASE/api/sync/changes?since=0" -H "Authorization: Bearer $DEVICE1_TOKEN"

# 5. Push: create a bookmark under "toolbar" (fixed guid 00000000-0000-0000-0000-000000000001)
curl -s -X POST "$BASE/api/sync/changes" \
  -H "Authorization: Bearer $DEVICE1_TOKEN" -H "Content-Type: application/json" \
  -d '{"changes":[{"operation":"Create","clientProvisionalId":"prov-1","parentGuid":"00000000-0000-0000-0000-000000000001","nodeType":"Bookmark","title":"Example","url":"https://example.com","clientChangeId":"11111111-1111-1111-1111-111111111111"}]}'
# -> note "assignedGuid" as $NODE_GUID and "newCursor"

# 6. Incremental pull with the new cursor
curl -s "$BASE/api/sync/changes?since=1" -H "Authorization: Bearer $DEVICE1_TOKEN"

# 7. Idempotency: resend EXACTLY the same payload from step 5
#    -> expected: "AlreadyApplied" status, no new node created
curl -s -X POST "$BASE/api/sync/changes" \
  -H "Authorization: Bearer $DEVICE1_TOKEN" -H "Content-Type: application/json" \
  -d '{"changes":[{"operation":"Create","clientProvisionalId":"prov-1","parentGuid":"00000000-0000-0000-0000-000000000001","nodeType":"Bookmark","title":"Example","url":"https://example.com","clientChangeId":"11111111-1111-1111-1111-111111111111"}]}'

# 8. Second device, to simulate a move conflict
curl -s -X POST "$BASE/api/admin/devices" -H "Authorization: Bearer $ADMIN" -d '{"name":"test-device-2"}'
# -> $DEVICE2_TOKEN

# 9. Device2 moves the node into "other" (00...02), correctly knowing it was in "toolbar"
curl -s -X POST "$BASE/api/sync/changes" -H "Authorization: Bearer $DEVICE2_TOKEN" \
  -d "{\"changes\":[{\"operation\":\"Move\",\"nodeGuid\":\"$NODE_GUID\",\"parentGuid\":\"00000000-0000-0000-0000-000000000002\",\"clientKnownParentGuid\":\"00000000-0000-0000-0000-000000000001\",\"clientChangeId\":\"22222222-2222-2222-2222-222222222222\"}]}"

# 10. Device1, unaware of the move, tries to move the same node into "mobile" (00...03) while
#     still declaring "toolbar" as the known parent -> expected: conflict detected and logged,
#     "mobile" wins (the operation that arrives most recently on the server)
curl -s -X POST "$BASE/api/sync/changes" -H "Authorization: Bearer $DEVICE1_TOKEN" \
  -d "{\"changes\":[{\"operation\":\"Move\",\"nodeGuid\":\"$NODE_GUID\",\"parentGuid\":\"00000000-0000-0000-0000-000000000003\",\"clientKnownParentGuid\":\"00000000-0000-0000-0000-000000000001\",\"clientChangeId\":\"33333333-3333-3333-3333-333333333333\"}]}"

# 11. Check the conflict log
curl -s "$BASE/api/conflicts" -H "Authorization: Bearer $DEVICE1_TOKEN"

# 12. Update-vs-delete: delete the node, then update it -> expected: node resurrected (isDeleted=false)
curl -s -X POST "$BASE/api/sync/changes" -H "Authorization: Bearer $DEVICE1_TOKEN" \
  -d "{\"changes\":[{\"operation\":\"Delete\",\"nodeGuid\":\"$NODE_GUID\",\"clientChangeId\":\"44444444-4444-4444-4444-444444444444\"}]}"
curl -s -X POST "$BASE/api/sync/changes" -H "Authorization: Bearer $DEVICE1_TOKEN" \
  -d "{\"changes\":[{\"operation\":\"Update\",\"nodeGuid\":\"$NODE_GUID\",\"title\":\"Updated title\",\"clientChangeId\":\"55555555-5555-5555-5555-555555555555\"}]}"

# 13. List registered devices (admin only)
curl -s "$BASE/api/admin/devices" -H "Authorization: Bearer $ADMIN"

# 14. Purge tombstones (admin only) — with a 0-day threshold the node just deleted/resurrected
#     is gone (it was restored), so it won't be purged; try it on a node that was deleted and
#     NEVER updated again to see purgedCount > 0
curl -s -X POST "$BASE/api/maintenance/purge-tombstones?olderThanDays=90" -H "Authorization: Bearer $ADMIN"

# 15. Revoke a device and verify it can no longer authenticate (expected 401)
curl -s -X POST "$BASE/api/admin/devices/<device2-id>/revoke" -H "Authorization: Bearer $ADMIN"
curl -i "$BASE/api/sync/changes?since=0" -H "Authorization: Bearer $DEVICE2_TOKEN"
```

All scenarios above were verified manually end-to-end during development, both running locally
(`dotnet run`) and — where Docker Desktop was available — via `docker compose up`.

## Security

- Custom bearer authentication: randomly generated 256-bit tokens, of which only the SHA-256 hash
  is persisted (never the plaintext). The plaintext token is shown exactly once, in the device
  creation response.
- `/health` is the only public endpoint; everything else requires an authenticated device
  (`FallbackPolicy = RequireAuthenticatedUser()`), and the `/api/admin/*` and
  `/api/maintenance/*` endpoints additionally require the `AdminOnly` policy.
- Native ASP.NET Core rate limiting: 100 requests/minute per device (or IP) on sync endpoints,
  20/minute on device management endpoints.
- Bookmark URLs are never logged at `Information` level, only at `Debug`.
- CORS configurable via `Cors:AllowedOrigins` in `appsettings.json` (to be populated with the
  `chrome-extension://...` / `moz-extension://...` extension ids in Phase 2).

## Phase 2 — Chrome/Brave browser extension (Manifest V3)

Code in `extension/` (TypeScript + esbuild + vitest, `webextension-polyfill`). Status: **complete
and verified**, both at the pure-logic level (42 vitest tests, clean typecheck) and end-to-end in
a real browser (all steps of the manual test sequence below, including move conflicts, the periodic
alarm, host permission revocation, and service worker restart with a pending queue).

### Build

```bash
cd extension
npm install
npm run build          # both targets: produces extension/dist-chrome/ and extension/dist-firefox/
npm run build:chrome   # Chrome/Brave only -> extension/dist-chrome/
npm run build:firefox  # Firefox only -> extension/dist-firefox/
npm run typecheck      # tsc --noEmit
npm test               # vitest run
npm run watch:chrome   # watch-mode build (Chrome) during development
npm run watch:firefox  # watch-mode build (Firefox) during development
```

### Loading in Chrome/Brave (developer mode)

1. `npm run build:chrome` in `extension/`.
2. Open `chrome://extensions` (or `brave://extensions`).
3. Enable "Developer mode" (top right).
4. Click "Load unpacked" and select the `extension/dist-chrome/` folder.
5. Verify the service worker shows as "active" with no errors (click "service worker" to open
   its console).

### Manual test sequence

Prerequisite: the Phase 1 server running with a device already created (see section above).
Example with admin token `phase2-admin-token-abcde` on `http://localhost:5299` and a
`chrome-dev-test` device already generated with its token.

1. **Options — connection**: open the extension's options page (right-click the icon → Options,
   or `chrome://extensions` → details → "Extension options"). Enter the server URL and the
   device token, click "Test connection". Expected: a native host permission prompt (accept it),
   then "Connected". Try a wrong token: expected "Invalid or revoked token" (distinct from
   "Server unreachable").
2. **First-sync**: if the Chrome profile already has bookmarks, the "Initial setup" panel should
   appear with 3 choices. Pick the one that fits your test scenario:
   - *Upload local to server*: safest for a first test, doesn't touch anything locally.
   - *Merge*: useful with a server that already has some nodes (verifies dedup: no duplicates
     created).
   - *Overwrite local*: destructive, requires a confirmation checkbox — use only on a test
     profile.
3. **Local → server sync**: manually create a bookmark in the browser, wait a few seconds
   (debounce), click "Sync now". Verify via curl (`GET /api/sync/changes?since=<cursor>` with the
   device token) that a `Create` arrived.
4. **Server → local sync**: create a node via curl with a second device (as in the Phase 1
   sequence), click "Sync now" in the browser. Expected: the bookmark shows up in the native
   tree, with no spurious re-sends (checkable in the service worker console).
5. **Loop prevention**: after step 4, check that no repeated attempts occur to send the
   just-received change back to the server.
6. **Service worker restart**: `chrome://extensions` → reload the extension while there's an
   unsynced local change. Verify it gets sent on the next sync cycle.
7. **Periodic alarm**: set the polling interval to 1 minute, make an external change via curl,
   wait without touching the browser: it should sync on its own within ~1 minute.
8. **Host permission revocation**: remove the granted host permission (from
   `chrome://extensions` → details, or by disabling/re-enabling), click "Sync now": expected a
   clear error, no crash.

If any step behaves differently than expected, share the error (especially the service worker
console logs) for debugging.

## Phase 3 — Firefox port

Same codebase as Phase 2 (`extension/`), no duplicated logic module: just a dedicated manifest
(`public/manifest.firefox.json`) and an extension of the native root mapping
(`src/rootMapping/rootMapper.ts`) to also recognize Firefox's ids. Main differences vs.
Chrome/Brave:

- **Root ids**: Firefox uses `toolbar_____`/`unfiled_____`/`mobile______` instead of `1`/`2`/`3`.
  Firefox's "Bookmarks Menu" (`menu________`, with no Chrome equivalent) is **not synced** in
  this phase: it stays local to Firefox, no change is made on the server.
- **Background**: Firefox MV3 uses `background.scripts` (non-persistent event page) instead of
  `background.service_worker` — same IIFE bundle, different manifest key.
- **Identity**: Firefox requires `browser_specific_settings.gecko.id`
  (`acbooksync@local.dev`, an arbitrary value for local use, changeable if it's ever distributed
  signed via AMO).

### Loading in Firefox (temporary add-on)

1. `npm run build:firefox` in `extension/`.
2. Open `about:debugging#/runtime/this-firefox`.
3. Click "Load Temporary Add-on…" and select the file
   `extension/dist-firefox/manifest.json` (not the folder).
4. Check the console for no manifest validation errors. The temporary add-on is lost on browser
   restart: it needs reloading for every test session.

### Manual test sequence

Same sequence already validated for Chrome in Phase 2 (connection, first-sync, local→server sync,
server→local sync, loop prevention, restart with a pending queue, periodic alarm, host permission
revocation), repeated on Firefox. Plus:

- **Cross Chrome↔Firefox test**: with `dist-chrome` and `dist-firefox` loaded at the same time
  in two different browsers pointed at the same server, create a bookmark in one and verify it
  shows up in the other after "Sync now" — the multi-browser end-to-end test called for by the
  original spec.
- Verify that Firefox's "Bookmarks Menu" is indeed ignored (no sync attempt, no console error).

No browser automation tooling is available for Firefox: this check is entirely manual.

## Phase 4 — WPF desktop client

Code in `client/ACBookSync.Client.Wpf/` (.NET 8, WPF with WPF-UI + MVVM), with pure-logic tests in
`client/ACBookSync.Client.Wpf.Tests/`. Directly reuses `ACBookSync.Core` (DTOs, enums,
`FractionalIndexService`) via a project reference: no duplicated domain logic.

Uses a single token — the admin token — for both device management and bookmark editing: the
admin is an authenticated device like any other (`BearerTokenAuthenticationHandler`), with no
extra restrictions on the sync endpoints. Changes made from the client show up in the changelog
attributed to the admin device.

### Build and run

```bash
dotnet build ACBookSync.slnx
dotnet test client/ACBookSync.Client.Wpf.Tests/ACBookSync.Client.Wpf.Tests.csproj
cd client/ACBookSync.Client.Wpf
dotnet run
```

Connection settings (server URL, admin token) are stored in plaintext in
`%AppData%\ACBookSync\client-settings.json` — the same trust model as the token stored by the
browser extensions, no additional encryption: consistent for a self-hosted tool meant for
personal use.

### Interface (5 tabs)

1. **Connection** — server URL + admin token, "Test connection" (checks `/health` and admin
   authorization), automatic reconnection on startup if settings are already saved.
2. **Devices** — list (name, created, last sync, status), create a new device (token shown only
   once), revoke, **regenerate token** for any selected device
   (`POST /api/admin/devices/{id}/rotate-token` endpoint, admin-only): doesn't "recover" a lost
   token (impossible, only its SHA-256 hash is stored) but assigns a new one, invalidating the
   previous one, without needing to delete and recreate the device. If the device being
   regenerated is the admin itself, the client immediately updates its own saved token, without
   disconnecting. The same action is also available from `wwwroot/admin.html` (an equivalent web
   page, useful without the client installed).
3. **Bookmarks** — `TreeView` of the whole canonical tree (the 3 fixed roots Toolbar/Other/Mobile,
   never present in the changelog by design — see below — so they're hardcoded client-side). New
   bookmark/folder, rename, delete (with confirmation if the folder isn't empty: the server still
   cascades the tombstone to children), move via drag&drop (dropping on a folder adds it as the
   last child; dropping on a bookmark inserts it right after as a sibling). Every action
   immediately sends a single `NodeChangeDto` and only refreshes the affected subtree, no full
   automatic reload (an "Refresh all" button forces one). No background polling: this is an
   on-demand admin tool, not a continuously synced device.
4. **Imported** — a local staging area for a bookmark export file in the "Netscape Bookmark File"
   format (the standard used by Chrome/Firefox/Edge for "Export bookmarks"), parsed with the
   `BookmarksManager` NuGet package. No calls to the server until you decide to:
   - **Load from HTML file...** reads the file and asks under which of the 3 canonical roots to
     import it. The folder the browser marks as the toolbar (`PERSONAL_TOOLBAR_FOLDER`) is
     "unwrapped": its content goes directly into the chosen root, not nested inside an extra
     "Bookmarks Bar" folder within the root.
   - `TreeView` with **checkboxes** for multi-selection (a WPF `TreeView` doesn't support
     ctrl/shift+click natively): "Delete selected" acts on every checked node at once. Drag&drop
     to reorganize, same simplified semantics as the Bookmarks tab.
   - **Delete duplicates** removes bookmarks (not folders) with the same title+url already
     present in the same staging-area folder — useful because merging into the server only
     compares against what's already on the server, not against itself within the same import:
     an export accumulated over time, with the same link saved multiple times, would otherwise
     push all of them to the server as-is.
   - **Merge selected root into server** uploads only what doesn't already exist (by title+url,
     the same logic as the extension's `dedupMatcher.ts` — ported into `ImportSyncService`),
     recursively for folders already present. **Replace selected root on server** deletes all
     current content of that root on the server and replaces it with the staging area's content:
     requires double confirmation (dialog + typing "REPLACE" by hand), an irreversible operation
     from the UI.
5. **Conflicts** (read-only) — list from `GET /api/conflicts`, useful for diagnostics.

> Technical note: the 3 canonical root folders (`WellKnownGuids.Toolbar/Other/Mobile`) are created
> by `DbInitializer` writing directly to `Nodes` **without** a changelog entry — that's why they
> never show up in a pull (`GET /api/sync/changes`), neither for the extensions nor for this
> client: both treat them as implicit roots, known upfront.

### Admin token recovery vs. rotation

Two distinct, non-interchangeable mechanisms:
- **Rotation** (`POST /api/admin/devices/{id}/rotate-token`, including `/me/rotate-token`):
  requires already being authenticated as admin. Useful for credential hygiene or if you suspect
  the token was accidentally exposed.
- **Recovery from a lost token** (`ACBOOKSYNC_ADMIN_RESET_TOKEN` + server restart, see
  `DbInitializer.ApplyAdminResetTokenAsync`): for when you can no longer authenticate at all.
  Requires direct access to the server machine — deliberately not exposed via API, otherwise
  anyone could "recover" an admin token the same way.

### Manual test sequence

Verified end-to-end in session: connection, device creation/revocation/regeneration (including
the admin itself, without disconnecting), bookmark creation/rename/move/deletion from the client
with DB/server-side verification, and propagation of client-made changes to already-configured
Chrome/Firefox ("Sync now" in the browsers after a client-made change). Also verified importing a
real HTML file (hundreds of bookmarks, arbitrarily nested folders): correct parsing,
checkbox multi-selection, drag&drop, duplicate removal, merge into the server with confirmation
via Chrome after "Sync now".

### Publishing (standalone executable)

Personal use on a single PC at a time: no installer, a single-file self-contained executable
(includes the .NET runtime, requires nothing installed on the target machine).

```bash
dotnet publish client/ACBookSync.Client.Wpf/ACBookSync.Client.Wpf.csproj \
  -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -o client/publish/win-x64
```

Produces `client/publish/win-x64/ACBookSync.Client.Wpf.exe` (~160 MB, includes the runtime).
Settings stay in `%AppData%\ACBookSync\client-settings.json`: replacing the exe with a newer
version requires no reconfiguration. Folder not versioned (`.gitignore`).

> Note: the client is localized (English/Italian, auto-detected from the Windows region at first
> launch, overridable from the in-app language switcher). Satellite resource assemblies aren't
> bundled into a single-file publish by default, so the exe is accompanied by an `it\` subfolder
> (`ACBookSync.Client.Wpf.resources.dll`) — copy it alongside the exe when distributing.

## Next steps

Publishing/distributing the extensions (Chrome Web Store, Firefox AMO) is out of scope for now.
A real installer (MSI/WiX) for the client, with a Start menu shortcut and clean uninstall, remains
a future option if distribution to multiple users is ever needed.

## License

Released under the [MIT](LICENSE) license — © Antonio Cervo.
