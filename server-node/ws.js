// WebSocket push for live PvP. The PHP/Node API still keeps the battle (state, moves, ratings).
// This only tells the two players "something changed, fetch it now", so nobody has to poll every second.
'use strict';
const { WebSocketServer } = require('ws');

const rooms = new Map(); // live battle id -> Set of sockets
// Battle room (the walking lobby): room name -> Map(pid -> player)
const lobbies = new Map();
const roomLog = []; // last chat lines, for the admin page
const MAX_ROOM = 40;
const clean = (s, n) => [...String(s ?? '').replace(/[\x00-\x1F\x7F]/g, '')].slice(0, n).join('').trim();
const send = (s, o) => { try { if (s.readyState === 1) s.send(JSON.stringify(o)); } catch { /* closed */ } };
function lobbyAll(room, o, exceptPid) { const L = lobbies.get(room); if (!L) return; for (const p of L.values()) if (p.pid !== exceptPid) send(p.s, o); }
// ---------- plaza mini-game: Berry rush (berries pop up on the plaza; walk over one to grab it) ----------
const PLAZA = { x0: 16.6, x1: 24.4, y0: 9.8, y1: 16.6 }; const MAX_BERRIES = 3; const ROUND_MS = 10 * 60e3; const KINDS = ['oran', 'sitrus', 'pecha', 'rawst', 'golden'];
function gameOf(room) { const L = lobbies.get(room); if (!L) return null; if (!L.game) L.game = { berries: new Map(), next: 1, scores: new Map(), ends: Date.now() + ROUND_MS }; return L.game; }
function top(G) { return [...G.scores.values()].sort((a, b) => b.n - a.n).slice(0, 5).map((v) => ({ name: v.name, n: v.n })); }
function gameTick() {
  for (const [room, L] of lobbies) {
    if (!L.size) continue; const G = gameOf(room); const t = Date.now();
    if (t > G.ends) { const best = top(G)[0]; lobbyAll(room, { t: 'round', winner: best ? best.name : '', n: best ? best.n : 0 }); G.scores.clear(); G.berries.clear(); G.ends = t + ROUND_MS; lobbyAll(room, { t: 'berries', list: [], top: [], ends: G.ends }); continue; }
    if (G.berries.size >= MAX_BERRIES || Math.random() < 0.35) continue;
    const id = G.next++; const k = Math.random() < 0.08 ? 'golden' : KINDS[Math.floor(Math.random() * 4)];
    const b = { id, x: +(PLAZA.x0 + Math.random() * (PLAZA.x1 - PLAZA.x0)).toFixed(2), y: +(PLAZA.y0 + Math.random() * (PLAZA.y1 - PLAZA.y0)).toFixed(2), k };
    G.berries.set(id, b); lobbyAll(room, { t: 'berry', b });
  }
}
function leaveLobby(s) { if (!s.lobby) return; const L = lobbies.get(s.lobby.room); if (L) { L.delete(s.lobby.pid); lobbyAll(s.lobby.room, { t: 'bye', pid: s.lobby.pid }); if (!L.size) lobbies.delete(s.lobby.room); } s.lobby = null; }

function notify(id) {
  const set = rooms.get(Number(id)); if (!set) return;
  for (const s of set) if (s.readyState === 1) s.send('{"t":"tick"}');
}

