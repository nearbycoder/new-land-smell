#!/usr/bin/env node
// Lists what is in media/ so the page only asks for files that exist, and writes the true download sizes.
//   node site/media.mjs                      after adding or removing media
//   node site/media.mjs <dist> <version>     also reads <dist>/new-land-smell-<version>-{windows,mac,linux}.zip and -android.apk into downloads.json, press/game.json and the links in index.html
import fs from "fs"; import path from "path"; import crypto from "crypto"; import { fileURLToPath } from "url";
const here = path.dirname(fileURLToPath(import.meta.url)), media = path.join(here, "media"), files = {};
for (const f of fs.readdirSync(media).sort()) if (/\.(mp4|webp|jpg|png|vtt)$/.test(f)) files[f] = fs.statSync(path.join(media, f)).size;
fs.writeFileSync(path.join(media, "media.json"), JSON.stringify({ files }, null, 1) + "\n"); console.log(`${Object.keys(files).length} media files listed`);
const [dist, version] = process.argv.slice(2);
if (dist && version) {
  const base = `https://github.com/nearbycoder/new-land-smell/releases/download/v${version}/`, out = { version, files: {} };
  for (const [os, ext] of [["windows", "zip"], ["mac", "zip"], ["linux", "zip"], ["android", "apk"]]) { const name = `new-land-smell-${version}-${os}.${ext}`, p = path.join(dist, name); if (!fs.existsSync(p)) { console.warn("missing " + name); continue; } out.files[os] = { name, bytes: fs.statSync(p).size, sha256: crypto.createHash("sha256").update(fs.readFileSync(p)).digest("hex"), url: base + name }; }
  fs.writeFileSync(path.join(here, "downloads.json"), JSON.stringify(out, null, 1) + "\n");
  const card = path.join(here, "../press/game.json"); if (fs.existsSync(card)) { const g = JSON.parse(fs.readFileSync(card, "utf8")); g.version = version; g.release = g.release.replace(/v[\d.]+$/, "v" + version); for (const [os, f] of Object.entries(out.files)) g.downloads[os] = { url: f.url, bytes: f.bytes }; fs.writeFileSync(card, JSON.stringify(g, null, 2) + "\n"); }
  const page = path.join(here, "index.html"); fs.writeFileSync(page, fs.readFileSync(page, "utf8").replace(/download\/v[\d.]+\//g, `download/v${version}/`).replace(/new-land-smell-[\d.]+-(windows|mac|linux|android)/g, `new-land-smell-${version}-$1`).replace(/(<span id="version">)[^<]*/, `$1${version}`)); console.log("downloads.json and links are at " + version);
}
