<?php
// Pokémon Battle (Full Edition) online server: GTS trades, Pokémon Home box and Wonder Trade.
// Every request is one POST with a JSON body to index.php?a=<action>. Responses are JSON: {"ok":true,...} or {"ok":false,"error":"..."}.
declare(strict_types=1);

const PKM_API_VERSION = 5;
const PKM_SCHEMA = 5;
const PKM_MAX_BODY = 32768;
require __DIR__ . '/social.php';
require __DIR__ . '/more.php';
require __DIR__ . '/extra.php';
require __DIR__ . '/safety.php';
require __DIR__ . '/coop.php';

final class PkmError extends Exception
{
    public int $http;
    public function __construct(string $msg, int $http = 400)
    {
        parent::__construct($msg);
        $this->http = $http;
    }
}

function pkm_out(array $data, int $http = 200): void
{
    http_response_code($http);
    header('Content-Type: application/json; charset=utf-8');
    header('Cache-Control: no-store');
    header('X-Content-Type-Options: nosniff');
    header('Referrer-Policy: no-referrer');
    echo json_encode($data, JSON_UNESCAPED_SLASHES | JSON_UNESCAPED_UNICODE);
}

function pkm_config(): array
{
    $f = __DIR__ . '/config.php';
    if (!is_file($f)) throw new PkmError('The server is not set up yet (config.php is missing).', 503);
    $c = require $f;
    if (!is_array($c) || empty($c['dsn'])) throw new PkmError('config.php is not filled in.', 503);
    return $c + [
        'user' => null, 'pass' => null, 'allow_register' => true, 'max_home' => 60, 'max_open_trades' => 5,
        'starter_ip_lock' => true, 'max_wonder_waiting' => 3, 'rate_per_minute' => 90, 'register_per_hour' => 5, 'expire_days' => 30,
        // 4.7 trade safety and co-op
        'trade_min_age_hours' => 24, 'max_trades_per_day' => 25, 'max_accounts_per_ip' => 6, 'block_same_ip_trades' => false, 'max_pending_offers' => 3,
        'dungeon_always_open' => false, 'coop_min_step_seconds' => 3, 'coop_min_fight_seconds' => 2,
    ];
}

function pkm_db(array $cfg): PDO
{
    $db = new PDO($cfg['dsn'], $cfg['user'], $cfg['pass'], [
        PDO::ATTR_ERRMODE => PDO::ERRMODE_EXCEPTION,
        PDO::ATTR_DEFAULT_FETCH_MODE => PDO::FETCH_ASSOC,
        PDO::ATTR_EMULATE_PREPARES => false,
    ]);
    pkm_install($db);
    return $db;
}

function pkm_is_mysql(PDO $db): bool
{
    return $db->getAttribute(PDO::ATTR_DRIVER_NAME) === 'mysql';
}

/** Creates the tables the first time (same as schema.sql), so the API works even if nobody imported the schema. */
function pkm_install(PDO $db): void
{
    try {
        $db->query('SELECT 1 FROM pkm_players LIMIT 1');
        pkm_migrate($db);
        return;
    } catch (PDOException $e) {
        // tables are missing: create them below
    }
    $my = pkm_is_mysql($db);
    $id = $my ? 'INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY' : 'INTEGER PRIMARY KEY AUTOINCREMENT';
    $end = $my ? ' ENGINE=InnoDB DEFAULT CHARSET=utf8mb4' : '';
    $sql = [
        "CREATE TABLE IF NOT EXISTS pkm_players (id $id, sec_hash CHAR(64) NOT NULL, name VARCHAR(16) NOT NULL, created INT NOT NULL, last_seen INT NOT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_trades (id $id, owner INT NOT NULL, mon TEXT NOT NULL, want VARCHAR(40) NULL, status VARCHAR(10) NOT NULL DEFAULT 'open', taker INT NULL, taker_name VARCHAR(16) NULL, taker_mon TEXT NULL, claimed TINYINT NOT NULL DEFAULT 0, created INT NOT NULL, done_at INT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_home (id $id, owner INT NOT NULL, mon TEXT NOT NULL, created INT NOT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_wonder (id $id, owner INT NOT NULL, mon TEXT NOT NULL, created INT NOT NULL, matched TINYINT NOT NULL DEFAULT 0, result_mon TEXT NULL, result_from VARCHAR(16) NULL, claimed TINYINT NOT NULL DEFAULT 0)$end",
        "CREATE TABLE IF NOT EXISTS pkm_rate (k VARCHAR(100) NOT NULL PRIMARY KEY, n INT NOT NULL, t INT NOT NULL)$end",
        'CREATE INDEX idx_trades_status ON pkm_trades (status, created)',
        'CREATE INDEX idx_trades_owner ON pkm_trades (owner)',
        'CREATE INDEX idx_home_owner ON pkm_home (owner)',
        'CREATE INDEX idx_wonder_match ON pkm_wonder (matched, created)',
        'CREATE INDEX idx_wonder_owner ON pkm_wonder (owner)',
    ];
    foreach ($sql as $q) {
        try { $db->exec($q); } catch (PDOException $e) { if (strpos($q, 'CREATE INDEX') !== 0) throw $e; }
    }
    pkm_migrate($db);
}

