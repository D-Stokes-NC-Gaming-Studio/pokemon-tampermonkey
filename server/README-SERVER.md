# Pokémon Battle online server (GoDaddy setup)

This folder is the game's online server. It runs **GTS trades**, the **Home box**, **Wonder Trade**, **live battles**, **leaderboards**, **events** (weekly gift, shared raid, Safari outbreak), **friends and gifts**, **shared replays** and **online contests**, plus an **admin page**.
It's plain PHP with MySQL, so it runs on GoDaddy shared hosting (cPanel) with nothing extra to install.
The game calls `https://dstokesncstudio.com/poke/api/`.

## Files

| File | What it does |
|---|---|
| `poke/api/index.php` | The only public file. Every request goes here (`index.php?a=<action>`). |
| `poke/api/lib.php` | Core server code (accounts, GTS, Home, Wonder Trade, checks, rate limits). Blocked from the web. |
| `poke/api/social.php` | Live battles, leaderboards, events, friends, replays, contests. Blocked from the web. |
| `poke/api/admin.php` | The admin page (needs `admin_password` in config.php). |
| `poke/api/replay.php` | Public page that plays a shared replay: `replay.php?id=...`. |
| `poke/api/more.php` | 4.4 actions (ranked live battles, chat, guilds, checked Tower, profiles, reports, dex). Blocked from the web. |
| `poke/api/extra.php` | 4.5 actions (quick match, best of 3, guild chat/shop/ranks, season prizes, GTS matches + history, Frontier, likes, community goal). Blocked from the web. |
| `poke/api/profile.php` | Public trainer profile: `profile.php?c=<friend code>` (only if the player made it public). |
| `poke/api/config.sample.php` | Copy to `config.php` and fill in your database details. |
| `poke/api/schema.sql` | The database tables (MySQL). |
| `poke/api/.htaccess` | Blocks direct access to everything except `index.php`. |

## Setup (about 10 minutes)

1. **Make a database.** In cPanel, open **MySQL® Databases**:
   - Create a database, for example `poke`. cPanel adds your account prefix, so it becomes something like `cpuser_poke`.
   - Create a user with a strong password.
   - Add the user to the database with **All Privileges**.
2. **Make the tables.** Open **phpMyAdmin**, click your database, choose **Import**, and pick `poke/api/schema.sql`.
   This step is optional: the API also creates the tables itself on the first request.
3. **Upload the files.** In **File Manager**, go to `public_html` and create the folders `poke/api`.
   Upload `index.php`, `lib.php`, `social.php`, `more.php`, `extra.php`, `admin.php`, `replay.php`, `profile.php`, `config.sample.php`, `schema.sql` and `.htaccess` into `public_html/poke/api/`.
   Turn on **Show Hidden Files** in File Manager's settings so you can see `.htaccess`.
4. **Fill in the config.** In `public_html/poke/api/`, copy `config.sample.php` to `config.php`. Edit it:
   ```php
   'dsn'  => 'mysql:host=localhost;dbname=cpuser_poke;charset=utf8mb4',
   'user' => 'cpuser_pokeuser',
   'pass' => 'your-password',
   ```
5. **Pick PHP 8.** In cPanel, open **Select PHP Version** (or **MultiPHP Manager**) and choose PHP 8.0 or newer.
   Make sure the `pdo_mysql` extension is ticked. It usually is by default.
6. **Test it.** Open `https://dstokesncstudio.com/poke/api/?a=hello` in your browser. You should see:
   ```json
   {"ok":true,"name":"Pokémon Battle server","version":1,"time":...}
   ```
   - If you see `"The server is not set up yet (config.php is missing)."`, step 4 isn't done.
   - If you see `"Server error"`, the database name, user or password in `config.php` is wrong.

That's it. In the game, open the Poké Ball menu → **🌐 Online: GTS, Home, Wonder** → **Connect to the game server**.

## Updating from an older server

Upload the new PHP files over the old ones and keep your `config.php`. On the first request, the server adds the new tables and columns by itself. Nothing in the database is lost.

## Admin page

