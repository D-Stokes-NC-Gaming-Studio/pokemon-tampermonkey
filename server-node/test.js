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
  'home_list', 'home_deposit', 'home_withdraw', 'wonder_send', 'wonder_mine', 'wonder_claim', 'wonder_cancel', 'score_submit', 'score_top', 'season_claim', 'profile_like', 'profile_likes', 'report', 'friend_me', 'friend_add', 'friend_remove', 'friend_list', 'fgift_send', 'fgift_inbox', 'fgift_claim', 'rating_me', 'rating_top', 'live_create', 'live_join', 'live_get', 'live_move', 'live_state', 'live_leave', 'live_watch', 'guild_create', 'guild_join', 'guild_leave', 'guild_info', 'guild_raid_hit', 'guild_raid_claim', 'guild_top', 'guild_chat_post', 'guild_chat_list', 'guild_me', 'guild_shop_buy', 'guild_role', 'events', 'gift_claim', 'raid_hit', 'raid_claim', 'queue_join', 'queue_status', 'queue_leave'];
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
  console.log('node tests OK'); process.exit(0);
});