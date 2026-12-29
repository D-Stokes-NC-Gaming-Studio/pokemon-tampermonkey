<?php
// Online features added in game version 4.7: trade safety (new-account wait, daily trade cap, accounts per
// connection, and a two-step GTS trade where BOTH players confirm) plus the schema step for Mystery Dungeon co-op.
declare(strict_types=1);

const PKM_TRADE_PENDING_TTL = 172800; // a pending offer the owner never answers goes back after 48 hours

function pkm_steps5(bool $my, string $end, string $id): array
{
    return [
        'ALTER TABLE pkm_players ADD COLUMN reg_ip VARCHAR(16) NULL',
        'ALTER TABLE pkm_trades ADD COLUMN pending_at INT NULL',
        'ALTER TABLE pkm_trades ADD COLUMN taker_claimed TINYINT NOT NULL DEFAULT 0',
        // Trades finished before 4.7 gave the other player their Pokémon at once, so there is nothing left for them to collect
        "UPDATE pkm_trades SET taker_claimed = 1 WHERE status = 'done'",
        "CREATE TABLE IF NOT EXISTS pkm_coop (id $id, code VARCHAR(8) NOT NULL, host INT NOT NULL, host_name VARCHAR(16) NOT NULL, guest INT NULL, guest_name VARCHAR(16) NULL,"
            . " status VARCHAR(6) NOT NULL, seed INT NOT NULL, h_lvl INT NOT NULL DEFAULT 5, g_lvl INT NOT NULL DEFAULT 5, base INT NOT NULL DEFAULT 5, slot INT NOT NULL,"
            . " floor INT NOT NULL DEFAULT 1, step INT NOT NULL DEFAULT 0, phase VARCHAR(6) NOT NULL DEFAULT 'walk', n INT NOT NULL DEFAULT 0, rev INT NOT NULL DEFAULT 0, evt TEXT NULL,"
            . " h_res VARCHAR(6) NULL, g_res VARCHAR(6) NULL, h_down TINYINT NOT NULL DEFAULT 0, g_down TINYINT NOT NULL DEFAULT 0, h_left TINYINT NOT NULL DEFAULT 0, g_left TINYINT NOT NULL DEFAULT 0,"
            . " h_seen INT NOT NULL DEFAULT 0, g_seen INT NOT NULL DEFAULT 0, h_emote INT NOT NULL DEFAULT -1, h_emote_t INT NOT NULL DEFAULT 0, g_emote INT NOT NULL DEFAULT -1, g_emote_t INT NOT NULL DEFAULT 0,"
            . " log TEXT NULL, step_at INT NOT NULL DEFAULT 0, created INT NOT NULL, updated INT NOT NULL)$end",
        "CREATE TABLE IF NOT EXISTS pkm_coop_claims (slot INT NOT NULL, player INT NOT NULL, PRIMARY KEY (slot, player))$end",
        'CREATE INDEX idx_coop_code ON pkm_coop (code, status)',
        'CREATE INDEX idx_players_ip ON pkm_players (reg_ip)',
        'CREATE INDEX idx_trades_taker ON pkm_trades (taker, status)',
    ];
}

/** Short hash of the caller's connection. Only used to count accounts and to spot trades between a player's own accounts. */
function pkm_reg_ip(): string
{
    return substr(pkm_ip_key(), 0, 16);
}

/** Throws when this account may not trade yet (too new, or too many trades today). */
function pkm_trade_gate(PDO $db, array $cfg, array $me): void
{
    $hours = (float)($cfg['trade_min_age_hours'] ?? 24);
    if ($hours > 0) {
        $left = (int)$me['created'] + (int)round($hours * 3600) - time();
        if ($left > 0) {
            $h = (int)floor($left / 3600);
            $m = (int)ceil(($left % 3600) / 60);
            throw new PkmError('New accounts have to wait before trading, to stop scams. You can trade in ' . ($h > 0 ? "$h h " : '') . "$m min.", 403);
        }
    }
    $cap = (int)($cfg['max_trades_per_day'] ?? 25);
    if ($cap > 0 && pkm_count($db, 'SELECT COUNT(*) FROM pkm_trade_log WHERE player = ? AND created > ?', [(int)$me['id'], time() - 86400]) >= $cap) {
        throw new PkmError("You've reached today's trade limit ($cap). Try again tomorrow.", 429);
    }
}

/** A pending offer goes back to its owner's list, and the other player's Pokémon returns to their Home box. */
function pkm_trade_release(PDO $db, array $r, string $why): void
{
    $db->prepare('INSERT INTO pkm_home (owner, mon, created, from_name) VALUES (?, ?, ?, ?)')->execute([(int)$r['taker'], $r['taker_mon'], time(), $why]);
    $db->prepare("UPDATE pkm_trades SET status = 'open', taker = NULL, taker_name = NULL, taker_mon = NULL, pending_at = NULL WHERE id = ? AND status = 'pending'")->execute([(int)$r['id']]);
}

/** Pending offers nobody answered in time go back (runs now and then, not on every request). */
function pkm_trade_sweep(PDO $db): void
{
    $st = $db->prepare("SELECT id, taker, taker_mon FROM pkm_trades WHERE status = 'pending' AND pending_at < ? LIMIT 20");
    $st->execute([time() - PKM_TRADE_PENDING_TTL]);
    foreach ($st->fetchAll() as $r) {
        $db->beginTransaction();
        try { pkm_trade_release($db, $r, 'Trade expired'); $db->commit(); } catch (PDOException $e) { $db->rollBack(); }
    }
}

