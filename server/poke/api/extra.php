<?php
// Online features added in game version 4.5: ranked quick match + best-of-3, guild chat / shop / ranks,
// season leaderboard rewards, GTS wish list + "offers you can fill" + trade history, server-checked
// Battle Frontier progress, profile backgrounds / favorites / likes, community catch goal with an event
// Pokémon, temporary bans, blocked words for names and an admin audit log.
declare(strict_types=1);

const PKM_GUILD_SHOP = [
    'ultra' => ['pkm_ultra_balls', 5, 'Ultra Balls', 40],
    'candy' => ['pkm_item_rare-candy', 2, 'Rare Candy', 60],
    'capsule' => ['pkm_item_ability-capsule', 1, 'Ability Capsule', 120],
    'mint' => ['pkm_item_nature-mint', 1, 'Nature Mint', 120],
    'patch' => ['pkm_item_ability-patch', 1, 'Ability Patch', 300],
    'master' => ['pkm_master_balls', 1, 'Master Ball', 600],
];
// Weekly community catch goal (when the admin hasn't set one): species, special move the reward knows
const PKM_COMMUNITY = [['pikachu', 'surf'], ['eevee', 'wish'], ['charmander', 'dragon-dance'], ['bulbasaur', 'petal-dance'], ['squirtle', 'aura-sphere'],
    ['magikarp', 'bounce'], ['snorlax', 'self-destruct'], ['psyduck', 'psychic'], ['meowth', 'pay-day'], ['jigglypuff', 'moonblast']];

function pkm_steps4(bool $my, string $end, string $id): array
{
    return [
        'ALTER TABLE pkm_players ADD COLUMN banned_until INT NOT NULL DEFAULT 0',
        'ALTER TABLE pkm_live ADD COLUMN bo INT NOT NULL DEFAULT 1',
        'ALTER TABLE pkm_live ADD COLUMN wins_host INT NOT NULL DEFAULT 0',
        'ALTER TABLE pkm_live ADD COLUMN wins_guest INT NOT NULL DEFAULT 0',
        'ALTER TABLE pkm_live ADD COLUMN game INT NOT NULL DEFAULT 1',
        "ALTER TABLE pkm_guild_members ADD COLUMN role VARCHAR(8) NOT NULL DEFAULT 'member'",
        'ALTER TABLE pkm_guild_members ADD COLUMN points INT NOT NULL DEFAULT 0',
        "CREATE TABLE IF NOT EXISTS pkm_queue (player INT NOT NULL PRIMARY KEY, name VARCHAR(16) NOT NULL, team TEXT NOT NULL, rating INT NOT NULL, live INT NULL, created INT NOT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_guild_chat (id $id, guild INT NOT NULL, player INT NOT NULL, msg INT NOT NULL, sp VARCHAR(40) NULL, created INT NOT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_season_claims (season VARCHAR(10) NOT NULL, player INT NOT NULL, PRIMARY KEY (season, player))$end",
        "CREATE TABLE IF NOT EXISTS pkm_trade_log (id $id, player INT NOT NULL, kind VARCHAR(10) NOT NULL, gave TEXT NULL, got TEXT NULL, partner VARCHAR(16) NULL, created INT NOT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_front (player INT NOT NULL, facility VARCHAR(10) NOT NULL, last_n INT NOT NULL DEFAULT 0, streak INT NOT NULL DEFAULT 0, last_t INT NOT NULL DEFAULT 0, PRIMARY KEY (player, facility))$end",
        "CREATE TABLE IF NOT EXISTS pkm_likes (player INT NOT NULL, target INT NOT NULL, created INT NOT NULL, PRIMARY KEY (player, target))$end",
        "CREATE TABLE IF NOT EXISTS pkm_community (event VARCHAR(30) NOT NULL, player INT NOT NULL, n INT NOT NULL DEFAULT 0, day VARCHAR(10) NOT NULL, today INT NOT NULL DEFAULT 0, claimed TINYINT NOT NULL DEFAULT 0, PRIMARY KEY (event, player))$end",
        "CREATE TABLE IF NOT EXISTS pkm_admin_log (id $id, action VARCHAR(30) NOT NULL, detail VARCHAR(200) NULL, ip VARCHAR(64) NOT NULL, created INT NOT NULL)$end",
        'CREATE INDEX idx_gchat ON pkm_guild_chat (guild, id)',
        'CREATE INDEX idx_tlog ON pkm_trade_log (player, id)',
    ];
}

