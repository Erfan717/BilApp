import { createServer } from 'node:http';
import { readFile } from 'node:fs/promises';
import { extname, join, normalize } from 'node:path';
import { fileURLToPath } from 'node:url';
import { evaluate } from './src/evaluate.js';
import { fetchFinnListing } from './src/finn.js';
import { lookupVehicle } from './src/vegvesen.js';

const PORT = Number(process.env.PORT) || 3000;
const PUBLIC = fileURLToPath(new URL('./public/', import.meta.url));
const TYPES = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.svg': 'image/svg+xml' };

function send(res, status, body) {
  res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8' });
  res.end(JSON.stringify(body));
}

async function readJson(req) {
  let size = 0;
  const chunks = [];
  for await (const c of req) {
    size += c.length;
    if (size > 100_000) throw new Error('For stor forespørsel.');
    chunks.push(c);
  }
  return chunks.length ? JSON.parse(Buffer.concat(chunks).toString('utf8')) : {};
}

async function handleApi(req, res, path) {
  try {
    const body = await readJson(req);
    if (path === '/api/evaluate') return send(res, 200, evaluate(body));
    if (path === '/api/finn') return send(res, 200, await fetchFinnListing(body.url));
    if (path === '/api/vegvesen') return send(res, 200, await lookupVehicle(body.regnr, process.env.VEGVESEN_API_KEY));
    return send(res, 404, { error: 'Ukjent API.' });
  } catch (err) {
    return send(res, err.code === 'NO_KEY' ? 501 : 400, { error: err.message || 'Noe gikk galt.' });
  }
}

const server = createServer(async (req, res) => {
  const url = new URL(req.url, 'http://localhost');
  if (url.pathname.startsWith('/api/')) {
    if (req.method !== 'POST') return send(res, 405, { error: 'Bruk POST.' });
    return handleApi(req, res, url.pathname);
  }
  const rel = url.pathname === '/' ? 'index.html' : url.pathname.slice(1);
  const file = normalize(join(PUBLIC, rel));
  if (!file.startsWith(PUBLIC)) return send(res, 403, { error: 'Nei.' });
  try {
    const data = await readFile(file);
    res.writeHead(200, { 'Content-Type': TYPES[extname(file)] || 'application/octet-stream' });
    res.end(data);
  } catch {
    send(res, 404, { error: 'Ikke funnet.' });
  }
});

server.listen(PORT, () => {
  console.log(`BilApp kjører på http://localhost:${PORT}`);
  if (!process.env.VEGVESEN_API_KEY) console.log('Tips: sett VEGVESEN_API_KEY for oppslag på registreringsnummer.');
});
