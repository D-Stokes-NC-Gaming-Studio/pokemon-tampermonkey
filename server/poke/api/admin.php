<?php
// Admin page for the Pokémon Battle server: /poke/api/admin.php
// Turn it on by setting 'admin_password' in config.php (see README-SERVER.md).
declare(strict_types=1);
require __DIR__ . '/lib.php';

header('Content-Type: text/html; charset=utf-8');
header('X-Content-Type-Options: nosniff');
header('X-Frame-Options: DENY');
header('Referrer-Policy: no-referrer');
header("Content-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; img-src https:; form-action 'self'; base-uri 'none'");
header('Cache-Control: no-store');

$h = static fn($s) => htmlspecialchars((string)$s, ENT_QUOTES | ENT_SUBSTITUTE, 'UTF-8');

function adm_page(string $title, string $body): void
{
    echo '<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta name="robots" content="noindex">'
        . '<title>' . htmlspecialchars($title) . ' · Pokémon Battle admin</title><style>'
        . 'body{margin:0;font:14px/1.45 system-ui,sans-serif;background:#f4f5fa;color:#1d1d2b}header{background:#1f2440;color:#fff;padding:10px 18px;display:flex;gap:14px;align-items:center;flex-wrap:wrap}'
        . 'header a{color:#ffcb05;text-decoration:none}main{padding:18px;max-width:1100px;margin:auto}table{border-collapse:collapse;width:100%;background:#fff;border-radius:10px;overflow:hidden}'
        . 'th,td{padding:6px 8px;border-bottom:1px solid #e5e7f0;text-align:left;vertical-align:top}th{background:#eef0f8}form.inline{display:inline}button{font:inherit;padding:4px 10px;border-radius:8px;border:1px solid #c5c9da;background:#fff;cursor:pointer}'
        . 'button.danger{border-color:#d33;color:#d33}button.primary{background:#1f2440;color:#fff;border-color:#1f2440}input,select,textarea{font:inherit;padding:5px;border-radius:6px;border:1px solid #c5c9da}'
        . '.cards{display:grid;grid-template-columns:repeat(auto-fill,minmax(160px,1fr));gap:10px}.card{background:#fff;border-radius:10px;padding:12px}.card b{font-size:22px;display:block}.msg{background:#e7f6ec;border:1px solid #9ad3ad;padding:8px 12px;border-radius:8px;margin-bottom:10px}'
        . '.err{background:#fde8e8;border-color:#e3a0a0}.dim{color:#667}code{background:#eef0f8;padding:1px 4px;border-radius:4px}'
        . '</style></head><body>' . $body . '</body></html>';
}

try {
    $cfg = pkm_config();
} catch (PkmError $e) {
    adm_page('Admin', '<main><div class="msg err">' . htmlspecialchars($e->getMessage()) . '</div></main>');
    exit;
}
$pass = (string)($cfg['admin_password'] ?? '');
if ($pass === '') {
    adm_page('Admin', '<main><div class="msg err">The admin page is off. Set <code>admin_password</code> in config.php to turn it on.</div></main>');
    exit;
}

session_name('pkmadmin');
session_set_cookie_params(['lifetime' => 0, 'path' => dirname($_SERVER['SCRIPT_NAME'] ?? '/') . '/', 'secure' => !empty($_SERVER['HTTPS']), 'httponly' => true, 'samesite' => 'Strict']);
session_start();
$db = pkm_db($cfg);

// ---------- Login ----------
if (isset($_GET['logout'])) { $_SESSION = []; session_destroy(); header('Location: admin.php'); exit; }
if (empty($_SESSION['pkm_admin'])) {
    $msg = '';
    if (($_SERVER['REQUEST_METHOD'] ?? '') === 'POST') {
        try {
            pkm_rate($db, 'adminlogin', 10, 3600);
            $try = (string)($_POST['password'] ?? '');
            $ok = str_starts_with($pass, '$2y$') || str_starts_with($pass, '$argon2') ? password_verify($try, $pass) : hash_equals($pass, $try);
            if ($ok) {
                session_regenerate_id(true);
                $_SESSION['pkm_admin'] = 1;
                $_SESSION['csrf'] = bin2hex(random_bytes(16));
                header('Location: admin.php');
                exit;
            }
            $msg = 'Wrong password.';
        } catch (PkmError $e) {
            $msg = $e->getMessage();
        }
    }
    adm_page('Sign in', '<main style="max-width:360px"><h2>Pokémon Battle admin</h2>' . ($msg ? '<div class="msg err">' . $h($msg) . '</div>' : '')
        . '<form method="post"><p><input type="password" name="password" placeholder="Admin password" autofocus required style="width:100%"></p><button class="primary">Sign in</button></form></main>');
    exit;
}