/** Blocked words for trainer and guild names (admin page → Names). */
function pkm_blocked_words(PDO $db): array
{
    static $cache = null;
    if ($cache !== null) return $cache;
    try {
        $st = $db->prepare('SELECT v FROM pkm_meta WHERE k = ?');
        $st->execute(['blocked_words']);
        $cache = array_values(array_filter(array_map(static fn($w) => strtolower(trim($w)), explode(',', (string)$st->fetchColumn()))));
    } catch (PDOException $e) {
        $cache = [];
    }
    return $cache;
}
/** Throws if the name contains a blocked word (letters only, so "B.a.d" is caught too). */
function pkm_check_name(PDO $db, string $name): string
{
    $flat = preg_replace('/[^a-z0-9]/', '', strtolower($name)) ?? '';
    foreach (pkm_blocked_words($db) as $w) {
        $w = preg_replace('/[^a-z0-9]/', '', $w) ?? '';
        if ($w !== '' && strpos($flat, $w) !== false) throw new PkmError("That name isn't allowed. Pick another one.");
    }
    return $name;
}

function pkm_log_trade(PDO $db, int $player, string $kind, ?array $gave, ?array $got, ?string $partner): void
{
    try {
        $db->prepare('INSERT INTO pkm_trade_log (player, kind, gave, got, partner, created) VALUES (?, ?, ?, ?, ?, ?)')
            ->execute([$player, $kind, $gave ? json_encode($gave) : null, $got ? json_encode($got) : null, $partner, time()]);
    } catch (PDOException $e) { /* history is nice to have */ }
}

function pkm_community(PDO $db, array $cfg): array
{
    $now = time();
    $st = $db->prepare('SELECT id, title, data, ends FROM pkm_events WHERE kind = ? AND starts <= ? AND ends > ? ORDER BY id DESC LIMIT 1');
    $st->execute(['community', $now, $now]);
    $r = $st->fetch();
    if ($r) return ['id' => 'e' . $r['id'], 'title' => $r['title'], 'ends' => (int)$r['ends']] + (json_decode((string)$r['data'], true) ?: []);
    $w = pkm_week();
    $n = (int)substr($w, -2) + (int)substr($w, 0, 4);
    [$sp, $mv] = PKM_COMMUNITY[$n % count(PKM_COMMUNITY)];
    return ['id' => "comm-$w", 'title' => 'Community catch goal', 'ends' => strtotime('next monday 00:00'), 'species' => $sp, 'move' => $mv, 'goal' => (int)($cfg['community_goal'] ?? 300), 'level' => 25];
}

/** Ranked quick match: pair two waiting players into a live battle (the one who waited longer hosts). */
function pkm_queue_try(PDO $db, int $pid, array $me, array $team, int $rating): ?array
{
    $now = time();
    $db->beginTransaction();
    $st = $db->prepare('SELECT player, name, team, rating FROM pkm_queue WHERE player <> ? AND live IS NULL AND created > ? ORDER BY ABS(rating - ?) ASC, created ASC LIMIT 1' . pkm_lock($db));
    $st->execute([$pid, $now - 120, $rating]);
    $o = $st->fetch();
    if (!$o) { $db->rollBack(); return null; }
    $code = pkm_rand_code(6);
    $db->prepare('INSERT INTO pkm_live (code, host, host_name, host_team, guest, guest_name, guest_team, status, turn, created, updated, ranked, bo) VALUES (?, ?, ?, ?, ?, ?, ?, ?, 0, ?, ?, 1, 1)')
        ->execute([$code, (int)$o['player'], $o['name'], $o['team'], $pid, $me['name'], json_encode($team), 'live', $now, $now]);
    $live = (int)$db->lastInsertId();
    $db->prepare('UPDATE pkm_queue SET live = ? WHERE player = ?')->execute([$live, (int)$o['player']]);
    $db->prepare('DELETE FROM pkm_queue WHERE player = ?')->execute([$pid]);
    $db->commit();
    return ['matched' => true, 'id' => $live, 'role' => 'guest', 'host' => $o['name']];
}

