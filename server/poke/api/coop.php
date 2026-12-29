<?php
// Mystery Dungeon co-op (game version 4.7): two players walk the same dungeon together. The server owns the dungeon
// (floor, step, what happens next, who is down, the prize); each player's own game runs their own battles and
// reports "won / lost / ran". Everything is polled with coop_get, the same way live battles are.
declare(strict_types=1);

const PKM_COOP_FLOORS = 5;
const PKM_COOP_FOES = ['geodude', 'zubat', 'machop', 'gastly', 'onix', 'rhyhorn', 'golbat', 'graveler', 'haunter', 'machoke', 'golem', 'cubone', 'koffing', 'mightyena', 'sableye', 'mawile',
    'aron', 'lairon', 'vulpix', 'growlithe', 'houndour', 'larvitar', 'pupitar', 'skarmory', 'sneasel', 'absol', 'shuppet', 'duskull', 'swablu', 'trapinch', 'vibrava', 'bagon', 'shelgon',
    'beldum', 'metang', 'riolu', 'gible', 'gabite', 'drilbur', 'timburr', 'gurdurr', 'litwick', 'lampent', 'pawniard', 'vullaby', 'deino', 'zweilous', 'axew', 'fraxure'];
const PKM_COOP_BOSSES = ['charizard', 'gengar', 'tyranitar', 'salamence', 'metagross', 'garchomp', 'lucario', 'hydreigon', 'volcarona', 'goodra', 'dragonite', 'snorlax', 'gyarados', 'blaziken', 'swampert', 'sceptile'];
const PKM_COOP_ITEMS = [['pkm_ultra_balls', 3, 'Ultra Balls'], ['pkm_revive', 1, 'Revive'], ['pkm_potions', 4, 'Potions'], ['pkm_item_tera-shard', 1, 'Tera Shard'],
    ['pkm_item_sitrus-berry', 2, 'Sitrus Berries'], ['pkm_item_lum-berry', 1, 'Lum Berry'], ['pkm_item_super-potion', 2, 'Super Potions'], ['pkm_item_rare-candy', 1, 'Rare Candy']];
const PKM_COOP_PRIZE_BERRIES = [['pkm_item_liechi-berry', 'Liechi Berry'], ['pkm_item_petaya-berry', 'Petaya Berry'], ['pkm_item_ganlon-berry', 'Ganlon Berry'], ['pkm_item_apicot-berry', 'Apicot Berry'], ['pkm_item_salac-berry', 'Salac Berry']];
const PKM_COOP_EMOTES = 6;

/** The dungeon is open 40 minutes of every 2 hours (the same rule the game uses). */
function pkm_coop_open(array $cfg): bool
{
    return !empty($cfg['dungeon_always_open']) || intdiv(time(), 60) % 120 < 40;
}

function pkm_coop_slot(): int
{
    return intdiv(time(), 7200);
}

function pkm_coop_log(array &$r, string $msg): void
{
    $l = json_decode((string)($r['log'] ?? ''), true);
    $l = is_array($l) ? $l : [];
    $l[] = $msg;
    $r['log'] = json_encode(array_slice($l, -8), JSON_UNESCAPED_UNICODE);
}

/** Saves every changing column of a co-op row. */
function pkm_coop_save(PDO $db, array $r): void
{
    $cols = ['status', 'guest', 'guest_name', 'base', 'g_lvl', 'floor', 'step', 'phase', 'n', 'rev', 'evt', 'h_res', 'g_res', 'h_down', 'g_down', 'h_left', 'g_left', 'h_seen', 'g_seen', 'log', 'step_at', 'updated'];
    $sets = implode(', ', array_map(static fn($c) => "$c = ?", $cols));
    $args = array_map(static fn($c) => $r[$c], $cols);
    $args[] = (int)$r['id'];
    $db->prepare("UPDATE pkm_coop SET $sets WHERE id = ?")->execute($args);
}

/** Loads a co-op row the caller belongs to (locked for the transaction). Returns [row, side] where side is 'h' or 'g'. */
function pkm_coop_load(PDO $db, int $id, int $pid): array
{
    $st = $db->prepare('SELECT * FROM pkm_coop WHERE id = ? AND (host = ? OR guest = ?)' . pkm_lock($db));
    $st->execute([$id, $pid, $pid]);
    $r = $st->fetch();
    if (!$r) throw new PkmError('That dungeon run is gone.');
    return [$r, (int)$r['host'] === $pid ? 'h' : 'g'];
}

