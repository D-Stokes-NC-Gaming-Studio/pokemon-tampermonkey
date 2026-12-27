// WebSocket push for live PvP. The PHP/Node API still keeps the battle (state, moves, ratings).
// This only tells the two players "something changed, fetch it now", so nobody has to poll every second.
'use strict';
const { WebSocketServer } = require('ws');

const rooms = new Map(); // live battle id -> Set of sockets

function notify(id) {
  const set = rooms.get(Number(id)); if (!set) return;
  for (const s of set) if (s.readyState === 1) s.send('{"t":"tick"}');
}

function attach(server, { auth, one }) {
  const wss = new WebSocketServer({ noServer: true, maxPayload: 2048 });
  server.on('upgrade', (req, socket, head) => {
    if (!/^\/(poke\/api\/)?ws\/?(\?.*)?$/.test(req.url || '')) { socket.destroy(); return; }
    wss.handleUpgrade(req, socket, head, (s) => wss.emit('connection', s, req));
  });
  wss.on('connection', (s) => {
    s.alive = true; s.room = null;
    s.on('pong', () => { s.alive = true; });
    s.on('message', async (buf) => {
      try {
        const m = JSON.parse(String(buf)); if (m.t !== 'sub') return;
        const me = await auth(m); const id = parseInt(m.id, 10) || 0;
        const live = await one('SELECT host, guest FROM pkm_live WHERE id = ?', [id]);
        if (!live || (Number(live.host) !== Number(me.id) && Number(live.guest) !== Number(me.id))) { s.send('{"t":"error","error":"That battle is gone."}'); return; }
        if (s.room) rooms.get(s.room)?.delete(s);
        s.room = id; if (!rooms.has(id)) rooms.set(id, new Set()); rooms.get(id).add(s); s.send('{"t":"ready"}');
      } catch { try { s.send('{"t":"error","error":"Bad request."}'); } catch { /* closed */ } }
    });
    s.on('close', () => { if (s.room) { const set = rooms.get(s.room); set?.delete(s); if (set && !set.size) rooms.delete(s.room); } });
  });
  const timer = setInterval(() => { for (const s of wss.clients) { if (!s.alive) { s.terminate(); continue; } s.alive = false; s.ping(); } }, 25000);
  wss.on('close', () => clearInterval(timer));
  return wss;
}
module.exports = { attach, notify, rooms };