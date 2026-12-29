<?php
// Online features added in game version 4.4: ranked live battles + spectators, trade chat (preset messages),
// guilds with a weekly guild raid, a server-checked Battle Tower, public profiles, player reports,
// a National Dex across browsers, and sending Pokémon to a friend's Home box.
declare(strict_types=1);

const PKM_CHAT_MSGS = 12;       // preset message ids 0..11 (the text lives in the game)
const PKM_REPORT_REASONS = ['cheating', 'bad-name', 'spam', 'scam', 'other'];
const PKM_GUILD_BOSSES = ['regigigas', 'groudon', 'kyogre', 'giratina-altered', 'dialga', 'palkia', 'zekrom', 'reshiram', 'yveltal', 'xerneas', 'solgaleo', 'lunala', 'eternatus', 'rayquaza'];

/** Tables and columns for schema 3 (added to the list in lib.php's pkm_migrate). */
function pkm_steps3(bool $my, string $end, string $id): array
{
    return [
        'ALTER TABLE pkm_players ADD COLUMN profile TEXT NULL',
        'ALTER TABLE pkm_players ADD COLUMN public_profile TINYINT NOT NULL DEFAULT 0',
        'ALTER TABLE pkm_live ADD COLUMN ranked TINYINT NOT NULL DEFAULT 0',
        'ALTER TABLE pkm_live ADD COLUMN rated TINYINT NOT NULL DEFAULT 0',
        'ALTER TABLE pkm_home ADD COLUMN from_name VARCHAR(16) NULL',
        "CREATE TABLE IF NOT EXISTS pkm_ratings (player INT NOT NULL PRIMARY KEY, rating INT NOT NULL DEFAULT 1000, wins INT NOT NULL DEFAULT 0, losses INT NOT NULL DEFAULT 0, updated INT NOT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_chat (id $id, player INT NOT NULL, msg INT NOT NULL, sp VARCHAR(40) NULL, created INT NOT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_guilds (id $id, name VARCHAR(16) NOT NULL, tag VARCHAR(4) NOT NULL, owner INT NOT NULL, created INT NOT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_guild_members (player INT NOT NULL PRIMARY KEY, guild INT NOT NULL, joined INT NOT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_guild_hits (guild INT NOT NULL, week VARCHAR(10) NOT NULL, player INT NOT NULL, dmg BIGINT NOT NULL DEFAULT 0, hits INT NOT NULL DEFAULT 0, day VARCHAR(10) NOT NULL, claimed TINYINT NOT NULL DEFAULT 0, PRIMARY KEY (guild, week, player))$end",
        "CREATE TABLE IF NOT EXISTS pkm_tower_runs (id $id, player INT NOT NULL, seed INT NOT NULL, started INT NOT NULL, last INT NOT NULL, wins INT NOT NULL DEFAULT 0, status VARCHAR(8) NOT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_daily (day VARCHAR(10) NOT NULL, player INT NOT NULL, PRIMARY KEY (day, player))$end",
        "CREATE TABLE IF NOT EXISTS pkm_reports (id $id, reporter INT NOT NULL, target INT NOT NULL, reason VARCHAR(30) NOT NULL, detail VARCHAR(120) NULL, created INT NOT NULL, status VARCHAR(10) NOT NULL DEFAULT 'open')$end",
        "CREATE TABLE IF NOT EXISTS pkm_dex (player INT NOT NULL PRIMARY KEY, names " . ($my ? 'MEDIUMTEXT' : 'TEXT') . " NOT NULL, updated INT NOT NULL)$end",
        'CREATE INDEX idx_chat_created ON pkm_chat (created)',
        'CREATE INDEX idx_guild_tag ON pkm_guilds (tag)',
        'CREATE INDEX idx_gm_guild ON pkm_guild_members (guild)',
        'CREATE INDEX idx_reports_status ON pkm_reports (status)',
    ];
}

