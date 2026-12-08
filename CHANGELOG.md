# Changelog

All notable changes to ACBookSync. Versions follow [semantic versioning](https://semver.org/).

## Extension 1.3.0 — 2026-12-08

First release for the Chrome Web Store and Firefox Add-ons. The server is unchanged (1.2.0).

- The browser extension is available in English and Italian, following the browser's language.
- Firefox: the add-on id is now `acbooksync@antcer.com`. A Firefox profile with an older test
  build must remove it and install the new one, then run the first sync again.
- Firefox: the manifest declares that the extension transmits bookmark data (to the server you
  configure).
- `npm run package` builds the zip files for the stores.
- The source code is now public under the MIT license.

## 1.2.0 — 2026-12-07

### Sync reliability: no more silently lost bookmarks

This release fixes several ways the browser extension could lose bookmark changes without
any error, and makes the server's folder deletion safer.

#### Extension (1.2.0)
- **Serialized storage writes**: the pending queue, the id mapping, the sync lock and the
  retry queue are now updated one operation at a time, so overlapping updates can no longer
  overwrite each other.
- **Changes made while a sync is running are no longer lost**: a confirmed change is removed
  from the queue only if it was not modified in the meantime.
- **Persistent retries**: moves and creations that cannot be sent yet are kept in storage
  and retried on every sync until they go through. Before, they were kept only in memory and
  dropped after 5 attempts.
- **Reconciliation of unlinked bookmarks**: on every sync, local bookmarks that the server
  doesn't know about are uploaded. If an identical bookmark already exists on the server, the
  extension links to it instead of creating a duplicate.
- **First sync with duplicate bookmarks**: two identical local bookmarks are no longer
  linked to the same server node. Existing installations are repaired automatically.

#### Server
- **Safer folder deletion**: when a folder is deleted, the extension now sends the exact
  list of items deleted with it. The server deletes only those. Any other item it finds in
  the folder is moved to the folder's parent instead of being deleted on every browser.
  Clients that don't send the list (such as the desktop client) keep the previous behavior.
- Bookmarks and folders with an **empty title** are now accepted. Before, they were
  rejected and never synced.
- Moving a deleted node now restores it.

#### Upgrade notes
Update both the server and the extension: the safer folder deletion needs both. Each one
still works with an older version of the other. After the upgrade, the first sync may upload
a number of previously unlinked bookmarks. This is expected.

## 1.1.0 — 2026-08-17

- The desktop client is available in English and Italian. The language is detected from the
  Windows region at first launch and can be switched from the EN/IT buttons in the sidebar.
- The single-file publish of the client now comes with an `it\` subfolder (satellite resource
  assembly), to keep next to the exe.

## 1.0.0 — 2026-08-15

First release:

- server (ASP.NET Core + SQLite, Docker image on GHCR) with changelog-based sync, conflict
  logging, idempotent changes and per-device tokens;
- browser extension for Chrome, Brave and Firefox with guided first sync;
- Windows desktop client to manage devices and bookmarks and to import HTML bookmark exports.
