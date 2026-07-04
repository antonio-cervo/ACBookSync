// Script di build unico: bundling con esbuild (background + options) e copia degli asset statici.
// Uso: node scripts/build.mjs [--watch]
import * as esbuild from "esbuild";
import { existsSync, mkdirSync, copyFileSync, readdirSync, statSync, watch } from "node:fs";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";

const __dirname = dirname(fileURLToPath(import.meta.url));
const root = join(__dirname, "..");
const outdir = join(root, "dist");
const publicDir = join(root, "public");
const isWatch = process.argv.includes("--watch");

function ensureDir(path) {
  if (!existsSync(path)) {
    mkdirSync(path, { recursive: true });
  }
}

function copyRecursive(srcDir, destDir) {
  ensureDir(destDir);
  for (const entry of readdirSync(srcDir)) {
    const srcPath = join(srcDir, entry);
    const destPath = join(destDir, entry === "manifest.chrome.json" ? "manifest.json" : entry);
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
  target: "chrome110",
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
  console.log("[build] esbuild in watch mode su src/...");

  watch(publicDir, { recursive: true }, () => {
    copyRecursive(publicDir, outdir);
    console.log("[build] asset statici ricopiati da public/");
  });
} else {
  await esbuild.build(buildOptions);
  console.log("[build] Build completata in dist/");
}