/** Brings an older database up to date (adds the 4.3 tables and columns). Safe to run on every request. */
function pkm_migrate(PDO $db): void
{
    $my = pkm_is_mysql($db);
    $end = $my ? ' ENGINE=InnoDB DEFAULT CHARSET=utf8mb4' : '';
    $id = $my ? 'INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY' : 'INTEGER PRIMARY KEY AUTOINCREMENT';
    $db->exec("CREATE TABLE IF NOT EXISTS pkm_meta (k VARCHAR(40) NOT NULL PRIMARY KEY, v VARCHAR(255) NOT NULL)$end");
    $st = $db->prepare('SELECT v FROM pkm_meta WHERE k = ?');
    $st->execute(['schema']);
    $v = (int)($st->fetchColumn() ?: 1);
    if ($v >= PKM_SCHEMA) return;
    $steps = [
        'ALTER TABLE pkm_players ADD COLUMN banned TINYINT NOT NULL DEFAULT 0',
        'ALTER TABLE pkm_players ADD COLUMN friend_code VARCHAR(12) NULL',
        'ALTER TABLE pkm_players ADD COLUMN badges VARCHAR(200) NULL',
        "CREATE TABLE IF NOT EXISTS pkm_live (id $id, code VARCHAR(8) NOT NULL, host INT NOT NULL, host_name VARCHAR(16) NOT NULL, host_team TEXT NOT NULL, guest INT NULL, guest_name VARCHAR(16) NULL, guest_team TEXT NULL, guest_move TEXT NULL, state TEXT NULL, status VARCHAR(8) NOT NULL, turn INT NOT NULL DEFAULT 0, created INT NOT NULL, updated INT NOT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_scores (player INT NOT NULL, board VARCHAR(20) NOT NULL, score INT NOT NULL, updated INT NOT NULL, PRIMARY KEY (player, board))$end",
        "CREATE TABLE IF NOT EXISTS pkm_events (id $id, kind VARCHAR(10) NOT NULL, title VARCHAR(80) NOT NULL, data TEXT NOT NULL, starts INT NOT NULL, ends INT NOT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_raid_hits (event VARCHAR(30) NOT NULL, player INT NOT NULL, dmg BIGINT NOT NULL DEFAULT 0, hits INT NOT NULL DEFAULT 0, day VARCHAR(10) NOT NULL, claimed TINYINT NOT NULL DEFAULT 0, PRIMARY KEY (event, player))$end",
        "CREATE TABLE IF NOT EXISTS pkm_gift_claims (event VARCHAR(30) NOT NULL, player INT NOT NULL, PRIMARY KEY (event, player))$end",
        "CREATE TABLE IF NOT EXISTS pkm_friends (a INT NOT NULL, b INT NOT NULL, created INT NOT NULL, PRIMARY KEY (a, b))$end",
        "CREATE TABLE IF NOT EXISTS pkm_fgifts (id $id, sender INT NOT NULL, receiver INT NOT NULL, kind VARCHAR(8) NOT NULL, payload TEXT NOT NULL, created INT NOT NULL, claimed TINYINT NOT NULL DEFAULT 0)$end",
        "CREATE TABLE IF NOT EXISTS pkm_replays (id VARCHAR(12) NOT NULL PRIMARY KEY, owner INT NOT NULL, title VARCHAR(80) NOT NULL, result VARCHAR(20) NOT NULL, body MEDIUMTEXT NOT NULL, created INT NOT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_contest (week VARCHAR(10) NOT NULL, cat VARCHAR(10) NOT NULL, player INT NOT NULL, mon TEXT NOT NULL, score INT NOT NULL, created INT NOT NULL, PRIMARY KEY (week, cat, player))$end",
        "CREATE TABLE IF NOT EXISTS pkm_contest_claims (week VARCHAR(10) NOT NULL, cat VARCHAR(10) NOT NULL, player INT NOT NULL, PRIMARY KEY (week, cat, player))$end",
        'CREATE INDEX idx_live_code ON pkm_live (code, status)',
        'CREATE INDEX idx_scores_board ON pkm_scores (board, score)',
        'CREATE INDEX idx_fgifts_to ON pkm_fgifts (receiver, claimed)',
        'CREATE INDEX idx_players_fc ON pkm_players (friend_code)',
    ];
    $steps = array_merge($steps, pkm_steps3($my, $end, $id), pkm_steps4($my, $end, $id), pkm_steps5($my, $end, $id));
    foreach ($steps as $q) {
        try { $db->exec($my ? $q : str_replace('MEDIUMTEXT', 'TEXT', $q)); } catch (PDOException $e) { /* column or index already there */ }
    }
    if ($my) $db->prepare('INSERT INTO pkm_meta (k, v) VALUES (?, ?) ON DUPLICATE KEY UPDATE v = VALUES(v)')->execute(['schema', (string)PKM_SCHEMA]);
    else $db->prepare('INSERT INTO pkm_meta (k, v) VALUES (?, ?) ON CONFLICT(k) DO UPDATE SET v = excluded.v')->execute(['schema', (string)PKM_SCHEMA]);
}

