<?php
// Online features added in game version 4.3: live battles, leaderboards, events (weekly gift, shared raid,
// Safari outbreak), friends and gifts, shared replays, online contests and profile badges.
declare(strict_types=1);

const PKM_BADGE_IDS = ['champ', 'champ8', 'allbadges', 'dex100', 'dex500', 'shiny', 'tower50', 'villain', 'nuzlocke', 'master'];
const PKM_CONTEST_CATS = ['cool', 'beauty', 'cute', 'smart', 'tough'];
const PKM_RAID_BOSSES = ['charizard', 'gengar', 'tyranitar', 'salamence', 'metagross', 'garchomp', 'lucario', 'hydreigon', 'volcarona', 'goodra', 'kommo-o', 'dragapult', 'snorlax', 'gyarados', 'dragonite', 'aegislash'];
const PKM_OUTBREAKS = ['eevee', 'dratini', 'chansey', 'scyther', 'pinsir', 'tauros', 'kangaskhan', 'larvitar', 'bagon', 'gible', 'riolu', 'axew', 'deino', 'goomy', 'jangmo-o', 'dreepy', 'ralts', 'beldum'];
const PKM_GIFT_ITEMS = '/^pkm_(item_[a-z0-9-]{2,30}|balls|great_balls|ultra_balls|master_balls|potions|revive)$/';

/** ISO week id like 2026-W07 (weeks start on Monday). */
function pkm_week(int $t = 0): string
{
    return date('o-\WW', $t ?: time());
}

function pkm_badges_out(?string $j): array
{
    $a = json_decode((string)$j, true);
    return is_array($a) ? array_values(array_intersect($a, PKM_BADGE_IDS)) : [];
}

function pkm_text($s, int $max): string
{
    $s = preg_replace('/[\x00-\x1F\x7F]/u', '', (string)$s) ?? '';
    return mb_substr($s, 0, $max);
}

