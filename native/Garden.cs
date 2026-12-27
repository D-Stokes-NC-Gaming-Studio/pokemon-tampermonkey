namespace PokemonNative;

public record Recipe(string Name, Dictionary<string, int> Need, string Out, int OutN, int Coins = 0);

/// <summary>Berry garden (plant, water, harvest) and a workshop that crafts items.</summary>
public class GardenPage : Page
{
    static readonly Dictionary<string, int> GrowMin = new() { ["oranberry"] = 8, ["sitrusberry"] = 15, ["cheriberry"] = 10, ["chestoberry"] = 10, ["pechaberry"] = 10, ["rawstberry"] = 10, ["aspearberry"] = 10, ["lumberry"] = 25 };
    static readonly Recipe[] Recipes =
    {
        new("Super Potion", new() { ["potion"] = 3 }, "superpotion", 1),
        new("Hyper Potion", new() { ["superpotion"] = 3 }, "hyperpotion", 1),
        new("Revive", new() { ["hyperpotion"] = 2 }, "revive", 1),
        new("2 Great Balls", new() { ["pokeball"] = 3, ["oranberry"] = 1 }, "greatball", 2),
        new("2 Ultra Balls", new() { ["greatball"] = 3, ["sitrusberry"] = 1 }, "ultraball", 2),
        new("Full Heal", new() { ["cheriberry"] = 1, ["chestoberry"] = 1, ["pechaberry"] = 1, ["rawstberry"] = 1, ["aspearberry"] = 1 }, "fullheal", 1),
        new("Lum Berry", new() { ["cheriberry"] = 2, ["chestoberry"] = 2, ["pechaberry"] = 2 }, "lumberry", 1),
        new("Rare Candy", new() { ["oranberry"] = 10, ["sitrusberry"] = 5 }, "rarecandy", 1, 500),
        new("Nature Mint", new() { ["sitrusberry"] = 8, ["lumberry"] = 2 }, "mint", 1, 300),
    };
    readonly Card[] plotCards = new Card[4];
    readonly DarkList list = new() { Left = 0, Top = 300, Width = 560, Height = 300 };
    readonly Lbl need = new("", T.Body, T.Muted) { Left = 580, Top = 310, MaximumSize = new Size(360, 0) };
    readonly Btn bCraft;
    readonly System.Windows.Forms.Timer tm = new() { Interval = 5000 };

    public GardenPage()
    {
        var h = UI.H("Berry garden and workshop"); h.Left = 0; h.Top = 0;
        Controls.Add(h);
        for (int i = 0; i < 4; i++) { plotCards[i] = new Card { Left = i * 236, Top = 56, Width = 224, Height = 170 }; Controls.Add(plotCards[i]); }
        var wl = UI.Section("Workshop: craft items"); wl.Left = 0; wl.Top = 262; Controls.Add(wl);
        foreach (var r in Recipes) list.Items.Add(r.Name);
        list.SelectedIndexChanged += (_, _) => ShowNeed();
        bCraft = UI.B("Craft", () => Craft(), true, 160); bCraft.Left = 580; bCraft.Top = 420;
        Controls.AddRange(new Control[] { list, need, bCraft });
        tm.Tick += (_, _) => { if (Visible && App?.GS != null) Redraw(); };
    }

