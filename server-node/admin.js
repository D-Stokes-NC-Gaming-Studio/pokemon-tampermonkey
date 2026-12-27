// Admin page: /admin. Turn it on by setting ADMIN_PASSWORD (a long one). Without it the page does not exist.
'use strict';
const crypto = require('crypto');
const express = require('express');

const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const when = (t) => (t ? new Date(Number(t) * 1000).toLocaleString() : '-');
const monTxt = (j) => { try { const m = JSON.parse(j); return `${esc(m.s)} Lv ${Number(m.l) || 1}${m.x ? ' (shiny)' : ''}`; } catch { return '-'; } };

function router({ q, one, count, serverLog, push }) {
  const pass = process.env.ADMIN_PASSWORD || '';
  const r = express.Router();
  if (!pass) { r.use((req, res) => res.status(404).send('Not found')); return r; }
  const key = crypto.createHash('sha256').update('pkm-admin|' + pass).digest();
  const sign = (v) => crypto.createHmac('sha256', key).update(v).digest('hex');
  const token = () => { const exp = String(Date.now() + 8 * 3600e3); return exp + '.' + sign(exp); };
  const valid = (t) => { const [exp, sig] = String(t || '').split('.'); if (!exp || !sig || Number(exp) < Date.now()) return false; const a = Buffer.from(sig), b = Buffer.from(sign(exp)); return a.length === b.length && crypto.timingSafeEqual(a, b); };
  const cookie = (req) => Object.fromEntries(String(req.headers.cookie || '').split(';').map((x) => x.trim().split('=')).filter((x) => x[0]));
  const page = (title, body, nav = true) => `<!doctype html><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>${esc(title)}</title>
<style>body{font:14px system-ui;background:#0e1424;color:#e6ebf7;margin:0}header{background:#1b2a4a;padding:10px 18px;display:flex;gap:14px;align-items:center}header a{color:#ff9900;text-decoration:none;font-weight:600}
main{padding:18px;max-width:1100px;margin:auto}table{border-collapse:collapse;width:100%}td,th{border-bottom:1px solid #2e3e66;padding:6px 8px;text-align:left}.card{display:inline-block;background:#162038;border:1px solid #2e3e66;border-radius:8px;padding:12px 18px;margin:0 10px 10px 0;min-width:130px}
.card b{display:block;font-size:22px;color:#ff9900}button{background:#2e3e66;color:#fff;border:0;border-radius:6px;padding:5px 10px;cursor:pointer}button.d{background:#a33}input{background:#162038;color:#fff;border:1px solid #2e3e66;border-radius:6px;padding:6px}form.i{display:inline}.ok{color:#3ddc84}.dim{color:#8fa0c8}</style>
<header><b>Pokemon Battle admin (Node)</b>${nav ? '<a href="/admin">Dashboard</a><a href="/admin/reports">Reports</a><a href="/admin/players">Players</a><a href="/admin/trades">GTS</a><a href="/admin/wonder">Wonder</a><a href="/admin/live">Live battles</a><a href="/admin/log">Server log</a><a href="/admin/room">Battle room</a><a href="/admin/chat">Chat</a><a href="/admin/reportlog">Report log</a><form class="i" method="post" action="/admin/logout"><button>Log out</button></form>' : ''}</header><main>${body}</main>`;
  const form = (action, fields, label, cls = '') => `<form class="i" method="post" action="/admin/do"><input type="hidden" name="do" value="${esc(action)}">${Object.entries(fields).map(([k, v]) => `<input type="hidden" name="${esc(k)}" value="${esc(v)}">`).join('')}<button class="${cls}">${esc(label)}</button></form>`;

  r.use(express.urlencoded({ extended: false, limit: '8kb' }));
  r.use((req, res, next) => { res.set({ 'Cache-Control': 'no-store', 'X-Frame-Options': 'DENY', 'Content-Security-Policy': "default-src 'self'; style-src 'unsafe-inline'" }); next(); });
  r.post('/login', (req, res) => {
    const a = Buffer.from(String(req.body.password || '')), b = Buffer.from(pass);
    if (a.length === b.length && crypto.timingSafeEqual(a, b)) { res.set('Set-Cookie', `pkm_admin=${token()}; HttpOnly; Secure; SameSite=Strict; Path=/admin; Max-Age=28800`); return res.redirect('/admin'); }
    setTimeout(() => res.status(401).send(page('Login', '<p>Wrong password.</p><p><a href="/admin">Try again</a></p>', false)), 800);
  });
  r.post('/logout', (req, res) => { res.set('Set-Cookie', 'pkm_admin=; HttpOnly; Secure; SameSite=Strict; Path=/admin; Max-Age=0'); res.redirect('/admin'); });
  r.use((req, res, next) => {
    if (valid(cookie(req).pkm_admin)) return next();
    res.status(401).send(page('Login', '<h2>Sign in</h2><form method="post" action="/admin/login"><input type="password" name="password" placeholder="Admin password" autofocus> <button>Sign in</button></form>', false));
  });
  const flash = (req) => (req.query.m ? `<p class="ok">${esc(req.query.m)}</p>` : '');

  r.post('/do', async (req, res) => {
    const id = parseInt(req.body.id, 10) || 0; let m = 'Nothing done.';
    try {
      switch (String(req.body.do)) {
        case 'ban': await q('UPDATE pkm_players SET banned = 1 WHERE id = ?', [id]); await q("UPDATE pkm_trades SET status = 'removed' WHERE owner = ? AND status = 'open'", [id]); m = `Player #${id} banned and their open trades removed.`; break;
        case 'unban': await q('UPDATE pkm_players SET banned = 0 WHERE id = ?', [id]); m = `Player #${id} unbanned.`; break;
        case 'trade_remove': await q("UPDATE pkm_trades SET status = 'removed' WHERE id = ? AND status = 'open'", [id]); m = `Trade #${id} removed.`; break;
        case 'wonder_remove': await q('DELETE FROM pkm_wonder WHERE id = ? AND matched = 0', [id]); m = `Wonder Trade #${id} removed.`; break;
        case 'live_close': await q("UPDATE pkm_live SET status = 'over', updated = ? WHERE id = ?", [Math.floor(Date.now() / 1000), id]); m = `Battle #${id} closed.`; break;
        case 'queue_clear': await q('DELETE FROM pkm_queue WHERE live IS NULL'); m = 'Quick match queue cleared.'; break;
        case 'chat_remove': await q('DELETE FROM pkm_chat WHERE id = ?', [id]); m = `Chat message #${id} removed.`; break;
        case 'report_close': await q("UPDATE pkm_reports SET status = 'closed' WHERE id = ?", [id]); m = `Report #${id} closed.`; break;
        case 'report_ban': {
          const t = Number((await one('SELECT target FROM pkm_reports WHERE id = ?', [id]))?.target || 0);
          if (t) { await q('UPDATE pkm_players SET banned = 1 WHERE id = ?', [t]); await q("UPDATE pkm_trades SET status = 'removed' WHERE owner = ? AND status = 'open'", [t]); await q("UPDATE pkm_reports SET status = 'closed' WHERE target = ?", [t]); }
          m = `Player #${t} banned and their reports closed.`; break;
        }
      }
    } catch (e) { m = 'Error: ' + e.message; }
    res.redirect(String(req.get('referer') || '/admin').replace(/[?#].*$/, '').replace(/^https?:\/\/[^/]+/, '') + '?m=' + encodeURIComponent(m));
  });

  r.get('/', async (req, res) => {
    const c = (sql, a = []) => count(sql, a);
    const cards = { Players: await c('SELECT COUNT(*) FROM pkm_players'), 'Active today': await c('SELECT COUNT(*) FROM pkm_players WHERE last_seen > ?', [Math.floor(Date.now() / 1000) - 86400]), Banned: await c('SELECT COUNT(*) FROM pkm_players WHERE banned = 1'),
      'Open GTS offers': await c("SELECT COUNT(*) FROM pkm_trades WHERE status = 'open'"), 'Trades done': await c("SELECT COUNT(*) FROM pkm_trades WHERE status = 'done'"), 'In Home boxes': await c('SELECT COUNT(*) FROM pkm_home'),
      'Wonder waiting': await c('SELECT COUNT(*) FROM pkm_wonder WHERE matched = 0'), 'Live battles': await c("SELECT COUNT(*) FROM pkm_live WHERE status = 'live'"), 'Open reports': await c("SELECT COUNT(*) FROM pkm_reports WHERE status = 'open'") };
    res.send(page('Dashboard', flash(req) + '<h2>Dashboard</h2>' + Object.entries(cards).map(([k, v]) => `<div class="card"><b>${v}</b>${esc(k)}</div>`).join('')));
  });
  r.get('/reports', async (req, res) => {
    const rows = await q("SELECT r.*, a.name AS rname, b.name AS tname, b.banned FROM pkm_reports r JOIN pkm_players a ON a.id = r.reporter JOIN pkm_players b ON b.id = r.target ORDER BY (r.status = 'open') DESC, r.id DESC LIMIT 200");
    res.send(page('Reports', flash(req) + '<h2>Reports</h2><table><tr><th>#</th><th>Reported</th><th>Reason</th><th>Details</th><th>By</th><th>When</th><th>Status</th><th></th></tr>' + rows.map((x) => `<tr><td>${x.id}</td><td>${esc(x.tname)} <span class="dim">#${x.target}${Number(x.banned) ? ' (banned)' : ''}</span></td><td>${esc(x.reason)}</td><td>${esc(x.detail)}</td><td>${esc(x.rname)}</td><td>${when(x.created)}</td><td>${esc(x.status)}</td><td>${x.status === 'open' ? form('report_ban', { id: x.id }, 'Ban player', 'd') + ' ' + form('report_close', { id: x.id }, 'Dismiss') : ''}</td></tr>`).join('') + '</table>'));
  });
  r.get('/players', async (req, res) => {
    const s = String(req.query.q || '').slice(0, 30); const num = /^\d+$/.test(s);
    const rows = s ? await q(`SELECT id, name, friend_code, banned, last_seen FROM pkm_players WHERE ${num ? 'id = ? OR friend_code = ?' : 'name LIKE ?'} LIMIT 100`, num ? [Number(s), s] : ['%' + s + '%']) : await q('SELECT id, name, friend_code, banned, last_seen FROM pkm_players ORDER BY last_seen DESC LIMIT 50');
    res.send(page('Players', flash(req) + `<h2>Players</h2><form method="get"><input name="q" value="${esc(s)}" placeholder="name, id or friend code"> <button>Search</button></form><table><tr><th>#</th><th>Name</th><th>Friend code</th><th>Last seen</th><th></th></tr>` + rows.map((x) => `<tr><td>${x.id}</td><td>${esc(x.name)}</td><td>${esc(x.friend_code)}</td><td>${when(x.last_seen)}</td><td>${Number(x.banned) ? form('unban', { id: x.id }, 'Unban') : form('ban', { id: x.id }, 'Ban', 'd')}</td></tr>`).join('') + '</table>'));
  });
  r.get('/trades', async (req, res) => {
    const rows = await q("SELECT t.id, t.mon, t.want, t.created, p.name FROM pkm_trades t JOIN pkm_players p ON p.id = t.owner WHERE t.status = 'open' ORDER BY t.id DESC LIMIT 100");
    res.send(page('GTS', flash(req) + '<h2>Open GTS offers</h2><table><tr><th>#</th><th>Owner</th><th>Pokemon</th><th>Wants</th><th>When</th><th></th></tr>' + rows.map((x) => `<tr><td>${x.id}</td><td>${esc(x.name)}</td><td>${monTxt(x.mon)}</td><td>${esc(x.want || 'anything')}</td><td>${when(x.created)}</td><td>${form('trade_remove', { id: x.id }, 'Remove', 'd')}</td></tr>`).join('') + '</table>'));
  });
  r.get('/wonder', async (req, res) => {
    const rows = await q('SELECT w.id, w.mon, w.created, p.name FROM pkm_wonder w JOIN pkm_players p ON p.id = w.owner WHERE w.matched = 0 ORDER BY w.id DESC LIMIT 100');
    res.send(page('Wonder', flash(req) + '<h2>Wonder Trade waiting</h2><table><tr><th>#</th><th>Owner</th><th>Pokemon</th><th>When</th><th></th></tr>' + rows.map((x) => `<tr><td>${x.id}</td><td>${esc(x.name)}</td><td>${monTxt(x.mon)}</td><td>${when(x.created)}</td><td>${form('wonder_remove', { id: x.id }, 'Remove', 'd')}</td></tr>`).join('') + '</table>'));
  });
  r.get('/live', async (req, res) => {
    const t = Math.floor(Date.now() / 1000);
    const rows = await q("SELECT id, code, host_name, guest_name, status, ranked, bo, game, wins_host, wins_guest, turn, created, updated FROM pkm_live WHERE status IN ('wait', 'live') OR updated > ? ORDER BY (status = 'live') DESC, (status = 'wait') DESC, id DESC LIMIT 100", [t - 3600]);
    const queued = await count('SELECT COUNT(*) FROM pkm_queue WHERE live IS NULL AND created > ?', [t - 120]);
    const live = rows.filter((x) => x.status === 'live').length, wait = rows.filter((x) => x.status === 'wait').length;
    const ago = (u) => { const s = t - Number(u); return s < 60 ? s + 's ago' : s < 3600 ? Math.floor(s / 60) + 'm ago' : Math.floor(s / 3600) + 'h ago'; };
    res.send(page('Live battles', flash(req) + `<h2>Live battles</h2><div class="card"><b>${live}</b>fighting now</div><div class="card"><b>${wait}</b>waiting for a guest</div><div class="card"><b>${queued}</b>in quick match queue</div> ${queued ? form('queue_clear', {}, 'Clear queue') : ''}<table><tr><th>#</th><th>Code</th><th>Host</th><th>Guest</th><th>Status</th><th>Mode</th><th>Turn</th><th>Last move</th><th></th></tr>` + rows.map((x) => `<tr><td>${x.id}</td><td>${esc(x.code)}</td><td>${esc(x.host_name)}</td><td>${esc(x.guest_name || '-')}</td><td>${esc(x.status)}</td><td>${Number(x.ranked) ? 'ranked' : 'friendly'}${Number(x.bo) === 3 ? ` bo3 (${x.wins_host}-${x.wins_guest}, game ${x.game})` : ''}</td><td>${x.turn}</td><td>${ago(x.updated)}</td><td>${x.status === 'over' ? '' : form('live_close', { id: x.id }, 'Close', 'd')}</td></tr>`).join('') + '</table>'));
  });
  r.get('/log', async (req, res) => {
    const L = serverLog || { reqs: [], errors: [], total: 0, failed: 0, php: 0, started: Date.now() };
    const up = Math.floor((Date.now() - L.started) / 60000); const per = {}; for (const x of L.reqs) { const p = per[x.a] || (per[x.a] = { n: 0, bad: 0, ms: 0 }); p.n++; p.ms += x.ms; if (x.status >= 400) p.bad++; }
    let dbms = '-'; try { const t0 = Date.now(); await one('SELECT 1'); dbms = (Date.now() - t0) + ' ms'; } catch (e) { dbms = 'DOWN: ' + e.message; }
    const mem = Math.round(process.memoryUsage().rss / 1048576);
    const cards = { Uptime: up + ' min', Requests: L.total, Failed: L.failed, 'Sent to PHP': L.php, Database: dbms, Memory: mem + ' MB', 'Node': process.version };
    const top = Object.entries(per).sort((a, b) => b[1].n - a[1].n).slice(0, 12).map(([k, v]) => `<tr><td>${esc(k)}</td><td>${v.n}</td><td>${v.bad}</td><td>${Math.round(v.ms / v.n)} ms</td></tr>`).join('');
    const hh = (t) => new Date(t).toLocaleTimeString();
    res.send(page('Server log', flash(req) + '<h2>Server log</h2>' + Object.entries(cards).map(([k, v]) => `<div class="card"><b>${esc(v)}</b>${esc(k)}</div>`).join('') +
      `<h3>Busiest actions (last 500)</h3><table><tr><th>Action</th><th>Calls</th><th>Failed</th><th>Average</th></tr>${top}</table>` +
      `<h3>Errors (last ${L.errors.length})</h3><table>${L.errors.slice().reverse().map((e) => `<tr><td>${hh(e.t)}</td><td>${esc(e.msg)}</td></tr>`).join('') || '<tr><td>No errors.</td></tr>'}</table>` +
      `<h3>Latest requests</h3><table><tr><th>Time</th><th>Action</th><th>Status</th><th>ms</th><th>Via</th><th>Visitor</th></tr>${L.reqs.slice(-150).reverse().map((x) => `<tr><td>${hh(x.t)}</td><td>${esc(x.a)}</td><td>${x.status}</td><td>${x.ms}</td><td>${x.php ? 'PHP' : 'Node'}</td><td class="dim">${esc(x.ip)}</td></tr>`).join('')}</table>`));
  });
  r.get('/room', (req, res) => {
    const lobbies = push && push.lobbies ? [...push.lobbies.entries()] : []; const log = push && push.roomLog ? push.roomLog.slice(-150).reverse() : [];
    const hh = (t) => new Date(t).toLocaleTimeString();
    res.send(page('Battle room', flash(req) + '<h2>Battle room</h2>' + (lobbies.map(([name, L]) => `<div class="card"><b>${L.size}</b>in "${esc(name)}"</div>`).join('') || '<p>Nobody is in a room.</p>') +
      '<h3>Who is in there</h3><table><tr><th>#</th><th>Name</th><th>Spot</th></tr>' + lobbies.map(([name, L]) => [...L.values()].map((p) => `<tr><td>${p.pid}</td><td>${esc(p.name)}</td><td>${esc(name)} (${Math.round(p.x)}, ${Math.round(p.y)})</td><td>${form('ban', { id: p.pid }, 'Ban', 'd')}</td></tr>`).join('')).join('') + '</table>' +
      '<h3>Chat (last 150)</h3><table><tr><th>Time</th><th>Who</th><th>Said</th></tr>' + (log.map((x) => `<tr><td>${hh(x.t)}</td><td>${esc(x.name)} <span class="dim">#${x.pid}</span></td><td>${esc(x.text)}</td></tr>`).join('') || '<tr><td>No messages yet.</td></tr>') + '</table>'));
  });
  const PHRASES = ['Hello everyone!', 'Looking for {x}!', 'Offering {x} on the GTS.', 'Anyone up for a live battle?', 'Join my guild! Tag: {x}', 'Thanks for the trade!', 'GG!', 'Who wants to Wonder Trade?', 'The shared raid boss is almost down!', 'Just caught a shiny {x}!', 'Need help with our guild raid!', 'Good luck, trainers!'];
  r.get('/chat', async (req, res) => {
    const rows = await q('SELECT c.id, c.player, c.msg, c.sp, c.created, p.name, p.banned FROM pkm_chat c JOIN pkm_players p ON p.id = c.player ORDER BY c.id DESC LIMIT 200');
    res.send(page('Chat', flash(req) + '<h2>Trade chat (last 200)</h2><table><tr><th>#</th><th>Who</th><th>Said</th><th>When</th><th></th></tr>' + rows.map((x) => `<tr><td>${x.id}</td><td>${esc(x.name)} <span class="dim">#${x.player}${Number(x.banned) ? ' (banned)' : ''}</span></td><td>${esc((PHRASES[x.msg] || '?').replace('{x}', x.sp || '?'))}</td><td>${when(x.created)}</td><td>${form('chat_remove', { id: x.id }, 'Remove', 'd')} ${Number(x.banned) ? '' : form('ban', { id: x.player }, 'Ban', 'd')}</td></tr>`).join('') + '</table>'));
  });
  r.get('/reportlog', async (req, res) => {
    const rows = await q('SELECT r.*, a.name AS rname, b.name AS tname FROM pkm_reports r JOIN pkm_players a ON a.id = r.reporter JOIN pkm_players b ON b.id = r.target ORDER BY r.id DESC LIMIT 500');
    const per = {}; for (const x of rows) per[x.target] = (per[x.target] || 0) + 1;
    const top = Object.entries(per).sort((a, b) => b[1] - a[1]).slice(0, 5).map(([id, n]) => { const x = rows.find((y) => String(y.target) === id); return `${esc(x.tname)} (#${id}): ${n}`; }).join(', ') || 'none';
    res.send(page('Report log', flash(req) + `<h2>Report log (all, last 500)</h2><p class="dim">Most reported: ${top}</p><table><tr><th>#</th><th>Reported</th><th>Reason</th><th>Details</th><th>By</th><th>When</th><th>Status</th></tr>` + rows.map((x) => `<tr><td>${x.id}</td><td>${esc(x.tname)} <span class="dim">#${x.target}</span></td><td>${esc(x.reason)}</td><td>${esc(x.detail)}</td><td>${esc(x.rname)}</td><td>${when(x.created)}</td><td>${esc(x.status)}</td></tr>`).join('') + '</table>'));
  });
  r.use((err, req, res, next) => { console.error('admin:', err.message); res.status(500).send(page('Error', '<p>Server error.</p>')); });
  return r;
}
module.exports = { router };