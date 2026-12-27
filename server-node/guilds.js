// Guilds, shared raids, events and the ranked quick-match queue for the Node server.
// Same tables and same answers as the PHP server.
'use strict';

module.exports = function guilds(d) {
  const { q, one, count, tx, row1, ApiError, slug, cleanMon, badgesOut, text, now, push, rating, randCode, checkName, cleanName } = d;
  const env = process.env;
  const CFG = { guildMax: +env.GUILD_MAX || 30, guildRaidHp: +env.GUILD_RAID_HP || 200000, raidHp: +env.RAID_HP || 300000 };
  const GUILD_BOSSES = ['regigigas', 'groudon', 'kyogre', 'giratina-altered', 'dialga', 'palkia', 'zekrom', 'reshiram', 'yveltal', 'xerneas', 'solgaleo', 'lunala', 'eternatus', 'rayquaza'];
  const RAID_BOSSES = ['charizard', 'gengar', 'tyranitar', 'salamence', 'metagross', 'garchomp', 'lucario', 'hydreigon', 'volcarona', 'goodra', 'kommo-o', 'dragapult', 'snorlax', 'gyarados', 'dragonite', 'aegislash'];
  const OUTBREAKS = ['eevee', 'dratini', 'chansey', 'scyther', 'pinsir', 'tauros', 'kangaskhan', 'larvitar', 'bagon', 'gible', 'riolu', 'axew', 'deino', 'goomy', 'jangmo-o', 'dreepy', 'ralts', 'beldum'];
  const SHOP = { ultra: ['pkm_ultra_balls', 5, 'Ultra Balls', 40], candy: ['pkm_item_rare-candy', 2, 'Rare Candy', 60], capsule: ['pkm_item_ability-capsule', 1, 'Ability Capsule', 120],
    mint: ['pkm_item_nature-mint', 1, 'Nature Mint', 120], patch: ['pkm_item_ability-patch', 1, 'Ability Patch', 300], master: ['pkm_master_balls', 1, 'Master Ball', 600] };
  const jsonOrNull = (s) => { try { return s == null || s === '' ? null : JSON.parse(s); } catch { return null; } };

  // PHP date('o-\WW'): the ISO year and week
  function isoWeekParts(t = new Date()) {
    const x = new Date(Date.UTC(t.getFullYear(), t.getMonth(), t.getDate())); const day = x.getUTCDay() || 7; x.setUTCDate(x.getUTCDate() + 4 - day);
    const y = x.getUTCFullYear(); const w = Math.ceil(((x - Date.UTC(y, 0, 1)) / 86400000 + 1) / 7); return { y, w };
  }
  const week = () => { const { y, w } = isoWeekParts(); return `${y}-W${String(w).padStart(2, '0')}`; };
  const today = () => { const t = new Date(); return `${t.getFullYear()}-${String(t.getMonth() + 1).padStart(2, '0')}-${String(t.getDate()).padStart(2, '0')}`; };
  const nextMonday = () => { const t = new Date(); t.setHours(0, 0, 0, 0); t.setDate(t.getDate() + ((8 - t.getDay()) % 7 || 7)); return Math.floor(t.getTime() / 1000); };

  async function event(kind) {
    const t = now(); const r = await one('SELECT id, title, data, starts, ends FROM pkm_events WHERE kind = ? AND starts <= ? AND ends > ? ORDER BY id DESC LIMIT 1', [kind, t, t]);
    if (r) return { ...(jsonOrNull(r.data) || {}), id: 'e' + r.id, title: r.title, ends: Number(r.ends) };
    const w = week(); const { y, w: wn } = isoWeekParts(); const n = wn + y; const ends = nextMonday();
    if (kind === 'gift') return { id: `gift-${w}`, title: 'Weekly Mystery Gift', ends, coins: 1000, items: [['pkm_ultra_balls', 5, 'Ultra Balls'], ['pkm_item_rare-candy', 1, 'Rare Candy']] };
    if (kind === 'raid') return { id: `raid-${w}`, title: 'Weekly shared raid', ends, species: RAID_BOSSES[n % RAID_BOSSES.length], level: 75, hp: CFG.raidHp };
    return { id: `out-${w}`, title: 'Safari outbreak', ends, species: OUTBREAKS[n % OUTBREAKS.length] };
  }
  const raidTotal = (ev) => count('SELECT COALESCE(SUM(dmg), 0) FROM pkm_raid_hits WHERE event = ?', [ev]);
  async function guildOf(pid) { return one('SELECT g.id, g.name, g.tag, g.owner FROM pkm_guild_members m JOIN pkm_guilds g ON g.id = m.guild WHERE m.player = ?', [pid]); }
  function guildBoss(gid) { const w = week(); const n = parseInt(w.slice(-2), 10) + Number(gid); return { week: w, species: GUILD_BOSSES[n % GUILD_BOSSES.length], level: 80, hp: CFG.guildRaidHp }; }
  const guildTotal = (gid, w) => count('SELECT COALESCE(SUM(dmg), 0) FROM pkm_guild_hits WHERE guild = ? AND week = ?', [gid, w]);

  let appCol = false;
  async function ensureAppCol() { if (appCol) return; try { await q('ALTER TABLE pkm_queue ADD COLUMN app VARCHAR(10) NULL'); } catch { /* already there */ } appCol = true; }
  async function queueTry(me, team, rate, app) {
    return tx(async (c) => {
      const o = await row1(c, 'SELECT player, name, team, rating FROM pkm_queue WHERE player <> ? AND live IS NULL AND created > ? AND app <=> ? ORDER BY ABS(rating - ?) ASC, created ASC LIMIT 1 FOR UPDATE', [me.id, now() - 120, app, rate]);
      if (!o) return null;
      const code = randCode(6), t = now();
      const r = await c.query('INSERT INTO pkm_live (code, host, host_name, host_team, guest, guest_name, guest_team, status, turn, created, updated, ranked, bo) VALUES (?, ?, ?, ?, ?, ?, ?, ?, 0, ?, ?, 1, 1)', [code, o.player, o.name, o.team, me.id, me.name, JSON.stringify(team), 'live', t, t]);
      const live = Number(r[0].insertId);
      await c.query('UPDATE pkm_queue SET live = ? WHERE player = ?', [live, o.player]); await c.query('DELETE FROM pkm_queue WHERE player = ?', [me.id]);
      return { matched: true, id: live, role: 'guest', host: o.name };
    });
  }

  const A = {
    // ---------- events and shared raid ----------
    async events(inp, me) {
      const g = await event('gift'), r = await event('raid'), o = await event('outbreak'), t = now();
      g.claimed = (await count('SELECT COUNT(*) FROM pkm_gift_claims WHERE event = ? AND player = ?', [g.id, me.id])) > 0;
      const mine = (await one('SELECT dmg, hits, day, claimed FROM pkm_raid_hits WHERE event = ? AND player = ?', [r.id, me.id])) || { dmg: 0, hits: 0, day: '', claimed: 0 };
      r.total = await raidTotal(r.id); r.mine = Number(mine.dmg); r.hitsToday = mine.day === today() ? Number(mine.hits) : 0; r.claimed = Number(mine.claimed) === 1;
      r.players = await count('SELECT COUNT(*) FROM pkm_raid_hits WHERE event = ?', [r.id]);
      const sr = await one('SELECT id, title, data, ends FROM pkm_events WHERE kind = ? AND starts <= ? AND ends > ? ORDER BY id DESC LIMIT 1', ['season', t, t]);
      const season = sr ? { ...(jsonOrNull(sr.data) || {}), id: 'e' + sr.id, title: sr.title, ends: Number(sr.ends) } : null;
      return { gift: g, raid: r, outbreak: o, season, week: week() };
    },
    async gift_claim(inp, me) {
      const g = await event('gift'); if (String(inp.id || '') !== g.id) throw new ApiError('That gift has ended.');
      try { await q('INSERT INTO pkm_gift_claims (event, player) VALUES (?, ?)', [g.id, me.id]); } catch { throw new ApiError('You already opened this gift.'); }
      return { coins: Number(g.coins || 0), items: g.items || [] };
    },
    async raid_hit(inp, me) {
      const r = await event('raid'); if (String(inp.id || '') !== r.id) throw new ApiError('That raid has ended.');
      const dmg = Math.max(0, Math.min(60000, parseInt(inp.dmg, 10) || 0)), day = today();
      await tx(async (c) => {
        const row = await row1(c, 'SELECT dmg, hits, day FROM pkm_raid_hits WHERE event = ? AND player = ? FOR UPDATE', [r.id, me.id]);
        const hits = row && row.day === day ? Number(row.hits) : 0; if (hits >= 5) throw new ApiError('You can fight the raid 5 times a day.');
        if (row) await c.query('UPDATE pkm_raid_hits SET dmg = dmg + ?, hits = ?, day = ? WHERE event = ? AND player = ?', [dmg, hits + 1, day, r.id, me.id]);
        else await c.query('INSERT INTO pkm_raid_hits (event, player, dmg, hits, day, claimed) VALUES (?, ?, ?, 1, ?, 0)', [r.id, me.id, dmg, day]);
      });
      return { total: await raidTotal(r.id), hp: Number(r.hp), added: dmg };
    },
    async raid_claim(inp, me) {
      const r = await event('raid'); if (String(inp.id || '') !== r.id) throw new ApiError('That raid has ended.');
      if ((await raidTotal(r.id)) < Number(r.hp)) throw new ApiError('The raid boss is still standing.');
      const up = await q('UPDATE pkm_raid_hits SET claimed = 1 WHERE event = ? AND player = ? AND claimed = 0 AND dmg > 0', [r.id, me.id]);
      if (up.affectedRows !== 1) throw new ApiError('Nothing to claim (you need to have hit the boss).');
      return { coins: 5000, items: [['pkm_master_balls', 1, 'Master Ball'], ['pkm_item_ability-patch', 1, 'Ability Patch']] };
    },

    // ---------- guilds ----------
    async guild_create(inp, me) {
      if (await guildOf(me.id)) throw new ApiError('Leave your guild first.');
      const name = await checkName(cleanName(inp.name)); const tag = String(inp.tag || '').replace(/[^A-Za-z0-9]/g, '').toUpperCase();
      if (tag.length < 2 || tag.length > 4) throw new ApiError('A guild tag has 2 to 4 letters or numbers.');
      if (await count('SELECT COUNT(*) FROM pkm_guilds WHERE tag = ?', [tag])) throw new ApiError('That tag is taken.');
      const r = await q('INSERT INTO pkm_guilds (name, tag, owner, created) VALUES (?, ?, ?, ?)', [name, tag, me.id, now()]); const gid = Number(r.insertId);
      await q("INSERT INTO pkm_guild_members (player, guild, joined, role) VALUES (?, ?, ?, 'leader')", [me.id, gid, now()]);
      return { id: gid, tag, name };
    },
    async guild_join(inp, me) {
      if (await guildOf(me.id)) throw new ApiError('Leave your guild first.');
      const tag = String(inp.tag || '').replace(/[^A-Za-z0-9]/g, '').toUpperCase(); const g = await one('SELECT id, name FROM pkm_guilds WHERE tag = ?', [tag]);
      if (!g) throw new ApiError('No guild has that tag.');
      if ((await count('SELECT COUNT(*) FROM pkm_guild_members WHERE guild = ?', [g.id])) >= CFG.guildMax) throw new ApiError('That guild is full.');
      await q('INSERT INTO pkm_guild_members (player, guild, joined) VALUES (?, ?, ?)', [me.id, g.id, now()]); return { name: g.name, tag };
    },
    async guild_leave(inp, me) {
      const g = await guildOf(me.id); if (!g) return {};
      await q('DELETE FROM pkm_guild_members WHERE player = ?', [me.id]);
      if (!(await count('SELECT COUNT(*) FROM pkm_guild_members WHERE guild = ?', [g.id]))) await q('DELETE FROM pkm_guilds WHERE id = ?', [g.id]);
      else if (Number(g.owner) === Number(me.id)) {
        const nx = await one("SELECT player FROM pkm_guild_members WHERE guild = ? ORDER BY (role = 'officer') DESC, joined LIMIT 1", [g.id]);
        if (nx) { await q('UPDATE pkm_guilds SET owner = ? WHERE id = ?', [nx.player, g.id]); await q("UPDATE pkm_guild_members SET role = 'leader' WHERE player = ?", [nx.player]); }
      }
      return {};
    },
    async guild_info(inp, me) {
      const g = await guildOf(me.id); if (!g) return { guild: null };
      const boss = guildBoss(g.id);
      const rows = await q('SELECT p.id, p.name, p.badges, p.last_seen, m.role, m.points, COALESCE(h.dmg, 0) AS dmg FROM pkm_guild_members m JOIN pkm_players p ON p.id = m.player LEFT JOIN pkm_guild_hits h ON h.guild = m.guild AND h.player = m.player AND h.week = ? WHERE m.guild = ? ORDER BY dmg DESC, p.name', [boss.week, g.id]);
      const members = rows.map((r) => ({ pid: Number(r.id), name: r.name, badges: badgesOut(r.badges), dmg: Number(r.dmg), seen: Number(r.last_seen), owner: Number(r.id) === Number(g.owner), role: Number(r.id) === Number(g.owner) ? 'leader' : (r.role || 'member'), points: Number(r.points) }));
      const m = (await one('SELECT dmg, hits, day, claimed FROM pkm_guild_hits WHERE guild = ? AND week = ? AND player = ?', [g.id, boss.week, me.id])) || { dmg: 0, hits: 0, day: '', claimed: 0 };
      boss.total = await guildTotal(g.id, boss.week); boss.id = `guild-${g.id}-${boss.week}`; boss.mine = Number(m.dmg); boss.hitsToday = m.day === today() ? Number(m.hits) : 0; boss.claimed = Number(m.claimed) === 1;
      return { guild: { id: Number(g.id), name: g.name, tag: g.tag, owner: Number(g.owner) === Number(me.id) }, members, raid: boss };
    },
    async guild_raid_hit(inp, me) {
      const g = await guildOf(me.id); if (!g) throw new ApiError('Join a guild first.');
      const boss = guildBoss(g.id); if (String(inp.id || '') !== `guild-${g.id}-${boss.week}`) throw new ApiError('That guild raid has ended.');
      const dmg = Math.max(0, Math.min(60000, parseInt(inp.dmg, 10) || 0)), day = today(), pts = Math.floor(dmg / 1000);
      await tx(async (c) => {
        const row = await row1(c, 'SELECT hits, day FROM pkm_guild_hits WHERE guild = ? AND week = ? AND player = ? FOR UPDATE', [g.id, boss.week, me.id]);
        const hits = row && row.day === day ? Number(row.hits) : 0; if (hits >= 3) throw new ApiError('You can fight the guild boss 3 times a day.');
        if (row) await c.query('UPDATE pkm_guild_hits SET dmg = dmg + ?, hits = ?, day = ? WHERE guild = ? AND week = ? AND player = ?', [dmg, hits + 1, day, g.id, boss.week, me.id]);
        else await c.query('INSERT INTO pkm_guild_hits (guild, week, player, dmg, hits, day, claimed) VALUES (?, ?, ?, ?, 1, ?, 0)', [g.id, boss.week, me.id, dmg, day]);
        await c.query('UPDATE pkm_guild_members SET points = points + ? WHERE player = ?', [pts, me.id]);
      });
      return { total: await guildTotal(g.id, boss.week), hp: boss.hp, added: dmg, points: pts };
    },
    async guild_raid_claim(inp, me) {
      const g = await guildOf(me.id); if (!g) throw new ApiError('Join a guild first.');
      const boss = guildBoss(g.id); if ((await guildTotal(g.id, boss.week)) < boss.hp) throw new ApiError('Your guild boss is still standing.');
      const up = await q('UPDATE pkm_guild_hits SET claimed = 1 WHERE guild = ? AND week = ? AND player = ? AND claimed = 0 AND dmg > 0', [g.id, boss.week, me.id]);
      if (up.affectedRows !== 1) throw new ApiError('Nothing to claim (hit the boss first).');
      await q('UPDATE pkm_guild_members SET points = points + 100 WHERE player = ?', [me.id]);
      return { coins: 3000, items: [['pkm_ultra_balls', 5, 'Ultra Balls'], ['pkm_item_rare-candy', 2, 'Rare Candy']] };
    },
    async guild_top(inp, me) {
      const w = week();
      const rows = await q('SELECT g.id, g.name, g.tag, COALESCE(SUM(h.dmg), 0) AS pts, (SELECT COUNT(*) FROM pkm_guild_members m WHERE m.guild = g.id) AS n FROM pkm_guilds g LEFT JOIN pkm_guild_hits h ON h.guild = g.id AND h.week = ? GROUP BY g.id, g.name, g.tag ORDER BY pts DESC, g.id ASC LIMIT 30', [w]);
      const mine = await guildOf(me.id);
      return { top: rows.map((r, i) => ({ rank: i + 1, name: r.name, tag: r.tag, score: Number(r.pts), members: Number(r.n), me: !!mine && Number(mine.id) === Number(r.id) })), week: w };
    },
    async guild_chat_post(inp, me) {
      const g = await guildOf(me.id); if (!g) throw new ApiError('Join a guild first.');
      const msg = parseInt(inp.msg, 10); if (!(msg >= 0 && msg < 20)) throw new ApiError('Pick a message.');
      if ((await count('SELECT COUNT(*) FROM pkm_guild_chat WHERE player = ? AND created > ?', [me.id, now() - 5])) > 0) throw new ApiError('Wait a moment between messages.');
      await q('INSERT INTO pkm_guild_chat (guild, player, msg, sp, created) VALUES (?, ?, ?, ?, ?)', [g.id, me.id, msg, slug(inp.sp) || null, now()]); return {};
    },
    async guild_chat_list(inp, me) {
      const g = await guildOf(me.id); if (!g) return { chat: [] };
      const rows = (await q('SELECT c.id, c.player, c.msg, c.sp, c.created, p.name, m.role FROM pkm_guild_chat c JOIN pkm_players p ON p.id = c.player LEFT JOIN pkm_guild_members m ON m.player = c.player WHERE c.guild = ? ORDER BY c.id DESC LIMIT 40', [g.id])).reverse();
      return { chat: rows.map((r) => ({ id: Number(r.id), pid: Number(r.player), name: r.name, role: r.role || '', msg: Number(r.msg), sp: r.sp, created: Number(r.created), me: Number(r.player) === Number(me.id) })) };
    },
    async guild_me(inp, me) {
      const r = await one('SELECT role, points FROM pkm_guild_members WHERE player = ?', [me.id]);
      return { role: r ? r.role : null, points: r ? Number(r.points) : 0, shop: Object.entries(SHOP).map(([k, v]) => ({ id: k, label: v[2] + ' x ' + v[1], cost: v[3] })) };
    },
    async guild_shop_buy(inp, me) {
      const it = SHOP[String(inp.item || '')]; if (!it) throw new ApiError('Unknown item.');
      const up = await q('UPDATE pkm_guild_members SET points = points - ? WHERE player = ? AND points >= ?', [it[3], me.id, it[3]]);
      if (up.affectedRows !== 1) throw new ApiError('Not enough guild points.'); return { items: [[it[0], it[1], it[2]]] };
    },
    async guild_role(inp, me) {
      const g = await guildOf(me.id); if (!g) throw new ApiError('Join a guild first.');
      const target = parseInt(inp.target, 10) || 0, act = String(inp.do || '');
      let mine = String((await one('SELECT role FROM pkm_guild_members WHERE player = ? AND guild = ?', [me.id, g.id]))?.role || '');
      if (Number(g.owner) === Number(me.id)) mine = 'leader';
      const tr = await one('SELECT role FROM pkm_guild_members WHERE player = ? AND guild = ?', [target, g.id]);
      if (!tr || target === Number(me.id)) throw new ApiError('That trainer is not in your guild.');
      if (Number(g.owner) === target) throw new ApiError("You can't change the leader.");
      if (act === 'promote' || act === 'demote') { if (mine !== 'leader') throw new ApiError('Only the leader can change ranks.'); await q('UPDATE pkm_guild_members SET role = ? WHERE player = ?', [act === 'promote' ? 'officer' : 'member', target]); return {}; }
      if (act === 'kick') {
        if (!['leader', 'officer'].includes(mine) || (mine === 'officer' && tr.role !== 'member')) throw new ApiError("You can't remove that trainer.");
        await q('DELETE FROM pkm_guild_members WHERE player = ?', [target]); return {};
      }
      throw new ApiError('Unknown action.');
    },

    // ---------- ranked quick match ----------
    async queue_join(inp, me) {
      const team = (Array.isArray(inp.team) ? inp.team : []).slice(0, 6).map(cleanMon); if (!team.length) throw new ApiError('Bring at least one Pokemon.');
      await ensureAppCol(); const app = slug(inp.app, 10) || null; const rate = (await rating(Number(me.id))).rating; const m = await queueTry(me, team, rate, app); if (m) { push.notify(m.id); return m; }
      await q('DELETE FROM pkm_queue WHERE player = ?', [me.id]);
      await q('INSERT INTO pkm_queue (player, name, team, rating, live, created, app) VALUES (?, ?, ?, ?, NULL, ?, ?)', [me.id, me.name, JSON.stringify(team), rate, now(), app]);
      return { matched: false, waiting: await count('SELECT COUNT(*) FROM pkm_queue WHERE live IS NULL AND created > ?', [now() - 120]) };
    },
    async queue_status(inp, me) {
      const r = await one('SELECT live, created FROM pkm_queue WHERE player = ?', [me.id]); if (!r) return { matched: false, queued: false };
      if (r.live) { await q('DELETE FROM pkm_queue WHERE player = ?', [me.id]); return { matched: true, id: Number(r.live), role: 'host' }; }
      await q('UPDATE pkm_queue SET created = ? WHERE player = ?', [now(), me.id]);
      return { matched: false, queued: true, waiting: await count('SELECT COUNT(*) FROM pkm_queue WHERE live IS NULL AND created > ?', [now() - 120]) };
    },
    async queue_size(inp, me) {
      return { waiting: await count('SELECT COUNT(*) FROM pkm_queue WHERE live IS NULL AND created > ?', [now() - 120]), battles: await count("SELECT COUNT(*) FROM pkm_live WHERE status = 'live' AND updated > ?", [now() - 600]) };
    },
    async queue_leave(inp, me) { await q('DELETE FROM pkm_queue WHERE player = ? AND live IS NULL', [me.id]); return {}; },
  };
  return { actions: A, isoWeekParts, week, event };
};