    public override void OnShow() { tm.Start(); if (list.SelectedIndex < 0) list.SelectedIndex = 0; Redraw(); }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (!Visible) tm.Stop(); }

    static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    static int SecondsLeft(GardenPlot p) { int grow = GrowMin.TryGetValue(p.Berry, out var g) ? g : 10; double f = Math.Pow(0.8, p.Water); return (int)Math.Max(0, p.Planted + grow * 60 * f - Now); }

    public override void Redraw()
    {
        var gs = App.GS; if (gs == null) return;
        while (gs.Garden.Count < 4) gs.Garden.Add(new GardenPlot());
        for (int i = 0; i < 4; i++)
        {
            var c = plotCards[i]; var p = gs.Garden[i]; int idx = i; c.Controls.Clear();
            c.Controls.Add(new Lbl("Plot " + (i + 1), T.Bold, T.Accent) { Left = 12, Top = 8 });
            if (string.IsNullOrEmpty(p.Berry))
            {
                c.Controls.Add(new Lbl("Empty soil", T.Body, T.Muted) { Left = 12, Top = 40 });
                var b = new Btn { Text = "Plant a berry", Accent = true, Left = 12, Top = 120, Width = 196, Height = 36 }; b.Click += (_, _) => Plant(idx); c.Controls.Add(b);
            }
            else
            {
                int left = SecondsLeft(p);
                c.Controls.Add(new Lbl(Items.Get(p.Berry).Name, T.Bold) { Left = 12, Top = 36 });
                c.Controls.Add(new Lbl(left == 0 ? "Ready to pick!" : $"Grows... {(left + 59) / 60} min left", T.Body, left == 0 ? T.Green : T.Muted) { Left = 12, Top = 62 });
                c.Controls.Add(new Lbl($"Watered {p.Water}/3", T.Small, T.Muted) { Left = 12, Top = 86 });
                if (left == 0) { var b = new Btn { Text = "Harvest", Accent = true, Left = 12, Top = 120, Width = 196, Height = 36 }; b.Click += (_, _) => Harvest(idx); c.Controls.Add(b); }
                else { var b = new Btn { Text = "Water (faster)", Left = 12, Top = 120, Width = 196, Height = 36, Enabled = p.Water < 3 }; b.Click += (_, _) => { p.Water++; Sound.Play("heal"); App.Save(); Redraw(); }; c.Controls.Add(b); }
            }
        }
        ShowNeed();
    }

    void Plant(int i)
    {
        var gs = App.GS; var berries = Items.All.Where(x => GrowMin.ContainsKey(x.Key) && gs.Item(x.Key) > 0).ToList();
        if (berries.Count == 0) { App.Toast("You have no berries to plant. Buy some in the Shop.", true); return; }
        var b = Dlg.Pick(App, "Plant", "Plant which berry? (it is used up and grows into more)", berries, x => $"{x.Name} x{gs.Item(x.Key)}   grows in {GrowMin[x.Key]} min"); if (b == null) return;
        gs.Add(b.Key, -1); gs.Garden[i] = new GardenPlot { Berry = b.Key, Planted = Now }; Sound.Play("click"); App.Save(); Redraw();
    }

    void Harvest(int i)
    {
        var gs = App.GS; var p = gs.Garden[i]; if (string.IsNullOrEmpty(p.Berry) || SecondsLeft(p) > 0) return;
        int n = Api.Rng.Next(3, 6) + (p.Water >= 2 ? 1 : 0); gs.Add(p.Berry, n); var name = Items.Get(p.Berry).Name;
        gs.Garden[i] = new GardenPlot(); Sound.Play("catch"); App.Save(); App.Toast($"You picked {n} {name}."); Redraw();
    }

    void ShowNeed()
    {
        var gs = App.GS; if (gs == null || list.SelectedIndex < 0) return; var r = Recipes[list.SelectedIndex];
        need.Text = "Needs:\n" + string.Join("\n", r.Need.Select(kv => $"  {kv.Value} x {Items.Get(kv.Key).Name}   (you have {gs.Item(kv.Key)})")) + (r.Coins > 0 ? $"\n  {r.Coins} coins   (you have {gs.Coins})" : "") + $"\n\nMakes: {r.OutN} x {Items.Get(r.Out).Name}";
        bCraft.Enabled = r.Need.All(kv => gs.Item(kv.Key) >= kv.Value) && gs.Coins >= r.Coins;
    }

    void Craft()
    {
        var gs = App.GS; if (list.SelectedIndex < 0) return; var r = Recipes[list.SelectedIndex];
        if (!r.Need.All(kv => gs.Item(kv.Key) >= kv.Value) || gs.Coins < r.Coins) { App.Toast("You are missing something.", true); return; }
        foreach (var kv in r.Need) gs.Add(kv.Key, -kv.Value); gs.Coins -= r.Coins; gs.Add(r.Out, r.OutN);
        Sound.Play("buy"); App.Save(); App.UpdateHeader(); App.Toast($"Crafted {r.OutN} x {Items.Get(r.Out).Name}."); ShowNeed();
    }
}

