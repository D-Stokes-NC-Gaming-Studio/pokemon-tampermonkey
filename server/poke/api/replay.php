<?php
// Public page for a shared battle replay: /poke/api/replay.php?id=abc123defg
declare(strict_types=1);
require __DIR__ . '/lib.php';

$id = preg_replace('/[^a-z0-9]/', '', (string)($_GET['id'] ?? '')) ?? '';
$nonce = base64_encode(random_bytes(12));
header('Content-Type: text/html; charset=utf-8');
header('X-Content-Type-Options: nosniff');
header('X-Frame-Options: DENY');
header('Referrer-Policy: no-referrer');
header("Content-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; script-src 'nonce-$nonce'; img-src https:; base-uri 'none'; form-action 'none'");

$rep = null;
$err = '';
try {
    $cfg = pkm_config();
    $db = pkm_db($cfg);
    pkm_rate($db, 'replay', 120, 60);
    $rep = pkm_replay_get($db, $id);
} catch (Throwable $e) {
    $err = $e instanceof PkmError ? $e->getMessage() : 'The replay could not be loaded.';
}
$h = static fn($s) => htmlspecialchars((string)$s, ENT_QUOTES | ENT_SUBSTITUTE, 'UTF-8');
?><!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title><?= $rep ? $h($rep['title']) . ' · ' : '' ?>Pokémon Battle replay</title>
<style>
body{margin:0;font:15px/1.45 system-ui,sans-serif;background:#111421;color:#e8eaf6;display:flex;justify-content:center}
main{width:min(720px,94vw);padding:24px 0}
h1{font-size:20px;margin:0 0 4px}.dim{opacity:.7;font-size:13px}
.log{margin-top:14px;background:#1b1f33;border-radius:14px;padding:12px 16px;min-height:200px}
.log div{padding:3px 0;border-bottom:1px solid rgba(255,255,255,.05)}
.log div.new{animation:fade .35s}@keyframes fade{from{opacity:0;transform:translateY(4px)}}
button{font:inherit;padding:7px 14px;border-radius:10px;border:0;background:#ffcb05;color:#222;font-weight:700;cursor:pointer;margin-right:6px}
.err{background:#5a1f1f;padding:12px;border-radius:10px}
</style></head><body><main>
<?php if ($rep): ?>
<h1>⚔️ <?= $h($rep['title']) ?></h1>
<div class="dim"><?= $h($rep['result']) ?> · shared by <?= $h($rep['owner']) ?> · <?= $h(date('M j, Y', $rep['created'])) ?></div>
<p><button id="play" type="button">▶ Play</button><button id="all" type="button">Show all</button></p>
<div class="log" id="log" aria-live="polite"></div>
<script nonce="<?= $h($nonce) ?>">
const lines = <?= json_encode($rep['lines'], JSON_HEX_TAG | JSON_HEX_AMP | JSON_HEX_APOS | JSON_HEX_QUOT | JSON_UNESCAPED_UNICODE) ?>;
const log = document.getElementById("log");
let timer = null;
const add = (t) => { const d = document.createElement("div"); d.className = "new"; d.textContent = t; log.appendChild(d); };
document.getElementById("all").onclick = () => { clearInterval(timer); log.textContent = ""; lines.forEach(add); };
document.getElementById("play").onclick = () => { clearInterval(timer); log.textContent = ""; let i = 0; timer = setInterval(() => { if (i >= lines.length) return clearInterval(timer); add(lines[i++]); }, 700); };
document.getElementById("play").click();
</script>
<?php else: ?>
<h1>Pokémon Battle replay</h1>
<div class="err"><?= $h($err ?: 'Replay not found.') ?></div>
<?php endif; ?>
<p class="dim">Pokémon Battle (Full Edition) · a fan-made browser game</p>
</main></body></html>
