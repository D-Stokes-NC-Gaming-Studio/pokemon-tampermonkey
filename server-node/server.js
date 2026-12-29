// Pokemon Battle: Node.js backend (step 1).
// Speaks the same protocol as the PHP server: POST ?a=<action> with a JSON body, answers {ok:true,...} or {ok:false,error}.
// It uses the SAME MySQL database. Actions it has not learned yet are forwarded to the PHP server, so you can switch the
// game to this app today and move the rest over one action at a time.
'use strict';
const crypto = require('crypto');
const express = require('express');
const http = require('http');
const mysql = require('mysql2/promise');
const push = require('./ws');
const admin = require('./admin');

const env = process.env;
const cfg = {
  port: +env.PORT || 3000,
  // PKM_DB_* win over DB_*: hosts like GoDaddy Airo fill DB_* with their own empty database, but the game's data is in the
  // MySQL the PHP site uses. DB_PASSWORD (Airo's name) works as well as DB_PASS.
  db: { host: env.PKM_DB_HOST || env.DB_HOST || 'localhost', port: +(env.PKM_DB_PORT || env.DB_PORT) || 3306, database: env.PKM_DB_NAME || env.DB_NAME,
    user: env.PKM_DB_USER || env.DB_USER, password: env.PKM_DB_PASS || env.DB_PASS || env.DB_PASSWORD, waitForConnections: true, connectionLimit: 8, charset: 'utf8mb4', connectTimeout: 8000,
    // DB_SSL=1: TLS to MySQL (needed by MySQL 8 caching_sha2_password over the network). DB_SSL=strict also checks the certificate.
    ...((env.PKM_DB_SSL || env.DB_SSL) ? { ssl: { rejectUnauthorized: (env.PKM_DB_SSL || env.DB_SSL) === 'strict' } } : {}) },
  fallback: env.PHP_FALLBACK_URL || 'https://dstokesncstudio.com/poke/api/index.php',
  ratePerMinute: +env.RATE_PER_MINUTE || 90,
  expireDays: +env.EXPIRE_DAYS || 30,
};
const MAX_BODY = 32768;
const BADGE_IDS = ['champ', 'champ8', 'allbadges', 'dex100', 'dex500', 'shiny', 'tower50', 'villain', 'nuzlocke', 'master'];
const REPORT_REASONS = ['cheating', 'bad-name', 'spam', 'scam', 'other'];

// ---------- request log (in memory, for the admin page) ----------
const serverLog = { started: Date.now(), reqs: [], errors: [], total: 0, failed: 0, php: 0 };
function logReq(e) { serverLog.total++; if (e.status >= 400) serverLog.failed++; if (e.php) serverLog.php++; serverLog.reqs.push(e); if (serverLog.reqs.length > 500) serverLog.reqs.shift(); }
function logErr(msg) { serverLog.errors.push({ t: Date.now(), msg: String(msg).slice(0, 300) }); if (serverLog.errors.length > 200) serverLog.errors.shift(); }
class ApiError extends Error { constructor(msg, http = 400) { super(msg); this.http = http; } }

