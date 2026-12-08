# Building the ACBookSync extension

These steps reproduce the packages published on the Chrome Web Store and on Firefox Add-ons.

Requirements: Node.js 20 or later and npm. Tested on Windows 11 and Ubuntu 24.04.

```bash
npm ci
npm run build
```

The build bundles `src/` with esbuild (no minification) and copies `public/`:

- `dist-chrome/`: the Chrome / Brave package;
- `dist-firefox/`: the Firefox package.

`npm run package` also creates the store zip files in `release/` (source maps excluded).

Runtime dependency: `webextension-polyfill` (from npm, unmodified). Everything else in the
bundles is the TypeScript code in `src/`.