function pkm_coop_events(array $r): array
{
    $e = json_decode((string)($r['evt'] ?? ''), true);
    return is_array($e) ? $e : [];
}

/** Moves the party on one step (and down a floor after the third). Everyone who was down is back up on a new floor. */
function pkm_coop_advance(array &$r): void
{
    $r['step']++;
    if ($r['step'] >= 3 && $r['floor'] < PKM_COOP_FLOORS) {
        $r['floor']++;
        $r['step'] = 0;
        $r['rev']++;
        $r['h_down'] = 0;
        $r['g_down'] = 0;
        pkm_coop_log($r, "🪜 Stairs to floor {$r['floor']}! Fainted partners wake up.");
    } elseif ($r['step'] > 2) {
        $r['step'] = 2;
    }
}

/** Ends the run when nobody is left standing. Returns true if it ended. */
function pkm_coop_check_over(array &$r): bool
{
    $alive = 0;
    foreach (['h', 'g'] as $s) {
        if ($s === 'g' && !$r['guest']) continue;
        if (!(int)$r[$s . '_left'] && !(int)$r[$s . '_down']) $alive++;
    }
    if ($alive > 0) return false;
    $r['status'] = 'over';
    $r['phase'] = 'walk';
    pkm_coop_log($r, '💤 Nobody is left standing. The dungeon pushed you out.');
    return true;
}

/** Looks at a fight once enough reports are in (or the wait ran out) and moves the run on. */
function pkm_coop_resolve(array &$r): void
{
    if ($r['status'] !== 'live' || $r['phase'] !== 'fight') return;
    $now = time();
    $exp = [];
    foreach (['h', 'g'] as $s) {
        if ($s === 'g' && !$r['guest']) continue;
        if ((int)$r[$s . '_left'] || (int)$r[$s . '_down']) continue;
        $exp[] = $s;
    }
    $waiting = array_filter($exp, static fn($s) => $r[$s . '_res'] === null);
    if ($waiting && $now - (int)$r['step_at'] <= 300) return;
    $win = false;
    foreach ($exp as $s) {
        $res = $r[$s . '_res'] ?? 'ran';
        if ($res === 'won' || $res === 'caught') $win = true;
        if ($res === 'lost') { $r[$s . '_down'] = 1; pkm_coop_log($r, '😵 ' . ($s === 'h' ? $r['host_name'] : $r['guest_name']) . ' fainted.'); }
    }
    $evts = pkm_coop_events($r);
    $last = end($evts) ?: [];
    $boss = ($last['kind'] ?? '') === 'boss';
    $r['h_res'] = null;
    $r['g_res'] = null;
    $r['phase'] = 'walk';
    if ($win) {
        if ($boss) { $r['status'] = 'won'; pkm_coop_log($r, '🏆 The guardian fell! The dungeon is cleared!'); }
        else { pkm_coop_log($r, '⚔️ Foe beaten!'); pkm_coop_advance($r); }
        return;
    }
    if (pkm_coop_check_over($r)) return;
    pkm_coop_log($r, '↩️ The party backed away. Try again.');
}

/** Marks a player who stopped polling as gone, and closes old runs. */
function pkm_coop_sweep(array &$r): void
{
    $now = time();
    if ($r['status'] === 'wait' && $now - (int)$r['created'] > 900) { $r['status'] = 'over'; return; }
    if ($r['status'] !== 'live' && $r['status'] !== 'won') return;
    if ($now - (int)$r['created'] > 5400) { $r['status'] = 'over'; return; }
    if ($r['status'] === 'won') return;
    foreach (['h', 'g'] as $s) {
        if ($s === 'g' && !$r['guest']) continue;
        if (!(int)$r[$s . '_left'] && (int)$r[$s . '_seen'] > 0 && $now - (int)$r[$s . '_seen'] > 180) {
            $r[$s . '_left'] = 1;
            pkm_coop_log($r, '📴 ' . ($s === 'h' ? $r['host_name'] : $r['guest_name']) . ' lost the connection.');
        }
    }
    if ((int)$r['h_left'] && (int)$r['g_left']) { $r['status'] = 'over'; return; }
    if (pkm_coop_check_over($r)) return;
    pkm_coop_resolve($r);
}