/** Remember that this player was active today (for the admin chart). */
function pkm_mark_daily(PDO $db, int $pid): void
{
    $sql = pkm_is_mysql($db) ? 'INSERT IGNORE INTO pkm_daily (day, player) VALUES (?, ?)' : 'INSERT OR IGNORE INTO pkm_daily (day, player) VALUES (?, ?)';
    try { $db->prepare($sql)->execute([date('Y-m-d'), $pid]); } catch (PDOException $e) { /* table not ready yet */ }
}

function pkm_rating(PDO $db, int $pid): array
{
    $st = $db->prepare('SELECT rating, wins, losses FROM pkm_ratings WHERE player = ?');
    $st->execute([$pid]);
    $r = $st->fetch();
    return $r ? ['rating' => (int)$r['rating'], 'wins' => (int)$r['wins'], 'losses' => (int)$r['losses']] : ['rating' => 1000, 'wins' => 0, 'losses' => 0];
}

/** Elo update after a ranked live battle (once per battle). */
function pkm_live_rate(PDO $db, int $liveId): void
{
    $st = $db->prepare('SELECT host, guest, state, ranked, rated FROM pkm_live WHERE id = ?');
    $st->execute([$liveId]);
    $r = $st->fetch();
    if (!$r || !(int)$r['ranked'] || (int)$r['rated'] || !$r['guest']) return;
    $s = json_decode((string)$r['state'], true);
    $w = is_array($s) ? ($s['winner'] ?? null) : null;
    if ($w !== 'host' && $w !== 'guest') return;
    $up = $db->prepare('UPDATE pkm_live SET rated = 1 WHERE id = ? AND rated = 0');
    $up->execute([$liveId]);
    if ($up->rowCount() !== 1) return;
    $win = $w === 'host' ? (int)$r['host'] : (int)$r['guest'];
    $lose = $w === 'host' ? (int)$r['guest'] : (int)$r['host'];
    $a = pkm_rating($db, $win)['rating'];
    $b = pkm_rating($db, $lose)['rating'];
    $exp = 1 / (1 + pow(10, ($b - $a) / 400));
    $delta = max(1, (int)round(32 * (1 - $exp)));
    $now = time();
    foreach ([[$win, $delta, 1, 0], [$lose, -$delta, 0, 1]] as [$p, $d, $wi, $lo]) {
        $cur = pkm_rating($db, $p);
        $nr = max(100, $cur['rating'] + $d);
        if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_ratings WHERE player = ?', [$p])) {
            $db->prepare('UPDATE pkm_ratings SET rating = ?, wins = wins + ?, losses = losses + ?, updated = ? WHERE player = ?')->execute([$nr, $wi, $lo, $now, $p]);
        } else {
            $db->prepare('INSERT INTO pkm_ratings (player, rating, wins, losses, updated) VALUES (?, ?, ?, ?, ?)')->execute([$p, $nr, $wi, $lo, $now]);
        }
    }
}

function pkm_guild_of(PDO $db, int $pid): ?array
{
    $st = $db->prepare('SELECT g.id, g.name, g.tag, g.owner FROM pkm_guild_members m JOIN pkm_guilds g ON g.id = m.guild WHERE m.player = ?');
    $st->execute([$pid]);
    $g = $st->fetch();
    return $g ?: null;
}

function pkm_guild_boss(array $cfg, int $gid): array
{
    $w = pkm_week();
    $n = (int)substr($w, -2) + $gid;
    return ['week' => $w, 'species' => PKM_GUILD_BOSSES[$n % count(PKM_GUILD_BOSSES)], 'level' => 80, 'hp' => (int)($cfg['guild_raid_hp'] ?? 200000)];
}

function pkm_guild_total(PDO $db, int $gid, string $week): int
{
    return pkm_count($db, 'SELECT COALESCE(SUM(dmg), 0) FROM pkm_guild_hits WHERE guild = ? AND week = ?', [$gid, $week]);
}

