// Prepara i pacchetti da caricare sugli store, nella cartella release/:
//   acbooksync-chrome-<versione>.zip   -> Chrome Web Store
//   acbooksync-firefox-<versione>.zip  -> Firefox Add-ons (AMO)
//   acbooksync-source-<versione>.zip   -> sorgenti richiesti da AMO per il codice generato da esbuild
// Uso: npm run package (esegue prima la build di entrambi i target).
import { execFileSync } from "node:child_process";
import { mkdirSync, readFileSync, readdirSync, statSync, writeFileSync } from "node:fs";
import { dirname, join, relative } from "node:path";
import { fileURLToPath } from "node:url";
import { zipSync } from "fflate";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const version = JSON.parse(readFileSync(join(root, "package.json"), "utf8")).version;
const outDir = join(root, "release");
mkdirSync(outDir, { recursive: true });

for (const target of ["chrome", "firefox"]) {
  const manifest = JSON.parse(readFileSync(join(root, `public/manifest.${target}.json`), "utf8"));
  if (manifest.version !== version) {
    throw new Error(`manifest.${target}.json ha la versione ${manifest.version}, package.json ${version}`);
  }
}

// Le source map restano fuori dai pacchetti: servono solo in sviluppo.
function collect(dir, base = dir, files = {}) {
  for (const entry of readdirSync(dir)) {
    const path = join(dir, entry);
    if (statSync(path).isDirectory()) {
      collect(path, base, files);
    } else if (!entry.endsWith(".map")) {
      // percorsi con "/" anche su Windows: AMO rifiuta gli zip con "\"
      files[relative(base, path).split("\\").join("/")] = readFileSync(path);
    }
  }
  return files;
}

for (const target of ["chrome", "firefox"]) {
  const file = join(outDir, `acbooksync-${target}-${version}.zip`);
  writeFileSync(file, zipSync(collect(join(root, `dist-${target}`)), { level: 9 }));
  console.log(`[package] ${relative(root, file)}`);
}

// Sorgenti dell'estensione così come sono nel commit corrente (solo file versionati).
const sourceFile = join(outDir, `acbooksync-source-${version}.zip`);
execFileSync("git", ["archive", "--format=zip", `--prefix=acbooksync-extension-${version}/`, "-o", sourceFile, "HEAD", "."], { cwd: root });
console.log(`[package] ${relative(root, sourceFile)} (dal commit HEAD: fai commit prima di caricarlo su AMO)`);
