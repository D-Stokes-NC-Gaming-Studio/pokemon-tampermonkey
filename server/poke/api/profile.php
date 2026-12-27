<?php
// Public trainer profile: /poke/api/profile.php?c=<12-digit friend code>
// Only shown when the player turned "Public profile" on in the game (Online → Friends).
declare(strict_types=1);
require __DIR__ . '/lib.php';

header('Content-Type: text/html; charset=utf-8');
header('X-Content-Type-Options: nosniff');
header('X-Frame-Options: DENY');
header('Referrer-Policy: no-referrer');
header("Content-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; img-src https://play.pokemonshowdown.com; base-uri 'none'; form-action 'none'");

$h = static fn($s) => htmlspecialchars((string)$s, ENT_QUOTES | ENT_SUBSTITUTE, 'UTF-8');
$code = preg_replace('/\D/', '', (string)($_GET['c'] ?? '')) ?? '';
$p = null;
$err = '';
try {
    $cfg = pkm_config();
    $db = pkm_db($cfg);
    pkm_rate($db, 'profile', 120, 60);
    $st = $db->prepare('SELECT id, name, badges, profile, public_profile, created, last_seen FROM pkm_players WHERE friend_code = ? AND banned = 0');
    $st->execute([$code]);
    $r = $st->fetch();
    if (!$r || !(int)$r['public_profile']) throw new PkmError('This trainer profile is private or doesn\'t exist.', 404);
    $likes = pkm_count($db, 'SELECT COUNT(*) FROM pkm_likes WHERE target = ?', [(int)$r['id']]);
    $p = ['likes' => $likes, 'name' => $r['name'], 'badges' => pkm_badges_out($r['badges']), 'data' => json_decode((string)$r['profile'], true) ?: [], 'created' => (int)$r['created'], 'seen' => (int)$r['last_seen'], 'rating' => pkm_rating($db, (int)$r['id'])];
} catch (Throwable $e) {
    http_response_code($e instanceof PkmError ? $e->http : 500);
    $err = $e instanceof PkmError ? $e->getMessage() : 'The profile could not be loaded.';
}
$BADGES = ['champ' => ['🏆', 'Champion'], 'champ8' => ['👑', 'Champion of every region'], 'allbadges' => ['🎖️', 'All 64 Gym badges'], 'dex100' => ['📕', '100 Pokédex entries'], 'dex500' => ['📚', '500 Pokédex entries'],
    'shiny' => ['✨', 'Shiny hunter'], 'tower50' => ['🗼', '50-win Tower streak'], 'villain' => ['🦹', 'Stopped a villain team'], 'nuzlocke' => ['🪦', 'Nuzlocke trainer'], 'master' => ['🎀', 'Master Contest winner']];
$BGS = ['linear-gradient(180deg,#111421,#1b2140)', 'linear-gradient(180deg,#0f2a1a,#1f4d2e)', 'linear-gradient(180deg,#2a1020,#5a1f3a)', 'linear-gradient(180deg,#0a2a40,#1a5a7a)',
    'linear-gradient(180deg,#3a2a0a,#7a5a1a)', 'radial-gradient(circle at 30% 20%,#3a2a6a,#111421 70%)', 'linear-gradient(180deg,#1a1a1a,#3a3a3a)', 'linear-gradient(180deg,#402010,#a04020)'];
