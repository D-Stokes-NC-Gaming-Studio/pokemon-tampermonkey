# Node.js backend (step 5: battle room)

Same API as the PHP server (`POST ?a=<action>`, JSON in, `{ok:true,...}` out). Same MySQL database.
PHP stays as the backup. Two safety nets:
1. Actions Node has not learned yet are forwarded to the PHP server (`PHP_FALLBACK_URL`).
2. If the Node server is down, the game retries on the PHP server by itself.

## Learned by Node
hello, register, rename, me, chat_post, chat_list, trade_list, trade_create, trade_cancel, trade_accept, trade_mine, trade_claim, trade_match, trade_history,
home_list, home_deposit, home_withdraw, wonder_send, wonder_mine, wonder_claim, wonder_cancel, score_submit, score_top, season_claim, profile_like, profile_likes, report.
Also in Node now: friend_me, friend_add, friend_remove, friend_list, fgift_send, fgift_inbox, fgift_claim (friends and gifts), rating_me, rating_top, and all of live PvP: live_create, live_join, live_get, live_move, live_state, live_leave, live_watch (best-of-3 and Elo ratings included).
Also in Node: events, gift_claim, raid_hit, raid_claim (shared raid), all guild actions (create, join, leave, info, raid, shop, chat, roles, top) and the quick match queue (queue_join, queue_status, queue_leave).
Still on PHP (forwarded): replays, contests, profile, dex sync, Battle Tower, community goal, frontier progress, home_send, score/ladder extras.

## PHP backup
Three layers: unknown actions go to PHP; if a Node action crashes, the same call is tried on PHP; if Node is down, the game itself switches to PHP. Settings in the game has a status light (green, orange = on PHP backup, red).

## Battle room (walking lobby)
The game page **Room** shows trainers walking around (a 32x32 sprite each). Over the same WebSocket (/ws) they chat (80 letters, blocked-word filter, 1 message per 1.5 s), challenge each other to a friendly battle and trade. Players show their outfit, a pet and can use 8 emotes. Each region has its own room (plaza-kanto, ...). Nothing about the room is saved in the database. The admin **Battle room** page shows who is in and the last 150 chat lines.
Also in Node now: tower_start/win/end (Battle Tower), community, community_catch, community_claim, replay_share, replay_get, contest_enter/board/claim, queue_size.
Quick match only pairs players who use this app (the queue has an pp column), so a native player never lands in a web-game battle.

## PvP over WebSockets
`wss://YOUR-ADDRESS/ws`. The battle still lives in the database (PHP or Node). Node only pushes "something changed" to the two players,
so the game stops polling every second. If the socket drops, the game goes back to polling. The PHP server has no socket, so PvP polls there as before.

## Admin page
Set `ADMIN_PASSWORD` (long!). Open `https://YOUR-ADDRESS/admin`. Dashboard, Reports (ban or dismiss), Report log (all reports, most reported), Live battles (close, clear the quick match queue), Server log (requests, errors, database), Battle room, Chat (remove or ban), Players (search, ban, unban), GTS, Wonder.
Without `ADMIN_PASSWORD` the page does not exist. The session lasts 8 hours.

## Deploy on GoDaddy ("Deploy your Node.js app")
1. Use `pokemon-battle-node.zip` (server.js, social.js, guilds.js, extras.js, ws.js, admin.js, package.json, .env.sample, this file). Pick **Upload a zip**.
2. Set `DB_HOST`, `DB_NAME`, `DB_USER`, `DB_PASS` (same as `config.php`), `PHP_FALLBACK_URL`, `ADMIN_PASSWORD`. Start command: `npm start`. Node 18+.
3. Open `https://YOUR-ADDRESS/?a=hello`. It must answer `"node":true`.
4. In the game: Settings > "Server address (PHP or Node)..." and paste `https://YOUR-ADDRESS/`. Empty = back to PHP.

## Check it without a database
`npm install` then `npm test`.

## Move one more action
Add a function to `actions` in `server.js` with the same name as the PHP `case`. It takes over at once.
