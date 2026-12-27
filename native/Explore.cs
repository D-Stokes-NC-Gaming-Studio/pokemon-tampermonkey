using System.Text.Json.Nodes;

namespace PokemonNative;

public record Storm(string Id, string Name, string Kind, string[] Pool);
public static class Storms
{
    public static readonly Storm[] All =
    {
        new("snow", "snowstorm", "Ice", new[] { "snorunt", "swinub", "snover", "vanillite", "cubchoo", "bergmite", "snom", "spheal", "sneasel", "delibird", "smoochum", "cryogonal" }),
        new("heat", "heatwave", "Fire", new[] { "vulpix", "growlithe", "ponyta", "magby", "slugma", "numel", "torkoal", "houndour", "litleo", "salandit", "sizzlipede", "litwick" }),
        new("thunder", "thunderstorm", "Electric", new[] { "pikachu", "magnemite", "voltorb", "elekid", "mareep", "electrike", "shinx", "blitzle", "tynamo", "joltik", "helioptile", "yamper" }),
        new("fog", "thick fog", "Ghost and Psychic", new[] { "gastly", "misdreavus", "shuppet", "duskull", "drifloon", "phantump", "pumpkaboo", "sinistea", "abra", "natu", "ralts", "espurr" }),
        new("sand", "sandstorm", "Ground and Rock", new[] { "sandshrew", "diglett", "geodude", "onix", "larvitar", "trapinch", "gible", "hippopotas", "drilbur", "sandile", "rolycoly", "silicobra" }),
    };
    /// <summary>The weather event in a region right now. It changes every 4 hours and is the same for everyone.</summary>
    public static Storm Now(string region)
    {
        long slot = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / (4 * 3600);
        int h = SeasonData.Hash(region + ":" + slot); double r = (h % 1000) / 1000.0;
        return r < 0.3 ? All[(int)(r / 0.3 * All.Length) % All.Length] : null;
    }
}

/// <summary>Explore real places from PokeAPI: see which Pokemon live there and go wild battling in them.</summary>
public class ExplorePage : Page
{
    static readonly string[] Regions = { "kanto", "johto", "hoenn", "sinnoh", "unova", "kalos", "alola", "galar", "paldea" };
    readonly Btn[] tabs = new Btn[9];
    readonly DarkList places = new() { Left = 0, Top = 92, Width = 290, Height = 520 };
    readonly DarkList enc = new() { Left = 306, Top = 92, Width = 640, Height = 380 };
    readonly Lbl info = new("", T.Body, T.Muted) { Left = 306, Top = 480, MaximumSize = new Size(640, 0) };
    readonly Btn bWalk, bSurf, bFish, bRock;
    string region = "kanto"; string placeName; int gen;
    List<string> placeSlugs = new();
    record Entry(string Species, int Dex, string Group, int Min, int Max, int Chance);
    List<Entry> entries = new();

    public ExplorePage()
    {
        var h = UI.H("Explore"); h.Left = 0; h.Top = 0;
        for (int i = 0; i < 9; i++) { int k = i; var b = UI.B(Api.Cap(Regions[i]), async () => { region = Regions[k]; await LoadRegion(); }, false, 92); b.Left = i * 96; b.Top = 46; b.Height = 32; b.Font = T.F(9f, FontStyle.Bold); tabs[i] = b; Controls.Add(b); }
        bWalk = UI.B("Explore on foot", async () => await Go("Walk"), true, 150); bSurf = UI.B("Surf", async () => await Go("Surf"), false, 110); bFish = UI.B("Fish", async () => await Go("Fish"), false, 110); bRock = UI.B("Rock Smash", async () => await Go("Rock"), false, 130);
        int x = 306; foreach (var b in new[] { bWalk, bSurf, bFish, bRock }) { b.Left = x; b.Top = 540; b.Height = 38; x += b.Width + 8; Controls.Add(b); }
        var bWorm = UI.B("Ultra Wormhole", async () => await Wormhole(), false, 170); bWorm.Left = 306; bWorm.Top = 588; bWorm.Height = 34; Controls.Add(bWorm);
        var bRoam = UI.B("Roaming legend today", async () => await Roaming(), false, 200); bRoam.Left = 484; bRoam.Top = 588; bRoam.Height = 34; Controls.Add(bRoam);
        var bDun = UI.B("Mystery Dungeon", async () => await Dungeon(), false, 190); bDun.Left = 692; bDun.Top = 588; bDun.Height = 34; Controls.Add(bDun);
        places.SelectedIndexChanged += async (_, _) => await LoadPlace();
        Controls.AddRange(new Control[] { h, places, enc, info });
    }