$COLORS = [['#1f6fe0', '#7a2fb5'], ['#d6322a', '#7a1414'], ['#2f9e5a', '#14522e'], ['#d6a12a', '#7a5414'], ['#e05aa0', '#7a2f6a'], ['#2a2f5a', '#0e1128']];
?><!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title><?= $p ? $h($p['name']) . ' · ' : '' ?>Pokémon Battle trainer</title>
<style>
body{margin:0;font:15px/1.45 system-ui,sans-serif;background:#111421;color:#e8eaf6;display:flex;justify-content:center}
main{width:min(720px,94vw);padding:24px 0}
.card{border-radius:18px;padding:18px;display:flex;gap:16px;align-items:center;color:#fff}
.card img{width:110px;height:110px;image-rendering:pixelated}
h1{margin:0;font-size:24px}.dim{opacity:.75;font-size:13px}
.badges span{font-size:20px;margin-right:4px}
.stats{display:grid;grid-template-columns:repeat(auto-fill,minmax(130px,1fr));gap:8px;margin:14px 0}
.stats div{background:#1b1f33;border-radius:12px;padding:10px;text-align:center}.stats b{display:block;font-size:22px}
.team{display:grid;grid-template-columns:repeat(auto-fill,minmax(105px,1fr));gap:8px}
.team div{background:#1b1f33;border-radius:12px;padding:8px;text-align:center;font-size:13px}.team img{width:72px;height:72px;image-rendering:pixelated}
.err{background:#5a1f1f;padding:12px;border-radius:10px}
.team.fav div{background:linear-gradient(180deg,#3a3060,#1b1f33);outline:1px solid #ffcb05}
</style></head><body><main>
<?php if ($p):
    $d = $p['data']; $look = $d['look'] ?? []; $c = $COLORS[(int)($look['color'] ?? 0)] ?? $COLORS[0]; $s = $d['stats'] ?? []; $bg = $BGS[(int)($d['bg'] ?? 0)] ?? $BGS[0]; ?>
<style>body{background:<?= $bg ?>;background-attachment:fixed}</style>
<div class="card" style="background:linear-gradient(120deg,<?= $c[0] ?>,<?= $c[1] ?>)">
  <img src="https://play.pokemonshowdown.com/sprites/trainers/<?= $h(pkm_slug($look['sprite'] ?? '') ?: 'red') ?>.png" alt="">
  <div><h1><?= $h($p['name']) ?></h1><div><?= $h($look['title'] ?? '') ?></div>
  <div class="badges"><?php foreach ($p['badges'] as $b) if (isset($BADGES[$b])) echo '<span title="' . $h($BADGES[$b][1]) . '">' . $BADGES[$b][0] . '</span>'; ?></div>
  <div class="dim">Trainer since <?= $h(date('M j, Y', $p['created'])) ?> · last seen <?= $h(date('M j', $p['seen'])) ?> · 👍 <?= (int)$p['likes'] ?> like<?= (int)$p['likes'] === 1 ? '' : 's' ?></div></div>
</div>
<div class="stats">
  <div><b><?= (int)($s['dex'] ?? 0) ?></b>Pokédex</div><div><b><?= (int)($s['badges'] ?? 0) ?></b>Gym badges</div><div><b><?= (int)($s['champs'] ?? 0) ?></b>Leagues won</div>
  <div><b><?= (int)($s['tower'] ?? 0) ?></b>Best Tower streak</div><div><b><?= (int)($s['shinies'] ?? 0) ?></b>Shiny species</div><div><b><?= (int)$p['rating']['rating'] ?></b>Live rating</div>
</div>
<?php if (!empty($d['favs'])): ?><h2>⭐ Favorites</h2>
<div class="team fav"><?php foreach ($d['favs'] as $m): ?>
  <div><img src="https://play.pokemonshowdown.com/sprites/<?= !empty($m['x']) ? 'gen5-shiny' : 'gen5' ?>/<?= $h($m['s']) ?>.png" alt=""><br><b><?= $h(ucwords(str_replace('-', ' ', $m['s']))) ?></b><?= !empty($m['x']) ? ' ✨' : '' ?><br><span class="dim">Lv <?= (int)$m['l'] ?></span></div>
<?php endforeach; ?></div><?php endif; ?>
<h2>Team</h2>
<div class="team"><?php foreach (($d['team'] ?? []) as $m): ?>
  <div><img src="https://play.pokemonshowdown.com/sprites/<?= !empty($m['x']) ? 'gen5-shiny' : 'gen5' ?>/<?= $h($m['s']) ?>.png" alt=""><br><b><?= $h(ucwords(str_replace('-', ' ', $m['s']))) ?></b><?= !empty($m['x']) ? ' ✨' : '' ?><br><span class="dim">Lv <?= (int)$m['l'] ?></span></div>
<?php endforeach; ?></div>
<?php else: ?>
<h1>Pokémon Battle trainer</h1><div class="err"><?= $h($err ?: 'Not found.') ?></div>
<?php endif; ?>
<p class="dim">Pokémon Battle (Full Edition) · a fan-made browser game</p>
</main></body></html>
