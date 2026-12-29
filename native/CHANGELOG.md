# Pokemon Battle Native: release notes

Windows app (no browser). Download `Pokemon.Battle.Setup.exe` from the release and run it. The app updates itself.
Each section below is the text of that GitHub release.

## 2.20.0
**Battle room: trainer cards, pet emotes, day and night, mini-games.**
- **Trainer cards.** Click a trainer and pick See trainer card. My card shows your own.
- **Pet emotes.** Hop, Spin, Love and Sleep buttons (or Ctrl+1-4). Everyone in the room sees your pet do it.
- **Day and night.** The room follows your PC clock: evening glow, then night with lamp light around the plaza, trainers and windows. The Sky button forces day or night.
- **Plaza mini-games.** Berry rush: berries pop up on the plaza, walk over them to grab them (5 coins, golden berry 15 coins), top trainer wins each 10-minute round. Rock paper scissors with any trainer.
- **Fix:** the battle room no longer says Sign in first when the Node server cannot reach the database; it checks your account with the PHP server instead.
- **Fix:** Settings no longer hides the server and save folder text behind the server status card.

## 2.19.1
**Node server by default.**
- The game now uses the new Node server (https://a819b3tm44.c44.airoapp.ai) without any setup.
- If Node is down, slow or sends a wrong page, the game uses the PHP server instead, and tries Node again after 2 minutes.
- Settings > Server address: leave it empty for Node with PHP backup, or type php to use only the PHP server.

## 2.19.0
**Battle room update.**
- **One room per region.** Nine themed maps: Kanto town, Johto shrine, Hoenn lake and palms, Sinnoh snow, Unova city blocks, Kalos hedge garden, Alola beach, Galar fields, Paldea desert. Pick one with the Region button.
- **Battle pads.** Stand on one red pad while another trainer stands on the other, and a battle challenge is sent.
- **Pets.** A Pokemon follows you around, and others see it follow you. Pick it with the Pet button.
- **Mute and block.** Click a trainer to mute their chat or block them (hidden, no requests). The Chat button turns all chat off or clears your lists.
- Outfits now also recolour the female sprite.
- Fix: holding Shift with an arrow key no longer jumps to the chat box.
## 2.18.0
**Battle room: outfits and emotes.**
- Your room sprite wears the outfit you picked on the Trainer page (the cap and jacket take its colours). Others see it too.
- 8 emotes (Heart, Wow, Huh?, Smile, Sad, Music, Angry, Zzz). Press keys 1 to 8 or click the buttons. A bubble shows over your head for 3 seconds.
- `build.ps1` builds, tests and copies to `dist` in one go, and can bump the version.
## 2.17.0
**Battle room.** A new "Room" page where trainers walk around as 32x32 sprites (walk, Shift to run, male or female look).
- Chat with Enter (80 letters, blocked words are refused). Chat bubbles show over heads.
- Click a trainer: challenge to a friendly battle, or offer a trade. Trades use the safe two-step server trade.
- Needs the Node server (Settings > Server address).

**Quick match.** PvP tab has a Quick match (ranked) button and shows how many players are waiting.
**Node server:** Battle Tower, community goal, replays and contests now run in Node. New admin pages: Server log and Battle room.

## 2.16.0
- The title bar shows which server answers: Node, PHP, or "PHP backup (Node is down)".
- Node server now runs guilds, the shared raid, weekly events and gifts, and the quick match queue.
- Admin: Live battles page (close a battle, clear the queue).

## 2.15.0
- Node server now runs PvP (best-of-3, ranked Elo, spectate), friends and friend gifts.
- Admin: Chat page and Report log page.
- Battle speed option in Settings (1x, 2x, 4x, 8x).
- Server status light in Settings (green, orange when on the PHP backup, red).
- A GitHub Action builds the Setup.exe when a tag like `native-v2.15.0` is pushed.
- PHP is the backup: if Node is down, the game switches to PHP by itself.

## 2.14.0
- Node server: register, rename, chat, GTS trades, Wonder Trade and Home box. WebSocket push for PvP. Admin page at `/admin`.

## 2.13.0
- Spikes, Toxic Spikes, Sunny Day, Rain Dance (and Sandstorm, Hail) as moves. Foes use Tailwind, Reflect and other field moves when they help.
- Weather events marked with `*` on the Explore tabs.
- First Node.js server (hello, trades list, scores, season prize, profile likes, reports).

## 2.12.0
- Battle screen shows Trick Room, Tailwind, Reflect, Light Screen and Stealth Rock with turns left.
- Reflect, Light Screen and Stealth Rock moves. Click a map region to see its gyms and rival.
- Habitat hunt streak raises shiny odds.

## 2.11.0
- Trick Room and Tailwind. World map and Habitat map. List of who liked your profile. Tower and Camp season missions.

## 2.10.0
- Season pass (weekly missions, 20 tiers, bonus track, ranking, villain outfits).
- Profile backgrounds and likes, GTS wish-list matches, map weather events, Pokedex entry text, reports, rival dialogue.

## 2.9.0
- Rotation battles, gym puzzles, rival quests, Alola and Galar trials, GTS trade chat.