/** Returns null when the action isn't one of these. */
function pkm_handle_extra(PDO $db, array $cfg, string $a, array $in, array $me): ?array
{
    $now = time();
    $pid = (int)$me['id'];
    switch ($a) {
        // ---------- Quick match ----------
        case 'queue_join': {
            $team = [];
            foreach (array_slice(is_array($in['team'] ?? null) ? $in['team'] : [], 0, 6) as $m) $team[] = pkm_clean_mon($m);
            if (!$team) throw new PkmError('Bring at least one Pokémon.');
            $rating = pkm_rating($db, $pid)['rating'];
            $m = pkm_queue_try($db, $pid, $me, $team, $rating);
            if ($m) return $m;
            $db->prepare('DELETE FROM pkm_queue WHERE player = ?')->execute([$pid]);
            $db->prepare('INSERT INTO pkm_queue (player, name, team, rating, live, created) VALUES (?, ?, ?, ?, NULL, ?)')->execute([$pid, $me['name'], json_encode($team), $rating, $now]);
            return ['matched' => false, 'waiting' => pkm_count($db, 'SELECT COUNT(*) FROM pkm_queue WHERE live IS NULL AND created > ?', [$now - 120])];
        }
        case 'queue_status': {
            $st = $db->prepare('SELECT live, created FROM pkm_queue WHERE player = ?');
            $st->execute([$pid]);
            $q = $st->fetch();
            if (!$q) return ['matched' => false, 'queued' => false];
            if ($q['live']) {
                $db->prepare('DELETE FROM pkm_queue WHERE player = ?')->execute([$pid]);
                return ['matched' => true, 'id' => (int)$q['live'], 'role' => 'host'];
            }
            $db->prepare('UPDATE pkm_queue SET created = ? WHERE player = ?')->execute([$now, $pid]); // still here
            return ['matched' => false, 'queued' => true, 'waiting' => pkm_count($db, 'SELECT COUNT(*) FROM pkm_queue WHERE live IS NULL AND created > ?', [$now - 120])];
        }
        case 'queue_leave':
            $db->prepare('DELETE FROM pkm_queue WHERE player = ? AND live IS NULL')->execute([$pid]);
            return [];

        // ---------- Guild chat, shop and ranks ----------
        case 'guild_chat_post': {
            $g = pkm_guild_of($db, $pid);
            if (!$g) throw new PkmError('Join a guild first.');
            $msg = (int)($in['msg'] ?? -1);
            if ($msg < 0 || $msg >= 20) throw new PkmError('Pick a message.');
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_guild_chat WHERE player = ? AND created > ?', [$pid, $now - 5]) > 0) throw new PkmError('Wait a moment between messages.');
            $sp = pkm_slug($in['sp'] ?? '');
            $db->prepare('INSERT INTO pkm_guild_chat (guild, player, msg, sp, created) VALUES (?, ?, ?, ?, ?)')->execute([(int)$g['id'], $pid, $msg, $sp === '' ? null : $sp, $now]);
            return [];
        }
        case 'guild_chat_list': {
            $g = pkm_guild_of($db, $pid);
            if (!$g) return ['chat' => []];
            $st = $db->prepare('SELECT c.id, c.player, c.msg, c.sp, c.created, p.name, m.role FROM pkm_guild_chat c JOIN pkm_players p ON p.id = c.player LEFT JOIN pkm_guild_members m ON m.player = c.player WHERE c.guild = ? ORDER BY c.id DESC LIMIT 40');
            $st->execute([(int)$g['id']]);
            $rows = [];
            foreach (array_reverse($st->fetchAll()) as $r) $rows[] = ['id' => (int)$r['id'], 'pid' => (int)$r['player'], 'name' => $r['name'], 'role' => $r['role'] ?: '', 'msg' => (int)$r['msg'], 'sp' => $r['sp'], 'created' => (int)$r['created'], 'me' => (int)$r['player'] === $pid];
            return ['chat' => $rows];
        }
        case 'guild_me': {
            $st = $db->prepare('SELECT role, points FROM pkm_guild_members WHERE player = ?');
            $st->execute([$pid]);
            $r = $st->fetch();
            $shop = [];
            foreach (PKM_GUILD_SHOP as $k => $v) $shop[] = ['id' => $k, 'label' => $v[1] . ' x ' . $v[2], 'cost' => $v[3]];
            return ['role' => $r ? $r['role'] : null, 'points' => $r ? (int)$r['points'] : 0, 'shop' => $shop];
        }
        case 'guild_shop_buy': {
            $item = PKM_GUILD_SHOP[(string)($in['item'] ?? '')] ?? null;
            if (!$item) throw new PkmError('Unknown item.');
            $up = $db->prepare('UPDATE pkm_guild_members SET points = points - ? WHERE player = ? AND points >= ?');
            $up->execute([$item[3], $pid, $item[3]]);
            if ($up->rowCount() !== 1) throw new PkmError('Not enough guild points.');
            return ['items' => [[$item[0], $item[1], $item[2]]]];
        }
        case 'guild_role': {
            $g = pkm_guild_of($db, $pid);
            if (!$g) throw new PkmError('Join a guild first.');
            $target = (int)($in['target'] ?? 0);
            $do = (string)($in['do'] ?? '');
            $st = $db->prepare('SELECT role FROM pkm_guild_members WHERE player = ? AND guild = ?');
            $st->execute([$pid, (int)$g['id']]);
            $mine = (string)$st->fetchColumn();
            if ((int)$g['owner'] === $pid) $mine = 'leader';
            $st->execute([$target, (int)$g['id']]);
            $theirs = $st->fetchColumn();
            if ($theirs === false || $target === $pid) throw new PkmError('That trainer is not in your guild.');
            if ((int)$g['owner'] === $target) throw new PkmError("You can't change the leader.");
            if ($do === 'promote' || $do === 'demote') {
                if ($mine !== 'leader') throw new PkmError('Only the leader can change ranks.');
                $db->prepare('UPDATE pkm_guild_members SET role = ? WHERE player = ?')->execute([$do === 'promote' ? 'officer' : 'member', $target]);
                return [];
            }
            if ($do === 'kick') {
                if (!in_array($mine, ['leader', 'officer'], true) || ($mine === 'officer' && $theirs !== 'member')) throw new PkmError('You can\'t remove that trainer.');
                $db->prepare('DELETE FROM pkm_guild_members WHERE player = ?')->execute([$target]);
                return [];
            }
            throw new PkmError('Unknown action.');
        }

        // ---------- Season leaderboard rewards ----------
        case 'season_claim': {
            $season = (string)($in['season'] ?? '');
            if (!preg_match('/^\d{4}-\d{2}$/', $season) || $season >= date('Y-m')) throw new PkmError('That season hasn\'t ended yet.');
            $st = $db->prepare('SELECT score, updated FROM pkm_scores WHERE player = ? AND board = ?');
            $st->execute([$pid, "season-$season"]);
            $mine = $st->fetch();
            if (!$mine) throw new PkmError('You had no season points that season.');
            try {
                $db->prepare('INSERT INTO pkm_season_claims (season, player) VALUES (?, ?)')->execute([$season, $pid]);
            } catch (PDOException $e) {
                throw new PkmError('You already collected this season\'s prize.');
            }
            $rank = 1 + pkm_count($db, 'SELECT COUNT(*) FROM pkm_scores s JOIN pkm_players p ON p.id = s.player WHERE s.board = ? AND p.banned = 0 AND (s.score > ? OR (s.score = ? AND s.updated < ?))', ["season-$season", (int)$mine['score'], (int)$mine['score'], (int)$mine['updated']]);
            $coins = $rank === 1 ? 20000 : ($rank <= 3 ? 10000 : ($rank <= 10 ? 5000 : ($rank <= 50 ? 2000 : 500)));
            $items = $rank <= 10 ? [['pkm_master_balls', 1, 'Master Ball']] : [];
            return ['rank' => $rank, 'coins' => $coins, 'items' => $items];
        }

        // ---------- GTS: wish list matches, offers you can fill, trade history ----------
        case 'trade_match': {
            $clean = static function ($list) { $o = []; foreach (array_slice(is_array($list) ? $list : [], 0, 300) as $n) { $n = pkm_slug($n); if ($n !== '') $o[$n] = 1; } return array_keys($o); };
            $have = $clean($in['have'] ?? []);
            $wish = array_slice($clean($in['wish'] ?? []), 0, 20);
            $rows = static function (PDO $db, string $where, array $args) {
                $st = $db->prepare("SELECT t.id, t.mon, t.want, t.created, p.name, p.badges FROM pkm_trades t JOIN pkm_players p ON p.id = t.owner WHERE t.status = 'open' AND p.banned = 0 AND $where ORDER BY t.id DESC LIMIT 40");
                $st->execute($args);
                return array_map(static fn($r) => ['id' => (int)$r['id'], 'mon' => pkm_mon_out($r['mon']), 'want' => $r['want'], 'owner' => $r['name'], 'badges' => pkm_badges_out($r['badges']), 'created' => (int)$r['created']], $st->fetchAll());
            };
            $fill = $have ? $rows($db, 't.owner <> ? AND t.want IN (' . implode(',', array_fill(0, count($have), '?')) . ')', array_merge([$pid], $have)) : [];
            $wishRows = [];
            foreach ($wish as $w) $wishRows = array_merge($wishRows, $rows($db, 't.owner <> ? AND t.mon LIKE ?', [$pid, '%"s":"' . $w . '"%']));
            return ['fill' => $fill, 'wish' => array_slice($wishRows, 0, 40)];
        }
        case 'trade_history': {
            $st = $db->prepare('SELECT kind, gave, got, partner, created FROM pkm_trade_log WHERE player = ? ORDER BY id DESC LIMIT 50');
            $st->execute([$pid]);
            return ['history' => array_map(static fn($r) => ['kind' => $r['kind'], 'gave' => pkm_mon_out($r['gave']), 'got' => pkm_mon_out($r['got']), 'partner' => $r['partner'], 'created' => (int)$r['created']], $st->fetchAll())];
        }

        // ---------- Server-checked Battle Frontier progress ----------
        case 'frontier_progress': {
            $fac = (string)($in['facility'] ?? '');
            if (!in_array($fac, ['factory', 'arcade', 'pike', 'hall', 'castle'], true)) throw new PkmError('Unknown facility.');
            $n = max(0, min(1000, (int)($in['n'] ?? 0)));
            $min = (int)($cfg['tower_min_seconds'] ?? 15);
            $st = $db->prepare('SELECT last_n, streak, last_t FROM pkm_front WHERE player = ? AND facility = ?');
            $st->execute([$pid, $fac]);
            $r = $st->fetch() ?: ['last_n' => 0, 'streak' => 0, 'last_t' => 0];
            $counted = false;
            $streak = (int)$r['streak'];
            if ($n === (int)$r['last_n'] + 1 && $now - (int)$r['last_t'] >= $min) { $streak++; $counted = true; }
            elseif ($n === 1 && $now - (int)$r['last_t'] >= $min) { $streak = 1; $counted = true; }
            // anything else (a gap, or too fast) just re-syncs the count without credit
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_front WHERE player = ? AND facility = ?', [$pid, $fac])) $db->prepare('UPDATE pkm_front SET last_n = ?, streak = ?, last_t = ? WHERE player = ? AND facility = ?')->execute([$n, $streak, $now, $pid, $fac]);
            else $db->prepare('INSERT INTO pkm_front (player, facility, last_n, streak, last_t) VALUES (?, ?, ?, ?, ?)')->execute([$pid, $fac, $n, $streak, $now]);
            if ($counted) {
                $board = "front-$fac";
                $o = $db->prepare('SELECT score FROM pkm_scores WHERE player = ? AND board = ?');
                $o->execute([$pid, $board]);
                $old = $o->fetchColumn();
                if ($old === false) $db->prepare('INSERT INTO pkm_scores (player, board, score, updated) VALUES (?, ?, ?, ?)')->execute([$pid, $board, $streak, $now]);
                elseif ($streak > (int)$old) $db->prepare('UPDATE pkm_scores SET score = ?, updated = ? WHERE player = ? AND board = ?')->execute([$streak, $now, $pid, $board]);
            }
            return ['counted' => $counted, 'streak' => $streak];
        }

        // ---------- Profile likes ----------
        case 'profile_like': {
            $code = preg_replace('/\D/', '', (string)($in['code'] ?? '')) ?? '';
            $st = $db->prepare('SELECT id FROM pkm_players WHERE friend_code = ? AND public_profile = 1 AND banned = 0');
            $st->execute([$code]);
            $t = (int)$st->fetchColumn();
            if (!$t) throw new PkmError('That profile is private or gone.');
            if ($t === $pid) throw new PkmError("You can't like your own profile.");
            $sql = pkm_is_mysql($db) ? 'INSERT IGNORE INTO pkm_likes (player, target, created) VALUES (?, ?, ?)' : 'INSERT OR IGNORE INTO pkm_likes (player, target, created) VALUES (?, ?, ?)';
            $db->prepare($sql)->execute([$pid, $t, $now]);
            return ['likes' => pkm_count($db, 'SELECT COUNT(*) FROM pkm_likes WHERE target = ?', [$t])];
        }

        // ---------- Who liked my profile ----------
        case 'profile_likes': {
            $st = $db->prepare('SELECT p.name, p.badges, l.created FROM pkm_likes l JOIN pkm_players p ON p.id = l.player WHERE l.target = ? AND p.banned = 0 ORDER BY l.created DESC LIMIT 50');
            $st->execute([$pid]);
            $rows = array_map(static fn($r) => ['name' => $r['name'], 'badges' => pkm_badges_out($r['badges']), 'created' => (int)$r['created']], $st->fetchAll());
            return ['likes' => pkm_count($db, 'SELECT COUNT(*) FROM pkm_likes WHERE target = ?', [$pid]), 'who' => $rows];
        }

        // ---------- Community catch goal ----------
        case 'community': {
            $c = pkm_community($db, $cfg);
            $st = $db->prepare('SELECT n, day, today, claimed FROM pkm_community WHERE event = ? AND player = ?');
            $st->execute([$c['id'], $pid]);
            $m = $st->fetch() ?: ['n' => 0, 'day' => '', 'today' => 0, 'claimed' => 0];
            $c['total'] = pkm_count($db, 'SELECT COALESCE(SUM(n), 0) FROM pkm_community WHERE event = ?', [$c['id']]);
            $c['mine'] = (int)$m['n'];
            $c['claimed'] = (int)$m['claimed'] === 1;
            $c['players'] = pkm_count($db, 'SELECT COUNT(*) FROM pkm_community WHERE event = ?', [$c['id']]);
            return ['community' => $c];
        }
        case 'community_catch': {
            $c = pkm_community($db, $cfg);
            if ((string)($in['id'] ?? '') !== $c['id'] || pkm_slug($in['species'] ?? '') !== $c['species']) throw new PkmError('That catch is not part of the goal.');
            $day = date('Y-m-d');
            $st = $db->prepare('SELECT today, day FROM pkm_community WHERE event = ? AND player = ?');
            $st->execute([$c['id'], $pid]);
            $m = $st->fetch();
            $today = $m && $m['day'] === $day ? (int)$m['today'] : 0;
            if ($today >= 30) throw new PkmError('You already added 30 catches today. Thanks!');
            if ($m) $db->prepare('UPDATE pkm_community SET n = n + 1, today = ?, day = ? WHERE event = ? AND player = ?')->execute([$today + 1, $day, $c['id'], $pid]);
            else $db->prepare('INSERT INTO pkm_community (event, player, n, day, today, claimed) VALUES (?, ?, 1, ?, 1, 0)')->execute([$c['id'], $pid, $day]);
            return ['total' => pkm_count($db, 'SELECT COALESCE(SUM(n), 0) FROM pkm_community WHERE event = ?', [$c['id']]), 'goal' => (int)$c['goal']];
        }
        case 'community_claim': {
            $c = pkm_community($db, $cfg);
            if (pkm_count($db, 'SELECT COALESCE(SUM(n), 0) FROM pkm_community WHERE event = ?', [$c['id']]) < (int)$c['goal']) throw new PkmError('The community goal isn\'t reached yet.');
            $up = $db->prepare('UPDATE pkm_community SET claimed = 1 WHERE event = ? AND player = ? AND claimed = 0 AND n > 0');
            $up->execute([$c['id'], $pid]);
            if ($up->rowCount() !== 1) throw new PkmError('Nothing to collect (catch one first).');
            $mon = pkm_clean_mon(['s' => $c['species'], 'l' => (int)($c['level'] ?? 25), 'i' => 31, 'm' => [$c['move']], 'x' => 0]);
            return ['mon' => $mon, 'move' => $c['move'], 'coins' => 2000];
        }
    }
    return null;
}