let pool = null;
// When MySQL can't be reached (ETIMEDOUT, ECONNREFUSED, login refused), skip it for a minute and let PHP answer at once.
let dbDownUntil = 0;
const DB_DOWN = /^(ETIMEDOUT|ECONNREFUSED|ENOTFOUND|EHOSTUNREACH|ECONNRESET|ER_ACCESS_DENIED_ERROR|ER_DBACCESS_DENIED_ERROR|ER_BAD_DB_ERROR|PROTOCOL_CONNECTION_LOST|HANDSHAKE_\w+)$/;
const dbDown = () => Date.now() < dbDownUntil;
function noteDb(e) { if (e && (DB_DOWN.test(String(e.code || '')) || /caching_sha2|RSA public key/.test(String(e.message || '')))) dbDownUntil = Date.now() + 60e3; }
const db = () => (pool ||= mysql.createPool(cfg.db));
const q = async (sql, args = []) => { try { return (await db().query(sql, args))[0]; } catch (e) { noteDb(e); throw e; } };
const one = async (sql, args = []) => (await q(sql, args))[0];
const count = async (sql, args = []) => Number(Object.values((await one(sql, args)) || { c: 0 })[0]) || 0;
const sha256 = (s) => crypto.createHash('sha256').update(s).digest('hex');
const now = () => Math.floor(Date.now() / 1000);
const slug = (s, max = 40) => { s = String(s ?? '').toLowerCase(); return new RegExp('^[a-z0-9][a-z0-9\\-]{0,' + (max - 1) + '}$').test(s) ? s : ''; };
const text = (s, max) => [...String(s ?? '').replace(/[\x00-\x1F\x7F]/g, '')].slice(0, max).join('');
const badgesOut = (j) => { try { const a = JSON.parse(j); return Array.isArray(a) ? a.filter((x) => BADGE_IDS.includes(x)) : []; } catch { return []; } };
const monOut = (j) => { try { const m = JSON.parse(j); return m && typeof m === 'object' ? m : null; } catch { return null; } };
const ym = (d = new Date()) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`;

// ---------- rate limit (in memory, per visitor, per minute) ----------
const hits = new Map();
function rate(ip) {
  const k = ip + ':' + Math.floor(Date.now() / 60000); const n = (hits.get(k) || 0) + 1; hits.set(k, n);
  if (hits.size > 5000) for (const key of hits.keys()) if (!key.endsWith(':' + Math.floor(Date.now() / 60000))) hits.delete(key);
  if (n > cfg.ratePerMinute) throw new ApiError('Too many requests. Wait a minute and try again.', 429);
}

// ---------- sign-in ----------
async function auth(inp) {
  const pid = parseInt(inp.pid, 10) || 0, sec = String(inp.sec || '');
  if (pid <= 0 || !/^[a-f0-9]{64}$/.test(sec)) throw new ApiError('Sign in first.', 401);
  const p = await one('SELECT id, name, sec_hash, banned, banned_until FROM pkm_players WHERE id = ?', [pid]);
  if (!p || !crypto.timingSafeEqual(Buffer.from(p.sec_hash), Buffer.from(sha256(sec)))) throw new ApiError('Your online account was not found. Make a new one in the game.', 401);
  if (Number(p.banned) === 1) throw new ApiError('This online account has been banned.', 403);
  if (Number(p.banned_until || 0) > now()) throw new ApiError('This online account is suspended.', 403);
  await q('UPDATE pkm_players SET last_seen = ? WHERE id = ?', [now(), pid]);
  try { await q('INSERT IGNORE INTO pkm_daily (day, player) VALUES (?, ?)', [new Date().toISOString().slice(0, 10), pid]); } catch { /* table not ready */ }
  return p;
}

async function friendCode(pid) {
  const c = String((await one('SELECT friend_code FROM pkm_players WHERE id = ?', [pid]))?.friend_code || '');
  if (/^\d{12}$/.test(c)) return c;
  let n = '';
  for (let i = 0; i < 20; i++) { n = String(crypto.randomInt(100000000000, 999999999999)); if (!(await count('SELECT COUNT(*) FROM pkm_players WHERE friend_code = ?', [n]))) break; }
  await q('UPDATE pkm_players SET friend_code = ? WHERE id = ?', [n, pid]);
  return n;
}


// ---------- helpers for the write actions ----------
const cleanName = (n) => { n = String(n ?? '').replace(/[^\p{L}\p{N} _.\-]/gu, '').trim(); n = [...n].slice(0, 16).join(''); return n === '' ? 'Trainer' : n; };
let wordsCache = { t: 0, list: [] };
async function blockedText(msg) {
  await checkName('x'); const flat = msg.toLowerCase().replace(/[^a-z0-9]/g, '');
  return wordsCache.list.some((w) => flat.includes(w));
}
async function checkName(name) {
  if (Date.now() - wordsCache.t > 60000) {
    let list = []; try { list = String((await one('SELECT v FROM pkm_meta WHERE k = ?', ['blocked_words']))?.v || '').split(',').map((w) => w.trim().toLowerCase().replace(/[^a-z0-9]/g, '')).filter(Boolean); } catch { /* none */ }
    wordsCache = { t: Date.now(), list };
  }
  const flat = name.toLowerCase().replace(/[^a-z0-9]/g, '');
  for (const w of wordsCache.list) if (flat.includes(w)) throw new ApiError("That name isn't allowed. Pick another one.");
  return name;
}
function cleanMon(m) {
  if (!m || typeof m !== 'object') throw new ApiError('Missing Pokemon.');
  const s = slug(m.s); if (!s) throw new ApiError('That Pokemon is not valid.');
  const moves = (Array.isArray(m.m) ? m.m : []).slice(0, 4).map((x) => slug(x)).filter(Boolean);
  const g = String(m.g ?? '');
  return { s, l: Math.max(1, Math.min(100, parseInt(m.l, 10) || 1)), i: Math.max(0, Math.min(31, parseInt(m.i, 10) || 0)), n: slug(m.n, 20), a: slug(m.a), m: moves, h: '', x: m.x ? 1 : 0, g: ['male', 'female', 'none'].includes(g) ? g : '' };
}
async function logTrade(player, kind, gave, got, partner) {
  try { await q('INSERT INTO pkm_trade_log (player, kind, gave, got, partner, created) VALUES (?, ?, ?, ?, ?, ?)', [player, kind, gave ? JSON.stringify(gave) : null, got ? JSON.stringify(got) : null, partner, now()]); } catch { /* history is nice to have */ }
}
/** Runs fn(conn) inside a transaction. Throw to roll back. */
async function tx(fn) {
  const c = await db().getConnection();
  try { await c.beginTransaction(); const r = await fn(c); await c.commit(); return r; }
  catch (e) { try { await c.rollback(); } catch { /* ignore */ } throw e; }
  finally { c.release(); }
}
const row1 = async (c, sql, args) => (await c.query(sql, args))[0][0];
const LIMITS = { maxOpenTrades: 5, maxHome: 60, maxWonderWaiting: 3, registerPerHour: 5 };
const regHits = new Map();
const CHAT_MSGS = 12;
// ---------- the actions this app knows ----------
const actions = {
  async hello() { return { name: 'Pokemon Battle server (Node)', version: 4, time: now(), node: true, db: await dbState() }; },

  async me(inp, me) { return { pid: Number(me.id), name: me.name, friendCode: await friendCode(Number(me.id)) }; },

  async trade_list(inp, me) {
    const want = slug(inp.species); const args = ['open', me.id, now() - 86400 * cfg.expireDays];
    let sql = 'SELECT t.id, t.mon, t.want, t.created, p.name AS owner_name, p.badges FROM pkm_trades t JOIN pkm_players p ON p.id = t.owner WHERE t.status = ? AND t.owner <> ? AND t.created > ? AND p.banned = 0';
    if (want) { sql += ' AND t.mon LIKE ?'; args.push('%"s":"' + want + '"%'); }
    const rows = await q(sql + ' ORDER BY t.id DESC LIMIT 40', args);
    return { trades: rows.map((r) => ({ id: Number(r.id), mon: monOut(r.mon), want: r.want, owner: r.owner_name, badges: badgesOut(r.badges), created: Number(r.created) })) };
  },

  async trade_match(inp, me) {
    const clean = (l, max) => [...new Set((Array.isArray(l) ? l : []).slice(0, max).map((n) => slug(n)).filter(Boolean))];
    const have = clean(inp.have, 300), wish = clean(inp.wish, 300).slice(0, 20);
    const rows = async (where, args) => (await q(`SELECT t.id, t.mon, t.want, t.created, p.name, p.badges FROM pkm_trades t JOIN pkm_players p ON p.id = t.owner WHERE t.status = 'open' AND p.banned = 0 AND ${where} ORDER BY t.id DESC LIMIT 40`, args))
      .map((r) => ({ id: Number(r.id), mon: monOut(r.mon), want: r.want, owner: r.name, badges: badgesOut(r.badges), created: Number(r.created) }));
    const fill = have.length ? await rows(`t.owner <> ? AND t.want IN (${have.map(() => '?').join(',')})`, [me.id, ...have]) : [];
    let wishRows = [];
    for (const w of wish) wishRows = wishRows.concat(await rows('t.owner <> ? AND t.mon LIKE ?', [me.id, '%"s":"' + w + '"%']));
    return { fill, wish: wishRows.slice(0, 40) };
  },

  async trade_history(inp, me) {
    const rows = await q('SELECT kind, gave, got, partner, created FROM pkm_trade_log WHERE player = ? ORDER BY id DESC LIMIT 50', [me.id]);
    return { history: rows.map((r) => ({ kind: r.kind, gave: monOut(r.gave), got: monOut(r.got), partner: r.partner, created: Number(r.created) })) };
  },

  async score_submit(inp, me) {
    const board = String(inp.board || '');
    if (!/^(tower|dex|shiny|ladder-\d{4}-W\d{2}|season-\d{4}-\d{2})$/.test(board)) throw new ApiError('Unknown leaderboard.');
    if (board.startsWith('season-') && board !== 'season-' + ym()) throw new ApiError('That season is over.');
    let score = Math.max(0, Math.min(100000, parseInt(inp.score, 10) || 0)); if (board === 'tower') score = 0;
    const old = await one('SELECT score FROM pkm_scores WHERE player = ? AND board = ?', [me.id, board]);
    if (!old) await q('INSERT INTO pkm_scores (player, board, score, updated) VALUES (?, ?, ?, ?)', [me.id, board, score, now()]);
    else if (score > Number(old.score)) await q('UPDATE pkm_scores SET score = ?, updated = ? WHERE player = ? AND board = ?', [score, now(), me.id, board]);
    return { score: Math.max(score, Number(old?.score || 0)) };
  },

  async score_top(inp, me) {
    const board = String(inp.board || '');
    if (!/^(tower|dex|shiny|ladder-\d{4}-W\d{2}|season-\d{4}-\d{2}|front-(factory|arcade|pike|hall|castle))$/.test(board)) throw new ApiError('Unknown leaderboard.');
    const rows = await q('SELECT s.player, s.score, p.name, p.badges FROM pkm_scores s JOIN pkm_players p ON p.id = s.player WHERE s.board = ? AND p.banned = 0 AND s.score > 0 ORDER BY s.score DESC, s.updated ASC LIMIT 50', [board]);
    const mine = await one('SELECT score FROM pkm_scores WHERE player = ? AND board = ?', [me.id, board]);
    const rank = mine ? 1 + (await count('SELECT COUNT(*) FROM pkm_scores s JOIN pkm_players p ON p.id = s.player WHERE s.board = ? AND p.banned = 0 AND s.score > ?', [board, Number(mine.score)])) : null;
    return { top: rows.map((r, i) => ({ rank: i + 1, name: r.name, score: Number(r.score), badges: badgesOut(r.badges), me: Number(r.player) === Number(me.id) })), mine: mine ? Number(mine.score) : null, rank };
  },

  async season_claim(inp, me) {
    const season = String(inp.season || '');
    if (!/^\d{4}-\d{2}$/.test(season) || season >= ym()) throw new ApiError("That season hasn't ended yet.");
    const mine = await one('SELECT score, updated FROM pkm_scores WHERE player = ? AND board = ?', [me.id, 'season-' + season]);
    if (!mine) throw new ApiError('You had no season points that season.');
    try { await q('INSERT INTO pkm_season_claims (season, player) VALUES (?, ?)', [season, me.id]); } catch { throw new ApiError("You already collected this season's prize."); }
    const rank = 1 + (await count('SELECT COUNT(*) FROM pkm_scores s JOIN pkm_players p ON p.id = s.player WHERE s.board = ? AND p.banned = 0 AND (s.score > ? OR (s.score = ? AND s.updated < ?))', ['season-' + season, Number(mine.score), Number(mine.score), Number(mine.updated)]));
    const coins = rank === 1 ? 20000 : rank <= 3 ? 10000 : rank <= 10 ? 5000 : rank <= 50 ? 2000 : 500;
    return { rank, coins, items: rank <= 10 ? [['pkm_master_balls', 1, 'Master Ball']] : [] };
  },

  async profile_like(inp, me) {
    const code = String(inp.code || '').replace(/\D/g, '');
    const t = await one('SELECT id FROM pkm_players WHERE friend_code = ? AND public_profile = 1 AND banned = 0', [code]);
    if (!t) throw new ApiError('That profile is private or gone.');
    if (Number(t.id) === Number(me.id)) throw new ApiError("You can't like your own profile.");
    await q('INSERT IGNORE INTO pkm_likes (player, target, created) VALUES (?, ?, ?)', [me.id, t.id, now()]);
    return { likes: await count('SELECT COUNT(*) FROM pkm_likes WHERE target = ?', [t.id]) };
  },

  async profile_likes(inp, me) {
    const rows = await q('SELECT p.name, p.badges, l.created FROM pkm_likes l JOIN pkm_players p ON p.id = l.player WHERE l.target = ? AND p.banned = 0 ORDER BY l.created DESC LIMIT 50', [me.id]);
    return { likes: await count('SELECT COUNT(*) FROM pkm_likes WHERE target = ?', [me.id]), who: rows.map((r) => ({ name: r.name, badges: badgesOut(r.badges), created: Number(r.created) })) };
  },

  async report(inp, me) {
    const target = parseInt(inp.target, 10) || 0, reason = String(inp.reason || '');
    if (!REPORT_REASONS.includes(reason)) throw new ApiError('Pick a reason.');
    if (target === Number(me.id) || !(await count('SELECT COUNT(*) FROM pkm_players WHERE id = ?', [target]))) throw new ApiError('That player was not found.');
    if ((await count('SELECT COUNT(*) FROM pkm_reports WHERE reporter = ? AND created > ?', [me.id, now() - 3600])) >= 5) throw new ApiError('You sent a lot of reports this hour.');
    await q('INSERT INTO pkm_reports (reporter, target, reason, detail, created, status) VALUES (?, ?, ?, ?, ?, ?)', [me.id, target, reason, text(inp.detail, 120), now(), 'open']);
    return {};
  },
  // ---------- accounts and chat ----------
  async register(inp, _me, ctx) {
    const k = ctx.ip + ':' + Math.floor(Date.now() / 3600000); const n = (regHits.get(k) || 0) + 1; regHits.set(k, n);
    if (n > LIMITS.registerPerHour) throw new ApiError('Too many requests. Wait a minute and try again.', 429);
    const sec = crypto.randomBytes(32).toString('hex'); let name = cleanName(inp.name);
    try { await checkName(name); } catch { name = 'Trainer' + crypto.randomInt(100, 1000); }
    const r = await q('INSERT INTO pkm_players (sec_hash, name, created, last_seen) VALUES (?, ?, ?, ?)', [sha256(sec), name, now(), now()]);
    return { pid: Number(r.insertId), sec, name };
  },
  async rename(inp, me) {
    const name = await checkName(cleanName(inp.name)); await q('UPDATE pkm_players SET name = ? WHERE id = ?', [name, me.id]); return { name };
  },
  async chat_post(inp, me) {
    const msg = parseInt(inp.msg, 10); if (!(msg >= 0 && msg < CHAT_MSGS)) throw new ApiError('Pick a message.');
    if (await count('SELECT COUNT(*) FROM pkm_chat WHERE player = ? AND created > ?', [me.id, now() - 15])) throw new ApiError('Wait a few seconds between messages.');
    const sp = slug(inp.sp); const r = await q('INSERT INTO pkm_chat (player, msg, sp, created) VALUES (?, ?, ?, ?)', [me.id, msg, sp || null, now()]);
    if (crypto.randomInt(1, 51) === 1) await q('DELETE FROM pkm_chat WHERE created < ?', [now() - 7 * 86400]);
    return { id: Number(r.insertId) };
  },
  async chat_list(inp, me) {
    const since = Math.max(0, parseInt(inp.since, 10) || 0);
    const rows = (await q('SELECT c.id, c.player, c.msg, c.sp, c.created, p.name, p.badges FROM pkm_chat c JOIN pkm_players p ON p.id = c.player WHERE c.id > ? AND p.banned = 0 ORDER BY c.id DESC LIMIT 50', [since])).reverse();
    return { chat: rows.map((r) => ({ id: Number(r.id), pid: Number(r.player), name: r.name, badges: badgesOut(r.badges), msg: Number(r.msg), sp: r.sp, created: Number(r.created), me: Number(r.player) === Number(me.id) })) };
  },

  // ---------- GTS trades ----------
  async trade_create(inp, me) {
    const mon = cleanMon(inp.mon), want = slug(inp.want);
    if ((await count('SELECT COUNT(*) FROM pkm_trades WHERE owner = ? AND status = ?', [me.id, 'open'])) >= LIMITS.maxOpenTrades) throw new ApiError('You already have the most open offers allowed. Cancel one first.');
    const r = await q('INSERT INTO pkm_trades (owner, mon, want, status, created) VALUES (?, ?, ?, ?, ?)', [me.id, JSON.stringify(mon), want || null, 'open', now()]);
    return { id: Number(r.insertId) };
  },
  async trade_cancel(inp, me) {
    return tx(async (c) => {
      const r = await row1(c, 'SELECT id, mon FROM pkm_trades WHERE id = ? AND owner = ? AND status = ? FOR UPDATE', [parseInt(inp.id, 10) || 0, me.id, 'open']);
      if (!r) throw new ApiError('That offer is gone (someone may have taken it).');
      await c.query('UPDATE pkm_trades SET status = ? WHERE id = ?', ['cancelled', r.id]); return { mon: monOut(r.mon) };
    });
  },
  async trade_accept(inp, me) {
    const mon = cleanMon(inp.mon);
    const r = await tx(async (c) => {
      const t = await row1(c, 'SELECT id, owner, mon, want FROM pkm_trades WHERE id = ? AND status = ? FOR UPDATE', [parseInt(inp.id, 10) || 0, 'open']);
      if (!t) throw new ApiError('That offer was already taken or cancelled.');
      if (Number(t.owner) === Number(me.id)) throw new ApiError("That's your own offer.");
      if (t.want !== null && t.want !== mon.s) throw new ApiError('This trainer wants a ' + t.want + '.');
      const up = await c.query('UPDATE pkm_trades SET status = ?, taker = ?, taker_name = ?, taker_mon = ?, done_at = ? WHERE id = ? AND status = ?', ['done', me.id, me.name, JSON.stringify(mon), now(), t.id, 'open']);
      if (up[0].affectedRows !== 1) throw new ApiError('That offer was just taken.');
      return t;
    });
    const owner = await one('SELECT name FROM pkm_players WHERE id = ?', [r.owner]);
    await logTrade(me.id, 'gts', mon, monOut(r.mon), owner?.name || '');
    await logTrade(Number(r.owner), 'gts', monOut(r.mon), mon, me.name);
    return { mon: monOut(r.mon) };
  },
  async trade_mine(inp, me) {
    const rows = await q('SELECT id, mon, want, status, taker_name, taker_mon, created, done_at FROM pkm_trades WHERE owner = ? AND (status = ? OR (status = ? AND claimed = 0)) ORDER BY id DESC LIMIT 20', [me.id, 'open', 'done']);
    return { trades: rows.map((r) => ({ id: Number(r.id), mon: monOut(r.mon), want: r.want, status: r.status, taker: r.taker_name, got: monOut(r.taker_mon), created: Number(r.created) })) };
  },
  async trade_claim(inp, me) {
    return tx(async (c) => {
      const r = await row1(c, 'SELECT id, taker_mon, taker_name FROM pkm_trades WHERE id = ? AND owner = ? AND status = ? AND claimed = 0 FOR UPDATE', [parseInt(inp.id, 10) || 0, me.id, 'done']);
      if (!r) throw new ApiError('Nothing to collect for that trade.');
      await c.query('UPDATE pkm_trades SET claimed = 1 WHERE id = ?', [r.id]); return { mon: monOut(r.taker_mon), from: r.taker_name };
    });
  },

  // ---------- Pokemon Home ----------
  async home_list(inp, me) {
    const rows = await q('SELECT id, mon, created, from_name FROM pkm_home WHERE owner = ? ORDER BY id DESC', [me.id]);
    return { home: rows.map((r) => ({ id: Number(r.id), mon: monOut(r.mon), created: Number(r.created), from: r.from_name })), max: LIMITS.maxHome };
  },
  async home_deposit(inp, me) {
    const mon = cleanMon(inp.mon);
    if ((await count('SELECT COUNT(*) FROM pkm_home WHERE owner = ?', [me.id])) >= LIMITS.maxHome) throw new ApiError('Your Home box is full.');
    const r = await q('INSERT INTO pkm_home (owner, mon, created) VALUES (?, ?, ?)', [me.id, JSON.stringify(mon), now()]); return { id: Number(r.insertId) };
  },
  async home_withdraw(inp, me) {
    return tx(async (c) => {
      const r = await row1(c, 'SELECT id, mon FROM pkm_home WHERE id = ? AND owner = ? FOR UPDATE', [parseInt(inp.id, 10) || 0, me.id]);
      if (!r) throw new ApiError('That Pokemon is not in your Home box.');
      await c.query('DELETE FROM pkm_home WHERE id = ?', [r.id]); return { mon: monOut(r.mon) };
    });
  },

  // ---------- Wonder Trade ----------
  async wonder_send(inp, me) {
    const mon = cleanMon(inp.mon);
    const out = await tx(async (c) => {
      const r = await row1(c, 'SELECT w.id, w.owner, w.mon, p.name FROM pkm_wonder w JOIN pkm_players p ON p.id = w.owner WHERE w.matched = 0 AND w.owner <> ? AND p.banned = 0 ORDER BY w.id ASC LIMIT 1 FOR UPDATE', [me.id]);
      if (r) {
        const up = await c.query('UPDATE pkm_wonder SET matched = 1, result_mon = ?, result_from = ? WHERE id = ? AND matched = 0', [JSON.stringify(mon), me.name, r.id]);
        if (up[0].affectedRows === 1) return { matched: true, r };
      }
      const n = Number((await row1(c, 'SELECT COUNT(*) AS c FROM pkm_wonder WHERE owner = ? AND matched = 0', [me.id])).c);
      if (n >= LIMITS.maxWonderWaiting) throw new ApiError('You already have Pokemon waiting in Wonder Trade.');
      const ins = await c.query('INSERT INTO pkm_wonder (owner, mon, created) VALUES (?, ?, ?)', [me.id, JSON.stringify(mon), now()]);
      return { matched: false, id: Number(ins[0].insertId) };
    });
    if (!out.matched) return { matched: false, id: out.id };
    await logTrade(me.id, 'wonder', mon, monOut(out.r.mon), out.r.name);
    await logTrade(Number(out.r.owner), 'wonder', monOut(out.r.mon), mon, me.name);
    return { matched: true, mon: monOut(out.r.mon), from: out.r.name };
  },
  async wonder_mine(inp, me) {
    const rows = await q('SELECT id, mon, matched, result_mon, result_from, created FROM pkm_wonder WHERE owner = ? AND claimed = 0 ORDER BY id DESC LIMIT 10', [me.id]);
    return { wonder: rows.map((r) => ({ id: Number(r.id), mon: monOut(r.mon), matched: Number(r.matched) === 1, got: monOut(r.result_mon), from: r.result_from, created: Number(r.created) })) };
  },
  async wonder_claim(inp, me) {
    return tx(async (c) => {
      const r = await row1(c, 'SELECT id, result_mon, result_from FROM pkm_wonder WHERE id = ? AND owner = ? AND matched = 1 AND claimed = 0 FOR UPDATE', [parseInt(inp.id, 10) || 0, me.id]);
      if (!r) throw new ApiError('Nothing to collect there yet.');
      await c.query('UPDATE pkm_wonder SET claimed = 1 WHERE id = ?', [r.id]); return { mon: monOut(r.result_mon), from: r.result_from };
    });
  },
  async wonder_cancel(inp, me) {
    return tx(async (c) => {
      const r = await row1(c, 'SELECT id, mon FROM pkm_wonder WHERE id = ? AND owner = ? AND matched = 0 FOR UPDATE', [parseInt(inp.id, 10) || 0, me.id]);
      if (!r) throw new ApiError('That Pokemon was already traded.');
      await c.query('DELETE FROM pkm_wonder WHERE id = ?', [r.id]); return { mon: monOut(r.mon) };
    });
  },
};const socialMod = require('./social')({ q, one, count, tx, row1, ApiError, slug, cleanMon, badgesOut, text, now, friendCode, push });
Object.assign(actions, socialMod.actions);
const guildMod = require('./guilds')({ q, one, count, tx, row1, ApiError, slug, cleanMon, badgesOut, text, now, push, rating: socialMod.rating, randCode: socialMod.randCode, checkName, cleanName });
Object.assign(actions, guildMod.actions);
Object.assign(actions, require('./extras')({ q, one, count, ApiError, slug, cleanMon, text, now, randCode: socialMod.randCode, guildMod, badgesOut }).actions);
// Actions that need a signed-in player. 'hello' does not.
const open = new Set(['hello', 'register', 'replay_get']);

// ---------- database health (shown by ?a=hello; checked at most every 30 s) ----------
let dbSeen = { at: 0, v: 'unknown' };
async function dbState() {
  if (Date.now() - dbSeen.at < 30e3) return dbSeen.v;
  let v = 'ok'; try { dbDownUntil = 0; await q('SELECT 1'); } catch (e) { v = 'down: ' + (e.code || 'error') + (/caching_sha2|RSA public key/.test(e.message || '') ? ' (set DB_SSL=1)' : ''); }
  dbSeen = { at: Date.now(), v }; return v;
}

// The battle room signs players in over the WebSocket. If this app cannot reach the database, ask the PHP server who they are.
async function authRoom(m) {
  try { if (dbDown()) throw new Error('database down'); return await auth(m); }
  catch (e) {
    if (e instanceof ApiError) throw e;
    const f = await forward('me', { pid: m.pid, sec: m.sec });
    if (f.out && f.out.ok && Number(f.out.pid) === (parseInt(m.pid, 10) || 0)) return { id: Number(f.out.pid), name: String(f.out.name || 'Trainer') };
    throw new ApiError(f.out && f.out.error ? String(f.out.error) : 'Sign in first.', 401);
  }
}

// ---------- forward anything else to the PHP server ----------
async function forward(a, body) {
  const url = cfg.fallback + (cfg.fallback.includes('?') ? '&' : '?') + 'a=' + encodeURIComponent(a);
  const r = await fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
  const out = await r.json().catch(() => ({ ok: false, error: 'The old server sent a bad answer.' }));
  return { http: r.status, out };
}

const app = express();
app.disable('x-powered-by');
app.use(express.json({ limit: MAX_BODY }));
app.use((req, res, next) => { res.set({ 'Cache-Control': 'no-store', 'X-Content-Type-Options': 'nosniff', 'Referrer-Policy': 'no-referrer', 'Access-Control-Allow-Origin': '*', 'Access-Control-Allow-Headers': 'Content-Type', 'Access-Control-Allow-Methods': 'POST, GET, OPTIONS' }); next(); });

async function handle(req, res) {
  const t0 = Date.now(); const ev = { t: t0, a: String(req.query.a || 'hello').replace(/[^a-z_]/g, ''), status: 0, ms: 0, php: false, ip: sha256(req.ip || '0').slice(0, 6), err: '' };
  res.on('finish', () => { ev.status = res.statusCode; ev.ms = Date.now() - t0; logReq(ev); });
  try {
    if (req.method === 'OPTIONS') return res.sendStatus(204);
    const a = String(req.query.a || 'hello').replace(/[^a-z_]/g, '');
    if (req.method !== 'POST' && a !== 'hello') throw new ApiError('Use POST.', 405);
    const inp = req.body && typeof req.body === 'object' && !Array.isArray(req.body) ? req.body : {};
    rate(req.ip || '0');
    if (!actions[a] || (dbDown() && a !== 'hello')) { ev.php = true; const f = await forward(a, inp); if (a.startsWith('live_') && f.out && f.out.ok) push.notify(inp.id || f.out.id); return res.status(f.http).json(f.out); }
    const me = open.has(a) ? null : await auth(inp);
    return res.json({ ok: true, ...(await actions[a](inp, me, { ip: req.ip || '0' })) });
  } catch (e) {
    if (e instanceof ApiError) return res.status(e.http).json({ ok: false, error: e.message });
    console.error('pkm api:', e.message); logErr(ev.a + ': ' + e.message); ev.err = e.message;
    // PHP is the backup: if a Node action broke (not a normal 'no' answer), let the PHP server try the same call.
    try { const a2 = String(req.query.a || '').replace(/[^a-z_]/g, ''); if (actions[a2] && req.method === 'POST' && !req.phpTried) { req.phpTried = true; ev.php = true; const f = await forward(a2, req.body || {}); return res.status(f.http).json(f.out); } } catch (e2) { console.error('php backup failed:', e2.message); }
    return res.status(500).json({ ok: false, error: 'Server error. Try again later.' });
  }
}
app.use('/admin', admin.router({ q, one, count, serverLog, push }));
app.all(['/', '/index.php', '/poke/api', '/poke/api/', '/poke/api/index.php'], handle);
app.use((err, req, res, next) => res.status(err.status === 413 ? 413 : 400).json({ ok: false, error: err.status === 413 ? 'Request too large.' : 'Bad JSON.' }));

if (require.main === module) {
  const server = http.createServer(app); push.attach(server, { auth: authRoom, one, blocked: blockedText });
  server.listen(cfg.port, () => console.log('Pokemon Battle server on port ' + cfg.port));
}
module.exports = { serverLog, app, actions, slug, badgesOut, ym, guildMod };