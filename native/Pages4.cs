namespace PokemonNative;

public class FrontierPage : Page
{
    readonly Lbl bp = new("", T.Big, T.Accent) { Left = 0, Top = 52 };
    readonly Lbl state = new("", T.Body, T.Muted) { Left = 0, Top = 90, MaximumSize = new Size(940, 0) };
    readonly Dictionary<string, Lbl> bests = new();
    string fac; int streak, cp; List<Mon> team; bool running;
    static readonly string[] Names = { "hall", "factory", "arcade", "pike", "castle", "tower" };
    static readonly string[] TowerRules = { "Level 50: your team is set to Lv50.", "Level 100: everyone fights at Lv100.", "No healing: damage stays between rounds.", "Mono-type: every foe is one type.", "Solo: you fight with only your lead.", "Open level: your own levels count." };
    static int TowerRule() => Math.Abs(Challenges.WeekId(DateTime.Now).GetHashCode()) % 6;
    static string[] TowerTypes = { "normal", "fire", "water", "electric", "grass", "ice", "fighting", "poison", "ground", "flying", "psychic", "bug", "rock", "ghost", "dragon", "dark", "steel", "fairy" };
    static string TowerType() => TowerTypes[Math.Abs(Challenges.WeekId(DateTime.Now).GetHashCode() / 7) % TowerTypes.Length];

    public FrontierPage()
    {
        var h = UI.H("Battle Frontier"); h.Left = 0; h.Top = 0;
        Controls.AddRange(new Control[] { h, bp, state });
        var info = new[]
        {
            ("hall", "Battle Hall", "Your own team at Lv50. Heals between rounds."),
            ("factory", "Battle Factory", "Three random rental Pokemon at Lv50."),
            ("arcade", "Battle Arcade", "Your team at Lv50. A roulette spins before each round: weather, status or boosts."),
            ("pike", "Battle Pike", "14 rooms. Pick a door: battle, heal, status or nothing. No free healing."),
            ("castle", "Battle Castle", "Your team, no free healing. Win Castle Points (CP) and spend them between rounds."),
            ("tower", "Battle Tower", "Weekly rule: " + TowerRules[TowerRule()] + (TowerRule() == 3 ? " (" + Api.Cap(TowerType()) + ")" : "")),
        };
        int i = 0;
        foreach (var (id, name, text) in info)
        {
            var c = new Card { Left = (i % 3) * 318, Top = 130 + (i / 3) * 205, Width = 306, Height = 192 };
            c.Controls.Add(new Lbl(name, T.Big) { Left = 14, Top = 10 });
            c.Controls.Add(new Lbl(text, T.Small, T.Muted) { Left = 14, Top = 44, MaximumSize = new Size(280, 0) });
            var best = new Lbl("", T.Body, T.Muted) { Left = 14, Top = 106 }; bests[id] = best; c.Controls.Add(best);
            var b = new Btn { Text = "Start a run", Accent = true, Left = 14, Top = 138, Width = 180, Height = 38 };
            string fid = id; b.Click += async (_, _) => await Start(fid);
            c.Controls.Add(b); Controls.Add(c); i++;
        }
        var shop = UI.B("BP prize shop", () => PrizeShop(), false, 170); shop.Left = 790; shop.Top = 4;
        Controls.Add(shop);
    }

    public override void OnShow() => Redraw();
    public override void Redraw()
    {
        var gs = App.GS; if (gs == null) return;
        bp.Text = $"{gs.BP} BP";
        foreach (var n in Names) bests[n].Text = $"Best streak: {Best(n)}   Symbols: " + (gs.Symbols.Contains(n + "-gold") ? "Gold" : gs.Symbols.Contains(n + "-silver") ? "Silver" : "none");
        state.Text = running ? $"Run in progress: {Api.Cap(fac)}, streak {streak}" + (fac == "castle" ? $", {cp} CP" : "") + "." : "Win rounds to earn Battle Points (BP). Every 7th win gives a bonus. Your server checks the streaks.";
    }
    int Best(string f) => App.GS.FrontierBest.TryGetValue(f, out var v) ? v : 0;