/** Returns null when the action isn't one of these. */
function pkm_handle_safety(PDO $db, array $cfg, string $a, array $in, array $me): ?array
{
    $now = time();
    $pid = (int)$me['id'];
    switch ($a) {
        // The player who owns the offer confirms the offered Pokémon: the trade is final from here.
        case 'trade_confirm': {
            $db->beginTransaction();
            $st = $db->prepare("SELECT id, owner, mon, taker, taker_name, taker_mon FROM pkm_trades WHERE id = ? AND owner = ? AND status = 'pending'" . pkm_lock($db));
            $st->execute([(int)($in['id'] ?? 0), $pid]);
            $r = $st->fetch();
            if (!$r) { $db->rollBack(); throw new PkmError('That offer is no longer waiting for you.'); }
            $up = $db->prepare("UPDATE pkm_trades SET status = 'done', done_at = ? WHERE id = ? AND status = 'pending'");
            $up->execute([$now, (int)$r['id']]);
            if ($up->rowCount() !== 1) { $db->rollBack(); throw new PkmError('That offer just changed.'); }
            $db->commit();
            pkm_log_trade($db, $pid, 'gts', pkm_mon_out($r['mon']), pkm_mon_out($r['taker_mon']), (string)$r['taker_name']);
            pkm_log_trade($db, (int)$r['taker'], 'gts', pkm_mon_out($r['taker_mon']), pkm_mon_out($r['mon']), $me['name']);
            return ['confirmed' => true];
        }
        // The owner says no: the other player's Pokémon goes to their Home box and the offer opens again.
        case 'trade_decline': {
            $db->beginTransaction();
            $st = $db->prepare("SELECT id, taker, taker_mon FROM pkm_trades WHERE id = ? AND owner = ? AND status = 'pending'" . pkm_lock($db));
            $st->execute([(int)($in['id'] ?? 0), $pid]);
            $r = $st->fetch();
            if (!$r) { $db->rollBack(); throw new PkmError('That offer is no longer waiting for you.'); }
            pkm_trade_release($db, $r, 'Trade declined');
            $db->commit();
            return ['reopened' => true];
        }
        // The player who made the offer takes it back before the owner answers.
        case 'trade_withdraw': {
            $db->beginTransaction();
            $st = $db->prepare("SELECT id, taker, taker_mon FROM pkm_trades WHERE id = ? AND taker = ? AND status = 'pending'" . pkm_lock($db));
            $st->execute([(int)($in['id'] ?? 0), $pid]);
            $r = $st->fetch();
            if (!$r) { $db->rollBack(); throw new PkmError('That trade is already decided.'); }
            $db->prepare("UPDATE pkm_trades SET status = 'open', taker = NULL, taker_name = NULL, taker_mon = NULL, pending_at = NULL WHERE id = ?")->execute([(int)$r['id']]);
            $db->commit();
            return ['mon' => pkm_mon_out($r['taker_mon'])];
        }
        // Trades you offered a Pokémon for: waiting for the owner, or confirmed and ready to collect.
        case 'trade_theirs': {
            pkm_trade_sweep($db);
            $st = $db->prepare("SELECT t.id, t.mon, t.status, t.taker_mon, t.created, p.name AS owner_name FROM pkm_trades t JOIN pkm_players p ON p.id = t.owner WHERE t.taker = ? AND (t.status = 'pending' OR (t.status = 'done' AND t.taker_claimed = 0)) ORDER BY t.id DESC LIMIT 20");
            $st->execute([$pid]);
            $rows = [];
            foreach ($st->fetchAll() as $r) $rows[] = ['id' => (int)$r['id'], 'status' => $r['status'], 'get' => pkm_mon_out($r['mon']), 'gave' => pkm_mon_out($r['taker_mon']), 'owner' => $r['owner_name']];
            return ['trades' => $rows];
        }
        case 'trade_taker_claim': {
            $db->beginTransaction();
            $st = $db->prepare("SELECT t.id, t.mon, p.name AS owner_name FROM pkm_trades t JOIN pkm_players p ON p.id = t.owner WHERE t.id = ? AND t.taker = ? AND t.status = 'done' AND t.taker_claimed = 0" . pkm_lock($db));
            $st->execute([(int)($in['id'] ?? 0), $pid]);
            $r = $st->fetch();
            if (!$r) { $db->rollBack(); throw new PkmError('Nothing to collect for that trade.'); }
            $db->prepare('UPDATE pkm_trades SET taker_claimed = 1 WHERE id = ?')->execute([(int)$r['id']]);
            $db->commit();
            return ['mon' => pkm_mon_out($r['mon']), 'from' => $r['owner_name']];
        }
        // What the trade rules are right now, so the game can show them.
        case 'trade_rules': {
            $hours = (float)($cfg['trade_min_age_hours'] ?? 24);
            $left = max(0, (int)$me['created'] + (int)round($hours * 3600) - $now);
            return ['minAgeHours' => $hours, 'waitSeconds' => $left, 'maxPerDay' => (int)($cfg['max_trades_per_day'] ?? 25),
                'usedToday' => pkm_count($db, 'SELECT COUNT(*) FROM pkm_trade_log WHERE player = ? AND created > ?', [$pid, $now - 86400])];
        }
    }
    return null;
}