/** What one player sees. */
function pkm_coop_out(array $r, string $side): array
{
    $o = $side === 'h' ? 'g' : 'h';
    $emote = (int)$r[$o . '_emote'] >= 0 && time() - (int)$r[$o . '_emote_t'] < 8 ? ['e' => (int)$r[$o . '_emote'], 't' => (int)$r[$o . '_emote_t']] : null;
    $log = json_decode((string)($r['log'] ?? ''), true);
    return [
        'id' => (int)$r['id'], 'code' => $r['code'], 'status' => $r['status'], 'role' => $side === 'h' ? 'host' : 'guest',
        'me' => $side === 'h' ? $r['host_name'] : $r['guest_name'], 'partner' => $side === 'h' ? $r['guest_name'] : $r['host_name'],
        'floor' => (int)$r['floor'], 'floors' => PKM_COOP_FLOORS, 'step' => (int)$r['step'], 'phase' => $r['phase'], 'n' => (int)$r['n'], 'rev' => (int)$r['rev'],
        'events' => pkm_coop_events($r), 'myRes' => $r[$side . '_res'], 'partnerRes' => $r[$o . '_res'],
        'down' => (int)$r[$side . '_down'] === 1, 'partnerDown' => (int)$r[$o . '_down'] === 1, 'partnerLeft' => (int)$r[$o . '_left'] === 1 && (bool)$r[$o === 'g' ? 'guest' : 'host'],
        'log' => is_array($log) ? $log : [], 'emote' => $emote, 'slot' => (int)$r['slot'],
    ];
}

/** Picks what happens next (the same for both players, because the server decides). */
function pkm_coop_next_event(array $r): array
{
    mt_srand(((int)$r['seed'] + (int)$r['floor'] * 131 + (int)$r['step'] * 17 + (int)$r['n'] * 7919) & 0x7fffffff);
    $x = mt_rand() / mt_getrandmax();
    $lv = max(5, min(100, (int)$r['base'] + (int)$r['floor'] * 2 + 1));
    $boss = (int)$r['floor'] >= PKM_COOP_FLOORS && (int)$r['step'] >= 2;
    $n = (int)$r['n'] + 1;
    $at = ['floor' => (int)$r['floor'], 'step' => (int)$r['step'], 'n' => $n];
    if ($boss) return $at + ['kind' => 'boss', 'foe' => PKM_COOP_BOSSES[mt_rand(0, count(PKM_COOP_BOSSES) - 1)], 'lvl' => min(100, $lv + 7), 'text' => '👑 The guardian blocks the way!'];
    if ($x < 0.55) return $at + ['kind' => 'battle', 'foe' => PKM_COOP_FOES[mt_rand(0, count(PKM_COOP_FOES) - 1)], 'lvl' => $lv, 'text' => '⚔️ A wild Pokémon attacks!'];
    if ($x < 0.72) { $it = PKM_COOP_ITEMS[mt_rand(0, count(PKM_COOP_ITEMS) - 1)]; return $at + ['kind' => 'item', 'item' => $it, 'text' => "🎁 You both found {$it[1]} × {$it[2]}!"]; }
    if ($x < 0.82) return $at + ['kind' => 'trap', 'pct' => -0.06, 'text' => '🪤 A trap! Sharing the hit, everyone lost a little HP.'];
    if ($x < 0.92) return $at + ['kind' => 'spring', 'pct' => 0.4, 'text' => '⛲ A glowing spring healed the whole party.'];
    return $at + ['kind' => 'quiet', 'text' => '🕯️ Silence… nothing here.'];
}

/** The server decides the prize, so the game can't make its own. */
function pkm_coop_prize(array $r, bool $down): array
{
    $coins = (int)((5000 + (int)$r['base'] * 50) * 1.5);
    if ($down) $coins = (int)($coins * 0.6);
    $b = PKM_COOP_PRIZE_BERRIES[((int)$r['seed'] >> 3) % count(PKM_COOP_PRIZE_BERRIES)];
    return ['coins' => $coins, 'items' => [['pkm_master_balls', 1, 'Master Ball'], ['pkm_item_ability-patch', 1, 'Ability Patch'], ['pkm_ultra_balls', 8, 'Ultra Balls'], [$b[0], 3, $b[1]]]];
}

