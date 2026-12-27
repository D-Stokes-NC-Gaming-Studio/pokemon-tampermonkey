// Battle Tower, community goal, replays and contests for the Node server. Same tables and answers as the PHP server.
'use strict';

module.exports = function extras(d) {
  const { q, one, count, ApiError, slug, cleanMon, text, now, randCode, guildMod } = d;
  const COMMUNITY = [['pikachu', 'surf'], ['eevee', 'wish'], ['charmander', 'dragon-dance'], ['bulbasaur', 'petal-dance'], ['squirtle', 'aura-sphere'], ['magikarp', 'bounce'], ['snorlax', 'self-destruct'], ['psyduck', 'psychic'], ['meowth', 'pay-day'], ['jigglypuff', 'moonblast']];
  const CATS = ['cool', 'beauty', 'cute', 'smart', 'tough'];
  const TOWER_MIN = +process.env.TOWER_MIN_SECONDS || 15, GOAL = +process.env.COMMUNITY_GOAL || 300;
  const jsonOrNull = (s) => { try { return s == null || s === '' ? null : JSON.parse(s); } catch { return null; } };
  const today = () => { const t = new Date(); return `${t.getFullYear()}-${String(t.getMonth() + 1).padStart(2, '0')}-${String(t.getDate()).padStart(2, '0')}`; };
  const badgesOut = d.badgesOut;
  const weekAt = (ms) => { const { y, w } = guildMod.isoWeekParts(new Date(ms)); return `${y}-W${String(w).padStart(2, '0')}`; };
  const nextMonday = () => { const t = new Date(); t.setHours(0, 0, 0, 0); t.setDate(t.getDate() + ((8 - t.getDay()) % 7 || 7)); return Math.floor(t.getTime() / 1000); };

  async function community() {
    const t = now(); const r = await one('SELECT id, title, data, ends FROM pkm_events WHERE kind = ? AND starts <= ? AND ends > ? ORDER BY id DESC LIMIT 1', ['community', t, t]);
    if (r) return { ...(jsonOrNull(r.data) || {}), id: 'e' + r.id, title: r.title, ends: Number(r.ends) };
    const { y, w } = guildMod.isoWeekParts(); const n = w + y; const [sp, mv] = COMMUNITY[n % COMMUNITY.length];
    return { id: `comm-${y}-W${String(w).padStart(2, '0')}`, title: 'Community catch goal', ends: nextMonday(), species: sp, move: mv, goal: GOAL, level: 25 };
  }
  const commTotal = (id) => count('SELECT COALESCE(SUM(n), 0) FROM pkm_community WHERE event = ?', [id]);

  const A = {
    // ---------- server-checked Battle Tower ----------
    async tower_start(inp, me) {
      await q("UPDATE pkm_tower_runs SET status = 'ended' WHERE player = ? AND status = 'live'", [me.id]);
      const seed = 1 + Math.floor(Math.random() * 2000000000);
      const r = await q("INSERT INTO pkm_tower_runs (player, seed, started, last, wins, status) VALUES (?, ?, ?, ?, 0, 'live')", [me.id, seed, now(), now()]);
      return { run: Number(r.insertId), seed };
    },
    async tower_win(inp, me) {
      const r = await one("SELECT id, wins, last FROM pkm_tower_runs WHERE id = ? AND player = ? AND status = 'live'", [parseInt(inp.run, 10) || 0, me.id]);
      if (!r) throw new ApiError('That Tower run is over.');
      const streak = parseInt(inp.streak, 10) || 0;
      if (streak !== Number(r.wins) + 1) throw new ApiError('That win is out of order.');
      if (now() - Number(r.last) < TOWER_MIN) throw new ApiError('That battle was too fast to count.');
      await q('UPDATE pkm_tower_runs SET wins = ?, last = ? WHERE id = ?', [streak, now(), r.id]);
      const o = await one('SELECT score FROM pkm_scores WHERE player = ? AND board = ?', [me.id, 'tower']);
      if (!o) await q('INSERT INTO pkm_scores (player, board, score, updated) VALUES (?, ?, ?, ?)', [me.id, 'tower', streak, now()]);
      else if (streak > Number(o.score)) await q('UPDATE pkm_scores SET score = ?, updated = ? WHERE player = ? AND board = ?', [streak, now(), me.id, 'tower']);
      return { wins: streak };
    },
    async tower_end(inp, me) { await q("UPDATE pkm_tower_runs SET status = 'ended' WHERE id = ? AND player = ?", [parseInt(inp.run, 10) || 0, me.id]); return {}; },

    // ---------- community catch goal ----------
    async community(inp, me) {
      const c = await community(); const m = (await one('SELECT n, day, today, claimed FROM pkm_community WHERE event = ? AND player = ?', [c.id, me.id])) || { n: 0, claimed: 0 };
      c.total = await commTotal(c.id); c.mine = Number(m.n); c.claimed = Number(m.claimed) === 1; c.players = await count('SELECT COUNT(*) FROM pkm_community WHERE event = ?', [c.id]);
      return { community: c };
    },
    async community_catch(inp, me) {
      const c = await community(); if (String(inp.id || '') !== c.id || slug(inp.species) !== c.species) throw new ApiError('That catch is not part of the goal.');
      const day = today(); const m = await one('SELECT today, day FROM pkm_community WHERE event = ? AND player = ?', [c.id, me.id]);
      const td = m && m.day === day ? Number(m.today) : 0; if (td >= 30) throw new ApiError('You already added 30 catches today. Thanks!');
      if (m) await q('UPDATE pkm_community SET n = n + 1, today = ?, day = ? WHERE event = ? AND player = ?', [td + 1, day, c.id, me.id]);
      else await q('INSERT INTO pkm_community (event, player, n, day, today, claimed) VALUES (?, ?, 1, ?, 1, 0)', [c.id, me.id, day]);
      return { total: await commTotal(c.id), goal: Number(c.goal) };
    },
    async community_claim(inp, me) {
      const c = await community(); if ((await commTotal(c.id)) < Number(c.goal)) throw new ApiError("The community goal isn't reached yet.");
      const up = await q('UPDATE pkm_community SET claimed = 1 WHERE event = ? AND player = ? AND claimed = 0 AND n > 0', [c.id, me.id]);
      if (up.affectedRows !== 1) throw new ApiError('Nothing to collect (catch one first).');
      return { mon: cleanMon({ s: c.species, l: Number(c.level || 25), i: 31, m: [c.move], x: 0 }), move: c.move, coins: 2000 };
    },

    // ---------- shared replays ----------
    async replay_share(inp, me) {
      const lines = (Array.isArray(inp.lines) ? inp.lines : []).slice(0, 300).map((l) => text(l, 200));
      if (lines.length < 2) throw new ApiError('That battle log is too short to share.');
      if ((await count('SELECT COUNT(*) FROM pkm_replays WHERE owner = ? AND created > ?', [me.id, now() - 3600])) >= 20) throw new ApiError('You shared a lot of replays this hour. Try later.');
      const id = randCode(10, 'abcdefghijkmnpqrstuvwxyz23456789');
      await q('INSERT INTO pkm_replays (id, owner, title, result, body, created) VALUES (?, ?, ?, ?, ?, ?)', [id, me.id, text(inp.title ?? 'Battle', 80), text(inp.result ?? '', 20), JSON.stringify(lines), now()]);
      return { id };
    },
    async replay_get(inp) {
      const id = String(inp.id || ''); if (!/^[a-z0-9]{10}$/.test(id)) throw new ApiError('Replay not found.', 404);
      const r = await one('SELECT r.title, r.result, r.body, r.created, p.name FROM pkm_replays r JOIN pkm_players p ON p.id = r.owner WHERE r.id = ?', [id]);
      if (!r) throw new ApiError('Replay not found.', 404);
      const lines = jsonOrNull(r.body); return { title: r.title, result: r.result, lines: Array.isArray(lines) ? lines : [], owner: r.name, created: Number(r.created) };
    },

    // ---------- online contests ----------
    async contest_enter(inp, me) {
      const cat = String(inp.cat || ''); if (!CATS.includes(cat)) throw new ApiError('Unknown contest.');
      const mon = cleanMon(inp.mon), score = Math.max(0, Math.min(999, parseInt(inp.score, 10) || 0)), w = weekAt(Date.now());
      await q('DELETE FROM pkm_contest WHERE week = ? AND cat = ? AND player = ?', [w, cat, me.id]);
      await q('INSERT INTO pkm_contest (week, cat, player, mon, score, created) VALUES (?, ?, ?, ?, ?, ?)', [w, cat, me.id, JSON.stringify(mon), score, now()]);
      return { week: w, score };
    },
    async contest_board(inp, me) {
      const cat = String(inp.cat || ''); if (!CATS.includes(cat)) throw new ApiError('Unknown contest.');
      const w = /^\d{4}-W\d{2}$/.test(String(inp.week || '')) ? String(inp.week) : weekAt(Date.now());
      const rows = await q('SELECT c.player, c.mon, c.score, p.name, p.badges FROM pkm_contest c JOIN pkm_players p ON p.id = c.player WHERE c.week = ? AND c.cat = ? AND p.banned = 0 ORDER BY c.score DESC, c.created ASC LIMIT 20', [w, cat]);
      return { week: w, entries: rows.map((r, i) => ({ rank: i + 1, name: r.name, badges: badgesOut(r.badges), mon: jsonOrNull(r.mon), score: Number(r.score), me: Number(r.player) === Number(me.id) })) };
    },
    async contest_claim(inp, me) {
      const cat = String(inp.cat || ''); if (!CATS.includes(cat)) throw new ApiError('Unknown contest.');
      const w = weekAt(Date.now() - 7 * 86400000); const mine = await one('SELECT score, created FROM pkm_contest WHERE week = ? AND cat = ? AND player = ?', [w, cat, me.id]);
      if (!mine) throw new ApiError("You had no entry in last week's contest.");
      try { await q('INSERT INTO pkm_contest_claims (week, cat, player) VALUES (?, ?, ?)', [w, cat, me.id]); } catch { throw new ApiError('You already collected this prize.'); }
      const rank = 1 + (await count('SELECT COUNT(*) FROM pkm_contest c JOIN pkm_players p ON p.id = c.player WHERE c.week = ? AND c.cat = ? AND p.banned = 0 AND (c.score > ? OR (c.score = ? AND c.created < ?))', [w, cat, Number(mine.score), Number(mine.score), Number(mine.created)]));
      return { week: w, rank, coins: { 1: 5000, 2: 3000, 3: 1500 }[rank] || 300 };
    },
  };
  return { actions: A };
};