function attach(server, { auth, one, blocked }) {
  const wss = new WebSocketServer({ noServer: true, maxPayload: 2048 });
  server.on('upgrade', (req, socket, head) => {
    if (!/^\/(poke\/api\/)?ws\/?(\?.*)?$/.test(req.url || '')) { socket.destroy(); return; }
    wss.handleUpgrade(req, socket, head, (s) => wss.emit('connection', s, req));
  });
  wss.on('connection', (s) => {
    s.alive = true; s.room = null;
    s.on('pong', () => { s.alive = true; });
    s.on('message', async (buf) => {
      let m; try { m = JSON.parse(String(buf)); } catch { return; }
      // ----- battle room -----
      if (m.t === 'room') {
        try {
          const me = await auth(m); const room = /^[a-z0-9-]{1,20}$/.test(String(m.room || '')) ? String(m.room) : 'plaza'; leaveLobby(s);
          if (!lobbies.has(room)) lobbies.set(room, new Map()); const L = lobbies.get(room);
          if (L.size >= MAX_ROOM && !L.has(Number(me.id))) { send(s, { t: 'error', error: 'The room is full.' }); return; }
          const old = L.get(Number(me.id)); if (old && old.s !== s) { send(old.s, { t: 'error', error: 'You joined from another window.' }); old.s.lobby = null; try { old.s.close(); } catch { /* ignore */ } }
          const p = { pid: Number(me.id), name: me.name, x: +m.x || 20, y: +m.y || 13, dir: 1, run: 0, sex: m.sex === 'female' ? 'female' : 'male', outfit: /^[a-z0-9-]{1,20}$/.test(String(m.outfit || '')) ? String(m.outfit) : 'rookie', s, pet: Math.max(0, Math.min(1025, parseInt(m.pet, 10) || 0)), last: 0, said: 0, emoted: 0 };
          L.set(p.pid, p); s.lobby = { room, pid: p.pid };
          const info = (q) => ({ pid: q.pid, name: q.name, x: q.x, y: q.y, dir: q.dir, run: q.run, sex: q.sex, outfit: q.outfit, pet: q.pet });
          const G = gameOf(room);
          send(s, { t: 'room', you: p.pid, room, players: [...L.values()].map(info), berries: [...G.berries.values()], top: top(G), ends: G.ends }); lobbyAll(room, { t: 'join', p: info(p) }, p.pid);
        } catch (e) { send(s, { t: 'error', error: e && e.http && e.message ? e.message : 'The battle room could not check your account. Try again in a minute.' }); }
        return;
      }
      if (s.lobby) {
        const L = lobbies.get(s.lobby.room); const p = L && L.get(s.lobby.pid); if (!p) return;
        if (m.t === 'pos') {
          const t = Date.now(); if (t - p.last < 45) return; p.last = t;
          const x = Math.max(0, Math.min(200, +m.x || 0)), y = Math.max(0, Math.min(200, +m.y || 0)); p.x = x; p.y = y; p.dir = [0, 1, 2, 3].includes(m.dir) ? m.dir : 1; p.run = m.run ? 1 : 0;
          lobbyAll(s.lobby.room, { t: 'p', pid: p.pid, x, y, dir: p.dir, run: p.run }, p.pid); return;
        }
        if (m.t === 'pet') { p.pet = Math.max(0, Math.min(1025, parseInt(m.pet, 10) || 0)); lobbyAll(s.lobby.room, { t: 'pet', pid: p.pid, pet: p.pet }, p.pid); return; }
        if (m.t === 'emote') {
          const t = Date.now(); if (t - p.emoted < 700) return; p.emoted = t; const e = Math.max(0, Math.min(7, parseInt(m.e, 10) || 0));
          lobbyAll(s.lobby.room, { t: 'emote', pid: p.pid, e, pet: m.pet ? 1 : 0 }); return;
        }
        if (m.t === 'say') {
          const t = Date.now(); if (t - p.said < 1500) { send(s, { t: 'notice', text: 'Slow down a little.' }); return; }
          const msg = clean(m.text, 80); if (!msg) return;
          let bad = false; try { bad = blocked ? await blocked(msg) : false; } catch { /* allow */ }
          if (bad) { send(s, { t: 'notice', text: "That message isn't allowed." }); return; }
          p.said = t; roomLog.push({ t, room: s.lobby.room, pid: p.pid, name: p.name, text: msg }); if (roomLog.length > 200) roomLog.shift();
          lobbyAll(s.lobby.room, { t: 'say', pid: p.pid, name: p.name, text: msg }); return;
        }
        if (m.t === 'to') {
          const target = L.get(parseInt(m.to, 10) || 0); const k = String(m.k || '').replace(/[^a-z_]/g, '').slice(0, 20); if (!target || !k) { send(s, { t: 'notice', text: 'That trainer left the room.' }); return; }
          const data = JSON.stringify(m.data ?? null); if (data.length > 600) return;
          send(target.s, { t: 'msg', from: p.pid, name: p.name, k, data: JSON.parse(data) }); return;
        }
        if (m.t === 'grab') {
          const G = gameOf(s.lobby.room); const b = G && G.berries.get(parseInt(m.id, 10) || 0); if (!b) return;
          if (Math.hypot(p.x - b.x, p.y - b.y) > 1.4) return;
          G.berries.delete(b.id); const sc = G.scores.get(p.pid) || { name: p.name, n: 0 }; sc.n += b.k === 'golden' ? 3 : 1; G.scores.set(p.pid, sc);
          lobbyAll(s.lobby.room, { t: 'got', id: b.id, pid: p.pid, name: p.name, k: b.k, n: sc.n, top: top(G) }); return;
        }
        if (m.t === 'leave') { leaveLobby(s); return; }
      }
      // ----- live battle push -----
      try {
        if (m.t !== 'sub') return;
        const me = await auth(m); const id = parseInt(m.id, 10) || 0;
        // the push only says "look again", so when the database can't be read here the PHP API still guards the battle itself
        let live = null, dbOk = true; try { live = await one('SELECT host, guest FROM pkm_live WHERE id = ?', [id]); } catch { dbOk = false; }
        if (dbOk && (!live || (Number(live.host) !== Number(me.id) && Number(live.guest) !== Number(me.id)))) { s.send('{"t":"error","error":"That battle is gone."}'); return; }
        if (s.room) rooms.get(s.room)?.delete(s);
        s.room = id; if (!rooms.has(id)) rooms.set(id, new Set()); rooms.get(id).add(s); s.send('{"t":"ready"}');
      } catch { try { s.send('{"t":"error","error":"Bad request."}'); } catch { /* closed */ } }
    });
    s.on('close', () => { leaveLobby(s); if (s.room) { const set = rooms.get(s.room); set?.delete(s); if (set && !set.size) rooms.delete(s.room); } });
  });
  const gameTimer = setInterval(gameTick, 3000);
  const timer = setInterval(() => { for (const s of wss.clients) { if (!s.alive) { s.terminate(); continue; } s.alive = false; s.ping(); } }, 25000);
  wss.on('close', () => { clearInterval(timer); clearInterval(gameTimer); });
  return wss;
}
module.exports = { attach, notify, rooms, lobbies, roomLog, gameTick };