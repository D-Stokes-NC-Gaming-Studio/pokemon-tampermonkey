namespace PokemonNative;

public partial class GymsPage
{
    static readonly string[] PTypes = { "normal", "fire", "water", "electric", "grass", "ice", "fighting", "poison", "ground", "flying", "psychic", "bug", "rock", "ghost", "dragon", "dark", "steel", "fairy" };
    public static (string q, string[] opts, int ans) PuzzleQ()
    {
        while (true)
        {
            var def = PTypes[Api.Rng.Next(PTypes.Length)];
            var good = PTypes.Where(a => Api.Eff(a, new[] { def }) >= 2).ToList(); var bad = PTypes.Where(a => Api.Eff(a, new[] { def }) < 2).OrderBy(_ => Api.Rng.Next()).Take(3).ToList();
            if (good.Count == 0) continue;
            var ans = good[Api.Rng.Next(good.Count)]; var opts = bad.Append(ans).OrderBy(_ => Api.Rng.Next()).ToArray();
            return ($"Which type hits {Api.Cap(def)} for super effective damage?", opts, Array.IndexOf(opts, ans));
        }
    }
    async Task<bool> Puzzle(Gym g)
    {
        await Api.LoadTypes(); int ok = 0;
        for (int i = 0; i < 3; i++)
        {
            var (q, opts, ans) = PuzzleQ();
            var pick = Dlg.Pick(App, $"{g.Leader}'s puzzle {i + 1}/3", q, opts.Select(o => new Phrase(0, Api.Cap(o))).ToList(), x => x.Text);
            if (pick == null) return false;
            if (pick.Text == Api.Cap(opts[ans])) ok++;
        }
        if (ok >= 2) { App.Toast($"Puzzle solved ({ok}/3)."); return true; }
        App.Toast($"Puzzle failed ({ok}/3). Try again.", true); return false;
    }
    record LeagueMember(string Role, string Name, (int id, int lv)[] Team);
    static readonly Dictionary<string, LeagueMember[]> Leagues = new()
    {
        ["kanto"] = new[]
        {
            new LeagueMember("Elite Four", "Lorelei", new[] { (87, 54), (91, 53), (80, 54), (124, 56), (131, 56) }),
            new LeagueMember("Elite Four", "Bruno", new[] { (95, 53), (107, 55), (106, 55), (95, 56), (68, 58) }),
            new LeagueMember("Elite Four", "Agatha", new[] { (94, 56), (42, 56), (93, 55), (24, 58), (94, 60) }),
            new LeagueMember("Elite Four", "Lance", new[] { (130, 58), (148, 56), (148, 56), (142, 60), (149, 62) }),
            new LeagueMember("Champion", "Blue", new[] { (18, 61), (65, 59), (112, 61), (103, 61), (130, 61), (59, 63) }),
        },
        ["johto"] = new[]
        {
            new LeagueMember("Elite Four", "Will", new[] { (178, 40), (124, 41), (103, 41), (80, 41), (178, 42) }),
            new LeagueMember("Elite Four", "Koga", new[] { (168, 40), (205, 43), (89, 42), (49, 41), (169, 44) }),
            new LeagueMember("Elite Four", "Bruno", new[] { (237, 42), (106, 42), (107, 42), (95, 43), (68, 46) }),
            new LeagueMember("Elite Four", "Karen", new[] { (197, 42), (45, 42), (198, 44), (94, 45), (229, 47) }),
            new LeagueMember("Champion", "Lance", new[] { (130, 44), (149, 49), (149, 49), (149, 50), (142, 48), (6, 50) }),
        },
        ["hoenn"] = new[]
        {
            new LeagueMember("Elite Four", "Sidney", new[] { (262, 46), (275, 48), (332, 46), (342, 48), (359, 49) }),
            new LeagueMember("Elite Four", "Phoebe", new[] { (356, 48), (356, 48), (354, 49), (302, 50), (354, 49) }),
            new LeagueMember("Elite Four", "Glacia", new[] { (362, 50), (364, 50), (364, 50), (365, 52), (362, 52) }),
            new LeagueMember("Elite Four", "Drake", new[] { (372, 52), (334, 54), (330, 53), (330, 53), (373, 55) }),
            new LeagueMember("Champion", "Steven", new[] { (227, 57), (344, 55), (306, 56), (346, 56), (348, 56), (376, 58) }),
        },
        ["alola"] = new[]
        {
            new LeagueMember("Elite Four", "Molayne", new[] { (462, 54), (82, 54), (801, 56), (462, 56) }),
            new LeagueMember("Elite Four", "Olivia", new[] { (745, 54), (299, 54), (526, 55), (745, 56) }),
            new LeagueMember("Elite Four", "Acerola", new[] { (770, 54), (778, 55), (781, 55), (354, 56) }),
            new LeagueMember("Elite Four", "Kahili", new[] { (628, 55), (227, 55), (22, 55), (628, 57) }),
            new LeagueMember("Champion", "Professor Kukui", new[] { (745, 57), (628, 57), (462, 58), (143, 59), (38, 58), (727, 60) }),
        },
        ["galar"] = new[]
        {
            new LeagueMember("Challenger", "Marnie", new[] { (861, 58), (510, 58), (452, 59), (860, 60) }),
            new LeagueMember("Challenger", "Bede", new[] { (823, 60), (282, 60), (303, 60), (869, 61) }),
            new LeagueMember("Challenger", "Hop", new[] { (815, 61), (823, 61), (839, 61), (836, 62) }),
            new LeagueMember("Champion", "Leon", new[] { (681, 62), (887, 62), (612, 63), (537, 64), (866, 64), (6, 65) }),
        },    };

