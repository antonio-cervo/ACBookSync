<p align="center">
  <img src="assets/icon/icon128.png" width="96" alt="Icona di ACBookSync">
</p>

<h1 align="center">ACBookSync</h1>

<p align="center">
  Sincronizzazione bidirezionale e self-hosted dei preferiti tra Chrome, Brave e Firefox.<br>
  I preferiti restano sul tuo server: nessun account, nessun cloud, nessun servizio di terzi.
</p>

*[Read in English](README.md)*

---

ACBookSync tiene lo stesso albero di preferiti in tutti i browser che usi, anche tra famiglie
diverse: un preferito aggiunto in Firefox compare in Chrome e in Brave, e viceversa. Un piccolo
server ospitato da te conserva l'albero comune. Un'estensione per browser sincronizza ogni
browser con il server.

## Funzioni

- **Tra browser diversi**: Chrome, Brave e gli altri browser Chromium, e Firefox, tutti sullo
  stesso albero. Barra dei preferiti, "Altri preferiti" e "Preferiti su mobile" vengono
  abbinati tra un browser e l'altro.
- **Bidirezionale, quasi in tempo reale**: le modifiche locali partono pochi secondi dopo
  averle fatte. Quelle degli altri browser arrivano a intervalli che puoi scegliere, oppure
  subito con "Sync ora".
- **Pensato per non perdere nulla**: le modifiche sono idempotenti e vengono ritentate finché
  il server non le conferma. Gli spostamenti in conflitto vengono risolti e registrati.
  Cancellando una cartella si cancellano solo gli elementi che il browser conosceva: il resto
  viene spostato nella cartella superiore invece di andare perso.
- **Primo sync guidato**: unisce al server un browser che ha già dei preferiti, senza creare
  doppioni. In alternativa puoi caricarlo così com'è, o sostituirlo con la copia del server.
- **Un token per ogni dispositivo**: ogni browser ha il suo token, che puoi revocare o
  rigenerare. Il server conserva solo l'hash SHA-256 dei token.
- **Strumenti di amministrazione**: una pagina web sul server (`/admin.html`) per gestire i
  dispositivi. C'è anche un client desktop per Windows, facoltativo, per gestire i dispositivi,
  modificare i preferiti e importare un export HTML dei preferiti.
- **Leggero**: un solo container Docker con SQLite, che usa qualche decina di MB di RAM. Gira
  senza problemi su un NAS.

## Avvio rapido

### 1. Avvia il server

Crea una cartella con questo `docker-compose.yml`:

```yaml
services:
  acbooksync-server:
    image: ghcr.io/antonio-cervo/acbooksync-server:latest
    ports:
      - "5580:8080"
    volumes:
      - ./data:/app/data
    environment:
      # Usato solo al primissimo avvio, per creare il dispositivo admin.
      - ACBOOKSYNC_ADMIN_SEED_TOKEN=sostituisci-con-una-stringa-lunga-e-casuale
      - ConnectionStrings__Default=Data Source=/app/data/booksync.db
      - ASPNETCORE_URLS=http://+:8080
    restart: unless-stopped
```

Genera un token admin lungo e casuale (per esempio con `openssl rand -base64 32`), mettilo al
posto di `sostituisci-…` e avvia il server:

```bash
docker compose up -d
curl http://localhost:5580/health
```

Per un NAS Synology senza riga di comando c'è la [guida Synology](docs/synology-install.md).

> **Non esporre la porta 5580 direttamente su Internet.** Per sincronizzare anche fuori casa,
> metti il server dietro un reverse proxy HTTPS (Caddy, Traefik, nginx, il proxy inverso di
> Synology) oppure raggiungilo tramite una VPN come WireGuard o Tailscale.

### 2. Crea un token per ogni browser

Apri `http://<server>:5580/admin.html`, incolla il token admin e crea un dispositivo per ogni
browser (per esempio `chrome-portatile`, `firefox-fisso`). Il token di ogni dispositivo viene
mostrato **una volta sola**: copialo prima di chiudere la finestra.

### 3. Installa l'estensione

- **Chrome / Brave**: [Chrome Web Store](https://chromewebstore.google.com/detail/ebfaobmlndmncnmampidgphhonboeffn).
- **Firefox**: [componenti aggiuntivi di Firefox](https://addons.mozilla.org/firefox/addon/acbooksync/).
- Oppure puoi compilarla da te (vedi [Compilare dai sorgenti](#compilare-dai-sorgenti))
  e caricare `extension/dist-chrome` con "Carica estensione non pacchettizzata" in
  `chrome://extensions`. In Firefox, carica `extension/dist-firefox/manifest.json` da
  `about:debugging`.

Apri le opzioni dell'estensione, inserisci l'URL del server e il token del dispositivo, e premi
**Testa connessione**. Il browser chiede il permesso di contattare il tuo server: concedilo.
Poi scegli come fare il primo sync. **Unisci** è la scelta sicura se il browser ha già dei
preferiti.

### 4. Facoltativo: client desktop (Windows)

Scarica `ACBookSync.Client.Wpf-win-x64.zip` dall'[ultima release](https://github.com/antonio-cervo/ACBookSync/releases/latest),
estrailo e avvia l'exe (non serve installarlo). Collegalo con il token admin. Con il client
puoi gestire i dispositivi, modificare l'albero dei preferiti e importare nel server un export
HTML dei preferiti.

## Cosa viene sincronizzato

| Cartella del browser | Sincronizzata |
|---|---|
| Barra dei preferiti | ✅ |
| Altri preferiti | ✅ |
| Preferiti su mobile | ✅ |
| "Menu segnalibri" di Firefox | ❌ resta locale (Chromium non ha un equivalente) |

Vengono sincronizzati preferiti, cartelle, titoli, URL, ordine e spostamenti. Le etichette e
le parole chiave di Firefox no.

## Aggiornamento

```bash
docker compose pull && docker compose up -d
```

Vengono pubblicati anche i tag di versione (`:1.2.0`, `:1.2`), se preferisci fissare una
versione. Le note per l'aggiornamento sono nel [changelog](CHANGELOG.md).

## Compilare dai sorgenti

Servono .NET 8 SDK, Node.js 20 o superiore e, se vuoi, Docker.

```bash
# server e client desktop
dotnet build ACBookSync.slnx
dotnet test ACBookSync.slnx

# estensione
cd extension
npm install
npm test
npm run build        # produce dist-chrome/ e dist-firefox/

# immagine del server compilata dai sorgenti
docker compose up --build
```

Architettura, protocollo di sync, sequenze di test manuali e note di progetto sono in
[docs/development.md](docs/development.md) (in inglese).

## Sicurezza

Il server non ha un'interfaccia pubblica. Ogni chiamata all'API richiede il token di un
dispositivo, e la gestione dei dispositivi richiede il token admin. Usa HTTPS ogni volta che il
server è raggiungibile da fuori della rete di casa. Per segnalare una vulnerabilità leggi
[SECURITY.md](SECURITY.md).

L'estensione invia i preferiti solo al server che configuri tu. Vedi la
[privacy policy](PRIVACY.md).

## Contribuire

Segnalazioni di bug e pull request sono benvenute: leggi [CONTRIBUTING.md](CONTRIBUTING.md).

## Licenza

[MIT](LICENSE) © Antonio Cervo
