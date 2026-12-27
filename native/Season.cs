namespace PokemonNative;

public class SeasonState
{
    public string Id { get; set; } = ""; public int Sp { get; set; }
    public List<int> Tiers { get; set; } = new(); public List<int> BonusTiers { get; set; } = new();
    public List<string> Done { get; set; } = new(); public bool Bonus { get; set; }
}

public record SeasonReward(int Coins, string Item, int N, string Outfit, string Label);

public static class SeasonData
{
    public const int Tiers = 20, Step = 150, BonusCost = 5000;
    public static readonly (string ev, int n, string label)[] Missions =
    {
        ("win", 15, "Win 15 battles"), ("catch", 10, "Catch 10 Pokemon"), ("trainer", 8, "Beat 8 trainers"), ("evolve", 2, "Evolve 2 Pokemon"),
        ("hatch", 1, "Hatch an Egg"), ("frontier", 3, "Win 3 Frontier battles"), ("gym", 1, "Beat a Gym Leader"), ("raid", 1, "Clear a raid"), ("tower", 5, "Win 5 Battle Tower battles"), ("camp", 8, "Care for Pokemon at Camp 8 times"),
    };
    public static readonly (string id, string name)[] Outfits =
    {
        ("giovanni", "Giovanni"), ("cyrus", "Cyrus"), ("lysandre", "Lysandre"), ("guzma", "Guzma"), ("rose", "Chairman Rose"), ("plumeria", "Plumeria"),
        ("mars", "Mars"), ("courtney", "Courtney"), ("archer", "Archer"), ("ghetsis", "Ghetsis"), ("colress", "Colress"), ("oleana", "Oleana"),
    };
    public static int Hash(string s) { int h = 17; foreach (var c in s) h = h * 31 + c; return h & 0x7fffffff; }
    static Color Col(string id, int k) { int h = Hash(id + k); return Color.FromArgb(40 + h % 170, 40 + (h / 7) % 170, 40 + (h / 53) % 170); }
    public static OutfitDef[] OutfitDefs() => Outfits.Select(o => new OutfitDef(o.id, o.name + " (Season)", Col(o.id, 1), Col(o.id, 2), Col(o.id, 3), "Season pass tier 10 or 20.", g => g.SeasonOutfits.Contains(o.id))).ToArray();
    public static string Id(DateTime d) => d.ToString("yyyy-MM");
    public static string PrevId() => Id(new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).AddMonths(-1));
    public static SeasonState Cur(GameState gs) { var id = Id(DateTime.Now); if (gs.Season == null || gs.Season.Id != id) gs.Season = new SeasonState { Id = id }; return gs.Season; }
    public static (string id, string name)[] MonthOutfits() { int m = DateTime.Now.Month - 1; return new[] { Outfits[(m * 2) % Outfits.Length], Outfits[(m * 2 + 1) % Outfits.Length] }; }
    public static List<(string ev, int n, string label)> Weekly(string week)
    {
        var rnd = new Random(Hash("season" + week)); return Missions.OrderBy(_ => rnd.Next()).Take(5).ToList();
    }
    public static SeasonReward Normal(int t)
    {
        var o = MonthOutfits();
        if (t == 10) return new(0, null, 0, o[0].id, o[0].name + " outfit");
        if (t == 20) return new(0, null, 0, o[1].id, o[1].name + " outfit");
        var c = new SeasonReward[] { new(800, null, 0, null, "800 coins"), new(0, "greatball", 5, null, "5 Great Balls"), new(0, "rarecandy", 1, null, "Rare Candy"), new(0, "ultraball", 3, null, "3 Ultra Balls"),
            new(1500, null, 0, null, "1500 coins"), new(0, "abilitycapsule", 1, null, "Ability Capsule"), new(0, "revive", 2, null, "2 Revives"), new(0, "mint", 1, null, "Nature Mint"), new(0, "masterball", 1, null, "Master Ball") };
        return c[(t - 1) % c.Length];
    }
    public static SeasonReward Bonus(int t)
    {
        if (t == 10) return new(0, "abilitypatch", 1, null, "Ability Patch");
        if (t == 20) return new(3000, "masterball", 1, null, "Master Ball + 3000 coins");
        var c = new SeasonReward[] { new(0, "rarecandy", 2, null, "2 Rare Candy"), new(1000, null, 0, null, "1000 coins"), new(0, "ultraball", 5, null, "5 Ultra Balls"), new(0, "mint", 1, null, "Nature Mint"), new(0, "rarecandy", 3, null, "3 Rare Candy") };
        return c[(t - 1) % c.Length];
    }
    public static void Give(GameState gs, SeasonReward r)
    {
        if (r.Coins > 0) gs.Coins += r.Coins;
        if (r.Item != null && Items.Get(r.Item) != null) gs.Add(r.Item, r.N);
        if (r.Outfit != null && !gs.SeasonOutfits.Contains(r.Outfit)) gs.SeasonOutfits.Add(r.Outfit);
    }
}