function pkm_ip_key(): string
{
    return hash('sha256', ($_SERVER['REMOTE_ADDR'] ?? '0') . '|pkm');
}

/** Simple fixed-window rate limit. Throws when the caller is over the limit. */
function pkm_rate(PDO $db, string $bucket, int $limit, int $window): void
{
    $now = time();
    $k = substr($bucket . ':' . pkm_ip_key() . ':' . intdiv($now, $window), 0, 100);
    if (pkm_is_mysql($db)) {
        $db->prepare('INSERT INTO pkm_rate (k, n, t) VALUES (?, 1, ?) ON DUPLICATE KEY UPDATE n = n + 1')->execute([$k, $now]);
    } else {
        $db->prepare('INSERT INTO pkm_rate (k, n, t) VALUES (?, 1, ?) ON CONFLICT(k) DO UPDATE SET n = n + 1')->execute([$k, $now]);
    }
    $st = $db->prepare('SELECT n FROM pkm_rate WHERE k = ?');
    $st->execute([$k]);
    if ((int)$st->fetchColumn() > $limit) throw new PkmError('Too many requests. Wait a minute and try again.', 429);
    if (random_int(1, 200) === 1) $db->prepare('DELETE FROM pkm_rate WHERE t < ?')->execute([$now - 7200]);
}

function pkm_clean_name($n): string
{
    $n = preg_replace('/[^\p{L}\p{N} _.\-]/u', '', (string)$n) ?? '';
    $n = trim(mb_substr($n, 0, 16));
    return $n === '' ? 'Trainer' : $n;
}

function pkm_slug($s, int $max = 40): string
{
    $s = strtolower((string)$s);
    return preg_match('/^[a-z0-9][a-z0-9\-]{0,' . ($max - 1) . '}$/', $s) ? $s : '';
}

/** Checks a shared Pokémon ({s,l,i,n,a,m,x}) and returns a clean copy. Held items never travel through the server. */
function pkm_clean_mon($m): array
{
    if (!is_array($m)) throw new PkmError('Missing Pokémon.');
    $s = pkm_slug($m['s'] ?? '');
    if ($s === '') throw new PkmError('That Pokémon is not valid.');
    $moves = [];
    foreach (array_slice(is_array($m['m'] ?? null) ? $m['m'] : [], 0, 4) as $mv) {
        $mv = pkm_slug($mv);
        if ($mv !== '') $moves[] = $mv;
    }
    $g = (string)($m['g'] ?? '');
    return [
        's' => $s,
        'l' => max(1, min(100, (int)($m['l'] ?? 1))),
        'i' => max(0, min(31, (int)($m['i'] ?? 0))),
        'n' => pkm_slug($m['n'] ?? '', 20),
        'a' => pkm_slug($m['a'] ?? ''),
        'm' => $moves,
        'h' => '',
        'x' => empty($m['x']) ? 0 : 1,
        'g' => in_array($g, ['male', 'female', 'none'], true) ? $g : '',
    ];
}

