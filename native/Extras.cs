using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PokemonNative;

/// <summary>Checks GitHub for a newer Setup.exe, verifies its SHA-256, installs it silently and restarts.</summary>
public static class Updater
{
    public const string InfoUrl = "https://raw.githubusercontent.com/D-Stokes-NC-Gaming-Studio/pokemon-tampermonkey/main/native/latest.json";
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };

    public static async Task Check(MainForm app, bool silent)
    {
        try
        {
            var txt = await Http.GetStringAsync(InfoUrl);
            var j = JsonNode.Parse(txt);
            var ver = j["version"].GetValue<string>(); var url = j["url"].GetValue<string>(); var sha = j["sha256"]?.GetValue<string>() ?? "";
            if (!Version.TryParse(ver, out var nv) || !Version.TryParse(Api.Version, out var cv) || nv <= cv)
            { if (!silent) app.Toast($"You have the newest version ({Api.Version})."); return; }
            if (!url.StartsWith("https://")) { if (!silent) app.Toast("Update link is not https. Skipped.", true); return; }
            if (!Dlg.Yes(app, "Update available", $"Version {ver} is ready (you have {Api.Version}). Download and install now? The game restarts.")) return;
            app.Toast("Downloading update...");
            var file = Path.Combine(Path.GetTempPath(), "PokemonBattleSetup-" + ver + ".exe");
            using (var r = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                r.EnsureSuccessStatusCode();
                await using var fs = File.Create(file); await r.Content.CopyToAsync(fs);
            }
            if (sha != "")
            {
                using var fs = File.OpenRead(file);
                var got = Convert.ToHexString(await SHA256.HashDataAsync(fs));
                if (!got.Equals(sha, StringComparison.OrdinalIgnoreCase)) { File.Delete(file); app.Toast("Update failed the safety check (checksum). Nothing was installed.", true); return; }
            }
            app.Save();
            Process.Start(new ProcessStartInfo(file, "/S /run") { UseShellExecute = true });
            Application.Exit();
        }
        catch (Exception ex) { if (!silent) app.Toast("Could not check for updates: " + ex.Message, true); }
    }
}

/// <summary>"Fix my save": brings a Tampermonkey / WebView save into this app, or repairs the current one.</summary>
public static class SaveFixer
{
    static JsonNode Parse(JsonNode v)
    {
        if (v is JsonValue jv && jv.TryGetValue<string>(out var s))
        {
            s = s.Trim();
            if (s.StartsWith("{") || s.StartsWith("[")) { try { return JsonNode.Parse(s); } catch { } }
        }
        return v;
    }
    static int Int(JsonNode v, int d = 0) { try { v = Parse(v); if (v == null) return d; if (v is JsonValue jv) { if (jv.TryGetValue<int>(out var i)) return i; if (jv.TryGetValue<double>(out var x)) return (int)x; if (jv.TryGetValue<string>(out var s) && int.TryParse(s, out var k)) return k; } } catch { } return d; }

    public static bool LooksForeign(string path)
    {
        try { using var sr = new StreamReader(path); var head = new char[4000]; int n = sr.Read(head, 0, head.Length); var s = new string(head, 0, n); return s.Contains("\"pkm_party\"") || s.Contains("\"pkm_coins\""); } catch { return false; }
    }

    static readonly Dictionary<string, string> ItemMap = new()
    {
        ["pkm_balls"] = "pokeball", ["pkm_great_balls"] = "greatball", ["pkm_ultra_balls"] = "ultraball", ["pkm_master_balls"] = "masterball", ["pkm_potions"] = "potion", ["pkm_revive"] = "revive",
    };