    public override async void OnShow() { if (placeSlugs.Count == 0) await LoadRegion(); Banner(); }
    readonly Lbl storm = new("", T.Body, T.Accent) { Left = 600, Top = 10, MaximumSize = new Size(400, 0) };
    void TabWeather() { for (int i = 0; i < tabs.Length; i++) { var s = Storms.Now(Regions[i]); tabs[i].Text = Api.Cap(Regions[i]) + (s != null ? " *" : ""); tabs[i].Tint = s != null ? Color.FromArgb(150, 90, 20) : null; tabs[i].Invalidate(); } }
    void Banner() { TabWeather(); var s = Storms.Now(region); storm.Text = s == null ? "Weather: calm" : $"Weather event: {s.Name}. More {s.Kind} Pokemon on foot."; if (!Controls.Contains(storm)) Controls.Add(storm); }

    async Task LoadRegion()
    { Banner();
        foreach (var b in tabs) b.Selected = b.Text.ToLowerInvariant() == region;
        places.Items.Clear(); enc.Items.Clear(); placeSlugs.Clear(); entries.Clear(); SetButtons();
        info.Text = "Loading places...";
        try
        {
            var r = await Api.Get($"https://pokeapi.co/api/v2/region/{region}");
            foreach (var l in r["locations"].AsArray()) { var n = l["name"].GetValue<string>(); placeSlugs.Add(n); places.Items.Add(Api.Cap(n)); }
            info.Text = placeSlugs.Count == 0 ? "No places listed for this region." : $"{placeSlugs.Count} places. Pick one to see who lives there.";
        }
        catch (Exception ex) { info.Text = "Could not load places: " + ex.Message; }
    }

    void SetButtons()
    {
        bWalk.Enabled = entries.Any(e => e.Group == "Walk"); bSurf.Enabled = entries.Any(e => e.Group == "Surf"); bFish.Enabled = entries.Any(e => e.Group == "Fish"); bRock.Enabled = entries.Any(e => e.Group == "Rock");
    }

    static string GroupOf(string method) => method.Contains("rod") ? "Fish" : method.Contains("surf") ? "Surf" : method.Contains("rock-smash") ? "Rock" : (method.Contains("gift") || method.Contains("only-one") || method.Contains("npc") || method.Contains("devil") || method.Contains("squirt") || method.Contains("seaweed")) ? "Other" : "Walk";