function pkm_mon_out(?string $json): ?array
{
    if ($json === null) return null;
    $m = json_decode($json, true);
    return is_array($m) ? $m : null;
}

/** Returns the signed-in player row or throws. */
function pkm_auth(PDO $db, array $in): array
{
    $pid = (int)($in['pid'] ?? 0);
    $sec = (string)($in['sec'] ?? '');
    if ($pid <= 0 || !preg_match('/^[a-f0-9]{64}$/', $sec)) throw new PkmError('Sign in first.', 401);
    $st = $db->prepare('SELECT id, name, sec_hash, banned, banned_until, created FROM pkm_players WHERE id = ?');
    $st->execute([$pid]);
    $p = $st->fetch();
    if (!$p || !hash_equals($p['sec_hash'], hash('sha256', $sec))) throw new PkmError('Your online account was not found. Make a new one in the game.', 401);
    if ((int)$p['banned'] === 1) throw new PkmError('This online account has been banned.', 403);
    if ((int)($p['banned_until'] ?? 0) > time()) throw new PkmError('This online account is suspended until ' . date('M j, H:i', (int)$p['banned_until']) . '.', 403);
    $db->prepare('UPDATE pkm_players SET last_seen = ? WHERE id = ?')->execute([time(), $pid]);
    pkm_mark_daily($db, $pid);
    return $p;
}

function pkm_lock(PDO $db): string
{
    return pkm_is_mysql($db) ? ' FOR UPDATE' : '';
}

function pkm_count(PDO $db, string $sql, array $args): int
{
    $st = $db->prepare($sql);
    $st->execute($args);
    return (int)$st->fetchColumn();
}

const PKM_STARTERS = [
    'bulbasaur', 'charmander', 'squirtle', 'chikorita', 'cyndaquil', 'totodile', 'treecko', 'torchic', 'mudkip',
    'turtwig', 'chimchar', 'piplup', 'snivy', 'tepig', 'oshawott', 'chespin', 'fennekin', 'froakie',
    'rowlet', 'litten', 'popplio', 'grookey', 'scorbunny', 'sobble', 'sprigatito', 'fuecoco', 'quaxly',
];

/** Stored in pkm_meta as "a,b,c|chosen" under a key made from the visitor's hashed IP. Returns [trio, chosen]. */
function pkm_starter_row(PDO $db): array
{
    $st = $db->prepare('SELECT v FROM pkm_meta WHERE k = ?');
    $st->execute([pkm_starter_key()]);
    $v = $st->fetchColumn();
    if (!is_string($v) || $v === '') return [null, ''];
    $p = explode('|', $v, 2);
    return [explode(',', $p[0]), $p[1] ?? ''];
}

function pkm_starter_key(): string
{
    return 'st_' . substr(pkm_ip_key(), 0, 37);
}

function pkm_starter_save(PDO $db, array $trio, string $chosen): void
{
    $v = implode(',', $trio) . '|' . $chosen;
    if (pkm_is_mysql($db)) $db->prepare('INSERT INTO pkm_meta (k, v) VALUES (?, ?) ON DUPLICATE KEY UPDATE v = VALUES(v)')->execute([pkm_starter_key(), $v]);
    else $db->prepare('INSERT INTO pkm_meta (k, v) VALUES (?, ?) ON CONFLICT(k) DO UPDATE SET v = excluded.v')->execute([pkm_starter_key(), $v]);
}

