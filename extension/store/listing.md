# Store listing

Texts and answers for the Chrome Web Store and Firefox Add-ons (AMO). Images are in this folder:
`store-en-*.png` / `store-it-*.png` (1280×800 screenshots) and `tile-440x280.png` (small promo tile).
Packages: `npm run package` → `release/`.

---

## Shared texts

**Name:** ACBookSync

**Summary (EN, max 132 chars):**
Self-hosted, two-way bookmark sync between Chrome, Brave and Firefox. Your bookmarks stay on your own server.

**Summary (IT):**
Sincronizzazione bidirezionale dei preferiti tra Chrome, Brave e Firefox. I preferiti restano sul tuo server.

**Description (EN):**

```
Keep the same bookmarks in every browser you use: Chrome, Brave and Firefox, on any computer.
ACBookSync syncs them through a small server that YOU host. No account, no cloud, no third parties.

⚠ This extension needs the ACBookSync server, which you run yourself (one Docker container,
for example on a NAS or a home server). Setup guide:
https://github.com/antonio-cervo/ACBookSync

FEATURES
• Two-way sync: changes are sent within seconds, and changes from your other browsers arrive
  on a polling interval you choose, or right away with "Sync now".
• Works across browser families: a bookmark added in Firefox shows up in Chrome, and the other
  way round. The bookmarks bar, "Other bookmarks" and "Mobile bookmarks" are matched between
  browsers.
• Safe first sync: merge a browser that already has bookmarks with the server, without
  duplicates.
• Built not to lose anything: changes are retried until the server confirms them, conflicting
  moves are resolved, and deleting a folder never deletes items the browser didn't know about.
• One token per browser, which you can revoke at any time.
• Free and open source (MIT license).

PRIVACY
Your bookmarks are sent only to the server address you enter. The extension collects no
analytics and contacts no other server. Privacy policy:
https://github.com/antonio-cervo/ACBookSync/blob/master/PRIVACY.md
```

**Description (IT):**

```
Gli stessi preferiti in tutti i browser che usi: Chrome, Brave e Firefox, su qualsiasi computer.
ACBookSync li sincronizza tramite un piccolo server ospitato da TE. Nessun account, nessun cloud,
nessun servizio di terzi.

⚠ L'estensione richiede il server di ACBookSync, che gestisci tu (un solo container Docker,
per esempio su un NAS o un server di casa). Guida all'installazione:
https://github.com/antonio-cervo/ACBookSync

FUNZIONI
• Sincronizzazione bidirezionale: le modifiche partono in pochi secondi, e quelle degli altri
  browser arrivano a intervalli che scegli tu, oppure subito con "Sync ora".
• Funziona tra browser diversi: un preferito aggiunto in Firefox compare in Chrome, e viceversa.
  Barra dei preferiti, "Altri preferiti" e "Preferiti su mobile" vengono abbinati tra i browser.
• Primo sync sicuro: unisce al server un browser che ha già dei preferiti, senza doppioni.
• Pensato per non perdere nulla: le modifiche vengono ritentate finché il server non le
  conferma, gli spostamenti in conflitto vengono risolti, e cancellare una cartella non cancella
  mai elementi che il browser non conosceva.
• Un token per ogni browser, revocabile in qualsiasi momento.
• Gratuito e open source (licenza MIT).

PRIVACY
I preferiti vengono inviati solo all'indirizzo del server che inserisci tu. L'estensione non
raccoglie statistiche e non contatta altri server. Privacy policy:
https://github.com/antonio-cervo/ACBookSync/blob/master/PRIVACY.md
```

**Homepage:** https://github.com/antonio-cervo/ACBookSync
**Support:** https://github.com/antonio-cervo/ACBookSync/issues
**Privacy policy:** https://github.com/antonio-cervo/ACBookSync/blob/master/PRIVACY.md

---

## Chrome Web Store

- **Package:** `release/acbooksync-chrome-<version>.zip`
- **Category:** Tools (or Productivity → Workflow & Planning)
- **Language:** English; add Italian as a second language with the Italian texts and images.
- **Visibility:** Public.

### Privacy practices tab

**Single purpose:**
Sync the browser's bookmarks with a bookmark server that the user hosts and configures.

**Permission justifications:**
- `bookmarks`: read the user's bookmarks and apply the changes received from the user's sync
  server. This is the extension's only purpose.
- `storage`: store the server address, the device token and the sync state (pending changes and
  the mapping between local and server bookmark ids) locally.
- `alarms`: run the periodic sync at the interval chosen by the user.
- Host permissions (optional, `http://*/*`, `https://*/*`): the server is self-hosted, so its
  address is only known once the user enters it. Access is requested at runtime, only for that
  address, when the user clicks "Test connection".

**Remote code:** No, I am not using remote code.

**Data usage:**
- Check: *Web history* (bookmark titles and URLs) and *Authentication information* (the device
  token). Both are sent only to the server the user configures, never to the developer.
- Certify all three statements (not sold to third parties; not used for purposes unrelated to the
  single purpose; not used for creditworthiness or lending).

---

## Firefox Add-ons (AMO)

- **Package:** `release/acbooksync-firefox-<version>.zip`
- **Source code:** yes, upload `release/acbooksync-source-<version>.zip` (the code is bundled with
  esbuild).
- **Category:** Bookmarks
- **License:** MIT
- **Data collection:** the manifest declares `bookmarksInfo` (required).

**Notes to reviewer:**

```
The extension is bundled with esbuild (no minification). Build steps are in BUILD.md inside the
source zip: `npm ci && npm run build`, output in dist-firefox/. Node.js 20+.

To test it you need the ACBookSync server (open source, same repository):
  docker run -d -p 5580:8080 -v acbooksync-data:/app/data \
    -e ACBOOKSYNC_ADMIN_SEED_TOKEN=reviewer-admin-token \
    -e "ConnectionStrings__Default=Data Source=/app/data/booksync.db" \
    -e ASPNETCORE_URLS=http://+:8080 ghcr.io/antonio-cervo/acbooksync-server:1.2.0
Then open http://localhost:5580/admin.html, paste "reviewer-admin-token" in the "Admin token"
field, create a device, and paste its token in the extension's options together with the URL
http://localhost:5580.

Source: https://github.com/antonio-cervo/ACBookSync
```