    async Task LoadPlace()
    {
        int i = places.SelectedIndex; if (i < 0 || i >= placeSlugs.Count) return;
        int my = ++gen; placeName = placeSlugs[i]; enc.Items.Clear(); entries.Clear(); SetButtons(); info.Text = "Looking around " + Api.Cap(placeName) + "...";
        try
        {
            var loc = await Api.Get($"https://pokeapi.co/api/v2/location/{placeName}");
            var areas = loc["areas"].AsArray().Take(5).Select(a => a["url"].GetValue<string>()).ToList();
            var dict = new Dictionary<(string, string), Entry>();
            var all = await Task.WhenAll(areas.Select(async u => { try { return await Api.Get(u); } catch { return null; } }));
            foreach (var area in all.Where(x => x != null))
                foreach (var pe in area["pokemon_encounters"].AsArray())
                {
                    var sp = pe["pokemon"]["name"].GetValue<string>(); var url = pe["pokemon"]["url"].GetValue<string>().TrimEnd('/'); int dex = int.TryParse(url[(url.LastIndexOf('/') + 1)..], out var d) ? d : 0;
                    foreach (var vd in pe["version_details"].AsArray())
                        foreach (var ed in vd["encounter_details"].AsArray())
                        {
                            var g = GroupOf(ed["method"]["name"].GetValue<string>()); if (g == "Other") continue;
                            int mn = ed["min_level"].GetValue<int>(), mx = ed["max_level"].GetValue<int>(), ch = ed["chance"].GetValue<int>();
                            var key = (sp, g);
                            dict[key] = dict.TryGetValue(key, out var old) ? new Entry(sp, dex, g, Math.Min(old.Min, mn), Math.Max(old.Max, mx), Math.Max(old.Chance, ch)) : new Entry(sp, dex, g, mn, mx, ch);
                        }
                }
            if (my != gen) return;
            entries = dict.Values.OrderBy(e => e.Group).ThenByDescending(e => e.Chance).ThenBy(e => e.Species).ToList();
            var gs = App.GS; int caught = 0;
            foreach (var e in entries) { bool has = gs.Caught.Contains(e.Dex); if (has) caught++; enc.Items.Add($"{(has ? "[caught]" : "        ")}  {Api.Cap(e.Species),-18} {e.Group,-5}  Lv {(e.Min == e.Max ? e.Min.ToString() : e.Min + "-" + e.Max)}   {e.Chance}%"); }
            int species = entries.Select(e => e.Species).Distinct().Count();
            info.Text = entries.Count == 0 ? $"{Api.Cap(placeName)}: no wild Pokemon are listed here (a town, a building or a gift spot)." : $"{Api.Cap(placeName)}: {species} species, you have caught {entries.Where(e => gs.Caught.Contains(e.Dex)).Select(e => e.Species).Distinct().Count()} of them.";
            SetButtons();
        }
        catch (Exception ex) { info.Text = "Could not look around: " + ex.Message; }
    }

    static readonly int[] Beasts = { 793, 794, 795, 796, 797, 798, 799, 803, 804, 805, 806, 800 };
    static readonly int[] Legends = { 144, 145, 146, 150, 151, 243, 244, 245, 249, 250, 251, 377, 378, 379, 380, 381, 382, 383, 384, 385, 386, 480, 481, 482, 483, 484, 485, 486, 487, 488, 638, 639, 640, 641, 642, 643, 644, 716, 717, 718 };
    async Task Wormhole()
    {
        var gs = App.GS; var today = DateTime.Now.ToString("yyyy-MM-dd"); if (gs.WormholeDay != today) { gs.WormholeDay = today; gs.WormholeUsed = 0; }
        if (gs.WormholeUsed >= 3) { App.Toast("The Ultra Wormhole closed for today (3 trips).", true); return; }
        if (!gs.Badges.Any()) { App.Toast("Win at least one badge before you enter an Ultra Wormhole.", true); return; }
        gs.WormholeUsed++; App.Save(); var id = Beasts[Api.Rng.Next(Beasts.Length)];
        App.Go("Battle"); await App.Pages_Battle().FindWildOf(id.ToString(), 2, 45, 65, "Ultra Space");
    }
    async Task Roaming()
    {
        int day = DateTime.Now.DayOfYear + DateTime.Now.Year; var id = Legends[day % Legends.Length];
        if (!Dlg.Yes(App, "Roaming legend", $"Today a legendary Pokemon is roaming: #{id}. Go find it? (level 40-60)")) return;
        App.Go("Battle"); await App.Pages_Battle().FindWildOf(id.ToString(), 1, 40, 60, "Roaming legend");
    }