/** The 3 random starters offered to this visitor. With starter_ip_lock on, the same visitor always gets the same three. */
function pkm_starter_get(PDO $db, array $cfg): array
{
    if (empty($cfg['starter_ip_lock'])) {
        $pool = PKM_STARTERS; shuffle($pool);
        return ['trio' => array_slice($pool, 0, 3), 'chosen' => ''];
    }
    [$trio, $chosen] = pkm_starter_row($db);
    $ok = is_array($trio) && count($trio) === 3 && count(array_diff($trio, PKM_STARTERS)) === 0;
    if (!$ok) {
        $pool = PKM_STARTERS; shuffle($pool);
        $trio = array_slice($pool, 0, 3);
        $chosen = '';
        pkm_starter_save($db, $trio, $chosen);
    }
    return ['trio' => $trio, 'chosen' => in_array($chosen, $trio, true) ? $chosen : ''];
}

/** Records the starter this visitor picked. Once set it can't be changed. */
function pkm_starter_pick(PDO $db, array $cfg, string $species): array
{
    if (empty($cfg['starter_ip_lock'])) return ['chosen' => $species];
    $species = preg_replace('/[^a-z]/', '', strtolower($species)) ?? '';
    [$trio, $chosen] = pkm_starter_row($db);
    if (!is_array($trio)) throw new PkmError('Roll your starters first.', 400);
    if ($chosen !== '') return ['chosen' => $chosen];
    if (!in_array($species, $trio, true)) throw new PkmError('That starter was not offered.', 400);
    pkm_starter_save($db, $trio, $species);
    return ['chosen' => $species];
}

