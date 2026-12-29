// Offline checks (no database needed): node test.js
process.env.ADMIN_PASSWORD = 'test-password-123';
const assert = require('assert');
const http = require('http');
const { WebSocket } = require('ws');
const { app, actions, slug, badgesOut, ym } = require('./server');
const push = require('./ws');
assert.strictEqual(slug('Pikachu'), 'pikachu'); assert.strictEqual(slug('bad name!'), '');
assert.deepStrictEqual(badgesOut('["champ","evil","shiny"]'), ['champ', 'shiny']); assert.deepStrictEqual(badgesOut('nope'), []);
assert.ok(/^\d{4}-\d{2}$/.test(ym()));
const names = ['hello', 'me', 'register', 'rename', 'chat_post', 'chat_list', 'trade_list', 'trade_match', 'trade_history', 'trade_create', 'trade_cancel', 'trade_accept', 'trade_mine', 'trade_claim',
  'home_list', 'home_deposit', 'home_withdraw', 'wonder_send', 'wonder_mine', 'wonder_claim', 'wonder_cancel', 'score_submit', 'score_top', 'season_claim', 'profile_like', 'profile_likes', 'report', 'friend_me', 'friend_add', 'friend_remove', 'friend_list', 'fgift_send', 'fgift_inbox', 'fgift_claim', 'rating_me', 'rating_top', 'live_create', 'live_join', 'live_get', 'live_move', 'live_state', 'live_leave', 'live_watch', 'guild_create', 'guild_join', 'guild_leave', 'guild_info', 'guild_raid_hit', 'guild_raid_claim', 'guild_top', 'guild_chat_post', 'guild_chat_list', 'guild_me', 'guild_shop_buy', 'guild_role', 'events', 'gift_claim', 'raid_hit', 'raid_claim', 'queue_join', 'queue_status', 'queue_leave', 'queue_size', 'tower_start', 'tower_win', 'tower_end', 'community', 'community_catch', 'community_claim', 'replay_share', 'replay_get', 'contest_enter', 'contest_board', 'contest_claim'];
for (const n of names) assert.strictEqual(typeof actions[n], 'function', n);

