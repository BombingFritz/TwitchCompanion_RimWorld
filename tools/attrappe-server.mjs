// SPDX-License-Identifier: AGPL-3.0-or-later
// Attrappe des Twitch Companion JS server für Spieltests der Mod (Spec des Servers „Chat-Brücke“, Entwurf).
// Spricht nie mit Twitch und nie mit dem echten Server. Start: node tools/attrappe-server.mjs [port]
// Steuerung (nur für Tests, nicht Teil des Servers):
//   POST /attrappe/chat     {login, text, userId?, name?, badges?, private?}  → Ereignis chat an alle Verbindungen
//   POST /attrappe/privacy  {userId, login, private, silent?}                 → Privat-Liste ändern, Ereignis privacy (silent: ohne Ereignis)
//   GET  /api/privacy/optouts liefert die Privat-Liste wie der Server
//   POST /attrappe/channel  {category, live, categoryChangedAt?}              → Antwort von /api/twitch/channel
//   POST /attrappe/active   {chatters:[{id, login, name, lastChatAt?, ...}]}  → Antwort von /api/chat/active
//   POST /attrappe/drop                                                       → alle Ereignisströme trennen
//   GET  /attrappe/sent                                                       → gesendete Nachrichten
//   GET  /attrappe/status                                                     → Verbindungen, Anmeldungen
//   POST /attrappe/poll     {votes?:[n,...], status?}  → laufende Abstimmung jetzt beenden (Vorgabe: zufällige Stimmen, COMPLETED)
//   POST /attrappe/raid     {login, name?, viewers?}   → Ereignis raid an alle Verbindungen
//   GET  /attrappe/kartei                             → letzter angenommener und wartender Kartei-Stand, so wie er veröffentlicht würde (ohne linkedUserId)
//   POST /attrappe/kartei   {mode}                    → Antwort des Moduls: "ok" (Vorgabe), "disabled", "not_configured", "missing" (404 wie ein älterer Server), "error" (500)
// Stream-Kartei (Server-Spec stream-kartei.md, Stufe 2, Server-main d3a4ccc; maßgeblich ist der echte Server): POST /api/kartei/rimworld {pawns, colony},
// JSON, höchstens 256 KB, Antworten scheduled/unchanged bzw. invalid/disabled/not_configured; „veröffentlicht“ wird hier nur gespielt,
// höchstens alle 10 min, ein wartender Stand wird ersetzt.
// Abstimmung (Teil C, Server-PR #83): POST /api/twitch/poll/start startet eine gespielte Abstimmung; nach durationS
// kommt poll_result an die Verbindungen des startenden client. Läuft schon eine: 409 poll_active.
import http from 'node:http';
import { randomUUID } from 'node:crypto';

const port = Number(process.argv[2] || 3999);
if (port === 3000) {
  console.error('Port 3000 gehört dem echten Server. Bitte einen anderen Port wählen.');
  process.exit(1);
}

const streams = new Set();
const registrations = [];
const sent = [];
let lastSendAt = 0;
let channel = { category: 'RimWorld', categoryChangedAt: new Date(Date.now() - 3600_000).toISOString(), live: true, updatedAt: new Date().toISOString() };
let active = [];
const optouts = new Set(); // Twitch-IDs mit !privat
let poll = null; // {id, client, title, choices, endsAt, timer}
let lastPollStart = 0;
let kartei = null; // letzter angenommener Stand der Stream-Kartei
let karteiHash = null; // Inhalt ohne Zeitstempel, für „unchanged“
let karteiMode = 'ok';
let karteiLastPublish = 0;
let karteiTimer = null;
let karteiNextAt = null;
const KARTEI_GAP_MS = 10 * 60_000;
const KARTEI_MAX_BYTES = 256 * 1024;

function readRaw(req) {
  return new Promise((resolve) => {
    const chunks = [];
    let size = 0;
    req.on('data', (c) => { size += c.length; if (size <= KARTEI_MAX_BYTES + 1) chunks.push(c); });
    req.on('end', () => resolve({ size, text: Buffer.concat(chunks).toString('utf8') }));
  });
}