function pkm_handle(PDO $db, array $cfg, string $a, array $in): array
{
    $now = time();
    switch ($a) {
        case 'hello':
            return ['name' => 'Pokémon Battle server', 'version' => PKM_API_VERSION, 'time' => $now];

        case 'starter_get':
            return pkm_starter_get($db, $cfg);

        case 'starter_pick':
            return pkm_starter_pick($db, $cfg, (string)($in['species'] ?? ''));

        case 'replay_get':
            return pkm_replay_get($db, (string)($in['id'] ?? ''));

        case 'register':
            if (!$cfg['allow_register']) throw new PkmError('New accounts are closed right now.', 403);
            pkm_rate($db, 'reg', (int)$cfg['register_per_hour'], 3600);
            $maxIp = (int)$cfg['max_accounts_per_ip'];
            if ($maxIp > 0 && pkm_count($db, 'SELECT COUNT(*) FROM pkm_players WHERE reg_ip = ?', [pkm_reg_ip()]) >= $maxIp) throw new PkmError('Too many accounts were made from this connection. Use your link code to sign in to your existing account instead.', 429);
            $sec = bin2hex(random_bytes(32));
            $name = pkm_clean_name($in['name'] ?? '');
            try { pkm_check_name($db, $name); } catch (PkmError $e) { $name = 'Trainer' . random_int(100, 999); }
            $db->prepare('INSERT INTO pkm_players (sec_hash, name, created, last_seen, reg_ip) VALUES (?, ?, ?, ?, ?)')->execute([hash('sha256', $sec), $name, $now, $now, pkm_reg_ip()]);
            return ['pid' => (int)$db->lastInsertId(), 'sec' => $sec, 'name' => $name];
    }

    $me = pkm_auth($db, $in);
    $pid = (int)$me['id'];
    switch ($a) {
        case 'me':
            return ['pid' => $pid, 'name' => $me['name'], 'friendCode' => pkm_friend_code($db, $pid)];

        case 'rename':
            $name = pkm_check_name($db, pkm_clean_name($in['name'] ?? ''));
            $db->prepare('UPDATE pkm_players SET name = ? WHERE id = ?')->execute([$name, $pid]);
            return ['name' => $name];

        // ---------- GTS trades ----------
        case 'trade_list': {
            $want = pkm_slug($in['species'] ?? '');
            $sql = 'SELECT t.id, t.mon, t.want, t.created, p.name AS owner_name, p.badges FROM pkm_trades t JOIN pkm_players p ON p.id = t.owner WHERE t.status = ? AND t.owner <> ? AND t.created > ? AND p.banned = 0';
            $args = ['open', $pid, $now - 86400 * (int)$cfg['expire_days']];
            if ($want !== '') { $sql .= ' AND t.mon LIKE ?'; $args[] = '%"s":"' . $want . '"%'; }
            $st = $db->prepare($sql . ' ORDER BY t.id DESC LIMIT 40');
            $st->execute($args);
            $rows = [];
            foreach ($st->fetchAll() as $r) $rows[] = ['id' => (int)$r['id'], 'mon' => pkm_mon_out($r['mon']), 'want' => $r['want'], 'owner' => $r['owner_name'], 'badges' => pkm_badges_out($r['badges']), 'created' => (int)$r['created']];
            return ['trades' => $rows];
        }
        case 'trade_create': {
            pkm_trade_gate($db, $cfg, $me);
            $mon = pkm_clean_mon($in['mon'] ?? null);
            $want = pkm_slug($in['want'] ?? '');
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_trades WHERE owner = ? AND status = ?', [$pid, 'open']) >= (int)$cfg['max_open_trades']) throw new PkmError('You already have the most open offers allowed. Cancel one first.');
            $db->prepare('INSERT INTO pkm_trades (owner, mon, want, status, created) VALUES (?, ?, ?, ?, ?)')->execute([$pid, json_encode($mon), $want === '' ? null : $want, 'open', $now]);
            return ['id' => (int)$db->lastInsertId()];
        }
        case 'trade_cancel': {
            $db->beginTransaction();
            $st = $db->prepare('SELECT id, mon FROM pkm_trades WHERE id = ? AND owner = ? AND status = ?' . pkm_lock($db));
            $st->execute([(int)($in['id'] ?? 0), $pid, 'open']);
            $r = $st->fetch();
            if (!$r) { $db->rollBack(); throw new PkmError('That offer is gone (someone may have taken it).'); }
            $db->prepare('UPDATE pkm_trades SET status = ? WHERE id = ?')->execute(['cancelled', $r['id']]);
            $db->commit();
            return ['mon' => pkm_mon_out($r['mon'])];
        }
        // 4.7: making an offer for a GTS Pokémon doesn't finish the trade. The owner sees both Pokémon and has to confirm (trade_confirm).
        case 'trade_accept': {
            pkm_trade_gate($db, $cfg, $me);
            $mon = pkm_clean_mon($in['mon'] ?? null);
            if (pkm_count($db, "SELECT COUNT(*) FROM pkm_trades WHERE taker = ? AND status = 'pending'", [$pid]) >= (int)$cfg['max_pending_offers']) throw new PkmError('You already have the most waiting offers allowed. Wait for an answer or take one back.');
            $db->beginTransaction();
            $st = $db->prepare('SELECT id, owner, mon, want FROM pkm_trades WHERE id = ? AND status = ?' . pkm_lock($db));
            $st->execute([(int)($in['id'] ?? 0), 'open']);
            $r = $st->fetch();
            if (!$r) { $db->rollBack(); throw new PkmError('That offer was already taken or cancelled.'); }
            if ((int)$r['owner'] === $pid) { $db->rollBack(); throw new PkmError("That's your own offer."); }
            if ($r['want'] !== null && $r['want'] !== $mon['s']) { $db->rollBack(); throw new PkmError('This trainer wants a ' . $r['want'] . '.'); }
            if (!empty($cfg['block_same_ip_trades']) && pkm_count($db, 'SELECT COUNT(*) FROM pkm_players a JOIN pkm_players b ON a.reg_ip = b.reg_ip WHERE a.id = ? AND b.id = ? AND a.reg_ip IS NOT NULL', [$pid, (int)$r['owner']]) > 0) { $db->rollBack(); throw new PkmError('Trades between accounts made from the same connection are turned off.'); }
            $up = $db->prepare("UPDATE pkm_trades SET status = 'pending', taker = ?, taker_name = ?, taker_mon = ?, pending_at = ? WHERE id = ? AND status = 'open'");
            $up->execute([$pid, $me['name'], json_encode($mon), $now, $r['id']]);
            if ($up->rowCount() !== 1) { $db->rollBack(); throw new PkmError('That offer was just taken.'); }
            $db->commit();
            return ['pending' => true, 'id' => (int)$r['id']];
        }
        case 'trade_mine': {
            pkm_trade_sweep($db);
            $st = $db->prepare("SELECT id, mon, want, status, taker_name, taker_mon, created, done_at FROM pkm_trades WHERE owner = ? AND (status IN ('open', 'pending') OR (status = 'done' AND claimed = 0)) ORDER BY id DESC LIMIT 20");
            $st->execute([$pid]);
            $rows = [];
            foreach ($st->fetchAll() as $r) $rows[] = ['id' => (int)$r['id'], 'mon' => pkm_mon_out($r['mon']), 'want' => $r['want'], 'status' => $r['status'], 'taker' => $r['taker_name'], 'got' => pkm_mon_out($r['taker_mon']), 'created' => (int)$r['created']];
            return ['trades' => $rows];
        }
        case 'trade_claim': {
            $db->beginTransaction();
            $st = $db->prepare('SELECT id, taker_mon, taker_name FROM pkm_trades WHERE id = ? AND owner = ? AND status = ? AND claimed = 0' . pkm_lock($db));
            $st->execute([(int)($in['id'] ?? 0), $pid, 'done']);
            $r = $st->fetch();
            if (!$r) { $db->rollBack(); throw new PkmError('Nothing to collect for that trade.'); }
            $db->prepare('UPDATE pkm_trades SET claimed = 1 WHERE id = ?')->execute([$r['id']]);
            $db->commit();
            return ['mon' => pkm_mon_out($r['taker_mon']), 'from' => $r['taker_name']];
        }

        // ---------- Pokémon Home (your box on the server) ----------
        case 'home_list': {
            $st = $db->prepare('SELECT id, mon, created, from_name FROM pkm_home WHERE owner = ? ORDER BY id DESC');
            $st->execute([$pid]);
            $rows = [];
            foreach ($st->fetchAll() as $r) $rows[] = ['id' => (int)$r['id'], 'mon' => pkm_mon_out($r['mon']), 'created' => (int)$r['created'], 'from' => $r['from_name']];
            return ['home' => $rows, 'max' => (int)$cfg['max_home']];
        }
        case 'home_deposit': {
            $mon = pkm_clean_mon($in['mon'] ?? null);
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_home WHERE owner = ?', [$pid]) >= (int)$cfg['max_home']) throw new PkmError('Your Home box is full.');
            $db->prepare('INSERT INTO pkm_home (owner, mon, created) VALUES (?, ?, ?)')->execute([$pid, json_encode($mon), $now]);
            return ['id' => (int)$db->lastInsertId()];
        }
        case 'home_withdraw': {
            $db->beginTransaction();
            $st = $db->prepare('SELECT id, mon FROM pkm_home WHERE id = ? AND owner = ?' . pkm_lock($db));
            $st->execute([(int)($in['id'] ?? 0), $pid]);
            $r = $st->fetch();
            if (!$r) { $db->rollBack(); throw new PkmError('That Pokémon is not in your Home box.'); }
            $db->prepare('DELETE FROM pkm_home WHERE id = ?')->execute([$r['id']]);
            $db->commit();
            return ['mon' => pkm_mon_out($r['mon'])];
        }

        // ---------- Wonder Trade ----------
        case 'wonder_send': {
            pkm_trade_gate($db, $cfg, $me);
            $mon = pkm_clean_mon($in['mon'] ?? null);
            $db->beginTransaction();
            $st = $db->prepare('SELECT w.id, w.mon, p.name FROM pkm_wonder w JOIN pkm_players p ON p.id = w.owner WHERE w.matched = 0 AND w.owner <> ? AND p.banned = 0 ORDER BY w.id ASC LIMIT 1' . pkm_lock($db));
            $st->execute([$pid]);
            $r = $st->fetch();
            if ($r) {
                $up = $db->prepare('UPDATE pkm_wonder SET matched = 1, result_mon = ?, result_from = ? WHERE id = ? AND matched = 0');
                $up->execute([json_encode($mon), $me['name'], $r['id']]);
                if ($up->rowCount() === 1) {
                    $db->commit();
                    pkm_log_trade($db, $pid, 'wonder', $mon, pkm_mon_out($r['mon']), $r['name']);
                    $wo = $db->prepare('SELECT owner FROM pkm_wonder WHERE id = ?');
                    $wo->execute([$r['id']]);
                    pkm_log_trade($db, (int)$wo->fetchColumn(), 'wonder', pkm_mon_out($r['mon']), $mon, $me['name']);
                    return ['matched' => true, 'mon' => pkm_mon_out($r['mon']), 'from' => $r['name']];
                }
            }
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_wonder WHERE owner = ? AND matched = 0', [$pid]) >= (int)$cfg['max_wonder_waiting']) { $db->rollBack(); throw new PkmError('You already have Pokémon waiting in Wonder Trade.'); }
            $db->prepare('INSERT INTO pkm_wonder (owner, mon, created) VALUES (?, ?, ?)')->execute([$pid, json_encode($mon), $now]);
            $id = (int)$db->lastInsertId();
            $db->commit();
            return ['matched' => false, 'id' => $id];
        }
        case 'wonder_mine': {
            $st = $db->prepare('SELECT id, mon, matched, result_mon, result_from, created FROM pkm_wonder WHERE owner = ? AND claimed = 0 ORDER BY id DESC LIMIT 10');
            $st->execute([$pid]);
            $rows = [];
            foreach ($st->fetchAll() as $r) $rows[] = ['id' => (int)$r['id'], 'mon' => pkm_mon_out($r['mon']), 'matched' => (int)$r['matched'] === 1, 'got' => pkm_mon_out($r['result_mon']), 'from' => $r['result_from'], 'created' => (int)$r['created']];
            return ['wonder' => $rows];
        }
        case 'wonder_claim': {
            $db->beginTransaction();
            $st = $db->prepare('SELECT id, result_mon, result_from FROM pkm_wonder WHERE id = ? AND owner = ? AND matched = 1 AND claimed = 0' . pkm_lock($db));
            $st->execute([(int)($in['id'] ?? 0), $pid]);
            $r = $st->fetch();
            if (!$r) { $db->rollBack(); throw new PkmError('Nothing to collect there yet.'); }
            $db->prepare('UPDATE pkm_wonder SET claimed = 1 WHERE id = ?')->execute([$r['id']]);
            $db->commit();
            return ['mon' => pkm_mon_out($r['result_mon']), 'from' => $r['result_from']];
        }
        case 'wonder_cancel': {
            $db->beginTransaction();
            $st = $db->prepare('SELECT id, mon FROM pkm_wonder WHERE id = ? AND owner = ? AND matched = 0' . pkm_lock($db));
            $st->execute([(int)($in['id'] ?? 0), $pid]);
            $r = $st->fetch();
            if (!$r) { $db->rollBack(); throw new PkmError('That Pokémon was already traded.'); }
            $db->prepare('DELETE FROM pkm_wonder WHERE id = ?')->execute([$r['id']]);
            $db->commit();
            return ['mon' => pkm_mon_out($r['mon'])];
        }
    }
    $r = pkm_handle_social($db, $cfg, $a, $in, $me);
    if ($r !== null) return $r;
    $r = pkm_handle_more($db, $cfg, $a, $in, $me);
    if ($r !== null) return $r;
    $r = pkm_handle_extra($db, $cfg, $a, $in, $me);
    if ($r !== null) return $r;
    $r = pkm_handle_safety($db, $cfg, $a, $in, $me);
    if ($r !== null) return $r;
    $r = pkm_handle_coop($db, $cfg, $a, $in, $me);
    if ($r !== null) return $r;
    throw new PkmError('Unknown action.', 404);
}