1. In `config.php`, set `'admin_password'`. The best choice is a hash, which you can make in cPanel's **Terminal**:
   ```
   php -r "echo password_hash('your-long-password', PASSWORD_DEFAULT);"
   ```
   Paste the result (it starts with `$2y# Pokémon Battle online server (GoDaddy setup)

This folder is the game's online server. It runs **GTS trades**, the **Home box**, **Wonder Trade**, **live battles**, **leaderboards**, **events** (weekly gift, shared raid, Safari outbreak), **friends and gifts**, **shared replays** and **online contests**, plus an **admin page**.
It's plain PHP with MySQL, so it runs on GoDaddy shared hosting (cPanel) with nothing extra to install.
The game calls `https://dstokesncstudio.com/poke/api/`.

## Files

| File | What it does |
|---|---|
| `poke/api/index.php` | The only public file. Every request goes here (`index.php?a=<action>`). |
| `poke/api/lib.php` | Core server code (accounts, GTS, Home, Wonder Trade, checks, rate limits). Blocked from the web. |
| `poke/api/social.php` | Live battles, leaderboards, events, friends, replays, contests. Blocked from the web. |
| `poke/api/admin.php` | The admin page (needs `admin_password` in config.php). |
| `poke/api/replay.php` | Public page that plays a shared replay: `replay.php?id=...`. |
| `poke/api/config.sample.php` | Copy to `config.php` and fill in your database details. |
| `poke/api/schema.sql` | The database tables (MySQL). |
| `poke/api/.htaccess` | Blocks direct access to everything except `index.php`. |

## Setup (about 10 minutes)

1. **Make a database.** In cPanel, open **MySQL® Databases**:
   - Create a database, for example `poke`. cPanel adds your account prefix, so it becomes something like `cpuser_poke`.
   - Create a user with a strong password.
   - Add the user to the database with **All Privileges**.
2. **Make the tables.** Open **phpMyAdmin**, click your database, choose **Import**, and pick `poke/api/schema.sql`.
   This step is optional: the API also creates the tables itself on the first request.
3. **Upload the files.** In **File Manager**, go to `public_html` and create the folders `poke/api`.
   Upload `index.php`, `lib.php`, `social.php`, `admin.php`, `replay.php`, `config.sample.php`, `schema.sql` and `.htaccess` into `public_html/poke/api/`.
   Turn on **Show Hidden Files** in File Manager's settings so you can see `.htaccess`.
4. **Fill in the config.** In `public_html/poke/api/`, copy `config.sample.php` to `config.php`. Edit it:
   ```php
   'dsn'  => 'mysql:host=localhost;dbname=cpuser_poke;charset=utf8mb4',
   'user' => 'cpuser_pokeuser',
   'pass' => 'your-password',
   ```
5. **Pick PHP 8.** In cPanel, open **Select PHP Version** (or **MultiPHP Manager**) and choose PHP 8.0 or newer.
   Make sure the `pdo_mysql` extension is ticked. It usually is by default.
6. **Test it.** Open `https://dstokesncstudio.com/poke/api/?a=hello` in your browser. You should see:
   ```json
   {"ok":true,"name":"Pokémon Battle server","version":1,"time":...}
   ```
   - If you see `"The server is not set up yet (config.php is missing)."`, step 4 isn't done.
   - If you see `"Server error"`, the database name, user or password in `config.php` is wrong.

That's it. In the game, open the Poké Ball menu → **🌐 Online: GTS, Home, Wonder** → **Connect to the game server**.

) as the value. A plain long password also works.
2. Open `https://dstokesncstudio.com/poke/api/admin.php` and sign in.

Here is what each page lets you do:
- **Dashboard:** see counts and a players-per-day chart for the last 30 days, and close every live battle.
- **Admin log:** every admin action, with the time and a short hash of the admin's IP.
- **Names:** a blocked-words list for trainer and guild names, plus a button to rename everyone whose name contains one.
- **Reports:** reports players sent from the game (cheating, bad name, spam, trade scam). Ban the player or dismiss the report.
- **Chat, Guilds:** remove chat messages or whole guilds.
- **Players:** search, ban (this also removes their open GTS offers), unban, suspend for 24 hours or 7 days, or rename.
- **GTS trades, Wonder Trade:** remove bad offers.
- **Events:** add a Mystery Gift (coins plus items), a shared raid (species, level, HP), a Safari outbreak, a **community catch goal** (species, special move for the reward, catches needed), or a **seasonal place** (place name, icon, costume emoji, Pokémon list, levels) with start and end dates. When no event is running, the server uses the weekly defaults.
- **Leaderboards, Contests, Replays:** delete entries.

Safety measures:
- Sign-ins are limited to 10 tries an hour.
- The session cookie is HttpOnly and SameSite=Strict.
- Every button needs a CSRF token.
- The page can't be put in a frame.

## How it works

- **Accounts.** The game makes an account the first time a player connects.
  - It gets a player number and a random 64-character secret, which the game keeps in Tampermonkey storage.
  - The server stores only a SHA-256 hash of the secret.
  - The **link code** (`PKH1.<number>.<secret>`) signs the same account in on another browser. That's how Home works across browsers.
- **GTS.** A player puts up a Pokémon, optionally asking for a species. Another player takes it by giving one of theirs.
  - The swap is one database transaction, so two people can't take the same offer.
  - The first player collects their new Pokémon the next time they open Online.
- **Home.** A private box of up to 60 Pokémon per account.
- **Wonder Trade.** A Pokémon you send is matched with the oldest one waiting from another player.
  - If nobody is waiting, yours waits, and you collect your new Pokémon later.
  - Without the server, the game falls back to a random Pokémon from a built-in list.
