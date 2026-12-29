-- Pokémon Battle (Full Edition) online server tables (MySQL / MariaDB).
-- Import this in GoDaddy cPanel → phpMyAdmin → your database → Import.
-- (The API also creates these tables by itself on the first request if they are missing.)
-- Tables and columns added after 4.2 (including 4.7: pkm_coop, pkm_coop_claims, pkm_players.reg_ip, pkm_trades.pending_at / taker_claimed)
-- are always created and updated by the API itself (see pkm_steps3, pkm_steps4 and pkm_steps5), so you don't need to import them here.

CREATE TABLE IF NOT EXISTS pkm_players (
  id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
  sec_hash CHAR(64) NOT NULL,
  name VARCHAR(16) NOT NULL,
  created INT NOT NULL,
  last_seen INT NOT NULL,
  banned TINYINT NOT NULL DEFAULT 0,
  friend_code VARCHAR(12) NULL,
  badges VARCHAR(200) NULL,
  INDEX idx_players_fc (friend_code)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS pkm_trades (
  id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
  owner INT NOT NULL,
  mon TEXT NOT NULL,
  want VARCHAR(40) NULL,
  status VARCHAR(10) NOT NULL DEFAULT 'open',
  taker INT NULL,
  taker_name VARCHAR(16) NULL,
  taker_mon TEXT NULL,
  claimed TINYINT NOT NULL DEFAULT 0,
  created INT NOT NULL,
  done_at INT NULL,
  INDEX idx_trades_status (status, created),
  INDEX idx_trades_owner (owner)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS pkm_home (
  id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
  owner INT NOT NULL,
  mon TEXT NOT NULL,
  created INT NOT NULL,
  INDEX idx_home_owner (owner)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS pkm_wonder (
  id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
  owner INT NOT NULL,
  mon TEXT NOT NULL,
  created INT NOT NULL,
  matched TINYINT NOT NULL DEFAULT 0,
  result_mon TEXT NULL,
  result_from VARCHAR(16) NULL,
  claimed TINYINT NOT NULL DEFAULT 0,
  INDEX idx_wonder_match (matched, created),
  INDEX idx_wonder_owner (owner)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS pkm_rate (
  k VARCHAR(100) NOT NULL PRIMARY KEY,
  n INT NOT NULL,
  t INT NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Added in game version 4.3 (live battles, leaderboards, events, friends, replays, contests)
CREATE TABLE IF NOT EXISTS pkm_meta (k VARCHAR(40) NOT NULL PRIMARY KEY, v VARCHAR(255) NOT NULL) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
INSERT INTO pkm_meta (k, v) VALUES ('schema', '2') ON DUPLICATE KEY UPDATE v = '2';
CREATE TABLE IF NOT EXISTS pkm_live (id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY, code VARCHAR(8) NOT NULL, host INT NOT NULL, host_name VARCHAR(16) NOT NULL, host_team TEXT NOT NULL,
  guest INT NULL, guest_name VARCHAR(16) NULL, guest_team TEXT NULL, guest_move TEXT NULL, state TEXT NULL, status VARCHAR(8) NOT NULL, turn INT NOT NULL DEFAULT 0, created INT NOT NULL, updated INT NOT NULL,
  INDEX idx_live_code (code, status)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
CREATE TABLE IF NOT EXISTS pkm_scores (player INT NOT NULL, board VARCHAR(20) NOT NULL, score INT NOT NULL, updated INT NOT NULL, PRIMARY KEY (player, board), INDEX idx_scores_board (board, score)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
CREATE TABLE IF NOT EXISTS pkm_events (id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY, kind VARCHAR(10) NOT NULL, title VARCHAR(80) NOT NULL, data TEXT NOT NULL, starts INT NOT NULL, ends INT NOT NULL) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
CREATE TABLE IF NOT EXISTS pkm_raid_hits (event VARCHAR(30) NOT NULL, player INT NOT NULL, dmg BIGINT NOT NULL DEFAULT 0, hits INT NOT NULL DEFAULT 0, day VARCHAR(10) NOT NULL, claimed TINYINT NOT NULL DEFAULT 0, PRIMARY KEY (event, player)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
CREATE TABLE IF NOT EXISTS pkm_gift_claims (event VARCHAR(30) NOT NULL, player INT NOT NULL, PRIMARY KEY (event, player)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
CREATE TABLE IF NOT EXISTS pkm_friends (a INT NOT NULL, b INT NOT NULL, created INT NOT NULL, PRIMARY KEY (a, b)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
CREATE TABLE IF NOT EXISTS pkm_fgifts (id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY, sender INT NOT NULL, receiver INT NOT NULL, kind VARCHAR(8) NOT NULL, payload TEXT NOT NULL, created INT NOT NULL, claimed TINYINT NOT NULL DEFAULT 0, INDEX idx_fgifts_to (receiver, claimed)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
CREATE TABLE IF NOT EXISTS pkm_replays (id VARCHAR(12) NOT NULL PRIMARY KEY, owner INT NOT NULL, title VARCHAR(80) NOT NULL, result VARCHAR(20) NOT NULL, body MEDIUMTEXT NOT NULL, created INT NOT NULL) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
CREATE TABLE IF NOT EXISTS pkm_contest (week VARCHAR(10) NOT NULL, cat VARCHAR(10) NOT NULL, player INT NOT NULL, mon TEXT NOT NULL, score INT NOT NULL, created INT NOT NULL, PRIMARY KEY (week, cat, player)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
CREATE TABLE IF NOT EXISTS pkm_contest_claims (week VARCHAR(10) NOT NULL, cat VARCHAR(10) NOT NULL, player INT NOT NULL, PRIMARY KEY (week, cat, player)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