function pkm_run(): void
{
    try {
        $a = preg_replace('/[^a-z_]/', '', (string)($_GET['a'] ?? 'hello')) ?? '';
        $method = $_SERVER['REQUEST_METHOD'] ?? 'GET';
        if ($method === 'OPTIONS') { http_response_code(204); return; }
        if ($method !== 'POST' && $a !== 'hello') throw new PkmError('Use POST.', 405);
        $raw = $method === 'POST' ? (string)file_get_contents('php://input', false, null, 0, PKM_MAX_BODY + 1) : '';
        if (strlen($raw) > PKM_MAX_BODY) throw new PkmError('Request too large.', 413);
        $in = $raw === '' ? [] : json_decode($raw, true);
        if (!is_array($in)) throw new PkmError('Bad JSON.');
        $cfg = pkm_config();
        $db = pkm_db($cfg);
        pkm_rate($db, 'all', (int)$cfg['rate_per_minute'], 60);
        pkm_out(['ok' => true] + pkm_handle($db, $cfg, $a, $in));
    } catch (PkmError $e) {
        pkm_out(['ok' => false, 'error' => $e->getMessage()], $e->http);
    } catch (Throwable $e) {
        error_log('pkm api: ' . $e->getMessage());
        pkm_out(['ok' => false, 'error' => 'Server error. Try again later.'], 500);
    }
}