// ---------- Actions (POST + CSRF token) ----------
$flash = '';
if (($_SERVER['REQUEST_METHOD'] ?? '') === 'POST') {
    if (!hash_equals((string)($_SESSION['csrf'] ?? ''), (string)($_POST['csrf'] ?? ''))) {
        $flash = 'Your session expired. Try again.';
    } else {
        $logDo = (string)($_POST['do'] ?? '');
        $id = (int)($_POST['id'] ?? 0);
        switch ((string)($_POST['do'] ?? '')) {
            case 'ban': $db->prepare('UPDATE pkm_players SET banned = 1 WHERE id = ?')->execute([$id]); $db->prepare("UPDATE pkm_trades SET status = 'removed' WHERE owner = ? AND status = 'open'")->execute([$id]); $flash = "Player #$id banned and their open trades removed."; break;
            case 'unban': $db->prepare('UPDATE pkm_players SET banned = 0 WHERE id = ?')->execute([$id]); $flash = "Player #$id unbanned."; break;
            case 'rename': $db->prepare('UPDATE pkm_players SET name = ? WHERE id = ?')->execute([pkm_clean_name($_POST['name'] ?? ''), $id]); $flash = "Player #$id renamed."; break;
            case 'trade_remove': $db->prepare("UPDATE pkm_trades SET status = 'removed' WHERE id = ? AND status = 'open'")->execute([$id]); $flash = "Trade #$id removed."; break;
            case 'wonder_remove': $db->prepare('DELETE FROM pkm_wonder WHERE id = ? AND matched = 0')->execute([$id]); $flash = "Wonder Trade #$id removed."; break;
            case 'replay_remove': $db->prepare('DELETE FROM pkm_replays WHERE id = ?')->execute([preg_replace('/[^a-z0-9]/', '', (string)($_POST['rid'] ?? ''))]); $flash = 'Replay deleted.'; break;
            case 'contest_remove': $db->prepare('DELETE FROM pkm_contest WHERE week = ? AND cat = ? AND player = ?')->execute([(string)($_POST['week'] ?? ''), (string)($_POST['cat'] ?? ''), $id]); $flash = 'Contest entry deleted.'; break;
            case 'score_remove': $db->prepare('DELETE FROM pkm_scores WHERE player = ? AND board = ?')->execute([$id, (string)($_POST['board'] ?? '')]); $flash = 'Score deleted.'; break;
            case 'event_add': {
                $kind = (string)($_POST['kind'] ?? '');
                $starts = strtotime((string)($_POST['starts'] ?? '')) ?: time();
                $ends = strtotime((string)($_POST['ends'] ?? '')) ?: ($starts + 7 * 86400);
                $data = [];
                if ($kind === 'gift') {
                    $items = [];
                    foreach (preg_split('/\R/', (string)($_POST['items'] ?? '')) as $line) {
                        $p = array_map('trim', explode(',', $line));
                        if (count($p) >= 2 && preg_match(PKM_GIFT_ITEMS, $p[0])) $items[] = [$p[0], max(1, min(99, (int)$p[1])), pkm_text($p[2] ?? $p[0], 30)];
                    }
                    $data = ['coins' => max(0, min(100000, (int)($_POST['coins'] ?? 0))), 'items' => $items];
                } elseif ($kind === 'raid') {
                    $data = ['species' => pkm_slug($_POST['species'] ?? '') ?: 'snorlax', 'level' => max(1, min(100, (int)($_POST['level'] ?? 75))), 'hp' => max(1000, min(100000000, (int)($_POST['hp'] ?? 300000)))];
                } elseif ($kind === 'outbreak') {
                    $data = ['species' => pkm_slug($_POST['species'] ?? '') ?: 'eevee'];
                } elseif ($kind === 'community') {
                    $data = ['species' => pkm_slug($_POST['species'] ?? '') ?: 'pikachu', 'move' => pkm_slug($_POST['move'] ?? '') ?: 'surf', 'goal' => max(10, min(1000000, (int)($_POST['goal'] ?? 300))), 'level' => max(1, min(100, (int)($_POST['level'] ?? 25)))];
                } elseif ($kind === 'season') {
                    $pool = [];
                    foreach (explode(',', (string)($_POST['pool'] ?? '')) as $s) { $s = pkm_slug(trim($s)); if ($s !== '') $pool[] = $s; }
                    $data = ['place' => pkm_text($_POST['place'] ?? 'Event Grove', 30) ?: 'Event Grove', 'icon' => pkm_text($_POST['icon'] ?? '🎉', 4) ?: '🎉',
                        'costume' => pkm_text($_POST['costume'] ?? '🎀', 4) ?: '🎀', 'pool' => array_slice($pool ?: ['pikachu', 'eevee'], 0, 30),
                        'lv' => [max(1, min(100, (int)($_POST['lvmin'] ?? 10))), max(1, min(100, (int)($_POST['lvmax'] ?? 40)))]];
                } else { $flash = 'Pick an event type.'; break; }
                $db->prepare('INSERT INTO pkm_events (kind, title, data, starts, ends) VALUES (?, ?, ?, ?, ?)')->execute([$kind, pkm_text($_POST['title'] ?? ucfirst($kind), 80) ?: ucfirst($kind), json_encode($data), $starts, $ends]);
                $flash = 'Event added.';
                break;
            }
            case 'event_remove': $db->prepare('DELETE FROM pkm_events WHERE id = ?')->execute([$id]); $flash = 'Event deleted.'; break;
            case 'live_close': $db->exec("UPDATE pkm_live SET status = 'over' WHERE status <> 'over'"); $flash = 'All live battles closed.'; break;
            case 'report_close': $db->prepare("UPDATE pkm_reports SET status = 'closed' WHERE id = ?")->execute([$id]); $flash = "Report #$id closed."; break;
            case 'report_ban': {
                $st = $db->prepare('SELECT target FROM pkm_reports WHERE id = ?'); $st->execute([$id]); $t = (int)$st->fetchColumn();
                if ($t) { $db->prepare('UPDATE pkm_players SET banned = 1 WHERE id = ?')->execute([$t]); $db->prepare("UPDATE pkm_trades SET status = 'removed' WHERE owner = ? AND status = 'open'")->execute([$t]); $db->prepare("UPDATE pkm_reports SET status = 'closed' WHERE target = ?")->execute([$t]); }
                $flash = "Player #$t banned and their reports closed."; break;
            }
            case 'chat_remove': $db->prepare('DELETE FROM pkm_chat WHERE id = ?')->execute([$id]); $flash = 'Message removed.'; break;
            case 'guild_remove': $db->prepare('DELETE FROM pkm_guild_members WHERE guild = ?')->execute([$id]); $db->prepare('DELETE FROM pkm_guilds WHERE id = ?')->execute([$id]); $flash = "Guild #$id removed."; break;
            case 'rating_reset': $db->prepare('DELETE FROM pkm_ratings WHERE player = ?')->execute([$id]); $flash = "Rating for player #$id reset."; break;
            case 'tempban': {
                $hours = max(1, min(24 * 90, (int)($_POST['hours'] ?? 24)));
                $db->prepare('UPDATE pkm_players SET banned_until = ? WHERE id = ?')->execute([time() + $hours * 3600, $id]);
                $flash = "Player #$id suspended for $hours hour(s)."; break;
            }
            case 'untempban': $db->prepare('UPDATE pkm_players SET banned_until = 0 WHERE id = ?')->execute([$id]); $flash = "Suspension for player #$id lifted."; break;
            case 'words': {
                $w = implode(',', array_slice(array_values(array_filter(array_map(static fn($x) => strtolower(trim($x)), preg_split('/[,\n]/', (string)($_POST['words'] ?? ''))))), 0, 500));
                if (pkm_is_mysql($db)) $db->prepare('INSERT INTO pkm_meta (k, v) VALUES (?, ?) ON DUPLICATE KEY UPDATE v = VALUES(v)')->execute(['blocked_words', mb_substr($w, 0, 255)]);
                else $db->prepare('INSERT INTO pkm_meta (k, v) VALUES (?, ?) ON CONFLICT(k) DO UPDATE SET v = excluded.v')->execute(['blocked_words', mb_substr($w, 0, 255)]);
                $flash = 'Blocked words saved.'; break;
            }
            case 'rename_bad': {
                $words = pkm_blocked_words($db); $n = 0;
                foreach ($db->query('SELECT id, name FROM pkm_players')->fetchAll() as $pl) { try { pkm_check_name($db, $pl['name']); } catch (PkmError $e) { $db->prepare('UPDATE pkm_players SET name = ? WHERE id = ?')->execute(['Trainer' . $pl['id'], $pl['id']]); $n++; } }
                $flash = "Renamed $n player(s) with blocked words." . ($words ? '' : ' (The list is empty.)'); break;
            }
        }
        // Audit log: every admin action, with a short hash of the admin's IP
        if ($logDo !== '' && $flash !== '') {
            try { $db->prepare('INSERT INTO pkm_admin_log (action, detail, ip, created) VALUES (?, ?, ?, ?)')->execute([substr($logDo, 0, 30), mb_substr($flash, 0, 200), substr(pkm_ip_key(), 0, 16), time()]); } catch (PDOException $e) { /* ignore */ }
        }
    }
}

