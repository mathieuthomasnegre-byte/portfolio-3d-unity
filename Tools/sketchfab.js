#!/usr/bin/env node
// Outil local (jamais inclus dans la build) : recherche et téléchargement de modèles Sketchfab.
// Le jeton est lu dans .env (SKETCHFAB_API_TOKEN), ignoré par Git.
//
//   node Tools/sketchfab.js search "bureau en bois" [--count 10]
//   node Tools/sketchfab.js info <uid>
//   node Tools/sketchfab.js download <uid> [--name nom-dossier]
//
// Seules les licences CC0 et CC-BY sont acceptées (dépôt public) ; chaque modèle téléchargé
// est crédité dans Assets/ThirdParty/Sketchfab/CREDITS.md.
'use strict';
const fs = require('node:fs');
const path = require('node:path');

const ROOT = path.resolve(__dirname, '..');
const OUT_DIR = path.join(ROOT, 'Assets', 'ThirdParty', 'Sketchfab');
const API = 'https://api.sketchfab.com/v3';
const ALLOWED_LICENSES = new Set(['cc0', 'by']);

function readToken() {
  const envFile = path.join(ROOT, '.env');
  if (fs.existsSync(envFile)) process.loadEnvFile(envFile);
  const token = process.env.SKETCHFAB_API_TOKEN;
  if (!token) throw new Error('SKETCHFAB_API_TOKEN manquant dans .env');
  return token.trim();
}

async function api(route, auth = false) {
  const headers = auth ? { Authorization: `Token ${readToken()}` } : {};
  const res = await fetch(API + route, { headers });
  if (!res.ok) throw new Error(`Sketchfab ${res.status} sur ${route} : ${await res.text()}`);
  return res.json();
}

function slugify(text) {
  return text.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase()
    .replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '').slice(0, 40) || 'modele';
}

function option(args, name, fallback) {
  const i = args.indexOf(name);
  return i >= 0 && args[i + 1] ? args[i + 1] : fallback;
}

async function search(query, count) {
  const params = new URLSearchParams({
    type: 'models', q: query, downloadable: 'true', count: String(count),
    licenses: [...ALLOWED_LICENSES].join(','), sort_by: '-likeCount',
  });
  const { results } = await api(`/search?${params}`);
  if (!results.length) return console.log('Aucun résultat.');
  for (const m of results) {
    console.log(`${m.uid}  ${m.name}`);
    console.log(`    ${m.license?.label ?? '?'} | ${m.user.username} | ${m.faceCount ?? '?'} faces | ${m.likeCount} likes | ${`https://sketchfab.com/3d-models/${m.uid}`}`);
  }
}

async function info(uid) {
  const m = await api(`/models/${uid}`);
  console.log(JSON.stringify({
    uid: m.uid, name: m.name, author: m.user.username, license: m.license?.label,
    faces: m.faceCount, vertices: m.vertexCount, animations: m.animationCount,
    url: `https://sketchfab.com/3d-models/${m.uid}`, description: (m.description || '').slice(0, 300),
  }, null, 2));
}

async function download(uid, folderName) {
  const m = await api(`/models/${uid}`);
  const licenseSlug = m.license?.slug;
  if (!ALLOWED_LICENSES.has(licenseSlug)) {
    throw new Error(`Licence « ${m.license?.label ?? 'inconnue'} » refusée : seules CC0 et CC-BY sont acceptées.`);
  }
  const links = await api(`/models/${uid}/download`, true);
  if (!links.glb) throw new Error('Pas de version .glb disponible pour ce modèle.');

  const slug = slugify(folderName || m.name);
  const dir = path.join(OUT_DIR, `${slug}-${uid.slice(0, 8)}`);
  fs.mkdirSync(dir, { recursive: true });
  const file = path.join(dir, `${slug}.glb`);

  // Lien S3 pré-signé : on n'y envoie pas le jeton.
  const res = await fetch(links.glb.url);
  if (!res.ok) throw new Error(`Téléchargement échoué (${res.status}).`);
  fs.writeFileSync(file, Buffer.from(await res.arrayBuffer()));

  const credits = path.join(OUT_DIR, 'CREDITS.md');
  if (!fs.existsSync(credits)) {
    fs.writeFileSync(credits, '# Crédits des modèles Sketchfab\n\nModèles utilisés sous licence Creative Commons.\n\n');
  }
  const line = `- « ${m.name} » par ${m.user.displayName || m.user.username} (${m.user.profileUrl}) — ${m.license.label} — ${`https://sketchfab.com/3d-models/${m.uid}`}\n`;
  if (!fs.readFileSync(credits, 'utf8').includes(`https://sketchfab.com/3d-models/${m.uid}`)) fs.appendFileSync(credits, line);

  const rel = path.relative(ROOT, file).replaceAll('\\', '/');
  console.log(`OK : ${rel} (${(fs.statSync(file).size / 1e6).toFixed(1)} Mo, ${m.license.label}, par ${m.user.username})`);
}

async function main() {
  const [cmd, ...args] = process.argv.slice(2);
  const positional = args.filter((a, i) => !a.startsWith('--') && !args[i - 1]?.startsWith('--'));
  if (cmd === 'search' && positional.length) return search(positional.join(' '), Number(option(args, '--count', 10)));
  if (cmd === 'info' && positional[0]) return info(positional[0]);
  if (cmd === 'download' && positional[0]) return download(positional[0], option(args, '--name'));
  console.log('Usage : node Tools/sketchfab.js search <texte> [--count N] | info <uid> | download <uid> [--name nom]');
}

main().catch((err) => { console.error(`Erreur : ${err.message}`); process.exit(1); });