    async Task Dungeon()
    {
        var gs = App.GS; long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (now - gs.DungeonLast < 3600) { App.Toast($"The dungeon is closed. It opens again in {(3600 - (now - gs.DungeonLast) + 59) / 60} min.", true); return; }
        if (gs.Party.Count(p => p.CurHp > 0) == 0) { App.Toast("Heal your Pokemon first.", true); return; }
        if (!Dlg.Yes(App, "Mystery Dungeon", "5 floors of wild Pokemon with no healing in between. The last floor has a legendary boss. You find items on the way. It opens once an hour. Enter?")) return;
        gs.DungeonLast = now; App.Save();
        var zone = Gyms.Zones.First(z => z.name == gs.Region); int baseLv = (int)gs.Party.Average(p => p.Level); int cleared = 0; var loot = new List<string>();
        string[] drops = { "potion", "superpotion", "oranberry", "sitrusberry", "pokeball", "greatball", "revive", "fullheal" };
        for (int f = 1; f <= 5; f++)
        {
            bool boss = f == 5; int id = boss ? Legends[Api.Rng.Next(Legends.Length)] : Api.Rng.Next(zone.lo, zone.hi + 1); int lv = Math.Clamp(baseLv + f * (boss ? 3 : 1), 5, 100);
            var tcs = new TaskCompletionSource<string>();
            App.Go("Battle"); await App.Pages_Battle().FindWildOf(id.ToString(), boss ? 3 : 1, lv, lv, "Mystery Dungeon floor " + f, r => tcs.TrySetResult(r));
            if (!App.Pages_Battle().InBattle) return;
            var res = await tcs.Task; App.Go("Explore");
            if (res == "lose") { App.Toast("You were swept out of the dungeon.", true); break; }
            if (res == "ran") { App.Toast("You escaped the dungeon."); break; }
            cleared++;
            var d = drops[Api.Rng.Next(drops.Length)]; int n = Api.Rng.Next(1, 4); gs.Add(d, n); loot.Add($"{n} {Items.Get(d).Name}"); App.Save();
            if (f < 5)
            {
                var opts = new[] { $"Go down to floor {f + 1}", "Leave with my loot" };
                var pick = Dlg.Pick(App, "Mystery Dungeon", $"Floor {f} cleared. You found {loot.Last()}.\nTeam: " + string.Join(", ", gs.Party.Select(p => $"{p.Display} {p.CurHp}/{p.MaxHp}")), opts, x => x);
                if (pick == null || pick == opts[1]) break;
            }
        }
        int coins = cleared * 400 + (cleared == 5 ? 3000 : 0); gs.Coins += coins; if (cleared == 5) gs.Add("rarecandy", 2);
        Sound.Play(cleared == 5 ? "badge" : "buy"); App.Save(); App.UpdateHeader();
        Dlg.Info(App, "Mystery Dungeon", $"Floors cleared: {cleared} of 5.\nLoot: " + (loot.Count == 0 ? "none" : string.Join(", ", loot)) + $"\nPrize: {coins} coins" + (cleared == 5 ? " and 2 Rare Candies!" : "."));
    }

    async Task Go(string group)
    {
        var pool = entries.Where(e => e.Group == group).ToList(); if (pool.Count == 0) return;
        double total = pool.Sum(e => Math.Max(1, e.Chance)); double roll = Api.Rng.NextDouble() * total; Entry pick = pool[0];
        foreach (var e in pool) { roll -= Math.Max(1, e.Chance); if (roll <= 0) { pick = e; break; } }
        var storm = group == "Walk" ? Storms.Now(region) : null;
        App.Go("Battle");
        if (storm != null && Api.Rng.Next(100) < 35)
        {
            var sp = storm.Pool[Api.Rng.Next(storm.Pool.Length)]; int lo = (int)pool.Average(e => e.Min), hi = (int)pool.Average(e => e.Max);
            App.Toast($"A {storm.Name} brings {storm.Kind} Pokemon!");
            await App.Pages_Battle().FindWildOf(sp, 1, Math.Max(2, lo), Math.Max(lo + 1, hi), Api.Cap(placeName) + " (" + storm.Name + ")"); return;
        }
        await App.Pages_Battle().FindWildOf(pick.Species, 1, pick.Min, pick.Max, Api.Cap(placeName));
    }
}