/** Returns null when the action isn't one of these. */
function pkm_handle_coop(PDO $db, array $cfg, string $a, array $in, array $me): ?array
{
    $now = time();
    $pid = (int)$me['id'];
    switch ($a) {
        case 'coop_status':
            return ['open' => pkm_coop_open($cfg), 'slot' => pkm_coop_slot(), 'floors' => PKM_COOP_FLOORS,
                'claimed' => pkm_count($db, 'SELECT COUNT(*) FROM pkm_coop_claims WHERE slot = ? AND player = ?', [pkm_coop_slot(), $pid]) > 0];

        case 'coop_create': {
            if (!pkm_coop_open($cfg)) throw new PkmError('The Mystery Dungeon is closed right now. It opens for 40 minutes every 2 hours.');
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_coop_claims WHERE slot = ? AND player = ?', [pkm_coop_slot(), $pid]) > 0) throw new PkmError("You already cleared the dungeon together this time. It's back at the next opening.");
            $db->prepare("UPDATE pkm_coop SET status = 'over', updated = ? WHERE (host = ? OR guest = ?) AND status IN ('wait', 'live')")->execute([$now, $pid, $pid]);
            $code = pkm_rand_code(6);
            $lvl = max(5, min(100, (int)($in['lvl'] ?? 5)));
            $db->prepare('INSERT INTO pkm_coop (code, host, host_name, status, seed, h_lvl, base, slot, h_seen, log, created, updated) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)')
                ->execute([$code, $pid, $me['name'], 'wait', random_int(1, 2000000000), $lvl, $lvl, pkm_coop_slot(), $now, json_encode(['Waiting for a partner…']), $now, $now]);
            return ['id' => (int)$db->lastInsertId(), 'code' => $code];
        }
        case 'coop_join': {
            if (!pkm_coop_open($cfg)) throw new PkmError('The Mystery Dungeon is closed right now. It opens for 40 minutes every 2 hours.');
            $code = strtoupper(preg_replace('/[^A-Za-z0-9]/', '', (string)($in['code'] ?? '')) ?? '');
            $lvl = max(5, min(100, (int)($in['lvl'] ?? 5)));
            $db->beginTransaction();
            $st = $db->prepare("SELECT * FROM pkm_coop WHERE code = ? AND status = 'wait' AND created > ?" . pkm_lock($db));
            $st->execute([$code, $now - 900]);
            $r = $st->fetch();
            if (!$r) { $db->rollBack(); throw new PkmError('No open dungeon run with that code.'); }
            if ((int)$r['host'] === $pid) { $db->rollBack(); throw new PkmError("That's your own code. Send it to a friend."); }
            if (pkm_count($db, 'SELECT COUNT(*) FROM pkm_coop_claims WHERE slot = ? AND player = ?', [(int)$r['slot'], $pid]) > 0) { $db->rollBack(); throw new PkmError("You already cleared the dungeon together this time."); }
            $db->prepare("UPDATE pkm_coop SET status = 'over', updated = ? WHERE (host = ? OR guest = ?) AND status IN ('wait', 'live')")->execute([$now, $pid, $pid]);
            $r['guest'] = $pid; $r['guest_name'] = $me['name']; $r['g_lvl'] = $lvl; $r['g_seen'] = $now; $r['status'] = 'live';
            $r['base'] = max(5, min(100, (int)round(((int)$r['h_lvl'] + $lvl) / 2)));
            $r['step_at'] = $now; $r['updated'] = $now;
            pkm_coop_log($r, "👥 {$me['name']} joined {$r['host_name']}. Go deeper together!");
            pkm_coop_save($db, $r);
            $db->commit();
            return ['id' => (int)$r['id'], 'host' => $r['host_name']];
        }
        case 'coop_get': {
            $db->beginTransaction();
            [$r, $side] = pkm_coop_load($db, (int)($in['id'] ?? 0), $pid);
            $r[$side . '_seen'] = $now;
            if ((int)$r[$side . '_left']) $r[$side . '_left'] = 0; // came back
            pkm_coop_sweep($r);
            $r['updated'] = $now;
            pkm_coop_save($db, $r);
            $db->commit();
            return pkm_coop_out($r, $side);
        }
        // Either standing player walks on. The server picks the event so both games see the same thing.
        case 'coop_go': {
            $db->beginTransaction();
            [$r, $side] = pkm_coop_load($db, (int)($in['id'] ?? 0), $pid);
            $r[$side . '_seen'] = $now;
            pkm_coop_sweep($r);
            if ($r['status'] !== 'live') { pkm_coop_save($db, $r); $db->commit(); throw new PkmError($r['status'] === 'wait' ? 'Wait for your partner to join.' : 'This run is over.'); }
            if ($r['phase'] !== 'walk') { pkm_coop_save($db, $r); $db->commit(); throw new PkmError('A fight is going on. Finish it first.'); }
            if ((int)$r[$side . '_down']) { pkm_coop_save($db, $r); $db->commit(); throw new PkmError('You fainted. Your partner leads until the next stairs.'); }
            $min = (int)($cfg['coop_min_step_seconds'] ?? 3);
            if ($now - (int)$r['step_at'] < $min) { pkm_coop_save($db, $r); $db->commit(); throw new PkmError('Slow down a little.'); }
            $ev = pkm_coop_next_event($r);
            $r['n'] = (int)$ev['n'];
            $r['step_at'] = $now;
            $evts = pkm_coop_events($r);
            $evts[] = $ev;
            $r['evt'] = json_encode(array_slice($evts, -6), JSON_UNESCAPED_UNICODE);
            if ($ev['kind'] === 'battle' || $ev['kind'] === 'boss') {
                $r['phase'] = 'fight';
                $r['h_res'] = null;
                $r['g_res'] = null;
                pkm_coop_log($r, $ev['text']);
            } else {
                pkm_coop_log($r, $ev['text']);
                pkm_coop_advance($r);
            }
            $r['updated'] = $now;
            pkm_coop_save($db, $r);
            $db->commit();
            return pkm_coop_out($r, $side);
        }
        case 'coop_report': {
            $res = (string)($in['res'] ?? '');
            if (!in_array($res, ['won', 'caught', 'lost', 'ran'], true)) throw new PkmError('Bad result.');
            $db->beginTransaction();
            [$r, $side] = pkm_coop_load($db, (int)($in['id'] ?? 0), $pid);
            $r[$side . '_seen'] = $now;
            if ($r['status'] === 'live' && $r['phase'] === 'fight' && (int)$r['n'] === (int)($in['n'] ?? -1) && $r[$side . '_res'] === null && !(int)$r[$side . '_down']) {
                $r[$side . '_res'] = $res;
                // a very fast "win" can't be real: the foe has to be beaten, so ignore wins that come in under 2 seconds
                if (($res === 'won' || $res === 'caught') && $now - (int)$r['step_at'] < (int)($cfg['coop_min_fight_seconds'] ?? 2)) $r[$side . '_res'] = 'ran';
            }
            pkm_coop_sweep($r);
            pkm_coop_resolve($r);
            $r['updated'] = $now;
            pkm_coop_save($db, $r);
            $db->commit();
            return pkm_coop_out($r, $side);
        }
        case 'coop_emote': {
            $e = (int)($in['e'] ?? -1);
            if ($e < 0 || $e >= PKM_COOP_EMOTES) throw new PkmError('Unknown reaction.');
            $db->beginTransaction();
            [$r, $side] = pkm_coop_load($db, (int)($in['id'] ?? 0), $pid);
            $db->prepare("UPDATE pkm_coop SET {$side}_emote = ?, {$side}_emote_t = ? WHERE id = ?")->execute([$e, $now, (int)$r['id']]);
            $db->commit();
            return [];
        }
        case 'coop_claim': {
            $db->beginTransaction();
            [$r, $side] = pkm_coop_load($db, (int)($in['id'] ?? 0), $pid);
            if ($r['status'] !== 'won') { $db->rollBack(); throw new PkmError('The dungeon is not cleared yet.'); }
            if ((int)$r[$side . '_left']) { $db->rollBack(); throw new PkmError('You left this run, so there is no prize.'); }
            try {
                $db->prepare('INSERT INTO pkm_coop_claims (slot, player) VALUES (?, ?)')->execute([(int)$r['slot'], $pid]);
            } catch (PDOException $e) {
                $db->rollBack();
                throw new PkmError('You already collected this dungeon prize.');
            }
            $db->commit();
            return pkm_coop_prize($r, (int)$r[$side . '_down'] === 1);
        }
        case 'coop_leave': {
            $db->beginTransaction();
            [$r, $side] = pkm_coop_load($db, (int)($in['id'] ?? 0), $pid);
            if ($r['status'] === 'wait') $r['status'] = 'over';
            elseif ($r['status'] === 'live') {
                $r[$side . '_left'] = 1;
                pkm_coop_log($r, '🚪 ' . ($side === 'h' ? $r['host_name'] : $r['guest_name']) . ' left the dungeon.');
                if ((int)$r['h_left'] && (int)$r['g_left']) $r['status'] = 'over';
                else { if (!pkm_coop_check_over($r)) pkm_coop_resolve($r); }
            }
            $r['updated'] = $now;
            pkm_coop_save($db, $r);
            $db->commit();
            return [];
        }
    }
    return null;
}