// WebSocket: a bad sign-in must be refused with a clean message.
const server = http.createServer(app); push.attach(server, { auth: async () => { throw new Error('nope'); }, one: async () => null });
setTimeout(() => { console.error('test timed out'); process.exit(1); }, 20000).unref();
server.listen(0, async () => {
  const port = server.address().port, base = `http://127.0.0.1:${port}`;
  const j = await (await fetch(`${base}/?a=hello`)).json(); assert.strictEqual(j.ok, true); assert.strictEqual(j.node, true);
  assert.strictEqual((await fetch(`${base}/?a=me`)).status, 405);
  assert.strictEqual((await fetch(`${base}/?a=me`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{"pid":1,"sec":"x"}' })).status, 401);
  // admin: the page is locked until the right password is posted
  const lock = await fetch(`${base}/admin/`, { redirect: 'manual' }); assert.strictEqual(lock.status, 401);
  const bad = await fetch(`${base}/admin/login`, { method: 'POST', headers: { 'Content-Type': 'application/x-www-form-urlencoded' }, body: 'password=wrong', redirect: 'manual' }); assert.strictEqual(bad.status, 401);
  const good = await fetch(`${base}/admin/login`, { method: 'POST', headers: { 'Content-Type': 'application/x-www-form-urlencoded' }, body: 'password=test-password-123', redirect: 'manual' });
  assert.strictEqual(good.status, 302); assert.ok(/pkm_admin=\d+\.[a-f0-9]{64}/.test(good.headers.get('set-cookie')));
  const gm = require('./server').guildMod; assert.ok(/^\d{4}-W\d{2}$/.test(gm.week())); assert.deepStrictEqual(gm.isoWeekParts(new Date(2026, 0, 1)), { y: 2026, w: 1 }); assert.deepStrictEqual(gm.isoWeekParts(new Date(2027, 0, 1)), { y: 2026, w: 53 });
  // websocket
  const msg = await new Promise((res, rej) => { const ws = new WebSocket(`ws://127.0.0.1:${port}/ws`); ws.on('open', () => ws.send(JSON.stringify({ t: 'sub', id: 1, pid: 1, sec: 'x' }))); ws.on('message', (d) => { res(JSON.parse(String(d))); ws.close(); }); ws.on('error', rej); });
  assert.strictEqual(msg.t, 'error');
  // battle room: two players, walk, chat, direct message
  const room = await new Promise((res, rej) => { const lob = http.createServer(); push.attach(lob, { auth: async (m) => ({ id: Number(m.pid), name: 'P' + m.pid }), one: async () => null, blocked: async (t) => /badword/.test(t) }); lob.listen(0, () => { const pt = lob.address().port; const got = []; const mk = (pid) => new Promise((ok) => { const w = new WebSocket('ws://127.0.0.1:' + pt + '/ws'); w.on('open', () => w.send(JSON.stringify({ t: 'room', pid, sec: 'x', room: 'plaza', sex: 'female' }))); w.on('message', (d) => { const o = JSON.parse(String(d)); got.push([pid, o]); if (o.t === 'room') ok(w); }); }); (async () => { const a = await mk(1); const b = await mk(2); a.send(JSON.stringify({ t: 'pos', x: 5, y: 6, dir: 2, run: 1 })); await new Promise((r) => setTimeout(r, 120)); a.send(JSON.stringify({ t: 'pet', pet: 25 })); a.send(JSON.stringify({ t: 'emote', e: 3 })); a.send(JSON.stringify({ t: 'say', text: 'hello there' })); await new Promise((r) => setTimeout(r, 1600)); a.send(JSON.stringify({ t: 'say', text: 'a badword here' })); a.send(JSON.stringify({ t: 'to', to: 2, k: 'challenge', data: { x: 1 } })); await new Promise((r) => setTimeout(r, 200)); res(got); a.close(); b.close(); lob.close(); })().catch(rej); }); });
  const seen = (pid, t) => room.some(([p, o]) => p === pid && o.t === t);
  assert.ok(seen(2, 'pet') && seen(2, 'emote') && room.some(([p, o]) => o.t === 'join' && o.p.outfit === 'rookie')); assert.ok(seen(1, 'join') && seen(2, 'p') && seen(2, 'say') && seen(2, 'msg'), 'room events');
  assert.ok(!room.some(([p, o]) => p === 2 && o.t === 'say' && /badword/.test(o.text)), 'filter');
  assert.ok(push.roomLog.length >= 1 && seen(1, 'notice'));
  assert.ok(room.some(([p, o]) => p === 2 && o.t === 'emote' && o.pet === 0), 'emote carries the pet flag');
  // Berry rush: a berry on the plaza, grabbed by the player standing on it, too far = ignored
  const berry = await new Promise((res, rej) => { const lob = http.createServer(); push.attach(lob, { auth: async (m) => ({ id: Number(m.pid), name: 'P' + m.pid }), one: async () => null }); lob.listen(0, () => { const pt = lob.address().port; const got = []; const w = new WebSocket('ws://127.0.0.1:' + pt + '/ws'); w.on('open', () => w.send(JSON.stringify({ t: 'room', pid: 7, sec: 'x', room: 'plaza-berry', x: 1, y: 1 }))); w.on('message', (d) => { got.push(JSON.parse(String(d))); });
    (async () => { await new Promise((r) => setTimeout(r, 150)); const L = push.lobbies.get('plaza-berry'); L.game.berries.set(99, { id: 99, x: 20, y: 13, k: 'golden' }); w.send(JSON.stringify({ t: 'grab', id: 99 })); await new Promise((r) => setTimeout(r, 100)); const far = got.some((o) => o.t === 'got');
      w.send(JSON.stringify({ t: 'pos', x: 20.3, y: 13.2, dir: 1 })); await new Promise((r) => setTimeout(r, 80)); w.send(JSON.stringify({ t: 'grab', id: 99 })); await new Promise((r) => setTimeout(r, 150)); for (let i = 0; i < 20; i++) push.gameTick(); await new Promise((r) => setTimeout(r, 100)); res({ got, far }); w.close(); lob.close(); })().catch(rej); }); });
  assert.ok(berry.got.some((o) => o.t === 'room' && Array.isArray(o.berries)), 'room sends berries');
  assert.ok(!berry.far, 'too far away');
  assert.ok(berry.got.some((o) => o.t === 'got' && o.id === 99 && o.n === 3 && o.top[0].n === 3), 'golden berry = 3 points');
  assert.ok(berry.got.some((o) => o.t === 'berry'), 'new berries spawn');
  console.log('node tests OK'); process.exit(0);
});