public class SeasonPage : Page
{
    readonly FlowLayoutPanel flow = new() { Left = 0, Top = 50, Width = 960, Height = 560, BackColor = T.Bg, AutoScroll = true };
    public SeasonPage()
    {
        var h = UI.H("Season pass"); h.Left = 0; h.Top = 0;
        Controls.AddRange(new Control[] { h, flow });
        Resize += (_, _) => { flow.Width = Math.Max(500, ClientSize.Width - 6); flow.Height = Math.Max(300, ClientSize.Height - 56); };
    }
    public override void OnShow() { flow.Width = Math.Max(500, ClientSize.Width - 6); flow.Height = Math.Max(300, ClientSize.Height - 56); Redraw(); }
    void Sec(string t, string sub = "")
    {
        var l = new Lbl(t + (sub == "" ? "" : "     " + sub), T.Bold) { Margin = new Padding(0, 8, 0, 6) }; flow.Controls.Add(l); flow.SetFlowBreak(l, true);
    }
    public override void Redraw()
    {
        var gs = App.GS; if (gs == null) return; App.EnsureWeek();
        var s = SeasonData.Cur(gs); int tier = Math.Min(SeasonData.Tiers, s.Sp / SeasonData.Step);
        var now = DateTime.Now; int left = (int)Math.Ceiling((new DateTime(now.Year, now.Month, 1).AddMonths(1) - now).TotalDays);
        flow.SuspendLayout(); flow.Controls.Clear();
        var top = new Card { Width = 900, Height = 64, Margin = new Padding(0, 0, 0, 8) };
        top.Controls.Add(new Lbl($"Season {s.Id}", T.Big) { Left = 14, Top = 8 });
        top.Controls.Add(new Lbl($"{left} day(s) left    {s.Sp} points    tier {tier} of {SeasonData.Tiers}    next tier in {(tier >= SeasonData.Tiers ? 0 : SeasonData.Step - s.Sp % SeasonData.Step)} points", T.Small, T.Muted) { Left = 14, Top = 40 });
        flow.Controls.Add(top); flow.SetFlowBreak(top, true);
        string week = Challenges.WeekId(now); var list = SeasonData.Weekly(week);
        Sec("This week's missions", "new every Monday, +100 points each");
        for (int i = 0; i < list.Count; i++)
        {
            int k = i; var (ev, n, label) = list[i]; int have = Math.Min(n, gs.WeekCounts.TryGetValue(ev, out var hv) ? hv : 0); string key = week + ":" + i; bool done = s.Done.Contains(key);
            var c = new Card { Width = 440, Height = 64, Margin = new Padding(0, 0, 12, 8), Edge = done ? T.Green : T.Border };
            c.Controls.Add(new Lbl(label, T.Body) { Left = 14, Top = 8 });
            c.Controls.Add(new Lbl($"{have} / {n}", T.Small, T.Muted) { Left = 14, Top = 36 });
            var b = new Btn { Left = 300, Top = 14, Width = 125, Height = 36, Text = done ? "Taken" : "+100 points", Accent = have >= n && !done, Enabled = have >= n && !done };
            b.Click += (_, _) => { s.Done.Add(key); s.Sp += 100; Sound.Play("level"); App.Save(); App.Toast("+100 season points!"); Redraw(); };
            c.Controls.Add(b); flow.Controls.Add(c);
        }
        Tiers("Rewards", $"every {SeasonData.Step} points", false, s, tier);
        Sec("Bonus track", s.Bonus ? "unlocked this season" : $"{SeasonData.BonusCost} coins for this season");
        if (!s.Bonus)
        {
            var buy = new Btn { Width = 300, Height = 38, Text = "Unlock the bonus track", Accent = true, Enabled = gs.Coins >= SeasonData.BonusCost, Margin = new Padding(0, 0, 0, 8) };
            buy.Click += (_, _) => { if (gs.Coins < SeasonData.BonusCost) return; gs.Coins -= SeasonData.BonusCost; s.Bonus = true; App.Save(); App.UpdateHeader(); Redraw(); };
            flow.Controls.Add(buy); flow.SetFlowBreak(buy, true);
        }
        else Tiers(null, null, true, s, tier);
        Sec("Ranking", "needs your online account");
        var r1 = UI.B("Season ranking", async () => await Rank(), false, 200); var r2 = UI.B("Collect last season prize", async () => await Claim(), false, 240);
        flow.Controls.Add(r1); flow.Controls.Add(r2);
        flow.ResumeLayout();
    }
    void Tiers(string title, string sub, bool bonus, SeasonState s, int tier)
    {
        var gs = App.GS; if (title != null) Sec(title, sub);
        var done = bonus ? s.BonusTiers : s.Tiers;
        for (int t = 1; t <= SeasonData.Tiers; t++)
        {
            int tt = t; var r = bonus ? SeasonData.Bonus(t) : SeasonData.Normal(t); bool got = done.Contains(t); bool can = !got && s.Sp >= t * SeasonData.Step;
            var b = new Btn { Width = 170, Height = 46, Margin = new Padding(0, 0, 8, 8), Text = got ? $"{t}: done" : $"{t}: {r.Label}", Accent = can, Enabled = can };
            b.Font = T.F(8.5f);
            b.Click += (_, _) =>
            {
                SeasonData.Give(gs, r); done.Add(tt); Sound.Play("badge"); App.Save(); App.UpdateHeader();
                App.Toast($"Tier {tt}: {r.Label}!" + (r.Outfit != null ? " Wear it on the Trainer page." : "")); Redraw();
            };
            flow.Controls.Add(b);
            if (t % 5 == 0) flow.SetFlowBreak(b, true);
        }
    }
    async Task Rank()
    {
        var gs = App.GS; if (gs.Online == null) { App.Toast("Make an online account first (Online page).", true); return; }
        var s = SeasonData.Cur(gs); string board = "season-" + s.Id;
        try
        {
            await Api.Server("score_submit", new { board, score = s.Sp }, gs); var x = await Api.Server("score_top", new { board }, gs);
            var lines = x["top"].AsArray().Take(10).Select(y => $"#{y["rank"]}  {y["name"]}   {y["score"]}" + ((bool?)y["me"] == true ? "   (you)" : ""));
            Dlg.Info(App, "Season ranking", $"You: {x["mine"]} points, rank {x["rank"]}\n\n" + string.Join("\n", lines));
        }
        catch (Exception ex) { App.Toast(ex.Message, true); }
    }
    async Task Claim()
    {
        var gs = App.GS; if (gs.Online == null) { App.Toast("Make an online account first (Online page).", true); return; }
        try
        {
            var r = await Api.Server("season_claim", new { season = SeasonData.PrevId() }, gs);
            gs.Coins += r["coins"]?.GetValue<int>() ?? 0;
            foreach (var it in r["items"]?.AsArray() ?? new System.Text.Json.Nodes.JsonArray()) { var mine = OnlinePage.MapItem(it[0]?.ToString()); if (mine != null) gs.Add(mine, it[1]?.GetValue<int>() ?? 1); }
            Sound.Play("badge"); App.Save(); App.UpdateHeader(); Dlg.Info(App, "Last season", $"You placed #{r["rank"]}! +{r["coins"]} coins.");
        }
        catch (Exception ex) { App.Toast(ex.Message, true); }
        await Task.CompletedTask;
    }
}
