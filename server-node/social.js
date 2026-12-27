// Friends, gifts, ratings and live PvP for the Node server. Same tables and same answers as the PHP server.
'use strict';
const crypto = require('crypto');

module.exports = function social(d) {
  const { q, one, count, tx, row1, ApiError, slug, cleanMon, badgesOut, text, now, friendCode, push } = d;
  const GIFT_ITEMS = /^pkm_(item_[a-z0-9-]{2,30}|balls|great_balls|ultra_balls|master_balls|potions|revive)$/;
  const ABC = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
  const randCode = (n, abc = ABC) => Array.from({ length: n }, () => abc[crypto.randomInt(0, abc.length)]).join('');
  const jsonOrNull = (s) => { try { return s == null || s === '' ? null : JSON.parse(s); } catch { return null; } };
  const isFriend = async (a, b) => (await count('SELECT COUNT(*) FROM pkm_friends WHERE a = ? AND b = ?', [a, b])) > 0;
  const team = (t) => { const out = (Array.isArray(t) ? t : []).slice(0, 6).map(cleanMon); if (!out.length) throw new ApiError('Bring at least one Pokemon.'); return out; };

  // ---------- ratings (Elo) ----------
  async function rating(pid) {
    const r = await one('SELECT rating, wins, losses FROM pkm_ratings WHERE player = ?', [pid]);
    return r ? { rating: Number(r.rating), wins: Number(r.wins), losses: Number(r.losses) } : { rating: 1000, wins: 0, losses: 0 };
  }
  async function liveRate(liveId) {
    const r = await one('SELECT host, guest, state, ranked, rated FROM pkm_live WHERE id = ?', [liveId]);
    if (!r || !Number(r.ranked) || Number(r.rated) || !r.guest) return;
    const w = jsonOrNull(r.state)?.winner; if (w !== 'host' && w !== 'guest') return;
    const up = await q('UPDATE pkm_live SET rated = 1 WHERE id = ? AND rated = 0', [liveId]); if (up.affectedRows !== 1) return;
    const win = Number(w === 'host' ? r.host : r.guest), lose = Number(w === 'host' ? r.guest : r.host);
    const a = (await rating(win)).rating, b = (await rating(lose)).rating;
    const delta = Math.max(1, Math.round(32 * (1 - 1 / (1 + Math.pow(10, (b - a) / 400)))));
    for (const [p, dd, wi, lo] of [[win, delta, 1, 0], [lose, -delta, 0, 1]]) {
      const cur = await rating(p), nr = Math.max(100, cur.rating + dd);
      if (await count('SELECT COUNT(*) FROM pkm_ratings WHERE player = ?', [p])) await q('UPDATE pkm_ratings SET rating = ?, wins = wins + ?, losses = losses + ?, updated = ? WHERE player = ?', [nr, wi, lo, now(), p]);
      else await q('INSERT INTO pkm_ratings (player, rating, wins, losses, updated) VALUES (?, ?, ?, ?, ?)', [p, nr, wi, lo, now()]);
    }
  }
  async function liveSeries(liveId, winner) {
    const r = await one('SELECT bo, wins_host, wins_guest, game FROM pkm_live WHERE id = ?', [liveId]);
    if (!r || Number(r.bo) < 3) return null;
    const wh = Number(r.wins_host) + (winner === 'host' ? 1 : 0), wg = Number(r.wins_guest) + (winner === 'guest' ? 1 : 0), done = wh >= 2 || wg >= 2;
    if (done) await q('UPDATE pkm_live SET wins_host = ?, wins_guest = ? WHERE id = ?', [wh, wg, liveId]);
    else await q("UPDATE pkm_live SET wins_host = ?, wins_guest = ?, game = game + 1, status = 'live', state = NULL, guest_move = NULL, turn = 0, updated = ? WHERE id = ?", [wh, wg, now(), liveId]);
    return { host: wh, guest: wg, game: Number(r.game) + (done ? 0 : 1), done, winner: done ? (wh > wg ? 'host' : 'guest') : null };
  }

  const A = {
    // ---------- friends and gifts ----------
    async friend_me(inp, me) { return { code: await friendCode(Number(me.id)) }; },
    async friend_add(inp, me) {
      const code = String(inp.code || '').replace(/\D/g, ''); if (code.length !== 12) throw new ApiError('A friend code has 12 digits.');
      const f = await one('SELECT id, name FROM pkm_players WHERE friend_code = ? AND banned = 0', [code]);
      if (!f) throw new ApiError('No trainer has that friend code.');
      if (Number(f.id) === Number(me.id)) throw new ApiError("That's your own friend code.");
      if ((await count('SELECT COUNT(*) FROM pkm_friends WHERE a = ?', [me.id])) >= 100) throw new ApiError('Your friend list is full (100).');
      for (const [x, y] of [[me.id, f.id], [f.id, me.id]]) if (!(await isFriend(x, y))) await q('INSERT INTO pkm_friends (a, b, created) VALUES (?, ?, ?)', [x, y, now()]);
      return { name: f.name };
    },
    async friend_remove(inp, me) { const f = parseInt(inp.target, 10) || 0; await q('DELETE FROM pkm_friends WHERE (a = ? AND b = ?) OR (a = ? AND b = ?)', [me.id, f, f, me.id]); return {}; },
    async friend_list(inp, me) {
      const rows = await q('SELECT p.id, p.name, p.badges, p.last_seen, p.friend_code, p.public_profile FROM pkm_friends f JOIN pkm_players p ON p.id = f.b WHERE f.a = ? AND p.banned = 0 ORDER BY p.last_seen DESC', [me.id]);
      const out = [];
      for (const r of rows) {
        const sent = await count('SELECT COUNT(*) FROM pkm_fgifts WHERE sender = ? AND receiver = ? AND created > ?', [me.id, r.id, now() - 86400]);
        out.push({ pid: Number(r.id), name: r.name, badges: badgesOut(r.badges), seen: Number(r.last_seen), canGift: sent === 0, profile: Number(r.public_profile || 0) === 1 ? r.friend_code : null });
      }
      return { friends: out, code: await friendCode(Number(me.id)) };
    },
    async fgift_send(inp, me) {
      const to = parseInt(inp.to, 10) || 0;
      if (!(await isFriend(me.id, to))) throw new ApiError('You can only send gifts to friends.');
      if ((await count('SELECT COUNT(*) FROM pkm_fgifts WHERE sender = ? AND receiver = ? AND created > ?', [me.id, to, now() - 86400])) > 0) throw new ApiError('One gift per friend per day.');
      const kind = String(inp.kind || ''); let payload;
      if (kind === 'coins') payload = { coins: Math.max(1, Math.min(1000, parseInt(inp.amount, 10) || 0)) };
      else if (kind === 'item') { const key = String(inp.item || ''); if (!GIFT_ITEMS.test(key)) throw new ApiError("That item can't be sent."); payload = { item: key, n: Math.max(1, Math.min(5, parseInt(inp.amount, 10) || 1)), label: text(inp.label ?? key, 30) }; }
      else if (kind === 'mon') payload = { mon: cleanMon(inp.mon) };
      else throw new ApiError('Unknown gift.');
      const r = await q('INSERT INTO pkm_fgifts (sender, receiver, kind, payload, created, claimed) VALUES (?, ?, ?, ?, ?, 0)', [me.id, to, kind, JSON.stringify(payload), now()]);
      return { id: Number(r.insertId) };
    },
    async fgift_inbox(inp, me) {
      const rows = await q('SELECT g.id, g.kind, g.payload, g.created, p.name FROM pkm_fgifts g JOIN pkm_players p ON p.id = g.sender WHERE g.receiver = ? AND g.claimed = 0 ORDER BY g.id DESC LIMIT 30', [me.id]);
      return { gifts: rows.map((r) => ({ id: Number(r.id), kind: r.kind, gift: jsonOrNull(r.payload), from: r.name, created: Number(r.created) })) };
    },
    async fgift_claim(inp, me) {
      return tx(async (c) => {
        const r = await row1(c, 'SELECT g.id, g.kind, g.payload, p.name FROM pkm_fgifts g JOIN pkm_players p ON p.id = g.sender WHERE g.id = ? AND g.receiver = ? AND g.claimed = 0 FOR UPDATE', [parseInt(inp.id, 10) || 0, me.id]);
        if (!r) throw new ApiError('That gift was already opened.');
        await c.query('UPDATE pkm_fgifts SET claimed = 1 WHERE id = ?', [r.id]); return { kind: r.kind, gift: jsonOrNull(r.payload), from: r.name };
      });
    },

    // ---------- ratings ----------
    async rating_me(inp, me) { return rating(Number(me.id)); },
    async rating_top(inp, me) {
      const rows = await q('SELECT r.player, r.rating, r.wins, r.losses, p.name, p.badges FROM pkm_ratings r JOIN pkm_players p ON p.id = r.player WHERE p.banned = 0 ORDER BY r.rating DESC LIMIT 50');
      const mine = await rating(Number(me.id));
      const rank = 1 + (await count('SELECT COUNT(*) FROM pkm_ratings r JOIN pkm_players p ON p.id = r.player WHERE p.banned = 0 AND r.rating > ?', [mine.rating]));
      return { top: rows.map((r, i) => ({ rank: i + 1, name: r.name, score: Number(r.rating), wl: Number(r.wins) + '-' + Number(r.losses), badges: badgesOut(r.badges), me: Number(r.player) === Number(me.id) })), mine: mine.rating, rank };
    },

    // ---------- live PvP ----------
    async live_create(inp, me) {
      const t = team(inp.team);
      await q('UPDATE pkm_live SET status = ? WHERE host = ? AND status <> ?', ['over', me.id, 'over']);
      const code = randCode(6);
      const r = await q('INSERT INTO pkm_live (code, host, host_name, host_team, status, turn, created, updated, ranked) VALUES (?, ?, ?, ?, ?, 0, ?, ?, ?)', [code, me.id, me.name, JSON.stringify(t), 'wait', now(), now(), inp.ranked ? 1 : 0]);
      const id = Number(r.insertId); if (inp.bo3) await q('UPDATE pkm_live SET bo = 3 WHERE id = ?', [id]);
      return { id, code, ranked: !!inp.ranked, bo: inp.bo3 ? 3 : 1 };
    },
    async live_join(inp, me) {
      const code = String(inp.code || '').replace(/[^A-Za-z0-9]/g, '').toUpperCase(); const t = team(inp.team);
      const r = await tx(async (c) => {
        const x = await row1(c, 'SELECT id, host, host_name FROM pkm_live WHERE code = ? AND status = ? AND created > ? FOR UPDATE', [code, 'wait', now() - 7200]);
        if (!x) throw new ApiError('No open battle with that code.');
        if (Number(x.host) === Number(me.id)) throw new ApiError("That's your own battle code. Send it to a friend.");
        await c.query('UPDATE pkm_live SET guest = ?, guest_name = ?, guest_team = ?, status = ?, updated = ? WHERE id = ?', [me.id, me.name, JSON.stringify(t), 'live', now(), x.id]); return x;
      });
      return { id: Number(r.id), host: r.host_name };
    },
    async live_get(inp, me) {
      const r = await one('SELECT * FROM pkm_live WHERE id = ? AND (host = ? OR guest = ?)', [parseInt(inp.id, 10) || 0, me.id, me.id]);
      if (!r) throw new ApiError('That battle is gone.');
      const host = Number(r.host) === Number(me.id);
      const out = { id: Number(r.id), code: r.code, status: r.status, host: r.host_name, guest: r.guest_name, turn: Number(r.turn), state: jsonOrNull(r.state), role: host ? 'host' : 'guest', updated: Number(r.updated), ranked: Number(r.ranked || 0) === 1,
        series: { bo: Number(r.bo || 1), host: Number(r.wins_host || 0), guest: Number(r.wins_guest || 0), game: Number(r.game || 1) } };
      if (host) { out.guestTeam = jsonOrNull(r.guest_team); out.guestMove = jsonOrNull(r.guest_move); }
      return out;
    },
    async live_move(inp, me) {
      const mv = inp.move;
      if (!(mv === 'forfeit' || (Number.isInteger(mv) && mv >= 0 && mv <= 5) || (typeof mv === 'string' && /^s[0-5]$/.test(mv)))) throw new ApiError('Bad move.');
      const up = await q('UPDATE pkm_live SET guest_move = ?, updated = ? WHERE id = ? AND guest = ? AND status = ?', [JSON.stringify({ turn: parseInt(inp.turn, 10) || 0, move: mv }), now(), parseInt(inp.id, 10) || 0, me.id, 'live']);
      if (up.affectedRows !== 1) throw new ApiError('That battle is over.');
      push.notify(inp.id); return {};
    },
    async live_state(inp, me) {
      const state = inp.state; if (!state || typeof state !== 'object' || Array.isArray(state)) throw new ApiError('Bad state.');
      let json = JSON.stringify(state); if (json.length > 12000) throw new ApiError('State too large.');
      const over = !!state.over, lid = parseInt(inp.id, 10) || 0;
      if (over && (await count('SELECT COUNT(*) FROM pkm_live WHERE id = ? AND host = ? AND status <> ?', [lid, me.id, 'over']))) {
        const series = await liveSeries(lid, String(state.winner || ''));
        if (series && !series.done) { push.notify(lid); return { series }; }
        if (series) { state.winner = series.winner; state.series = series; json = JSON.stringify(state); }
      }
      const up = await q('UPDATE pkm_live SET state = ?, turn = ?, status = ?, updated = ? WHERE id = ? AND host = ? AND status <> ?', [json, parseInt(inp.turn, 10) || 0, over ? 'over' : 'live', now(), lid, me.id, 'over']);
      if (over) await liveRate(lid);
      push.notify(lid); return { ok2: up.affectedRows === 1, series: state.series ?? null };
    },
    async live_leave(inp, me) {
      await q('UPDATE pkm_live SET status = ?, updated = ? WHERE id = ? AND (host = ? OR guest = ?)', ['over', now(), parseInt(inp.id, 10) || 0, me.id, me.id]);
      push.notify(inp.id); return {};
    },
    async live_watch(inp) {
      const code = String(inp.code || '').replace(/[^A-Za-z0-9]/g, '').toUpperCase();
      const r = await one('SELECT id, status, host_name, guest_name, state, ranked, updated FROM pkm_live WHERE code = ? AND created > ? ORDER BY id DESC LIMIT 1', [code, now() - 7200]);
      if (!r) throw new ApiError('No battle with that code.');
      return { id: Number(r.id), status: r.status, host: r.host_name, guest: r.guest_name, state: jsonOrNull(r.state), ranked: Number(r.ranked) === 1, updated: Number(r.updated), role: 'watch' };
    },
  };
  return { actions: A, liveRate, liveSeries, rating, randCode };
};