// Pflichtfelder laut Server-Spec stream-kartei.md, Stufe 2; null, wenn alles passt.
function karteiProblem(b) {
  if (!b || typeof b !== 'object' || Array.isArray(b)) return 'Objekt erwartet';
  const { pawns, colony } = b;
  if (!pawns || typeof pawns !== 'object' || !colony || typeof colony !== 'object') return 'pawns und colony erwartet';
  for (const [name, part] of [['pawns', pawns], ['colony', colony]]) {
    if (part.schemaVersion !== 1) return `${name}.schemaVersion muss 1 sein`;
    if (part.game !== 'rimworld') return `${name}.game muss rimworld sein`;
  }
  for (const list of ['colonists', 'deceased']) {
    if (!Array.isArray(pawns[list])) return `pawns.${list} fehlt`;
    for (const [i, p] of pawns[list].entries()) {
      if (!p || typeof p !== 'object' || typeof p.name !== 'string' || !p.name.trim()) return `pawns.${list}[${i}].name fehlt`;
      if (p.linkedUserId !== undefined && !(typeof p.linkedUserId === 'string' && /^\d+$/.test(p.linkedUserId))) return `pawns.${list}[${i}].linkedUserId nur Ziffern`;
    }
  }
  return null;
}

function karteiContentHash(b) {
  const { generatedAt: g1, ...pawns } = b.pawns;
  const { generatedAt: g2, ...colony } = b.colony;
  return JSON.stringify({ pawns, colony });
}

function karteiPublish() {
  karteiTimer = null;
  karteiNextAt = null;
  karteiLastPublish = Date.now();
  if (kartei) kartei.publishedAt = new Date().toISOString();
  console.log(`[attrappe] Kartei „veröffentlicht“ (gespielt): ${kartei?.pawns.colonists.length} Kolonisten`);
}

function endPoll(votes, status = 'COMPLETED') {
  if (!poll) return null;
  clearTimeout(poll.timer);
  const v = poll.choices.map((_, i) => (votes && Number.isInteger(votes[i]) ? votes[i] : Math.floor(Math.random() * 5)));
  const best = Math.max(...v);
  const choices = poll.choices.map((title, i) => ({ id: `c${i}`, title, votes: v[i], channelPointsVotes: 0 }));
  const result = {
    pollId: poll.id, title: poll.title, status, choices, totalVotes: v.reduce((a, b) => a + b, 0),
    winners: choices.filter((c) => c.votes === best).map(({ id, title, votes }) => ({ id, title, votes })),
    startedAt: poll.startedAt, endedAt: new Date().toISOString(), at: new Date().toISOString(),
  };
  const frame = `event: poll_result\ndata: ${JSON.stringify(result)}\n\n`;
  let n = 0;
  for (const s of streams) if (s.client === poll.client) { s.res.write(frame); n++; }
  console.log(`[attrappe] poll_result ${status} an ${n} Verbindung(en): ${choices.map((c) => `${c.title}=${c.votes}`).join(', ')}`);
  poll = null;
  return result;
}

function json(res, status, body) {
  const text = JSON.stringify(body);
  res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8', 'Content-Length': Buffer.byteLength(text) });
  res.end(text);
}

function readBody(req) {
  return new Promise((resolve) => {
    let data = '';
    req.on('data', (c) => { data += c; });
    req.on('end', () => {
      try { resolve(data ? JSON.parse(data) : {}); } catch { resolve(null); }
    });
  });
}

function broadcast(event, payload) {
  const frame = `event: ${event}\ndata: ${JSON.stringify(payload)}\n\n`;
  for (const s of streams) s.res.write(frame);
  return streams.size;
}

function matches(reg, text) {
  const t = text.trimStart();
  if (reg.prefixes.some((p) => t.startsWith(p))) return true;
  const first = t.split(' ')[0].toLowerCase();
  return reg.commands.includes(first);
}