    async Task League()
    {
        var gs = App.GS;
        var regions = Leagues.Keys.ToList();
        string Need(string r) { int have = Gyms.All.Where(g => g.Region == r).Count(g => gs.Badges.Contains(g.Badge)); return have >= 8 ? "ready" : $"needs {8 - have} more badges"; }
        var reg = Dlg.Pick(App, "Pokemon League", "Beat the Elite Four and the Champion in a row. Your team keeps its damage between fights.", regions, r => $"{Api.Cap(r)} League   ({(gs.Champions.Contains(r) ? "Champion! " : "")}{Need(r)})"); if (reg == null) return;
        if (Need(reg) != "ready") { App.Toast($"You need all 8 {Api.Cap(reg)} badges first.", true); return; }
        if (!gs.Party.Any(p => p.CurHp > 0)) { App.Toast("Heal your Pokemon first.", true); return; }
        var stages = Leagues[reg]; bool again = gs.Champions.Contains(reg);
        for (int i = 0; i < stages.Length; i++)
        {
            var s = stages[i]; int bump = again ? 6 : 0;
            var team = s.Team.Select(t => (t.id, Math.Min(100, t.lv + bump))).ToList();
            var tcs = new TaskCompletionSource<string>();
            await App.Pages_Battle().StartTrainer(team, $"{s.Role} {s.Name}", null, team.Sum(t => t.Item2) * 20, r => tcs.TrySetResult(r));
            if (!App.Pages_Battle().InBattle) { return; }
            var res = await tcs.Task;
            if (res != "win") { App.Go("Gyms"); App.Toast($"{s.Name} beat you. Heal up and try the League again.", true); return; }
            App.Go("Gyms");
            if (i < stages.Length - 1)
            {
                while (true)
                {
                    var opts = new[] { $"Fight on: {stages[i + 1].Role} {stages[i + 1].Name}", "Heal my whole team (500 coins)", "Leave the League" };
                    var pick = Dlg.Pick(App, "Pokemon League", $"{s.Name} is beaten! Your team: " + string.Join(", ", gs.Party.Select(p => $"{p.Display} {p.CurHp}/{p.MaxHp}")), opts, x => x);
                    if (pick == null || pick == opts[2]) { App.Toast("You left the League."); return; }
                    if (pick == opts[1]) { if (gs.Coins < 500) { App.Toast("Not enough coins.", true); continue; } gs.Coins -= 500; foreach (var p in gs.Party) { p.CurHp = p.MaxHp; p.Status = ""; } Sound.Play("heal"); App.UpdateHeader(); continue; }
                    break;
                }
            }
        }
        bool first = !gs.Champions.Contains(reg); if (first) gs.Champions.Add(reg); if (gs.Nuzlocke) gs.NuzlockeWins++;
        int prize = first ? 8000 : 3000; gs.Coins += prize; gs.Add("rarecandy", first ? 3 : 1); if (first) gs.Add("masterball", 1);
        Sound.Play("badge"); App.Track("gym"); App.Save(); App.UpdateHeader();
        Dlg.Info(App, "Hall of Fame", $"You beat the {Api.Cap(reg)} League and are the Champion!\n\nHall of Fame: " + string.Join(", ", gs.Party.Select(p => $"{p.Display} Lv{p.Level}")) + $"\n\nPrize: {prize} coins" + (first ? ", 3 Rare Candies and a Master Ball." : " and a Rare Candy.") + (again ? "" : "\nCome back for a harder rematch."));
    }
}