/** Best-of-3: called when a live game ends. Returns the series score; resets the lobby for the next game. */
function pkm_live_series(PDO $db, int $liveId, string $winner): ?array
{
    $st = $db->prepare('SELECT bo, wins_host, wins_guest, game FROM pkm_live WHERE id = ?');
    $st->execute([$liveId]);
    $r = $st->fetch();
    if (!$r || (int)$r['bo'] < 3) return null;
    $wh = (int)$r['wins_host'] + ($winner === 'host' ? 1 : 0);
    $wg = (int)$r['wins_guest'] + ($winner === 'guest' ? 1 : 0);
    $done = $wh >= 2 || $wg >= 2;
    if ($done) {
        $db->prepare('UPDATE pkm_live SET wins_host = ?, wins_guest = ? WHERE id = ?')->execute([$wh, $wg, $liveId]);
    } else {
        $db->prepare("UPDATE pkm_live SET wins_host = ?, wins_guest = ?, game = game + 1, status = 'live', state = NULL, guest_move = NULL, turn = 0, updated = ? WHERE id = ?")->execute([$wh, $wg, time(), $liveId]);
    }
    return ['host' => $wh, 'guest' => $wg, 'game' => (int)$r['game'] + ($done ? 0 : 1), 'done' => $done, 'winner' => $done ? ($wh > $wg ? 'host' : 'guest') : null];
}