/** Returns null when the action isn't one of these. */
function pkm_handle_more(PDO $db, array $cfg, string $a, array $in, array $me): ?array
{
    $now = time();
    $pid = (int)$me['id'];
    switch ($a) {
        // ---------- Live battles: spectators and rating ----------
        case 'live_watch': {
            $code = strtoupper(preg_replace('/[^A-Za-z0-9]/', '', (string)($in['code'] ?? '')) ?? '');
            $st = $db->prepare('SELECT id, status, host_name, guest_name, state, ranked, updated FROM pkm_live WHERE code = ? AND created > ? ORDER BY id DESC LIMIT 1');
            $st->execute([$code, $now - 7200]);
            $r = $st->fetch();
            if (!$r) throw new PkmError('No battle with that code.');
            return ['id' => (int)$r['id'], 'status' => $r['status'], 'host' => $r['host_name'], 'guest' => $r['guest_name'], 'state' => json_decode((string)$r['state'], true), 'ranked' => (int)$r['ranked'] === 1, 'updated' => (int)$r['updated'], 'role' => 'watch'];
        }
        case 'rating_me':
            return pkm_rating($db, $pid);
        case 'rating_top': {
            $st = $db->query('SELECT r.player, r.rating, r.wins, r.losses, p.name, p.badges FROM pkm_ratings r JOIN pkm_players p ON p.id = r.player WHERE p.banned = 0 ORDER BY r.rating DESC LIMIT 50');
            $rows = [];
            foreach ($st->fetchAll() as $i => $r) $rows[] = ['rank' => $i + 1, 'name' => $r['name'], 'score' => (int)$r['rating'], 'wl' => (int)$r['wins'] . '-' . (int)$r['losses'], 'badges' => pkm_badges_out($r['badges']), 'me' => (int)$r['player'] === $pid];
            $mine = pkm_rating($db, $pid);
            $rank = 1 + pkm_count($db, 'SELECT COUNT(*) FROM pkm_ratings r JOIN pkm_players p ON p.id = r.player WHERE p.banned = 0 AND r.rating > ?', [$mine['rating']]);
            return ['top' => $rows, 'mine' => $mine['rating'], 'rank' => $rank];
        }

        // ---------- Trade chat (preset messages only, so no bad words to filter) ----------
        case 'chat_post': {
            $msg = (int)($in['msg'] ?? -1);
            if ($msg < 0 || $msg >= PKM_CHAT_MSGS) throw new PkmError('Pick a message.');
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_chat WHERE player = ? AND created > ?', [$pid, $now - 15]) > 0) throw new PkmError('Wait a few seconds between messages.');
            $sp = pkm_slug($in['sp'] ?? '');
            $db->prepare('INSERT INTO pkm_chat (player, msg, sp, created) VALUES (?, ?, ?, ?)')->execute([$pid, $msg, $sp === '' ? null : $sp, $now]);
            if (random_int(1, 50) === 1) $db->prepare('DELETE FROM pkm_chat WHERE created < ?')->execute([$now - 7 * 86400]);
            return ['id' => (int)$db->lastInsertId()];
        }
        case 'chat_list': {
            $since = max(0, (int)($in['since'] ?? 0));
            $st = $db->prepare('SELECT c.id, c.player, c.msg, c.sp, c.created, p.name, p.badges FROM pkm_chat c JOIN pkm_players p ON p.id = c.player WHERE c.id > ? AND p.banned = 0 ORDER BY c.id DESC LIMIT 50');
            $st->execute([$since]);
            $rows = [];
            foreach (array_reverse($st->fetchAll()) as $r) $rows[] = ['id' => (int)$r['id'], 'pid' => (int)$r['player'], 'name' => $r['name'], 'badges' => pkm_badges_out($r['badges']), 'msg' => (int)$r['msg'], 'sp' => $r['sp'], 'created' => (int)$r['created'], 'me' => (int)$r['player'] === $pid];
            return ['chat' => $rows];
        }

        // ---------- Reports ----------
        case 'report': {
            $target = (int)($in['target'] ?? 0);
            $reason = (string)($in['reason'] ?? '');
            if (!in_array($reason, PKM_REPORT_REASONS, true)) throw new PkmError('Pick a reason.');
            if ($target === $pid || !pkm_count($db, 'SELECT COUNT(*) FROM pkm_players WHERE id = ?', [$target])) throw new PkmError('That player was not found.');
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_reports WHERE reporter = ? AND created > ?', [$pid, $now - 3600]) >= 5) throw new PkmError('You sent a lot of reports this hour.');
            $db->prepare('INSERT INTO pkm_reports (reporter, target, reason, detail, created, status) VALUES (?, ?, ?, ?, ?, ?)')->execute([$pid, $target, $reason, pkm_text($in['detail'] ?? '', 120), $now, 'open']);
            return [];
        }

        // ---------- Guilds ----------
        case 'guild_create': {
            if (pkm_guild_of($db, $pid)) throw new PkmError('Leave your guild first.');
            $name = pkm_check_name($db, pkm_clean_name($in['name'] ?? ''));
            $tag = strtoupper(preg_replace('/[^A-Za-z0-9]/', '', (string)($in['tag'] ?? '')) ?? '');
            if (strlen($tag) < 2 || strlen($tag) > 4) throw new PkmError('A guild tag has 2 to 4 letters or numbers.');
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_guilds WHERE tag = ?', [$tag])) throw new PkmError('That tag is taken.');
            $db->prepare('INSERT INTO pkm_guilds (name, tag, owner, created) VALUES (?, ?, ?, ?)')->execute([$name, $tag, $pid, $now]);
            $gid = (int)$db->lastInsertId();
            $db->prepare("INSERT INTO pkm_guild_members (player, guild, joined, role) VALUES (?, ?, ?, 'leader')")->execute([$pid, $gid, $now]);
            return ['id' => $gid, 'tag' => $tag, 'name' => $name];
        }
        case 'guild_join': {
            if (pkm_guild_of($db, $pid)) throw new PkmError('Leave your guild first.');
            $tag = strtoupper(preg_replace('/[^A-Za-z0-9]/', '', (string)($in['tag'] ?? '')) ?? '');
            $st = $db->prepare('SELECT id, name FROM pkm_guilds WHERE tag = ?');
            $st->execute([$tag]);
            $g = $st->fetch();
            if (!$g) throw new PkmError('No guild has that tag.');
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_guild_members WHERE guild = ?', [(int)$g['id']]) >= (int)($cfg['guild_max'] ?? 30)) throw new PkmError('That guild is full.');
            $db->prepare('INSERT INTO pkm_guild_members (player, guild, joined) VALUES (?, ?, ?)')->execute([$pid, (int)$g['id'], $now]);
            return ['name' => $g['name'], 'tag' => $tag];
        }
        case 'guild_leave': {
            $g = pkm_guild_of($db, $pid);
            if (!$g) return [];
            $db->prepare('DELETE FROM pkm_guild_members WHERE player = ?')->execute([$pid]);
            if (!pkm_count($db, 'SELECT COUNT(*) FROM pkm_guild_members WHERE guild = ?', [(int)$g['id']])) $db->prepare('DELETE FROM pkm_guilds WHERE id = ?')->execute([(int)$g['id']]);
            elseif ((int)$g['owner'] === $pid) {
                $nx = $db->prepare("SELECT player FROM pkm_guild_members WHERE guild = ? ORDER BY (role = 'officer') DESC, joined LIMIT 1");
                $nx->execute([(int)$g['id']]);
                $next = (int)$nx->fetchColumn();
                $db->prepare('UPDATE pkm_guilds SET owner = ? WHERE id = ?')->execute([$next, (int)$g['id']]);
                $db->prepare("UPDATE pkm_guild_members SET role = 'leader' WHERE player = ?")->execute([$next]);
            }
            return [];
        }
        case 'guild_info': {
            $g = pkm_guild_of($db, $pid);
            if (!$g) return ['guild' => null];
            $boss = pkm_guild_boss($cfg, (int)$g['id']);
            $st = $db->prepare('SELECT p.id, p.name, p.badges, p.last_seen, m.role, m.points, COALESCE(h.dmg, 0) AS dmg FROM pkm_guild_members m JOIN pkm_players p ON p.id = m.player LEFT JOIN pkm_guild_hits h ON h.guild = m.guild AND h.player = m.player AND h.week = ? WHERE m.guild = ? ORDER BY dmg DESC, p.name');
            $st->execute([$boss['week'], (int)$g['id']]);
            $members = [];
            foreach ($st->fetchAll() as $r) $members[] = ['pid' => (int)$r['id'], 'name' => $r['name'], 'badges' => pkm_badges_out($r['badges']), 'dmg' => (int)$r['dmg'], 'seen' => (int)$r['last_seen'], 'owner' => (int)$r['id'] === (int)$g['owner'], 'role' => (int)$r['id'] === (int)$g['owner'] ? 'leader' : ($r['role'] ?: 'member'), 'points' => (int)$r['points']];
            $mine = $db->prepare('SELECT dmg, hits, day, claimed FROM pkm_guild_hits WHERE guild = ? AND week = ? AND player = ?');
            $mine->execute([(int)$g['id'], $boss['week'], $pid]);
            $m = $mine->fetch() ?: ['dmg' => 0, 'hits' => 0, 'day' => '', 'claimed' => 0];
            $boss['total'] = pkm_guild_total($db, (int)$g['id'], $boss['week']);
            $boss['id'] = 'guild-' . $g['id'] . '-' . $boss['week'];
            $boss['mine'] = (int)$m['dmg'];
            $boss['hitsToday'] = $m['day'] === date('Y-m-d') ? (int)$m['hits'] : 0;
            $boss['claimed'] = (int)$m['claimed'] === 1;
            return ['guild' => ['id' => (int)$g['id'], 'name' => $g['name'], 'tag' => $g['tag'], 'owner' => (int)$g['owner'] === $pid], 'members' => $members, 'raid' => $boss];
        }
        case 'guild_raid_hit': {
            $g = pkm_guild_of($db, $pid);
            if (!$g) throw new PkmError('Join a guild first.');
            $boss = pkm_guild_boss($cfg, (int)$g['id']);
            if ((string)($in['id'] ?? '') !== 'guild-' . $g['id'] . '-' . $boss['week']) throw new PkmError('That guild raid has ended.');
            $dmg = max(0, min(60000, (int)($in['dmg'] ?? 0)));
            $day = date('Y-m-d');
            $db->beginTransaction();
            $st = $db->prepare('SELECT hits, day FROM pkm_guild_hits WHERE guild = ? AND week = ? AND player = ?' . pkm_lock($db));
            $st->execute([(int)$g['id'], $boss['week'], $pid]);
            $row = $st->fetch();
            $hits = $row && $row['day'] === $day ? (int)$row['hits'] : 0;
            if ($hits >= 3) { $db->rollBack(); throw new PkmError('You can fight the guild boss 3 times a day.'); }
            if ($row) $db->prepare('UPDATE pkm_guild_hits SET dmg = dmg + ?, hits = ?, day = ? WHERE guild = ? AND week = ? AND player = ?')->execute([$dmg, $hits + 1, $day, (int)$g['id'], $boss['week'], $pid]);
            else $db->prepare('INSERT INTO pkm_guild_hits (guild, week, player, dmg, hits, day, claimed) VALUES (?, ?, ?, ?, 1, ?, 0)')->execute([(int)$g['id'], $boss['week'], $pid, $dmg, $day]);
            $pts = intdiv($dmg, 1000);
            $db->prepare('UPDATE pkm_guild_members SET points = points + ? WHERE player = ?')->execute([$pts, $pid]);
            $db->commit();
            return ['total' => pkm_guild_total($db, (int)$g['id'], $boss['week']), 'hp' => $boss['hp'], 'added' => $dmg, 'points' => $pts];
        }
        case 'guild_raid_claim': {
            $g = pkm_guild_of($db, $pid);
            if (!$g) throw new PkmError('Join a guild first.');
            $boss = pkm_guild_boss($cfg, (int)$g['id']);
            if (pkm_guild_total($db, (int)$g['id'], $boss['week']) < $boss['hp']) throw new PkmError('Your guild boss is still standing.');
            $up = $db->prepare('UPDATE pkm_guild_hits SET claimed = 1 WHERE guild = ? AND week = ? AND player = ? AND claimed = 0 AND dmg > 0');
            $up->execute([(int)$g['id'], $boss['week'], $pid]);
            if ($up->rowCount() !== 1) throw new PkmError('Nothing to claim (hit the boss first).');
            $db->prepare('UPDATE pkm_guild_members SET points = points + 100 WHERE player = ?')->execute([$pid]);
            return ['coins' => 3000, 'items' => [['pkm_ultra_balls', 5, 'Ultra Balls'], ['pkm_item_rare-candy', 2, 'Rare Candy']]];
        }
        case 'guild_top': {
            $w = pkm_week();
            $st = $db->prepare('SELECT g.id, g.name, g.tag, COALESCE(SUM(h.dmg), 0) AS pts, (SELECT COUNT(*) FROM pkm_guild_members m WHERE m.guild = g.id) AS n FROM pkm_guilds g LEFT JOIN pkm_guild_hits h ON h.guild = g.id AND h.week = ? GROUP BY g.id, g.name, g.tag ORDER BY pts DESC, g.id ASC LIMIT 30');
            $st->execute([$w]);
            $mine = pkm_guild_of($db, $pid);
            $rows = [];
            foreach ($st->fetchAll() as $i => $r) $rows[] = ['rank' => $i + 1, 'name' => $r['name'], 'tag' => $r['tag'], 'score' => (int)$r['pts'], 'members' => (int)$r['n'], 'me' => $mine && (int)$mine['id'] === (int)$r['id']];
            return ['top' => $rows, 'week' => $w];
        }

        // ---------- Server-checked Battle Tower ----------
        case 'tower_start': {
            $db->prepare("UPDATE pkm_tower_runs SET status = 'ended' WHERE player = ? AND status = 'live'")->execute([$pid]);
            $seed = random_int(1, 2000000000);
            $db->prepare("INSERT INTO pkm_tower_runs (player, seed, started, last, wins, status) VALUES (?, ?, ?, ?, 0, 'live')")->execute([$pid, $seed, $now, $now]);
            return ['run' => (int)$db->lastInsertId(), 'seed' => $seed];
        }
        case 'tower_win': {
            $min = (int)($cfg['tower_min_seconds'] ?? 15);
            $st = $db->prepare("SELECT id, wins, last FROM pkm_tower_runs WHERE id = ? AND player = ? AND status = 'live'");
            $st->execute([(int)($in['run'] ?? 0), $pid]);
            $r = $st->fetch();
            if (!$r) throw new PkmError('That Tower run is over.');
            $streak = (int)($in['streak'] ?? 0);
            if ($streak !== (int)$r['wins'] + 1) throw new PkmError('That win is out of order.');
            if ($now - (int)$r['last'] < $min) throw new PkmError('That battle was too fast to count.');
            $db->prepare('UPDATE pkm_tower_runs SET wins = ?, last = ? WHERE id = ?')->execute([$streak, $now, (int)$r['id']]);
            $old = $db->prepare('SELECT score FROM pkm_scores WHERE player = ? AND board = ?');
            $old->execute([$pid, 'tower']);
            $o = $old->fetchColumn();
            if ($o === false) $db->prepare('INSERT INTO pkm_scores (player, board, score, updated) VALUES (?, ?, ?, ?)')->execute([$pid, 'tower', $streak, $now]);
            elseif ($streak > (int)$o) $db->prepare('UPDATE pkm_scores SET score = ?, updated = ? WHERE player = ? AND board = ?')->execute([$streak, $now, $pid, 'tower']);
            return ['wins' => $streak];
        }
        case 'tower_end':
            $db->prepare("UPDATE pkm_tower_runs SET status = 'ended' WHERE id = ? AND player = ?")->execute([(int)($in['run'] ?? 0), $pid]);
            return [];

        // ---------- Public profile ----------
        case 'profile_full': {
            $team = [];
            foreach (array_slice(is_array($in['team'] ?? null) ? $in['team'] : [], 0, 6) as $m) $team[] = pkm_clean_mon($m);
            $look = is_array($in['look'] ?? null) ? $in['look'] : [];
            $stats = is_array($in['stats'] ?? null) ? $in['stats'] : [];
            $favs = [];
            foreach (array_slice(is_array($in['favs'] ?? null) ? $in['favs'] : [], 0, 3) as $m) $favs[] = pkm_clean_mon($m);
            $p = [
                'team' => $team, 'favs' => $favs, 'bg' => max(0, min(7, (int)($in['bg'] ?? 0))),
                'look' => ['sprite' => pkm_slug($look['sprite'] ?? '') ?: 'red', 'color' => max(0, min(9, (int)($look['color'] ?? 0))), 'title' => pkm_text($look['title'] ?? '', 24)],
                'stats' => array_map(static fn($v) => max(0, min(1000000, (int)$v)), array_intersect_key($stats, array_flip(['dex', 'badges', 'champs', 'tower', 'shinies', 'caught']))),
            ];
            $db->prepare('UPDATE pkm_players SET profile = ?, public_profile = ? WHERE id = ?')->execute([json_encode($p), empty($in['public']) ? 0 : 1, $pid]);
            return ['code' => pkm_friend_code($db, $pid), 'public' => !empty($in['public'])];
        }

        // ---------- National Dex across browsers + sending to a friend's Home ----------
        case 'dex_sync': {
            $names = [];
            foreach (array_slice(is_array($in['names'] ?? null) ? $in['names'] : [], 0, 2000) as $n) { $n = pkm_slug($n); if ($n !== '') $names[$n] = 1; }
            $st = $db->prepare('SELECT names FROM pkm_dex WHERE player = ?');
            $st->execute([$pid]);
            $old = json_decode((string)$st->fetchColumn(), true);
            foreach (is_array($old) ? $old : [] as $n) $names[(string)$n] = 1;
            $list = array_keys($names);
            sort($list);
            if (is_array($old)) $db->prepare('UPDATE pkm_dex SET names = ?, updated = ? WHERE player = ?')->execute([json_encode($list), $now, $pid]);
            else $db->prepare('INSERT INTO pkm_dex (player, names, updated) VALUES (?, ?, ?)')->execute([$pid, json_encode($list), $now]);
            return ['names' => $list];
        }
        case 'home_send': {
            $to = (int)($in['to'] ?? 0);
            if (!pkm_is_friend($db, $pid, $to)) throw new PkmError('You can only send to friends.');
            pkm_trade_gate($db, $cfg, $me);
            $mon = pkm_clean_mon($in['mon'] ?? null);
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_home WHERE from_name IS NOT NULL AND owner = ? AND created > ?', [$to, $now - 86400]) >= 20) throw new PkmError("Your friend's Home is getting a lot of Pokémon today. Try tomorrow.");
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_home WHERE owner = ?', [$to]) >= (int)$cfg['max_home']) throw new PkmError("Your friend's Home box is full.");
            $db->prepare('INSERT INTO pkm_home (owner, mon, created, from_name) VALUES (?, ?, ?, ?)')->execute([$to, json_encode($mon), $now, $me['name']]);
            return ['id' => (int)$db->lastInsertId()];
        }
    }
    return null;
}
