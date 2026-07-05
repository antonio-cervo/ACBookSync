// Script di build unico: bundling con esbuild (background + options) e copia degli asset statici.
// Uso: node scripts/build.mjs [--watch] [--target=chrome|firefox]
import * as esbuild from "esbuild";
import { existsSync, mkdirSync, copyFileSync, readdirSync, statSync, watch } from "node:fs";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";

const __dirname = dirname(fileURLToPath(import.meta.url));
const root = join(__dirname, "..");
const publicDir = join(root, "public");
const isWatch = process.argv.includes("--watch");

const targetArg = process.argv.find((arg) => arg.startsWith("--target="));
const target = targetArg ? targetArg.split("=")[1] : "chrome";
if (target !== "chrome" && target !== "firefox") {
  throw new Error(`Target sconosciuto: ${target} (atteso "chrome" o "firefox")`);
}

const manifestFileForTarget = `manifest.${target}.json`;
const otherManifestFile = target === "chrome" ? "manifest.firefox.json" : "manifest.chrome.json";
const outdir = join(root, `dist-${target}`);
const esbuildTarget = target === "chrome" ? "chrome110" : "firefox109";

function ensureDir(path) {
  if (!existsSync(path)) {
    mkdirSync(path, { recursive: true });
  }
}

// Copia public/* in dist-<target>/, rinominando SOLO il manifest del target corrente in
// manifest.json e ignorando quello dell'altro browser (evita ambiguità nella cartella dist).
function copyRecursive(srcDir, destDir) {
  ensureDir(destDir);
  for (const entry of readdirSync(srcDir)) {
    if (entry === otherManifestFile) {
      continue;
    }
    const srcPath = join(srcDir, entry);
    const destPath = join(destDir, entry === manifestFileForTarget ? "manifest.json" : entry);
    if (statSync(srcPath).isDirectory()) {
      copyRecursive(srcPath, destPath);
    } else {
      copyFileSync(srcPath, destPath);
    }
  }
}

const buildOptions = {
  entryPoints: {
    background: join(root, "src/background/index.ts"),
    options: join(root, "src/options/options.ts"),
  },
  bundle: true,
  format: "iife",
  platform: "browser",
  target: esbuildTarget,
  outdir,
  entryNames: "[name]",
  sourcemap: true,
  logLevel: "info",
};

ensureDir(outdir);
copyRecursive(publicDir, outdir);

if (isWatch) {
  const ctx = await esbuild.context(buildOptions);
  await ctx.watch();
  console.log(`[build] esbuild in watch mode su src/... (target: ${target})`);

  watch(publicDir, { recursive: true }, () => {
    copyRecursive(publicDir, outdir);
    console.log("[build] asset statici ricopiati da public/");
  });
} else {
  await esbuild.build(buildOptions);
  console.log(`[build] Build completata in dist-${target}/`);
}