function pkm_rand_code(int $n, string $abc = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789'): string
{
    $out = '';
    for ($i = 0; $i < $n; $i++) $out .= $abc[random_int(0, strlen($abc) - 1)];
    return $out;
}

/** The active event of one kind: an admin-made one, or the built-in weekly default. */
function pkm_event(PDO $db, array $cfg, string $kind): array
{
    $now = time();
    $st = $db->prepare('SELECT id, title, data, starts, ends FROM pkm_events WHERE kind = ? AND starts <= ? AND ends > ? ORDER BY id DESC LIMIT 1');
    $st->execute([$kind, $now, $now]);
    $r = $st->fetch();
    if ($r) {
        $d = json_decode((string)$r['data'], true) ?: [];
        return ['id' => 'e' . $r['id'], 'title' => $r['title'], 'ends' => (int)$r['ends']] + $d;
    }
    $w = pkm_week();
    $n = (int)substr($w, -2) + (int)substr($w, 0, 4);
    $ends = strtotime('next monday 00:00');
    if ($kind === 'gift') return ['id' => "gift-$w", 'title' => 'Weekly Mystery Gift', 'ends' => $ends, 'coins' => 1000, 'items' => [['pkm_ultra_balls', 5, 'Ultra Balls'], ['pkm_item_rare-candy', 1, 'Rare Candy']]];
    if ($kind === 'raid') return ['id' => "raid-$w", 'title' => 'Weekly shared raid', 'ends' => $ends, 'species' => PKM_RAID_BOSSES[$n % count(PKM_RAID_BOSSES)], 'level' => 75, 'hp' => (int)($cfg['raid_hp'] ?? 300000)];
    return ['id' => "out-$w", 'title' => 'Safari outbreak', 'ends' => $ends, 'species' => PKM_OUTBREAKS[$n % count(PKM_OUTBREAKS)]];
}

function pkm_raid_total(PDO $db, string $ev): int
{
    return pkm_count($db, 'SELECT COALESCE(SUM(dmg), 0) FROM pkm_raid_hits WHERE event = ?', [$ev]);
}

function pkm_friend_code(PDO $db, int $pid): string
{
    $st = $db->prepare('SELECT friend_code FROM pkm_players WHERE id = ?');
    $st->execute([$pid]);
    $c = (string)$st->fetchColumn();
    if (preg_match('/^\d{12}$/', $c)) return $c;
    for ($i = 0; $i < 20; $i++) {
        $c = (string)random_int(100000000000, 999999999999);
        if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_players WHERE friend_code = ?', [$c]) === 0) break;
    }
    $db->prepare('UPDATE pkm_players SET friend_code = ? WHERE id = ?')->execute([$c, $pid]);
    return $c;
}

function pkm_is_friend(PDO $db, int $a, int $b): bool
{
    return pkm_count($db, 'SELECT COUNT(*) FROM pkm_friends WHERE a = ? AND b = ?', [$a, $b]) > 0;
}

/** A shared replay (public, no sign-in needed). */
function pkm_replay_get(PDO $db, string $id): array
{
    if (!preg_match('/^[a-z0-9]{10}$/', $id)) throw new PkmError('Replay not found.', 404);
    $st = $db->prepare('SELECT r.title, r.result, r.body, r.created, p.name FROM pkm_replays r JOIN pkm_players p ON p.id = r.owner WHERE r.id = ?');
    $st->execute([$id]);
    $r = $st->fetch();
    if (!$r) throw new PkmError('Replay not found.', 404);
    $lines = json_decode((string)$r['body'], true);
    return ['title' => $r['title'], 'result' => $r['result'], 'lines' => is_array($lines) ? $lines : [], 'owner' => $r['name'], 'created' => (int)$r['created']];
}

/** Returns null when the action isn't one of these. */
function pkm_handle_social(PDO $db, array $cfg, string $a, array $in, array $me): ?array
{
    $now = time();
    $pid = (int)$me['id'];
    switch ($a) {
        // ---------- Profile badges ----------
        case 'profile': {
            $b = array_slice(array_values(array_unique(array_intersect(is_array($in['badges'] ?? null) ? $in['badges'] : [], PKM_BADGE_IDS))), 0, 6);
            $db->prepare('UPDATE pkm_players SET badges = ? WHERE id = ?')->execute([json_encode($b), $pid]);
            return ['badges' => $b];
        }

        // ---------- Leaderboards ----------
        case 'score_submit': {
            $board = (string)($in['board'] ?? '');
            if (!preg_match('/^(tower|dex|shiny|ladder-\d{4}-W\d{2}|season-\d{4}-\d{2})$/', $board)) throw new PkmError('Unknown leaderboard.');
            if (preg_match('/^season-/', $board) && $board !== 'season-' . date('Y-m')) throw new PkmError('That season is over.');
            $score = max(0, min(100000, (int)($in['score'] ?? 0)));
            if ($board === 'tower') $score = 0; // the Tower board only counts server-checked runs (tower_win)
            $st = $db->prepare('SELECT score FROM pkm_scores WHERE player = ? AND board = ?');
            $st->execute([$pid, $board]);
            $old = $st->fetchColumn();
            if ($old === false) $db->prepare('INSERT INTO pkm_scores (player, board, score, updated) VALUES (?, ?, ?, ?)')->execute([$pid, $board, $score, $now]);
            elseif ($score > (int)$old) $db->prepare('UPDATE pkm_scores SET score = ?, updated = ? WHERE player = ? AND board = ?')->execute([$score, $now, $pid, $board]);
            return ['score' => max($score, (int)$old)];
        }
        case 'score_top': {
            $board = (string)($in['board'] ?? '');
            if (!preg_match('/^(tower|dex|shiny|ladder-\d{4}-W\d{2}|season-\d{4}-\d{2}|front-(factory|arcade|pike|hall|castle))$/', $board)) throw new PkmError('Unknown leaderboard.');
            $st = $db->prepare('SELECT s.player, s.score, p.name, p.badges FROM pkm_scores s JOIN pkm_players p ON p.id = s.player WHERE s.board = ? AND p.banned = 0 AND s.score > 0 ORDER BY s.score DESC, s.updated ASC LIMIT 50');
            $st->execute([$board]);
            $rows = [];
            foreach ($st->fetchAll() as $i => $r) $rows[] = ['rank' => $i + 1, 'name' => $r['name'], 'score' => (int)$r['score'], 'badges' => pkm_badges_out($r['badges']), 'me' => (int)$r['player'] === $pid];
            $mine = $db->prepare('SELECT score FROM pkm_scores WHERE player = ? AND board = ?');
            $mine->execute([$pid, $board]);
            $my = $mine->fetchColumn();
            $rank = $my === false ? null : 1 + pkm_count($db, 'SELECT COUNT(*) FROM pkm_scores s JOIN pkm_players p ON p.id = s.player WHERE s.board = ? AND p.banned = 0 AND s.score > ?', [$board, (int)$my]);
            return ['top' => $rows, 'mine' => $my === false ? null : (int)$my, 'rank' => $rank];
        }

        // ---------- Events ----------
        case 'events': {
            $g = pkm_event($db, $cfg, 'gift');
            $r = pkm_event($db, $cfg, 'raid');
            $o = pkm_event($db, $cfg, 'outbreak');
            $g['claimed'] = pkm_count($db, 'SELECT COUNT(*) FROM pkm_gift_claims WHERE event = ? AND player = ?', [$g['id'], $pid]) > 0;
            $st = $db->prepare('SELECT dmg, hits, day, claimed FROM pkm_raid_hits WHERE event = ? AND player = ?');
            $st->execute([$r['id'], $pid]);
            $mine = $st->fetch() ?: ['dmg' => 0, 'hits' => 0, 'day' => '', 'claimed' => 0];
            $r['total'] = pkm_raid_total($db, $r['id']);
            $r['mine'] = (int)$mine['dmg'];
            $r['hitsToday'] = $mine['day'] === date('Y-m-d') ? (int)$mine['hits'] : 0;
            $r['claimed'] = (int)$mine['claimed'] === 1;
            $r['players'] = pkm_count($db, 'SELECT COUNT(*) FROM pkm_raid_hits WHERE event = ?', [$r['id']]);
            $se = $db->prepare('SELECT id, title, data, ends FROM pkm_events WHERE kind = ? AND starts <= ? AND ends > ? ORDER BY id DESC LIMIT 1');
            $se->execute(['season', $now, $now]);
            $sr = $se->fetch();
            $season = $sr ? ['id' => 'e' . $sr['id'], 'title' => $sr['title'], 'ends' => (int)$sr['ends']] + (json_decode((string)$sr['data'], true) ?: []) : null;
            return ['gift' => $g, 'raid' => $r, 'outbreak' => $o, 'season' => $season, 'week' => pkm_week()];
        }
        case 'gift_claim': {
            $g = pkm_event($db, $cfg, 'gift');
            if ((string)($in['id'] ?? '') !== $g['id']) throw new PkmError('That gift has ended.');
            try {
                $db->prepare('INSERT INTO pkm_gift_claims (event, player) VALUES (?, ?)')->execute([$g['id'], $pid]);
            } catch (PDOException $e) {
                throw new PkmError('You already opened this gift.');
            }
            return ['coins' => (int)($g['coins'] ?? 0), 'items' => $g['items'] ?? []];
        }
        case 'raid_hit': {
            $r = pkm_event($db, $cfg, 'raid');
            if ((string)($in['id'] ?? '') !== $r['id']) throw new PkmError('That raid has ended.');
            $dmg = max(0, min(60000, (int)($in['dmg'] ?? 0)));
            $day = date('Y-m-d');
            $db->beginTransaction();
            $st = $db->prepare('SELECT dmg, hits, day FROM pkm_raid_hits WHERE event = ? AND player = ?' . pkm_lock($db));
            $st->execute([$r['id'], $pid]);
            $row = $st->fetch();
            $hits = $row && $row['day'] === $day ? (int)$row['hits'] : 0;
            if ($hits >= 5) { $db->rollBack(); throw new PkmError('You can fight the raid 5 times a day.'); }
            if ($row) $db->prepare('UPDATE pkm_raid_hits SET dmg = dmg + ?, hits = ?, day = ? WHERE event = ? AND player = ?')->execute([$dmg, $hits + 1, $day, $r['id'], $pid]);
            else $db->prepare('INSERT INTO pkm_raid_hits (event, player, dmg, hits, day, claimed) VALUES (?, ?, ?, 1, ?, 0)')->execute([$r['id'], $pid, $dmg, $day]);
            $db->commit();
            return ['total' => pkm_raid_total($db, $r['id']), 'hp' => (int)$r['hp'], 'added' => $dmg];
        }
        case 'raid_claim': {
            $r = pkm_event($db, $cfg, 'raid');
            if ((string)($in['id'] ?? '') !== $r['id']) throw new PkmError('That raid has ended.');
            if (pkm_raid_total($db, $r['id']) < (int)$r['hp']) throw new PkmError('The raid boss is still standing.');
            $up = $db->prepare('UPDATE pkm_raid_hits SET claimed = 1 WHERE event = ? AND player = ? AND claimed = 0 AND dmg > 0');
            $up->execute([$r['id'], $pid]);
            if ($up->rowCount() !== 1) throw new PkmError('Nothing to claim (you need to have hit the boss).');
            return ['coins' => 5000, 'items' => [['pkm_master_balls', 1, 'Master Ball'], ['pkm_item_ability-patch', 1, 'Ability Patch']]];
        }

        // ---------- Friends and gifts ----------
        case 'friend_me':
            return ['code' => pkm_friend_code($db, $pid)];
        case 'friend_add': {
            $code = preg_replace('/\D/', '', (string)($in['code'] ?? '')) ?? '';
            if (strlen($code) !== 12) throw new PkmError('A friend code has 12 digits.');
            $st = $db->prepare('SELECT id, name FROM pkm_players WHERE friend_code = ? AND banned = 0');
            $st->execute([$code]);
            $f = $st->fetch();
            if (!$f) throw new PkmError('No trainer has that friend code.');
            if ((int)$f['id'] === $pid) throw new PkmError("That's your own friend code.");
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_friends WHERE a = ?', [$pid]) >= 100) throw new PkmError('Your friend list is full (100).');
            foreach ([[$pid, (int)$f['id']], [(int)$f['id'], $pid]] as [$x, $y]) {
                if (!pkm_is_friend($db, $x, $y)) $db->prepare('INSERT INTO pkm_friends (a, b, created) VALUES (?, ?, ?)')->execute([$x, $y, $now]);
            }
            return ['name' => $f['name']];
        }
        case 'friend_remove': {
            $f = (int)($in['target'] ?? 0);
            $db->prepare('DELETE FROM pkm_friends WHERE (a = ? AND b = ?) OR (a = ? AND b = ?)')->execute([$pid, $f, $f, $pid]);
            return [];
        }
        case 'friend_list': {
            $st = $db->prepare('SELECT p.id, p.name, p.badges, p.last_seen, p.friend_code, p.public_profile FROM pkm_friends f JOIN pkm_players p ON p.id = f.b WHERE f.a = ? AND p.banned = 0 ORDER BY p.last_seen DESC');
            $st->execute([$pid]);
            $since = $now - 86400;
            $rows = [];
            foreach ($st->fetchAll() as $r) {
                $sent = pkm_count($db, 'SELECT COUNT(*) FROM pkm_fgifts WHERE sender = ? AND receiver = ? AND created > ?', [$pid, (int)$r['id'], $since]);
                $rows[] = ['pid' => (int)$r['id'], 'name' => $r['name'], 'badges' => pkm_badges_out($r['badges']), 'seen' => (int)$r['last_seen'], 'canGift' => $sent === 0, 'profile' => (int)($r['public_profile'] ?? 0) === 1 ? $r['friend_code'] : null];
            }
            return ['friends' => $rows, 'code' => pkm_friend_code($db, $pid)];
        }
        case 'fgift_send': {
            $to = (int)($in['to'] ?? 0);
            if (!pkm_is_friend($db, $pid, $to)) throw new PkmError('You can only send gifts to friends.');
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_fgifts WHERE sender = ? AND receiver = ? AND created > ?', [$pid, $to, $now - 86400]) > 0) throw new PkmError('One gift per friend per day.');
            $kind = (string)($in['kind'] ?? '');
            if ($kind === 'coins') $payload = ['coins' => max(1, min(1000, (int)($in['amount'] ?? 0)))];
            elseif ($kind === 'item') {
                $key = (string)($in['item'] ?? '');
                if (!preg_match(PKM_GIFT_ITEMS, $key)) throw new PkmError('That item can\'t be sent.');
                $payload = ['item' => $key, 'n' => max(1, min(5, (int)($in['amount'] ?? 1))), 'label' => pkm_text($in['label'] ?? $key, 30)];
            } elseif ($kind === 'mon') $payload = ['mon' => pkm_clean_mon($in['mon'] ?? null)];
            else throw new PkmError('Unknown gift.');
            $db->prepare('INSERT INTO pkm_fgifts (sender, receiver, kind, payload, created, claimed) VALUES (?, ?, ?, ?, ?, 0)')->execute([$pid, $to, $kind, json_encode($payload), $now]);
            return ['id' => (int)$db->lastInsertId()];
        }
        case 'fgift_inbox': {
            $st = $db->prepare('SELECT g.id, g.kind, g.payload, g.created, p.name FROM pkm_fgifts g JOIN pkm_players p ON p.id = g.sender WHERE g.receiver = ? AND g.claimed = 0 ORDER BY g.id DESC LIMIT 30');
            $st->execute([$pid]);
            $rows = [];
            foreach ($st->fetchAll() as $r) $rows[] = ['id' => (int)$r['id'], 'kind' => $r['kind'], 'gift' => json_decode((string)$r['payload'], true), 'from' => $r['name'], 'created' => (int)$r['created']];
            return ['gifts' => $rows];
        }
        case 'fgift_claim': {
            $db->beginTransaction();
            $st = $db->prepare('SELECT g.id, g.kind, g.payload, p.name FROM pkm_fgifts g JOIN pkm_players p ON p.id = g.sender WHERE g.id = ? AND g.receiver = ? AND g.claimed = 0' . pkm_lock($db));
            $st->execute([(int)($in['id'] ?? 0), $pid]);
            $r = $st->fetch();
            if (!$r) { $db->rollBack(); throw new PkmError('That gift was already opened.'); }
            $db->prepare('UPDATE pkm_fgifts SET claimed = 1 WHERE id = ?')->execute([$r['id']]);
            $db->commit();
            return ['kind' => $r['kind'], 'gift' => json_decode((string)$r['payload'], true), 'from' => $r['name']];
        }

        // ---------- Shared replays ----------
        case 'replay_share': {
            $lines = [];
            foreach (array_slice(is_array($in['lines'] ?? null) ? $in['lines'] : [], 0, 300) as $l) $lines[] = pkm_text($l, 200);
            if (count($lines) < 2) throw new PkmError('That battle log is too short to share.');
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_replays WHERE owner = ? AND created > ?', [$pid, $now - 3600]) >= 20) throw new PkmError('You shared a lot of replays this hour. Try later.');
            $id = pkm_rand_code(10, 'abcdefghijkmnpqrstuvwxyz23456789');
            $db->prepare('INSERT INTO pkm_replays (id, owner, title, result, body, created) VALUES (?, ?, ?, ?, ?, ?)')->execute([$id, $pid, pkm_text($in['title'] ?? 'Battle', 80), pkm_text($in['result'] ?? '', 20), json_encode($lines, JSON_UNESCAPED_UNICODE), $now]);
            return ['id' => $id];
        }

        // ---------- Online contests (one entry per category per week) ----------
        case 'contest_enter': {
            $cat = (string)($in['cat'] ?? '');
            if (!in_array($cat, PKM_CONTEST_CATS, true)) throw new PkmError('Unknown contest.');
            $mon = pkm_clean_mon($in['mon'] ?? null);
            $score = max(0, min(999, (int)($in['score'] ?? 0)));
            $w = pkm_week();
            $db->prepare('DELETE FROM pkm_contest WHERE week = ? AND cat = ? AND player = ?')->execute([$w, $cat, $pid]);
            $db->prepare('INSERT INTO pkm_contest (week, cat, player, mon, score, created) VALUES (?, ?, ?, ?, ?, ?)')->execute([$w, $cat, $pid, json_encode($mon), $score, $now]);
            return ['week' => $w, 'score' => $score];
        }
        case 'contest_board': {
            $cat = (string)($in['cat'] ?? '');
            if (!in_array($cat, PKM_CONTEST_CATS, true)) throw new PkmError('Unknown contest.');
            $w = preg_match('/^\d{4}-W\d{2}$/', (string)($in['week'] ?? '')) ? (string)$in['week'] : pkm_week();
            $st = $db->prepare('SELECT c.player, c.mon, c.score, p.name, p.badges FROM pkm_contest c JOIN pkm_players p ON p.id = c.player WHERE c.week = ? AND c.cat = ? AND p.banned = 0 ORDER BY c.score DESC, c.created ASC LIMIT 20');
            $st->execute([$w, $cat]);
            $rows = [];
            foreach ($st->fetchAll() as $i => $r) $rows[] = ['rank' => $i + 1, 'name' => $r['name'], 'badges' => pkm_badges_out($r['badges']), 'mon' => pkm_mon_out($r['mon']), 'score' => (int)$r['score'], 'me' => (int)$r['player'] === $pid];
            return ['week' => $w, 'entries' => $rows];
        }
        case 'contest_claim': {
            $cat = (string)($in['cat'] ?? '');
            if (!in_array($cat, PKM_CONTEST_CATS, true)) throw new PkmError('Unknown contest.');
            $w = pkm_week($now - 7 * 86400);
            $st = $db->prepare('SELECT score, created FROM pkm_contest WHERE week = ? AND cat = ? AND player = ?');
            $st->execute([$w, $cat, $pid]);
            $mine = $st->fetch();
            if (!$mine) throw new PkmError('You had no entry in last week\'s contest.');
            try {
                $db->prepare('INSERT INTO pkm_contest_claims (week, cat, player) VALUES (?, ?, ?)')->execute([$w, $cat, $pid]);
            } catch (PDOException $e) {
                throw new PkmError('You already collected this prize.');
            }
            $rank = 1 + pkm_count($db, 'SELECT COUNT(*) FROM pkm_contest c JOIN pkm_players p ON p.id = c.player WHERE c.week = ? AND c.cat = ? AND p.banned = 0 AND (c.score > ? OR (c.score = ? AND c.created < ?))', [$w, $cat, (int)$mine['score'], (int)$mine['score'], (int)$mine['created']]);
            $coins = [1 => 5000, 2 => 3000, 3 => 1500][$rank] ?? 300;
            return ['week' => $w, 'rank' => $rank, 'coins' => $coins];
        }

        // ---------- Live battles (the host's game runs the battle; the guest sends moves) ----------
        case 'live_create': {
            $team = [];
            foreach (array_slice(is_array($in['team'] ?? null) ? $in['team'] : [], 0, 6) as $m) $team[] = pkm_clean_mon($m);
            if (!$team) throw new PkmError('Bring at least one Pokémon.');
            $db->prepare('UPDATE pkm_live SET status = ? WHERE host = ? AND status <> ?')->execute(['over', $pid, 'over']);
            $code = pkm_rand_code(6);
            $db->prepare('INSERT INTO pkm_live (code, host, host_name, host_team, status, turn, created, updated, ranked) VALUES (?, ?, ?, ?, ?, 0, ?, ?, ?)')->execute([$code, $pid, $me['name'], json_encode($team), 'wait', $now, $now, empty($in['ranked']) ? 0 : 1]);
            $lid = (int)$db->lastInsertId();
            if (!empty($in['bo3'])) $db->prepare('UPDATE pkm_live SET bo = 3 WHERE id = ?')->execute([$lid]);
            return ['id' => $lid, 'code' => $code, 'ranked' => !empty($in['ranked']), 'bo' => empty($in['bo3']) ? 1 : 3];
        }
        case 'live_join': {
            $code = strtoupper(preg_replace('/[^A-Za-z0-9]/', '', (string)($in['code'] ?? '')) ?? '');
            $team = [];
            foreach (array_slice(is_array($in['team'] ?? null) ? $in['team'] : [], 0, 6) as $m) $team[] = pkm_clean_mon($m);
            if (!$team) throw new PkmError('Bring at least one Pokémon.');
            $db->beginTransaction();
            $st = $db->prepare('SELECT id, host, host_name FROM pkm_live WHERE code = ? AND status = ? AND created > ?' . pkm_lock($db));
            $st->execute([$code, 'wait', $now - 7200]);
            $r = $st->fetch();
            if (!$r) { $db->rollBack(); throw new PkmError('No open battle with that code.'); }
            if ((int)$r['host'] === $pid) { $db->rollBack(); throw new PkmError("That's your own battle code. Send it to a friend."); }
            $db->prepare('UPDATE pkm_live SET guest = ?, guest_name = ?, guest_team = ?, status = ?, updated = ? WHERE id = ?')->execute([$pid, $me['name'], json_encode($team), 'live', $now, $r['id']]);
            $db->commit();
            return ['id' => (int)$r['id'], 'host' => $r['host_name']];
        }
        case 'live_get': {
            $st = $db->prepare('SELECT * FROM pkm_live WHERE id = ? AND (host = ? OR guest = ?)');
            $st->execute([(int)($in['id'] ?? 0), $pid, $pid]);
            $r = $st->fetch();
            if (!$r) throw new PkmError('That battle is gone.');
            $host = (int)$r['host'] === $pid;
            $out = ['id' => (int)$r['id'], 'code' => $r['code'], 'status' => $r['status'], 'host' => $r['host_name'], 'guest' => $r['guest_name'], 'turn' => (int)$r['turn'], 'state' => json_decode((string)$r['state'], true), 'role' => $host ? 'host' : 'guest', 'updated' => (int)$r['updated'], 'ranked' => (int)($r['ranked'] ?? 0) === 1,
                'series' => ['bo' => (int)($r['bo'] ?? 1), 'host' => (int)($r['wins_host'] ?? 0), 'guest' => (int)($r['wins_guest'] ?? 0), 'game' => (int)($r['game'] ?? 1)]];
            if ($host) { $out['guestTeam'] = json_decode((string)$r['guest_team'], true); $out['guestMove'] = json_decode((string)$r['guest_move'], true); }
            return $out;
        }
        case 'live_move': {
            $mv = $in['move'] ?? null;
            if (!($mv === 'forfeit' || (is_int($mv) && $mv >= 0 && $mv <= 5) || (is_string($mv) && preg_match('/^s[0-5]$/', $mv)))) throw new PkmError('Bad move.');
            $up = $db->prepare('UPDATE pkm_live SET guest_move = ?, updated = ? WHERE id = ? AND guest = ? AND status = ?');
            $up->execute([json_encode(['turn' => (int)($in['turn'] ?? 0), 'move' => $mv]), $now, (int)($in['id'] ?? 0), $pid, 'live']);
            if ($up->rowCount() !== 1) throw new PkmError('That battle is over.');
            return [];
        }
        case 'live_state': {
            $state = $in['state'] ?? null;
            if (!is_array($state)) throw new PkmError('Bad state.');
            $json = json_encode($state, JSON_UNESCAPED_UNICODE);
            if (strlen($json) > 12000) throw new PkmError('State too large.');
            $over = !empty($state['over']);
            $lid = (int)($in['id'] ?? 0);
            if ($over && pkm_count($db, 'SELECT COUNT(*) FROM pkm_live WHERE id = ? AND host = ? AND status <> ?', [$lid, $pid, 'over'])) {
                $series = pkm_live_series($db, $lid, (string)($state['winner'] ?? ''));
                if ($series && !$series['done']) return ['series' => $series];   // best-of-3 goes on: lobby reset for the next game
                if ($series) { $state['winner'] = $series['winner']; $state['series'] = $series; $json = json_encode($state, JSON_UNESCAPED_UNICODE); }
            }
            $up = $db->prepare('UPDATE pkm_live SET state = ?, turn = ?, status = ?, updated = ? WHERE id = ? AND host = ? AND status <> ?');
            $up->execute([$json, (int)($in['turn'] ?? 0), $over ? 'over' : 'live', $now, (int)($in['id'] ?? 0), $pid, 'over']);
            if ($over) pkm_live_rate($db, (int)($in['id'] ?? 0));
            return ['ok2' => $up->rowCount() === 1, 'series' => $state['series'] ?? null];
        }
        case 'live_leave': {
            $db->prepare('UPDATE pkm_live SET status = ?, updated = ? WHERE id = ? AND (host = ? OR guest = ?)')->execute(['over', $now, (int)($in['id'] ?? 0), $pid, $pid]);
            return [];
        }
    }
    return null;
}