$csrf = (string)$_SESSION['csrf'];
$btn = static function (string $do, string $label, array $extra = [], string $cls = '') use ($csrf, $h): string {
    $f = '<form class="inline" method="post"><input type="hidden" name="csrf" value="' . $h($csrf) . '"><input type="hidden" name="do" value="' . $h($do) . '">';
    foreach ($extra as $k => $v) $f .= '<input type="hidden" name="' . $h($k) . '" value="' . $h($v) . '">';
    return $f . '<button class="' . $h($cls) . '">' . $h($label) . '</button></form>';
};
$monTxt = static function (?string $j) use ($h): string {
    $m = json_decode((string)$j, true);
    if (!is_array($m)) return '-';
    return $h(ucfirst((string)($m['s'] ?? '?'))) . ' Lv ' . (int)($m['l'] ?? 1) . (!empty($m['x']) ? ' ✨' : '') . ' <span class="dim">IV ' . (int)($m['i'] ?? 0) . '</span>';
};
$ago = static fn(int $t): string => $t ? date('M j H:i', $t) : '-';

$p = (string)($_GET['p'] ?? 'dash');
$nav = '';
$openReports = pkm_count($db, "SELECT COUNT(*) FROM pkm_reports WHERE status = 'open'", []);
foreach (['dash' => 'Dashboard', 'log' => 'Admin log', 'names' => 'Names', 'reports' => 'Reports' . ($openReports ? " ($openReports)" : ''), 'players' => 'Players', 'trades' => 'GTS trades', 'wonder' => 'Wonder Trade', 'chat' => 'Chat', 'guilds' => 'Guilds', 'events' => 'Events', 'scores' => 'Leaderboards', 'contest' => 'Contests', 'replays' => 'Replays'] as $k => $l) $nav .= '<a href="?p=' . $k . '"' . ($p === $k ? ' style="color:#fff;font-weight:700"' : '') . '>' . $l . '</a>';
$body = '<header><b>⚙️ Pokémon Battle admin</b>' . $nav . '<a href="?logout=1" style="margin-left:auto">Sign out</a></header><main>' . ($flash ? '<div class="msg">' . $h($flash) . '</div>' : '');