    async Task Start(string f)
    {
        if (running || App.Pages_Battle().InBattle) { App.Toast("Finish your current battle first.", true); return; }
        var gs = App.GS;
        try
        {
            App.Toast("Setting up your team...");
            await Api.LoadTypes();
            if (f == "factory") team = (await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Api.Build(Api.Rng.Next(1, Gyms.MaxId + 1), 50)))).ToList();
            else
            {
                var src = gs.Party.Where(p => p.CurHp > 0).Take(f == "tower" && TowerRule() == 4 ? 1 : 3).ToList();
                if (src.Count == 0) { App.Toast("Heal your Pokemon first.", true); return; }
                team = new List<Mon>();
                foreach (var m in src) { var c = m.Clone(); int tl = f == "tower" ? (TowerRule() == 1 ? 100 : TowerRule() == 5 ? m.Level : 50) : 50; c.Level = tl; c.Xp = 0; c.Status = ""; c.Held = m.Held; await Api.PickMoves(c); c.CurHp = c.MaxHp; team.Add(c); }
            }
            fac = f; streak = 0; cp = 0; running = true;
            if (f == "factory") Dlg.Info(App, "Your rentals", string.Join("\n", team.Select(t => $"{t.Name}  ({string.Join("/", t.Types.Select(Api.Cap))})   {string.Join(", ", t.Moves.Select(x => x.Name))}")));
            Redraw();
            if (f == "pike") await PikeRoom(); else await Next();
        }
        catch (Exception ex) { App.Toast("Could not start: " + ex.Message, true); running = false; }
    }

    async Task<List<Mon>> MonoFoes(int n, int lv)
    {
        var j = await Api.Get($"https://pokeapi.co/api/v2/type/{TowerType()}");
        var ids = j["pokemon"].AsArray().Select(x => x["pokemon"]["url"].GetValue<string>().TrimEnd('/')).Select(u => int.TryParse(u[(u.LastIndexOf('/') + 1)..], out var i) ? i : 0).Where(i => i > 0 && i <= Gyms.MaxId).ToList();
        return (await Task.WhenAll(Enumerable.Range(0, n).Select(_ => Api.Build(ids[Api.Rng.Next(ids.Count)], lv)))).ToList();
    }
    async Task<List<Mon>> Foes(int n, int lv) => (await Task.WhenAll(Enumerable.Range(0, n).Select(_ => Api.Build(Api.Rng.Next(1, Gyms.MaxId + 1), lv)))).ToList();
    void FullHeal() { foreach (var m in team) { m.CurHp = m.MaxHp; m.Status = ""; foreach (var mv in m.Moves) mv.Pp = mv.MaxPp; } }

    static readonly Dictionary<string, (string name, int[] team)> Brains = new()
    {
        ["hall"] = ("Greta", new[] { 308, 214, 297, 68, 448 }), ["factory"] = ("Noland", new[] { 51, 310, 101, 82, 306 }), ["arcade"] = ("Dahlia", new[] { 94, 65, 282, 196, 199 }),
        ["pike"] = ("Lucy", new[] { 336, 130, 350, 169, 24 }), ["castle"] = ("Spenser", new[] { 242, 197, 143, 208, 248 }), ["tower"] = ("Palmer", new[] { 149, 248, 376, 373, 445, 6 }),
    };
    async Task<List<Mon>> BrainTeam(string f, int streakNow)
    {
        var b = Brains[f]; int lv = Math.Min(100, 55 + (streakNow / 7) * 4);
        var team = (await Task.WhenAll(b.team.Select(id => Api.Build(id, lv)))).ToList();
        Dlg.Info(App, "Frontier Brain", $"Frontier Brain {b.name} of the Battle {Api.Cap(f)} steps forward!\n\n\"Show me what you've got.\"\n\nTeam: " + string.Join(", ", team.Select(t => $"{t.Name} Lv{t.Level}")));
        return team;
    }
    void AwardSymbol(string f, bool second)
    {
        var gs = App.GS; string key = f + (second ? "-gold" : "-silver");
        if (!gs.Symbols.Contains(key)) { gs.Symbols.Add(key); gs.BP += 6; Sound.Play("badge"); Dlg.Info(App, "Symbol earned", $"You beat the Frontier Brain and earned the {Api.Cap(f)} {(second ? "Gold" : "Silver")} Symbol! +6 BP"); }
    }

    async Task Next()
    {
        int round = streak + 1; bool brain = round % 7 == 0;
        int lv = Math.Min(100, 50 + (streak / 7) * 4 + (brain ? 4 : 0)); if (fac == "tower") { int tr = TowerRule(); lv = tr == 1 ? 100 : tr == 5 ? (int)team.Average(t => t.Level) : lv; }
        var foes = brain ? await BrainTeam(fac, streak) : (fac == "tower" && TowerRule() == 3 ? await MonoFoes(3, lv) : await Foes(3, lv));
        if (fac == "hall" || fac == "factory" || fac == "arcade" || (fac == "tower" && TowerRule() != 2)) FullHeal();
        foreach (var m in team) m.Used = false;
        Action<Engine> setup = null;
        if (fac == "arcade")
        {
            string[] names = { "Rain falls", "The sun blazes", "A sandstorm blows", "Hail falls", "Your lead is burned", "The foe falls asleep", "Everyone is at half HP", "The foe is empowered", "Your team feels strong" };
            int r = Api.Rng.Next(names.Length);
            Dlg.Info(App, "Arcade roulette", "The roulette stops on...\n\n" + names[r]);
            setup = e =>
            {
                switch (r)
                {
                    case 0: e.Weather = "rain"; break; case 1: e.Weather = "sun"; break; case 2: e.Weather = "sand"; break; case 3: e.Weather = "hail"; break;
                    case 4: e.Me.Status = "brn"; break; case 5: e.Foe.Status = "slp"; e.Foe.SleepTurns = 2; break;
                    case 6: foreach (var m in e.MyTeam.Concat(e.FoeTeam)) m.CurHp = Math.Max(1, m.MaxHp / 2); break;
                    case 7: e.Foe.AtkMod = 1.4; break;
                    case 8: foreach (var m in e.MyTeam) m.AtkMod = 1.25; break;
                }
            };
        }
        string title = (brain ? "Frontier Brain " + Brains[fac].name : "Frontier Trainer " + Gyms.TrainerNames[Api.Rng.Next(Gyms.TrainerNames.Length)]) + $"  (round {round})";
        await App.Pages_Battle().StartFrontier(team, foes, title, async (r, _) => await Done(r), setup);
    }

    // ---------- Pike ----------
    async Task PikeRoom()
    {
        int room = streak + 1;
        if (room > 14) { await Finish(true); return; }
        string[] pool = { "trainer", "wild", "heal", "status", "empty", "hard", "trainer", "wild" };
        var doors = Enumerable.Range(0, 3).Select(_ => pool[Api.Rng.Next(pool.Length)]).ToList();
        var pick = Dlg.Pick(App, $"Battle Pike - room {room} of 14", "Choose a door. You cannot see what is behind it.", new[] { "Door A", "Door B", "Door C" }, x => x);
        if (pick == null) { await Finish(false); return; }
        string kind = room == 14 ? "brain" : doors[pick == "Door A" ? 0 : pick == "Door B" ? 1 : 2];
        switch (kind)
        {
            case "heal": foreach (var m in team) { m.CurHp = Math.Min(m.MaxHp, m.CurHp + m.MaxHp / 2); m.Status = ""; } Dlg.Info(App, "Pike", "A healing room. Your team got back half of its HP."); await Cleared(); break;
            case "status": { var lead = team.First(m => m.CurHp > 0); lead.Status = new[] { "par", "brn", "psn" }[Api.Rng.Next(3)]; Dlg.Info(App, "Pike", $"A gas room! {lead.Display} got a status problem."); await Cleared(); break; }
            case "empty": Dlg.Info(App, "Pike", "An empty room. You walk on."); await Cleared(); break;
            default:
                int lv = Math.Min(100, 50 + room / 3);
                var foes = kind == "brain" ? await BrainTeam("pike", Best("pike") > 0 ? 7 : 0) : await Foes(kind == "wild" ? 1 : kind == "hard" ? 3 : 2, kind == "hard" ? lv + 6 : lv);
                foreach (var m in team) m.Used = false;
                await App.Pages_Battle().StartFrontier(team, foes, kind == "brain" ? "Pike Queen " + Brains["pike"].name : kind == "wild" ? "Pike wild room" : $"Pike room {room}", async (r, _) => await Done(r));
                break;
        }
    }
    async Task Cleared()
    {
        streak++; Sound.Play("level"); await Report();
        if (!team.Any(m => m.CurHp > 0)) { await Finish(false); return; }
        await PikeRoom();
    }

    // ---------- shared round end ----------
    async Task Report()
    {
        var gs = App.GS;
        if (streak > Best(fac)) gs.FrontierBest[fac] = streak;
        App.Save();
        if (gs.Online != null) { try { await Api.Server("frontier_progress", new { facility = fac, n = streak }, gs); } catch { } }
    }

    async Task Done(string r)
    {
        var gs = App.GS;
        if (r != "win") { App.Go("Frontier"); await Finish(false); return; }
        streak++; int add = streak % 7 == 0 ? 4 : 1; gs.BP += add; cp += 6; App.Track("frontier"); if (fac == "tower") App.Track("tower");
        Sound.Play("badge"); await Report();
        App.Go("Frontier"); Redraw();
        if (fac == "pike") { if (streak >= 14) { AwardSymbol("pike", gs.Symbols.Contains("pike-silver")); await Finish(true); return; } await PikeRoom(); return; }
        if (streak % 7 == 0 && fac != "pike") AwardSymbol(fac, streak >= 14);
        if (fac == "castle") await CastleShop();
        if (Dlg.Yes(App, "Frontier", $"Round {streak} cleared! +{add} BP (total {gs.BP}).\nKeep going?")) { App.Go("Battle"); await Next(); return; }
        await Finish(false, true);
    }

    async Task CastleShop()
    {
        while (true)
        {
            var opts = new[] { "Fight on", "Heal the lead (10 CP)", "Heal the whole team (25 CP)", "Cure status and restore PP (8 CP)" };
            var pick = Dlg.Pick(App, "Battle Castle", $"You have {cp} CP. Team: " + string.Join(", ", team.Select(m => $"{m.Display} {m.CurHp}/{m.MaxHp}")), opts, x => x);
            if (pick == null || pick == opts[0]) return;
            int cost = pick == opts[1] ? 10 : pick == opts[2] ? 25 : 8;
            if (cp < cost) { App.Toast("Not enough CP.", true); continue; }
            cp -= cost; Sound.Play("heal");
            if (pick == opts[1]) { var l = team.FirstOrDefault(m => m.CurHp > 0 && m.CurHp < m.MaxHp) ?? team[0]; l.CurHp = l.MaxHp; }
            else if (pick == opts[2]) foreach (var m in team) m.CurHp = m.MaxHp;
            else foreach (var m in team) { m.Status = ""; foreach (var mv in m.Moves) mv.Pp = mv.MaxPp; }
        }
    }

    async Task Finish(bool won, bool retired = false)
    {
        var gs = App.GS; running = false;
        if (won) { gs.BP += 10; Sound.Play("win"); Dlg.Info(App, "Frontier", $"You cleared the {Api.Cap(fac)}! +10 BP."); }
        App.Save(); App.Go("Frontier");
        App.Toast(won ? "Run complete!" : retired ? $"You left with a streak of {streak}." : $"Your run ended at a streak of {streak}.");
        Redraw(); App.UpdateHeader();
        await Task.CompletedTask;
    }
    void PrizeShop()
    {
        var gs = App.GS;
        var prizes = new[] { new Prize("maxpotion", 5), new Prize("revive", 8), new Prize("rarecandy", 10), new Prize("firestone", 12), new Prize("waterstone", 12), new Prize("thunderstone", 12), new Prize("leafstone", 12), new Prize("moonstone", 12), new Prize("focussash", 20), new Prize("leftovers", 25), new Prize("lifeorb", 30), new Prize("masterball", 40) };
        var p = Dlg.Pick(App, "BP prize shop", $"You have {gs.BP} BP. Choose a prize:", prizes, x => $"{Items.Get(x.Key).Name}   {x.Cost} BP   {Items.Get(x.Key).Desc}");
        if (p == null) return;
        if (gs.BP < p.Cost) { App.Toast("Not enough BP.", true); return; }
        gs.BP -= p.Cost; gs.Add(p.Key, 1); Sound.Play("buy"); App.Save(); App.Toast($"You got a {Items.Get(p.Key).Name}."); Redraw();
    }
}

public record Prize(string Key, int Cost);