    /// <summary>Imports a web-game save (Tampermonkey export, or the old app's gm-storage.json) into gs.</summary>
    public static async Task<string> Import(GameState gs, string path, Action<string> progress)
    {
        var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? throw new Exception("That file is not a save.");
        JsonObject data = root;
        if (root["storage"]?["data"] is JsonObject d1) data = d1;
        else if (root["data"] is JsonObject d2 && d2.ContainsKey("pkm_party")) data = d2;
        if (!data.ContainsKey("pkm_party") && !data.ContainsKey("pkm_coins")) throw new Exception("No Pokemon Battle data found in that file.");
        var report = new List<string>();

        int coins = Int(data["pkm_coins"], -1);
        if (coins >= 0) { gs.Coins = Math.Max(gs.Coins, coins); report.Add($"{coins:N0} coins"); }
        foreach (var kv in ItemMap) { int n = Int(data[kv.Key], -1); if (n > 0) { gs.Items[kv.Value] = Math.Max(gs.Item(kv.Value), n); report.Add($"{n} {Items.Get(kv.Value).Name}"); } }
        var skipped = new List<string>();
        foreach (var kv in data.Where(k => k.Key.StartsWith("pkm_item_")))
        {
            int n = Int(kv.Value, -1); if (n <= 0) continue;
            var name = kv.Key[9..].Replace("-", ""); var def = Items.Get(name);
            if (def != null) { gs.Items[name] = Math.Max(gs.Item(name), n); report.Add($"{n} {def.Name}"); } else skipped.Add(kv.Key[9..]);
        }
        var tn = Parse(data["pkm_trainer_name"])?.ToString(); if (!string.IsNullOrWhiteSpace(tn)) gs.Trainer = tn.Trim('"');
        if (Parse(data["pkm_online"]) is JsonObject on && on["pid"] != null && on["sec"] != null)
        { gs.Online = new OnlineInfo { Pid = Int(on["pid"]), Sec = on["sec"].ToString(), Name = on["name"]?.ToString() ?? gs.Trainer }; report.Add("your online account"); }

        // badges: the web game numbers gyms 1..N in the same order as this app
        if (Parse(data["pkm_badges"]) is JsonArray ba)
            foreach (var b in ba) { int n = Int(b); if (n >= 1 && n <= Gyms.All.Length && !gs.Badges.Contains(Gyms.All[n - 1].Badge)) gs.Badges.Add(Gyms.All[n - 1].Badge); }

        // Pokemon
        var partyObj = Parse(data["pkm_party"]) as JsonObject ?? new JsonObject();
        var stats = Parse(data["pkm_stats"]) as JsonObject ?? new JsonObject();
        var starterKey = Parse(data["pkm_starter"])?.ToString()?.Trim('"');
        var entries = partyObj.Select(kv => (key: kv.Key, name: kv.Value?["name"]?.GetValue<string>(), shiny: (kv.Value?["isShiny"]?.GetValue<bool>() ?? false) || (kv.Value?["spriteUrl"]?.ToString().Contains("/shiny/") ?? false),
            lvl: Math.Clamp(Int(stats[kv.Key]?["level"], 1), 1, 100), caught: kv.Value?["caughtAt"]?.GetValue<long>() ?? 0)).Where(e => !string.IsNullOrEmpty(e.name)).ToList();
        var species = entries.Select(e => e.name.ToLowerInvariant()).Distinct().ToList();
        string lastErr = ""; var templates = new Dictionary<string, Mon>(); var failed = new List<string>(); int done = 0;
        await Task.WhenAll(species.Select(async sp =>
        {
            try
            {
                var t = await Api.Build(sp, 5, null, null, true); lock (templates) templates[sp] = t;
            }
            catch { lock (failed) failed.Add(sp); }
            progress?.Invoke($"Loading species {Interlocked.Increment(ref done)}/{species.Count}...");
        }));
        foreach (var sp in failed.ToList())
        {
            for (int tries = 0; tries < 3 && !templates.ContainsKey(sp); tries++)
            {
                try { await Task.Delay(300 * (tries + 1)); string slug = tries == 0 ? sp : await Api.DefaultForm(sp); templates[sp] = await Api.Build(slug, 5, null, null, true); failed.Remove(sp); } catch (Exception ex) { lastErr += " | " + sp + ": " + ex.GetType().Name + " " + ex.Message + " @" + string.Join(">", (ex.StackTrace ?? "").Split('\n').Take(2).Select(z => z.Trim())); }
            }
        }
        var mons = new List<(Mon m, string key, int lvl)>();
        foreach (var e in entries)
        {
            if (!templates.TryGetValue(e.name.ToLowerInvariant(), out var t)) continue;
            var m = t.Clone(); m.Level = e.lvl; m.Xp = 0; m.Iv = Api.Rng.Next(0, 32); m.Nature = Mon.Natures.Keys.ElementAt(Api.Rng.Next(Mon.Natures.Count)); m.RollGender(Api.Rng); m.Shiny = e.shiny; m.Status = ""; m.Held = ""; m.Moves = new(); m.CurHp = m.MaxHp;
            mons.Add((m, e.key, e.lvl));
        }
        var ordered = mons.OrderByDescending(x => x.key == starterKey ? 1 : 0).ThenByDescending(x => x.lvl).ToList();
        int added = 0;
        foreach (var x in ordered)
        {
            if (gs.Party.Count < 6) gs.Party.Add(x.m); else gs.Box.Add(x.m);
            int id = x.m.Dex > 0 ? x.m.Dex : x.m.Id; if (!gs.Seen.Contains(id)) gs.Seen.Add(id); if (!gs.Caught.Contains(id)) gs.Caught.Add(id); added++;
        }

        // Pokedex entries -> seen
        int dexN = 0;
        if (Parse(data["pkm_pokedex"]) is JsonArray dex)
            foreach (var e in dex) { int id = Int(e?["id"]); if (id > 0 && id <= Gyms.MaxId && !gs.Seen.Contains(id)) { gs.Seen.Add(id); dexN++; } }

        var sb = new System.Text.StringBuilder();
        sb.Append($"Imported {added} Pokemon ({gs.Party.Count} in your party, {gs.Box.Count} in the box)");
        if (failed.Count > 0) sb.Append($". {failed.Count} species were skipped: {string.Join(", ", failed.Take(6))} ({lastErr})");
        sb.Append($". {dexN} extra Pokedex entries");
        if (gs.Badges.Count > 0) sb.Append($", {gs.Badges.Count} badges");
        if (report.Count > 0) sb.Append(". Also: " + string.Join(", ", report.Take(10)));
        if (skipped.Count > 0) sb.Append($". Not in this app yet: {string.Join(", ", skipped)}");
        sb.Append(". Levels over 100 were set to 100, and moves are picked fresh when each Pokemon first fights.");
        return sb.ToString();
    }
    /// <summary>Repairs missing fields in the current save. Returns how many things were fixed.</summary>
    public static async Task<int> Repair(MainForm app)
    {
        var gs = app.GS; int fixedN = 0;
        foreach (var m in gs.Party.Concat(gs.Box))
        {
            try
            {
                if (string.IsNullOrEmpty(m.Species)) { m.Species = m.Name?.ToLowerInvariant(); fixedN++; }
                if (m.Id <= 0 || m.Base == null || m.Base.All(b => b == 0) || m.Types == null || m.Types.Length == 0)
                {
                    var f = await Api.Build(m.Species, m.Level); m.Id = f.Id; m.Base = f.Base; m.Types = f.Types; fixedN++;
                }
                if (m.Moves == null || m.Moves.Count == 0) { await Api.PickMoves(m); fixedN++; }
                if (m.Ability == null) { m.Ability = ""; fixedN++; }
                m.Status ??= ""; m.Held ??= "";
                m.Level = Math.Clamp(m.Level, 1, 100); m.Iv = Math.Clamp(m.Iv, 0, 31);
                if (m.CurHp > m.MaxHp || m.CurHp < 0) { m.CurHp = Math.Clamp(m.CurHp, 0, m.MaxHp); fixedN++; }
                foreach (var mv in m.Moves) if (mv.Pp > mv.MaxPp || mv.Pp < 0) { mv.Pp = Math.Clamp(mv.Pp, 0, mv.MaxPp); fixedN++; }
            }
            catch { }
        }
        if (gs.Party.Count == 0 && gs.Box.Count > 0) { gs.Party.Add(gs.Box[0]); gs.Box.RemoveAt(0); fixedN++; }
        while (gs.Party.Count > 6) { gs.Box.Add(gs.Party[^1]); gs.Party.RemoveAt(gs.Party.Count - 1); fixedN++; }
        foreach (var k in gs.Items.Where(kv => kv.Value <= 0 || Items.Get(kv.Key) == null).Select(kv => kv.Key).ToList()) { gs.Items.Remove(k); fixedN++; }
        if (gs.Coins < 0) { gs.Coins = 0; fixedN++; }
        foreach (var m in gs.Party.Concat(gs.Box)) { if (!gs.Seen.Contains(m.Id)) gs.Seen.Add(m.Id); if (!gs.Caught.Contains(m.Id)) gs.Caught.Add(m.Id); }
        app.Save(); app.UpdateHeader();
        return fixedN;
    }
}