- **Checks.** The server cleans every Pokémon it receives:
  - Species and move names must be simple slugs.
  - Level is clamped to 1–100 and IVs to 0–31.
  - Held items are always removed.
  - Requests over 16 KB are rejected.
  - Each visitor gets 90 requests a minute and can make 5 new accounts an hour.
  - Every query uses prepared statements.
- **Honor system.** Like the trade codes, the server can't prove a Pokémon was caught legitimately. It only makes sure the data is sane.

## Settings (`config.php`)

| Key | Default | Meaning |
|---|---|---|
| `allow_register` | `true` | Set to `false` to stop new accounts. |
| `max_home` | `60` | Pokémon per player in Home. |
| `max_open_trades` | `5` | Open GTS offers per player. |
| `max_wonder_waiting` | `3` | Pokémon per player waiting in Wonder Trade. |
| `rate_per_minute` | `90` | Requests per minute per visitor. |
| `register_per_hour` | `5` | New accounts per hour per visitor. |
| `expire_days` | `30` | GTS offers older than this stop showing in the list. |
| `raid_hp` | `300000` | HP of the default weekly shared raid boss. |
| `admin_password` | `''` | Turns on admin.php (empty = off). |
| `tower_min_seconds` | `15` | A checked Battle Tower win only counts this many seconds after the previous one. |
| `guild_raid_hp` | `200000` | HP of each guild's weekly raid boss. |
| `guild_max` | `30` | Members per guild. |
| `community_goal` | `300` | Catches needed for the default weekly community goal. |

## Actions (for reference)

All actions are `POST` with a JSON body. Signed-in actions include `"pid"` and `"sec"`.

- `hello` (GET is fine), `register {name}`, `me`, `rename {name}`
- `trade_list {species?}`, `trade_create {mon, want?}`, `trade_cancel {id}`, `trade_accept {id, mon}`, `trade_mine`, `trade_claim {id}`
- `home_list`, `home_deposit {mon}`, `home_withdraw {id}`
- `wonder_send {mon}`, `wonder_mine`, `wonder_claim {id}`, `wonder_cancel {id}`
- `profile {badges}`, `score_submit {board, score}`, `score_top {board}`
- `events`, `gift_claim {id}`, `raid_hit {id, dmg}`, `raid_claim {id}`
- `friend_me`, `friend_add {code}`, `friend_list`, `friend_remove {pid}`, `fgift_send {to, kind, ...}`, `fgift_inbox`, `fgift_claim {id}`
- `replay_share {title, result, lines}`, `replay_get {id}` (no sign-in)
- `contest_enter {cat, mon, score}`, `contest_board {cat}`, `contest_claim {cat}`
- 4.4: `live_watch {code}`, `rating_me`, `rating_top`, `chat_post {msg, sp}`, `chat_list`, `report {target, reason}`, `guild_create {name, tag}`, `guild_join {tag}`, `guild_leave`, `guild_info`, `guild_raid_hit {id, dmg}`, `guild_raid_claim`, `guild_top`, `tower_start`, `tower_win {run, streak}`, `tower_end {run}`, `profile_full {team, look, stats, public}`, `dex_sync {names}`, `home_send {to, mon}`
- 4.5: `queue_join {team}`, `queue_status`, `queue_leave`, `guild_chat_post {msg, sp}`, `guild_chat_list`, `guild_me`, `guild_shop_buy {item}`, `guild_role {target, do: promote|demote|kick}`, `season_claim {season}`, `trade_match {have, wish}`, `trade_history`, `frontier_progress {facility, n}`, `profile_like {code}`, `community`, `community_catch {id, species}`, `community_claim`
- `live_create {team, ranked?, bo3?}`, `live_join {code, team}`, `live_get {id}`, `live_move {id, turn, move}`, `live_state {id, turn, state}`, `live_leave {id}`

Live battles work like this: the host's game runs the real battle and posts a short state every turn. The guest's game shows that state and sends one move per turn. Scores, contest appeal and raid damage come from the players' games, so they're on the honor system. The server caps them (raid hits at 60,000 damage and 5 fights a day, contest appeal at 999), and the admin page can delete bad entries. Since 4.4 the **Tower** leaderboard only takes server-checked runs: wins must come in order and at least `tower_min_seconds` apart. Ranked live results come from the host's game.

A Pokémon (`mon`) looks like this:

```json
{"s":"pikachu","l":25,"i":31,"n":"jolly","a":"static","m":["thunderbolt"],"h":"","x":1,"g":"female"}
```

The fields are: species, level, IV, nature, ability, moves, held item (always empty), shiny, gender.

## Testing a different server

In the game: **Options & tools → Game → Game server**. Enter another `https://` address (for example a staging folder), or leave it empty for the default.
