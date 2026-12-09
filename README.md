<p align="center">
  <img src="assets/icon/icon128.png" width="96" alt="ACBookSync icon">
</p>

<h1 align="center">ACBookSync</h1>

<p align="center">
  Self-hosted, two-way bookmark sync between Chrome, Brave and Firefox.<br>
  Your bookmarks stay on your own server: no account, no cloud, no third parties.
</p>

<p align="center">
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-blue"></a>
  <a href="https://github.com/antonio-cervo/ACBookSync/releases"><img alt="Latest release" src="https://img.shields.io/github/v/release/antonio-cervo/ACBookSync"></a>
  <a href="https://github.com/antonio-cervo/ACBookSync/pkgs/container/acbooksync-server"><img alt="Docker image" src="https://img.shields.io/badge/docker-ghcr.io-2496ED?logo=docker&logoColor=white"></a>
</p>

*[Leggi in italiano](README.it.md)*

---

ACBookSync keeps the same bookmark tree in every browser you use, including across browser
families: a bookmark added in Firefox shows up in Chrome and Brave, and the other way round.
A small server that you host keeps the shared tree. A browser extension syncs each browser
with it.

## Features

- **Cross-browser**: Chrome, Brave and other Chromium browsers, and Firefox, all on the same tree.
  The bookmarks bar, "Other bookmarks" and "Mobile bookmarks" are mapped between browsers.
- **Two-way, near real time**: local changes are sent a few seconds after you make them. Remote
  changes arrive on a configurable polling interval, or right away with "Sync now".
- **Safe by design**: changes are idempotent and retried until the server confirms them. Moves
  that conflict are resolved and logged. Deleting a folder deletes only the items the browser
  knew about: anything else found in it is moved to the parent instead of being lost.
- **Guided first sync**: merge a browser that already has bookmarks with the server, without
  duplicates. You can also upload it as is, or replace it with the server's copy.
- **One token per device**: each browser has its own token, which you can revoke or rotate.
  The server stores only SHA-256 hashes of the tokens.
- **Admin tools**: a web page on the server (`/admin.html`) to manage devices. There is also an
  optional Windows desktop client to manage devices, edit bookmarks and import HTML bookmark
  exports.
- **Lightweight**: one Docker container with SQLite, using a few tens of MB of RAM. Runs fine on a NAS.

## How it works

```
 Chrome  ──┐                          ┌───────────────────────┐
 Brave   ──┼── extension, one token ─▶│   ACBookSync server   │◀── desktop client (admin token)
 Firefox ──┘     per browser          │ ASP.NET Core + SQLite │
                                      └───────────────────────┘
```

The server keeps the canonical tree and an append-only changelog. Each browser pushes its
local changes and pulls the changes made since its last cursor.

## Quick start

### 1. Run the server

Create a folder with this `docker-compose.yml`:

```yaml
services:
  acbooksync-server:
    image: ghcr.io/antonio-cervo/acbooksync-server:latest
    ports:
      - "5580:8080"
    volumes:
      - ./data:/app/data
    environment:
      # Used only on the very first start, to create the admin device.
      - ACBOOKSYNC_ADMIN_SEED_TOKEN=change-me-to-a-long-random-string
      - ConnectionStrings__Default=Data Source=/app/data/booksync.db
      - ASPNETCORE_URLS=http://+:8080
    restart: unless-stopped
```

Generate a long random admin token (for example with `openssl rand -base64 32`), put it in
place of `change-me-…`, then start the server:

```bash
docker compose up -d
curl http://localhost:5580/health
```

Installing on a Synology NAS without the command line? Follow the
[Synology guide](docs/synology-install.md) (in Italian).

> **Do not expose port 5580 directly to the internet.** To sync from outside your home, put
> the server behind an HTTPS reverse proxy (Caddy, Traefik, nginx, Synology's built-in reverse
> proxy) or reach it through a VPN such as WireGuard or Tailscale.

### 2. Create a token for each browser

Open `http://<server>:5580/admin.html`, paste the admin token and create one device per browser
(for example `chrome-laptop`, `firefox-desktop`). Each device token is shown **only once**:
copy it before closing the dialog.

### 3. Install the extension

- **Chrome / Brave**: [Chrome Web Store](https://chromewebstore.google.com/detail/ebfaobmlndmncnmampidgphhonboeffn).
- **Firefox**: [Firefox Add-ons](https://addons.mozilla.org/firefox/addon/acbooksync/).
- Or build it yourself (see [Building from source](#building-from-source)) and load
  `extension/dist-chrome` with "Load unpacked" in `chrome://extensions`. In Firefox, load
  `extension/dist-firefox/manifest.json` from `about:debugging`.

Open the extension's options, enter the server URL and the device token, and click
**Test connection**. The browser asks for permission to reach your server: allow it. Then pick
how to do the first sync. **Merge** is the safe choice when the browser already has bookmarks.

### 4. Optional: desktop client (Windows)

Download `ACBookSync.Client.Wpf-win-x64.zip` from the
[latest release](https://github.com/antonio-cervo/ACBookSync/releases/latest), unzip it and run
the exe (no installation needed). Connect it with the admin token. With it you can manage
devices, edit the bookmark tree and import an HTML bookmark export into the server.

## What is synced

| Browser folder | Synced |
|---|---|
| Bookmarks bar / Bookmarks toolbar | ✅ |
| Other bookmarks / Other Bookmarks | ✅ |
| Mobile bookmarks | ✅ |
| Firefox "Bookmarks Menu" | ❌ stays local (Chromium has no equivalent) |

Bookmarks, folders, titles, URLs, order and moves are synced. Firefox tags and keywords are not.

## Updating

```bash
docker compose pull && docker compose up -d
```

Version tags (`:1.2.0`, `:1.2`) are published too, if you prefer to pin a version. See the
[changelog](CHANGELOG.md) for upgrade notes.

## Building from source

Requirements: .NET 8 SDK, Node.js 20+, and Docker (optional).

```bash
# server and desktop client
dotnet build ACBookSync.slnx
dotnet test ACBookSync.slnx

# extension
cd extension
npm install
npm test
npm run build        # produces dist-chrome/ and dist-firefox/

# server image from source
docker compose up --build
```

Architecture, sync protocol, manual test sequences and design notes are in
[docs/development.md](docs/development.md).

## Security

The server has no user interface open to the public. Every API call needs a device token, and
device management needs the admin token. Use HTTPS whenever the server is reachable from
outside your LAN. To report a vulnerability, see [SECURITY.md](SECURITY.md).

The extension sends your bookmarks only to the server you configure. See the
[privacy policy](PRIVACY.md).

## Contributing

Bug reports and pull requests are welcome: see [CONTRIBUTING.md](CONTRIBUTING.md).

## License

[MIT](LICENSE) © Antonio Cervo