if ($p === 'log') {
    $st = $db->query('SELECT * FROM pkm_admin_log ORDER BY id DESC LIMIT 300');
    $body .= '<table><tr><th>When</th><th>Action</th><th>Details</th><th>From (IP hash)</th></tr>';
    foreach ($st->fetchAll() as $r) $body .= '<tr><td>' . $ago((int)$r['created']) . '</td><td>' . $h($r['action']) . '</td><td>' . $h($r['detail']) . '</td><td><code>' . $h($r['ip']) . '</code></td></tr>';
    $body .= '</table>';
} elseif ($p === 'names') {
    $words = implode(', ', pkm_blocked_words($db));
    $body .= '<h3>Blocked words in names</h3><p class="dim">Trainer and guild names that contain any of these (ignoring spaces, dots and capitals) are refused. New accounts with a blocked name get "Trainer###" instead.</p>'
        . '<form method="post"><input type="hidden" name="csrf" value="' . $h($csrf) . '"><input type="hidden" name="do" value="words"><textarea name="words" rows="5" cols="70" placeholder="word1, word2, word3">' . $h($words) . '</textarea><p><button class="primary">Save list</button></p></form>'
        . '<p>' . $btn('rename_bad', 'Rename everyone whose name has a blocked word', [], 'danger') . '</p>';
} elseif ($p === 'reports') {
    $st = $db->query("SELECT r.*, a.name AS rname, b.name AS tname, b.banned FROM pkm_reports r JOIN pkm_players a ON a.id = r.reporter JOIN pkm_players b ON b.id = r.target ORDER BY (r.status = 'open') DESC, r.id DESC LIMIT 200");
    $body .= '<table><tr><th>#</th><th>Reported</th><th>Reason</th><th>Details</th><th>By</th><th>When</th><th>Status</th><th></th></tr>';
    foreach ($st->fetchAll() as $r) $body .= '<tr><td>' . (int)$r['id'] . '</td><td>' . $h($r['tname']) . ' <span class="dim">#' . (int)$r['target'] . '</span>' . ($r['banned'] ? ' <b style="color:#d33">BANNED</b>' : '') . '</td><td>' . $h($r['reason']) . '</td><td>' . $h($r['detail'] ?? '') . '</td><td>' . $h($r['rname']) . '</td><td>' . $ago((int)$r['created']) . '</td><td>' . $h($r['status']) . '</td><td>'
        . ($r['status'] === 'open' ? $btn('report_ban', 'Ban player', ['id' => $r['id']], 'danger') . ' ' . $btn('report_close', 'Dismiss', ['id' => $r['id']]) : '') . '</td></tr>';
    $body .= '</table>';
} elseif ($p === 'chat') {
    $st = $db->query('SELECT c.*, p.name FROM pkm_chat c JOIN pkm_players p ON p.id = c.player ORDER BY c.id DESC LIMIT 200');
    $body .= '<p class="dim">Chat only allows preset messages (the game shows the text), plus an optional species name.</p><table><tr><th>#</th><th>Player</th><th>Message #</th><th>Species</th><th>When</th><th></th></tr>';
    foreach ($st->fetchAll() as $r) $body .= '<tr><td>' . (int)$r['id'] . '</td><td>' . $h($r['name']) . ' <span class="dim">#' . (int)$r['player'] . '</span></td><td>' . (int)$r['msg'] . '</td><td>' . $h($r['sp'] ?? '') . '</td><td>' . $ago((int)$r['created']) . '</td><td>' . $btn('chat_remove', 'Remove', ['id' => $r['id']], 'danger') . '</td></tr>';
    $body .= '</table>';
} elseif ($p === 'guilds') {
    $st = $db->query('SELECT g.*, p.name AS oname, (SELECT COUNT(*) FROM pkm_guild_members m WHERE m.guild = g.id) AS n FROM pkm_guilds g JOIN pkm_players p ON p.id = g.owner ORDER BY g.id DESC LIMIT 200');
    $body .= '<table><tr><th>#</th><th>Tag</th><th>Name</th><th>Leader</th><th>Members</th><th>Created</th><th></th></tr>';
    foreach ($st->fetchAll() as $r) $body .= '<tr><td>' . (int)$r['id'] . '</td><td>' . $h($r['tag']) . '</td><td>' . $h($r['name']) . '</td><td>' . $h($r['oname']) . '</td><td>' . (int)$r['n'] . '</td><td>' . $ago((int)$r['created']) . '</td><td>' . $btn('guild_remove', 'Remove guild', ['id' => $r['id']], 'danger') . '</td></tr>';
    $body .= '</table>';
} elseif ($p === 'players') {
    $q = trim((string)($_GET['q'] ?? ''));
    $sql = 'SELECT id, name, banned, banned_until, created, last_seen, friend_code FROM pkm_players';
    $args = [];
    if ($q !== '') { $sql .= ctype_digit($q) ? ' WHERE id = ? OR friend_code = ?' : ' WHERE name LIKE ?'; $args = ctype_digit($q) ? [(int)$q, $q] : ['%' . $q . '%']; }
    $st = $db->prepare($sql . ' ORDER BY last_seen DESC LIMIT 200');
    $st->execute($args);
    $body .= '<form method="get"><input type="hidden" name="p" value="players"><input name="q" value="' . $h($q) . '" placeholder="Name, player # or friend code"> <button>Search</button></form><br><table><tr><th>#</th><th>Name</th><th>Friend code</th><th>Joined</th><th>Last seen</th><th></th></tr>';
    foreach ($st->fetchAll() as $r) {
        $body .= '<tr><td>' . (int)$r['id'] . '</td><td>' . $h($r['name']) . ($r['banned'] ? ' <b style="color:#d33">BANNED</b>' : '') . ((int)$r['banned_until'] > time() ? ' <b style="color:#c70">SUSPENDED until ' . $h(date('M j H:i', (int)$r['banned_until'])) . '</b>' : '') . '</td><td>' . $h($r['friend_code'] ?? '') . '</td><td>' . $ago((int)$r['created']) . '</td><td>' . $ago((int)$r['last_seen']) . '</td><td>'
            . ($r['banned'] ? $btn('unban', 'Unban', ['id' => $r['id']]) : $btn('ban', 'Ban', ['id' => $r['id']], 'danger'))
            . ' ' . ((int)$r['banned_until'] > time() ? $btn('untempban', 'Lift suspension', ['id' => $r['id']]) : $btn('tempban', 'Suspend 24h', ['id' => $r['id'], 'hours' => 24]) . ' ' . $btn('tempban', '7 days', ['id' => $r['id'], 'hours' => 168]))
            . ' <form class="inline" method="post"><input type="hidden" name="csrf" value="' . $h($csrf) . '"><input type="hidden" name="do" value="rename"><input type="hidden" name="id" value="' . (int)$r['id'] . '"><input name="name" size="10" placeholder="New name"><button>Rename</button></form></td></tr>';
    }
    $body .= '</table>';
} elseif ($p === 'trades') {
    $st = $db->query('SELECT t.*, p.name AS owner_name FROM pkm_trades t JOIN pkm_players p ON p.id = t.owner ORDER BY t.id DESC LIMIT 200');
    $body .= '<table><tr><th>#</th><th>Owner</th><th>Offers</th><th>Wants</th><th>Status</th><th>Taken by</th><th>Created</th><th></th></tr>';
    foreach ($st->fetchAll() as $r) $body .= '<tr><td>' . (int)$r['id'] . '</td><td>' . $h($r['owner_name']) . ' <span class="dim">#' . (int)$r['owner'] . '</span></td><td>' . $monTxt($r['mon']) . '</td><td>' . $h($r['want'] ?? 'any') . '</td><td>' . $h($r['status']) . '</td><td>' . $h($r['taker_name'] ?? '') . ($r['taker_mon'] ? ' (' . $monTxt($r['taker_mon']) . ')' : '') . '</td><td>' . $ago((int)$r['created']) . '</td><td>' . ($r['status'] === 'open' ? $btn('trade_remove', 'Remove', ['id' => $r['id']], 'danger') : '') . '</td></tr>';
    $body .= '</table><p class="dim">Removing an open offer hides it from the GTS. The Pokémon doesn\'t go back to its owner.</p>';
} elseif ($p === 'wonder') {
    $st = $db->query('SELECT w.*, p.name FROM pkm_wonder w JOIN pkm_players p ON p.id = w.owner ORDER BY w.id DESC LIMIT 200');
    $body .= '<table><tr><th>#</th><th>From</th><th>Pokémon</th><th>Matched</th><th>Got</th><th>Created</th><th></th></tr>';
    foreach ($st->fetchAll() as $r) $body .= '<tr><td>' . (int)$r['id'] . '</td><td>' . $h($r['name']) . '</td><td>' . $monTxt($r['mon']) . '</td><td>' . ($r['matched'] ? 'yes' : 'waiting') . '</td><td>' . $monTxt($r['result_mon']) . '</td><td>' . $ago((int)$r['created']) . '</td><td>' . (!$r['matched'] ? $btn('wonder_remove', 'Remove', ['id' => $r['id']], 'danger') : '') . '</td></tr>';
    $body .= '</table>';
} elseif ($p === 'events') {
    $st = $db->query('SELECT * FROM pkm_events ORDER BY id DESC LIMIT 100');
    $body .= '<h3>Add an event</h3><p class="dim">Without events, the server runs a default weekly gift, raid and Safari outbreak.</p><form method="post"><input type="hidden" name="csrf" value="' . $h($csrf) . '"><input type="hidden" name="do" value="event_add"><table>'
        . '<tr><th>Type</th><td><select name="kind"><option value="gift">Mystery Gift</option><option value="raid">Shared raid</option><option value="outbreak">Safari outbreak</option><option value="season">Seasonal place (costume Pokémon)</option><option value="community">Community catch goal</option></select></td></tr>'
        . '<tr><th>Title</th><td><input name="title" size="40" placeholder="Summer gift"></td></tr><tr><th>Starts / ends</th><td><input type="datetime-local" name="starts"> → <input type="datetime-local" name="ends"> <span class="dim">(server time, default: now → +7 days)</span></td></tr>'
        . '<tr><th>Gift</th><td>Coins <input name="coins" type="number" value="1000" min="0"><br>Items, one per line: <code>key, amount, label</code><br><textarea name="items" rows="3" cols="50">pkm_ultra_balls, 5, Ultra Balls</textarea></td></tr>'
        . '<tr><th>Raid / outbreak</th><td>Species <input name="species" placeholder="snorlax"> Level <input name="level" type="number" value="75" min="1" max="100"> Boss HP <input name="hp" type="number" value="300000"></td></tr>'
        . '<tr><th>Community goal</th><td>Uses <i>Species</i> and <i>Level</i> above. Special move for the reward <input name="move" placeholder="surf"> Catches needed <input name="goal" type="number" value="300"></td></tr>'
        . '<tr><th>Seasonal place</th><td>Place <input name="place" placeholder="Winter Wonderland"> Icon <input name="icon" size="3" value="🎄"> Costume <input name="costume" size="3" value="🎅"><br>Pokémon (comma list) <input name="pool" size="50" placeholder="pikachu, eevee, snorunt, delibird"> Levels <input name="lvmin" type="number" value="10" style="width:60px">–<input name="lvmax" type="number" value="40" style="width:60px"></td></tr>'
        . '</table><p><button class="primary">Add event</button></p></form><h3>Events</h3><table><tr><th>#</th><th>Type</th><th>Title</th><th>Data</th><th>Starts</th><th>Ends</th><th></th></tr>';
    foreach ($st->fetchAll() as $r) $body .= '<tr><td>' . (int)$r['id'] . '</td><td>' . $h($r['kind']) . '</td><td>' . $h($r['title']) . '</td><td><code>' . $h($r['data']) . '</code></td><td>' . $ago((int)$r['starts']) . '</td><td>' . $ago((int)$r['ends']) . '</td><td>' . $btn('event_remove', 'Delete', ['id' => $r['id']], 'danger') . '</td></tr>';
    $body .= '</table>';
} elseif ($p === 'scores') {
    $st = $db->query('SELECT s.*, p.name FROM pkm_scores s JOIN pkm_players p ON p.id = s.player ORDER BY s.board, s.score DESC LIMIT 300');
    $body .= '<table><tr><th>Board</th><th>Player</th><th>Score</th><th>Updated</th><th></th></tr>';
    foreach ($st->fetchAll() as $r) $body .= '<tr><td>' . $h($r['board']) . '</td><td>' . $h($r['name']) . ' <span class="dim">#' . (int)$r['player'] . '</span></td><td>' . (int)$r['score'] . '</td><td>' . $ago((int)$r['updated']) . '</td><td>' . $btn('score_remove', 'Delete', ['id' => $r['player'], 'board' => $r['board']], 'danger') . '</td></tr>';
    $body .= '</table>';
} elseif ($p === 'contest') {
    $st = $db->query('SELECT c.*, p.name FROM pkm_contest c JOIN pkm_players p ON p.id = c.player ORDER BY c.week DESC, c.cat, c.score DESC LIMIT 300');
    $body .= '<table><tr><th>Week</th><th>Contest</th><th>Player</th><th>Pokémon</th><th>Score</th><th></th></tr>';
    foreach ($st->fetchAll() as $r) $body .= '<tr><td>' . $h($r['week']) . '</td><td>' . $h($r['cat']) . '</td><td>' . $h($r['name']) . '</td><td>' . $monTxt($r['mon']) . '</td><td>' . (int)$r['score'] . '</td><td>' . $btn('contest_remove', 'Delete', ['id' => $r['player'], 'week' => $r['week'], 'cat' => $r['cat']], 'danger') . '</td></tr>';
    $body .= '</table>';
} elseif ($p === 'replays') {
    $st = $db->query('SELECT r.id, r.title, r.result, r.created, p.name FROM pkm_replays r JOIN pkm_players p ON p.id = r.owner ORDER BY r.created DESC LIMIT 200');
    $body .= '<table><tr><th>Replay</th><th>Title</th><th>Result</th><th>By</th><th>Shared</th><th></th></tr>';
    foreach ($st->fetchAll() as $r) $body .= '<tr><td><a href="replay.php?id=' . $h($r['id']) . '" target="_blank" rel="noopener">' . $h($r['id']) . '</a></td><td>' . $h($r['title']) . '</td><td>' . $h($r['result']) . '</td><td>' . $h($r['name']) . '</td><td>' . $ago((int)$r['created']) . '</td><td>' . $btn('replay_remove', 'Delete', ['rid' => $r['id']], 'danger') . '</td></tr>';
    $body .= '</table>';
} else {
    $c = static fn(string $sql) => pkm_count($db, $sql, []);
    $cards = [
        'Players' => $c('SELECT COUNT(*) FROM pkm_players'), 'Active today' => pkm_count($db, 'SELECT COUNT(*) FROM pkm_players WHERE last_seen > ?', [time() - 86400]),
        'Banned' => $c('SELECT COUNT(*) FROM pkm_players WHERE banned = 1'), 'Open GTS offers' => $c("SELECT COUNT(*) FROM pkm_trades WHERE status = 'open'"),
        'Trades done' => $c("SELECT COUNT(*) FROM pkm_trades WHERE status = 'done'"), 'Pokémon in Home' => $c('SELECT COUNT(*) FROM pkm_home'),
        'Wonder waiting' => $c('SELECT COUNT(*) FROM pkm_wonder WHERE matched = 0'), 'Live battles now' => $c("SELECT COUNT(*) FROM pkm_live WHERE status = 'live'"),
        'Shared replays' => $c('SELECT COUNT(*) FROM pkm_replays'), 'Friend links' => intdiv($c('SELECT COUNT(*) FROM pkm_friends'), 2),
    ];
    $body .= '<div class="cards">';
    foreach ($cards as $k => $v) $body .= '<div class="card"><b>' . number_format($v) . '</b>' . $h($k) . '</div>';
    $days = [];
    for ($i = 29; $i >= 0; $i--) $days[date('Y-m-d', time() - $i * 86400)] = 0;
    $st = $db->prepare('SELECT day, COUNT(*) AS n FROM pkm_daily WHERE day >= ? GROUP BY day');
    $st->execute([array_key_first($days)]);
    foreach ($st->fetchAll() as $r) if (isset($days[$r['day']])) $days[$r['day']] = (int)$r['n'];
    $max = max(1, max($days));
    $body .= '</div><h3>Players per day (last 30 days)</h3><div style="display:flex;align-items:flex-end;gap:3px;height:140px;background:#fff;border-radius:10px;padding:10px">';
    foreach ($days as $day => $n) $body .= '<div title="' . $h($day) . ': ' . $n . '" style="flex:1;background:#1f2440;border-radius:3px 3px 0 0;height:' . max(2, (int)round($n / $max * 120)) . 'px"></div>';
    $body .= '</div><p class="dim">' . $h(array_key_first($days)) . ' → today · busiest day: ' . $max . ' players · ' . ($openReports ? '<a href="?p=reports">' . $openReports . ' open report(s)</a>' : 'no open reports') . '</p>';
    $body .= '<p>' . $btn('live_close', 'Close all live battles', [], 'danger') . '</p><p class="dim">Server API version ' . PKM_API_VERSION . ' · PHP ' . $h(PHP_VERSION) . ' · ' . $h(pkm_is_mysql($db) ? 'MySQL' : 'SQLite') . '</p>';
}
adm_page('Admin', $body . '</main>');
