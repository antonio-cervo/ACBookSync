# Privacy policy

*Last updated: 2026-12-08*

This policy covers the ACBookSync browser extension for Chrome, Brave and Firefox.

## What the extension accesses

- **Bookmarks**: the extension reads and changes your bookmarks in order to sync them.
- **Settings**: the server URL, the device token, the device name and the sync state are stored
  in the browser's local extension storage.

## Where your data goes

The extension sends your bookmarks **only to the ACBookSync server whose address you enter in
its options**. That server is software you host yourself, or that someone you trust hosts for
you. The author of the extension does not run any server and receives no data.

The extension does not collect analytics or telemetry, shows no ads, and does not share or sell
data to anyone. The only network requests it makes go to the server you configured.

## Permissions

- `bookmarks`: read and sync your bookmarks.
- `storage`: keep the settings and the sync state.
- `alarms`: run the periodic sync.
- Access to your server's address: requested at runtime, only for the URL you enter, when you
  click "Test connection".

## Deleting your data

Removing the extension deletes its local storage. Bookmarks stored on your server are under your
control: you can delete them from the server, or delete the server's database.

## Contact

Questions about this policy: open an issue at
https://github.com/antonio-cervo/ACBookSync/issues.