const handler = async (req, res) => {
  const url = new URL(req.url, `http://${req.headers.host}`);
  const path = url.pathname;
  if (!path.startsWith('/attrappe/')) console.log(`[attrappe] ${req.method} ${path}`);

  if (req.method === 'GET' && path === '/api/chat/stream') {
    const client = url.searchParams.get('client') || '';
    const prefixes = (url.searchParams.get('prefixes') || '').split(',').filter(Boolean);
    const commands = (url.searchParams.get('commands') || '').split(',').filter(Boolean).map((c) => c.toLowerCase());
    if (!/^[a-z0-9_-]{1,32}$/.test(client) || (prefixes.length === 0 && commands.length === 0)) {
      return json(res, 400, { error: 'client und prefixes oder commands nötig' });
    }
    res.writeHead(200, { 'Content-Type': 'text/event-stream', 'Cache-Control': 'no-cache', Connection: 'keep-alive' });
    res.write('retry: 5000\n\n');
    const entry = { res, client, prefixes, commands, since: new Date().toISOString() };
    streams.add(entry);
    const clientVersion = url.searchParams.get('client_version') || null;
    registrations.push({ client, clientVersion, prefixes, commands, at: entry.since });
    res.write(`event: hello\ndata: ${JSON.stringify({ server: 'twitch-companion-js-server', version: 'attrappe', client, commands, prefixes, botLogin: 'derbdu' })}\n\n`);
    const ping = setInterval(() => res.write(': ping\n\n'), 30_000);
    console.log(`[attrappe] verbunden: ${client} ${clientVersion ?? '(ohne Version)'} prefixes=${prefixes.join(' ')}`);
    req.on('close', () => { clearInterval(ping); streams.delete(entry); console.log(`[attrappe] getrennt: ${client}`); });
    return;
  }

  if (req.method === 'POST' && path === '/api/chat/send') {
    if (!(req.headers['content-type'] || '').includes('application/json')) return json(res, 415, { ok: false, sent: false, error: 'json nötig' });
    const body = await readBody(req);
    if (!body || body.feature !== 'rimworld' && body.feature !== 'coinflip') return json(res, 400, { ok: false, sent: false, error: 'feature unbekannt' });
    const message = String(body.message || '').trim();
    if (!message) return json(res, 400, { ok: false, sent: false, error: 'message leer' });
    const now = Date.now();
    if (now - lastSendAt < 1000) return json(res, 429, { ok: false, sent: false, error: 'zu früh', retryAfterMs: 1000 - (now - lastSendAt) });
    lastSendAt = now;
    const entry = { at: new Date(now).toISOString(), feature: body.feature, message: message.slice(0, 500), length: message.length };
    sent.push(entry);
    console.log(`[attrappe] Chat ← ${entry.message}`);
    return json(res, 200, { ok: true, sent: true, sender: 'bot' });
  }

  if (req.method === 'GET' && path === '/api/twitch/channel') return json(res, 200, channel);
  if (req.method === 'GET' && path === '/api/privacy/optouts') return json(res, 200, { userIds: [...optouts] });
  if (req.method === 'POST' && path === '/api/twitch/poll/start') {
    const b = await readBody(req);
    const bad = (error) => json(res, 400, { ok: false, reason: 'invalid', error });
    if (!b || typeof b.client !== 'string' || !/^[a-z0-9_-]{1,32}$/.test(b.client)) return bad('client');
    if (typeof b.title !== 'string' || !b.title.trim() || [...b.title.trim()].length > 60) return bad('title');
    if (!Array.isArray(b.choices) || b.choices.length < 2 || b.choices.length > 5
      || b.choices.some((c) => typeof c !== 'string' || !c.trim() || [...c.trim()].length > 25)) return bad('choices');
    if (!Number.isInteger(b.durationS) || b.durationS < 15 || b.durationS > 1800) return bad('durationS');
    if (Date.now() - lastPollStart < 5000) return json(res, 429, { ok: false, reason: 'too_fast', error: 'zu schnell', retryAfterMs: 5000 - (Date.now() - lastPollStart) });
    if (poll) return json(res, 409, { ok: false, reason: 'poll_active', error: 'läuft schon', activePollId: poll.id, endsAt: poll.endsAt });
    lastPollStart = Date.now();
    const startedAt = new Date().toISOString();
    const endsAt = new Date(Date.now() + b.durationS * 1000).toISOString();
    poll = { id: randomUUID(), client: b.client, title: b.title.trim(), choices: b.choices.map((c) => c.trim()), startedAt, endsAt };
    poll.timer = setTimeout(() => endPoll(), b.durationS * 1000);
    console.log(`[attrappe] Abstimmung gestartet (${poll.choices.length} Optionen, ${b.durationS} s, Kanalpunkte ${b.channelPointsPerVote ?? '-'}): ${poll.choices.join(' | ')}`);
    return json(res, 200, { ok: true, pollId: poll.id, startedAt, endsAt });
  }
  if (req.method === 'POST' && path === '/api/kartei/rimworld') {
    if (karteiMode === 'missing') return json(res, 404, { error: 'not found' });
    if (karteiMode === 'error') return json(res, 500, { ok: false, reason: 'error', error: 'Interner Fehler' });
    if (!(req.headers['content-type'] || '').includes('application/json')) return json(res, 415, { ok: false, reason: 'invalid', error: 'JSON nötig' });
    const raw = await readRaw(req);
    if (raw.size > KARTEI_MAX_BYTES) return json(res, 413, { ok: false, reason: 'invalid', error: 'größer als 256 KB' });
    if (karteiMode === 'disabled' || karteiMode === 'not_configured') return json(res, 503, { ok: false, reason: karteiMode });
    let b = null;
    try { b = JSON.parse(raw.text); } catch { b = null; }
    const problem = karteiProblem(b);
    if (problem) return json(res, 400, { ok: false, reason: 'invalid', error: problem });
    const hash = karteiContentHash(b);
    if (hash === karteiHash) {
      console.log('[attrappe] Kartei-Stand unverändert');
      return json(res, 200, { ok: true, status: 'unchanged' });
    }
    karteiHash = hash;
    const strip = (p) => { const { linkedUserId, ...rest } = p; return rest; };
    kartei = {
      receivedAt: new Date().toISOString(),
      pawns: { ...b.pawns, colonists: b.pawns.colonists.map(strip), deceased: b.pawns.deceased.map(strip) },
      colony: b.colony,
    };
    // Ein wartender Stand wird ersetzt; der Termin bleibt.
    if (!karteiTimer) {
      const wait = Math.max(0, karteiLastPublish + KARTEI_GAP_MS - Date.now());
      karteiNextAt = new Date(Date.now() + wait).toISOString();
      karteiTimer = setTimeout(karteiPublish, wait);
    }
    console.log(`[attrappe] Kartei-Stand: ${b.pawns.colonists.length} Kolonisten, ${b.pawns.deceased.length} Verstorbene, ${raw.size} Bytes, geht um ${karteiNextAt} raus`);
    return json(res, 200, { ok: true, status: 'scheduled', nextPublishAt: karteiNextAt });
  }
  if (req.method === 'GET' && path === '/attrappe/kartei') return json(res, kartei ? 200 : 404, kartei ? { ...kartei, nextPublishAt: karteiNextAt } : { error: 'noch kein Stand' });
  if (req.method === 'POST' && path === '/attrappe/kartei') {
    const b = (await readBody(req)) || {};
    if (!['ok', 'disabled', 'not_configured', 'missing', 'error'].includes(b.mode)) return json(res, 400, { error: 'mode: ok, disabled, not_configured, missing, error' });
    karteiMode = b.mode;
    console.log(`[attrappe] Kartei-Modus: ${karteiMode}`);
    return json(res, 200, { mode: karteiMode });
  }
  if (req.method === 'POST' && path === '/attrappe/poll') {
    const b = (await readBody(req)) || {};
    const r = endPoll(b.votes, b.status || 'COMPLETED');
    return json(res, r ? 200 : 404, r || { error: 'keine Abstimmung' });
  }
  if (req.method === 'POST' && path === '/attrappe/raid') {
    const b = (await readBody(req)) || {};
    const login = String(b.login || 'testkanal').toLowerCase();
    const n = broadcast('raid', { id: randomUUID(), at: new Date().toISOString(), fromId: '9999', fromLogin: login, fromName: b.name || login, viewers: Number(b.viewers || 5) });
    return json(res, 200, { delivered: n });
  }
  if (req.method === 'GET' && path === '/api/chat/active') {
    return json(res, 200, { updatedAt: active[0]?.lastChatAt ?? null, windowMinutes: 60, chatters: active });
  }

  // ── Steuerung ──
  if (req.method === 'POST' && path === '/attrappe/chat') {
    const b = await readBody(req);
    if (!b || !b.login || !b.text) return json(res, 400, { error: 'login und text nötig' });
    const payload = {
      messageId: randomUUID(),
      userId: String(b.userId || `attrappe-${b.login.toLowerCase()}`),
      userLogin: b.login.toLowerCase(),
      userName: b.name || b.login,
      text: b.text,
      at: new Date().toISOString(),
      badges: { broadcaster: false, moderator: false, vip: false, subscriber: false, ...(b.badges || {}) },
      private: !!b.private || optouts.has(String(b.userId)),
    };
    let delivered = 0;
    for (const s of streams) {
      if (!matches(s, payload.text)) continue;
      s.res.write(`event: chat\ndata: ${JSON.stringify(payload)}\n\n`);
      delivered++;
    }
    // Wie der Server: jede Nachricht zählt für aktive Chatter (außer !privat).
    if (!payload.private) {
      active = active.filter((c) => c.id !== payload.userId);
      active.unshift({ id: payload.userId, login: payload.userLogin, name: payload.userName, lastChatAt: payload.at,
        moderator: payload.badges.moderator, vip: payload.badges.vip, subscriber: payload.badges.subscriber });
    }
    return json(res, 200, { delivered, messageId: payload.messageId });
  }
  if (req.method === 'POST' && path === '/attrappe/privacy') {
    const b = (await readBody(req)) || {};
    if (b.private) optouts.add(String(b.userId)); else optouts.delete(String(b.userId));
    if (b.private) active = active.filter((c) => c.id !== String(b.userId)); // fällt wie beim Server sofort heraus
    const n = b.silent ? 0 : broadcast('privacy', { userId: String(b.userId), userLogin: b.login, private: !!b.private, at: new Date().toISOString() });
    return json(res, 200, { delivered: n, optouts: optouts.size });
  }
  if (req.method === 'POST' && path === '/attrappe/channel') {
    const b = (await readBody(req)) || {};
    if (b.category !== channel.category) channel.categoryChangedAt = b.categoryChangedAt || new Date().toISOString();
    channel = { ...channel, category: b.category ?? null, live: b.live ?? channel.live, updatedAt: new Date().toISOString() };
    return json(res, 200, channel);
  }
  if (req.method === 'POST' && path === '/attrappe/active') {
    const b = (await readBody(req)) || {};
    active = (b.chatters || []).map((c) => ({ lastChatAt: new Date().toISOString(), moderator: false, vip: false, subscriber: false, ...c }));
    return json(res, 200, { count: active.length });
  }
  if (req.method === 'POST' && path === '/attrappe/drop') {
    const n = streams.size;
    for (const s of streams) s.res.destroy();
    return json(res, 200, { dropped: n });
  }
  if (req.method === 'GET' && path === '/attrappe/sent') return json(res, 200, sent);
  if (req.method === 'GET' && path === '/attrappe/status') {
    return json(res, 200, { streams: [...streams].map((s) => ({ client: s.client, prefixes: s.prefixes, since: s.since })), registrations, channel, active: active.length, sent: sent.length });
  }

  json(res, 404, { error: 'not found' });
};

// Nur lokal, IPv4 und IPv6 („localhost“ kann auf beides zeigen).
http.createServer(handler).listen(port, '127.0.0.1', () => console.log(`[attrappe] läuft auf http://localhost:${port}`));
http.createServer(handler).listen(port, '::1').on('error', () => { /* ohne IPv6 */ });
