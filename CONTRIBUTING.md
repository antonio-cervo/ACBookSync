# Contributing

Thanks for your interest in ACBookSync!

## Reporting bugs

Open an [issue](https://github.com/antonio-cervo/ACBookSync/issues/new/choose) and include:

- the versions of the server and the extension, and the browser;
- what you did, what you expected and what happened instead;
- the extension's console output, if possible. In Chrome: `chrome://extensions` → ACBookSync →
  "service worker". In Firefox: `about:debugging` → ACBookSync → "Inspect";
- the server log around the same time (`docker compose logs`).

Logs can contain bookmark titles: check them before posting.

## Pull requests

1. For anything beyond a small fix, open an issue first, so we can agree on the approach.
2. Keep each pull request focused on one change.
3. Make sure the tests pass:

   ```bash
   dotnet test ACBookSync.slnx
   cd extension && npm run typecheck && npm test
   ```

4. Add tests for changes to the sync logic: the server's `SyncService` and the extension's
   queue, mapping and reconciliation code. A bug there can delete people's bookmarks.

See [docs/development.md](docs/development.md) for the architecture, the sync protocol and the
manual test sequences.

## Translations

The extension and the desktop client are available in English and Italian. To add a language
to the extension, add a `extension/public/_locales/<code>/messages.json` file. For the desktop
client, add a `.resx` file next to the existing ones.

By contributing, you agree that your contributions are licensed under the [MIT License](LICENSE).
