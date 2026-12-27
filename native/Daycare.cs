namespace PokemonNative;

public partial class MainForm
{
    /// <summary>Called after every won or caught battle: the daycare works and eggs get closer to hatching.</summary>
    public async Task EggStep()
    {
        var gs = GS; if (gs == null) return;
        try
        {
            var dc = gs.Daycare;
            if (dc.A != null && dc.B != null && !dc.EggReady)
            {
                dc.Wins++;
                if (dc.Wins >= 5)
                {
                    if (await Api.Compatible(dc.A, dc.B))
                    {
                        var ia = await Api.BreedInfo(dc.A); var ib = await Api.BreedInfo(dc.B);
                        dc.EggSpecies = ia.groups.Contains("ditto") ? ib.root : ia.root;
                        dc.EggIv = Math.Clamp((dc.A.Iv + dc.B.Iv) / 2 + Api.Rng.Next(0, 5), 0, 31);
                        int odds = (gs.Item("shinycharm") > 0 ? 2 : 1) * (dc.A.Species != dc.B.Species ? 3 : 1);
                        dc.EggShiny = Api.Rng.Next(Math.Max(2, 256 / odds)) == 0;
                        try { var em = await Api.EggMoveSlugs(dc.EggSpecies); var pm = dc.A.Moves.Concat(dc.B.Moves).Select(x => x.Slug).Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList(); dc.EggMoves = em.Intersect(pm).OrderBy(_ => Api.Rng.Next()).Take(2).ToList(); } catch { dc.EggMoves = new(); }
                        dc.EggReady = true; Sound.Play("level"); Toast("The Daycare has an Egg for you! (Daycare page)");
                    }
                    else dc.Wins = 0;
                }
            }
            foreach (var egg in gs.Eggs.ToList())
            {
                egg.Progress++;
                if (egg.Progress >= egg.Need) await Hatch(egg);
            }
            Save();
        }
        catch (Exception ex) { Toast("Daycare: " + ex.Message, true); }
    }

    async Task Hatch(EggInfo egg)
    {
        var gs = GS;
        var m = await Api.Build(egg.Species, 5); m.Iv = egg.Iv; m.Shiny = egg.Shiny;
        var learned = new List<string>();
        foreach (var slug in egg.Moves ?? new()) { try { var mv = await Api.GetMove(slug); if (m.Moves.Any(x => x.Slug == slug)) continue; if (m.Moves.Count < 4) m.Moves.Add(mv); else m.Moves[Api.Rng.Next(m.Moves.Count)] = mv; learned.Add(mv.Name); } catch { } }
        m.CurHp = m.MaxHp;
        gs.Eggs.Remove(egg); gs.Hatched++;
        if (gs.Party.Count < 6) gs.Party.Add(m); else gs.Box.Add(m);
        NoteCaught(m); Track("hatch"); Sound.Play("evolve");
        Dlg.Info(this, "An egg hatched!", $"Oh? The Egg hatched into {m.Name}!" + (m.Shiny ? "\nIt is shiny!" : "") + (learned.Count > 0 ? "\nIt was born knowing " + string.Join(" and ", learned) + " (egg moves from its parents)!" : "") + (gs.Party.Contains(m) ? "" : "\nIt was sent to your box."));
        UpdateHeader(); Current?.Redraw();
    }
}

public class DaycarePage : Page
{
    readonly Card slotA = new() { Left = 0, Top = 56, Width = 300, Height = 170 }, slotB = new() { Left = 316, Top = 56, Width = 300, Height = 170 };
    readonly Lbl compat = new("", T.Body, T.Muted) { Left = 0, Top = 238, MaximumSize = new Size(940, 0) };
    readonly Lbl eggState = new("", T.Bold, T.Accent) { Left = 0, Top = 270 };
    readonly Card eggs = new() { Left = 0, Top = 360, Width = 940, Height = 240 };
    readonly Btn bCollect;

    public DaycarePage()
    {
        var h = UI.H("Daycare"); h.Left = 0; h.Top = 0;
        var info = UI.M("Leave two Pokemon here. They need a shared egg group. After 5 wins in battle they may leave an Egg. Carried Eggs hatch with more wins."); info.Left = 0; info.Top = 30; info.MaximumSize = new Size(940, 0);
        var leave = UI.B("Leave a Pokemon", async () => await Leave(), true, 170); leave.Left = 640; leave.Top = 56;
        var ta = UI.B("Take back first", () => TakeBack(true), false, 170); ta.Left = 640; ta.Top = 100;
        var tb = UI.B("Take back second", () => TakeBack(false), false, 170); tb.Left = 640; tb.Top = 144;
        bCollect = UI.B("Collect the Egg", () => Collect(), true, 200); bCollect.Left = 0; bCollect.Top = 300;
        Controls.AddRange(new Control[] { h, info, slotA, slotB, leave, ta, tb, compat, eggState, bCollect, eggs });
        foreach (Control c in Controls) if (c != h) c.Top += 18;
    }

    public override void OnShow() => Redraw();
    public override async void Redraw()
    {
        var gs = App.GS; if (gs == null) return; var dc = gs.Daycare;
        Slot(slotA, dc.A, "First Pokemon"); Slot(slotB, dc.B, "Second Pokemon");
        if (dc.A == null || dc.B == null) compat.Text = "Leave two Pokemon to start.";
        else
        {
            compat.Text = "Checking...";
            try { bool ok = await Api.Compatible(dc.A, dc.B); compat.Text = ok ? $"They get along. Wins at the daycare: {dc.Wins}/5" : "They do not get along (no shared egg group). No Egg will come."; }
            catch { compat.Text = "Could not check (no connection)."; }
        }
        eggState.Text = dc.EggReady ? "The Daycare has an Egg for you!" : ""; bCollect.Visible = dc.EggReady;
        eggs.Controls.Clear();
        eggs.Controls.Add(new Lbl($"Eggs you carry ({gs.Eggs.Count}/5)", T.Bold, T.Accent) { Left = 14, Top = 10 });
        int y = 40;
        foreach (var e in gs.Eggs)
        {
            eggs.Controls.Add(new Lbl("Egg", T.Bold) { Left = 14, Top = y });
            eggs.Controls.Add(new Bar { Left = 70, Top = y + 4, Width = 500, Height = 16, Max = e.Need, Value = e.Progress, Fixed = T.Green, Text = $"{e.Progress}/{e.Need} wins" });
            y += 32;
        }
        if (gs.Eggs.Count == 0) eggs.Controls.Add(new Lbl("No eggs yet.", T.Body, T.Muted) { Left = 14, Top = 40 });
    }

    void Slot(Card c, Mon m, string title)
    {
        c.Controls.Clear(); c.Controls.Add(new Lbl(title, T.Bold, T.Accent) { Left = 12, Top = 8 });
        if (m == null) { c.Controls.Add(new Lbl("empty", T.Body, T.Muted) { Left = 12, Top = 40 }); return; }
        var mc = new MonCard(m) { Left = 22, Top = 40, Margin = new Padding(0) }; c.Controls.Add(mc);
    }

    async Task Leave()
    {
        var gs = App.GS; var dc = gs.Daycare;
        if (dc.A != null && dc.B != null) { App.Toast("The daycare is full. Take one back first.", true); return; }
        var all = gs.Party.Concat(gs.Box).ToList();
        var pick = Dlg.Pick(App, "Daycare", "Leave which Pokemon?", all, p => $"{p.Display} Lv{p.Level}   {string.Join("/", p.Types.Select(Api.Cap))}"); if (pick == null) return;
        if (gs.Party.Contains(pick) && gs.Party.Count < 2 && gs.Box.Count == 0) { App.Toast("Keep at least one Pokemon.", true); return; }
        if (gs.Party.Contains(pick) && gs.Party.Count < 2) { gs.Party.Remove(pick); gs.Party.Add(gs.Box[0]); gs.Box.RemoveAt(0); }
        else { gs.Party.Remove(pick); gs.Box.Remove(pick); }
        if (dc.A == null) dc.A = pick; else dc.B = pick;
        dc.Wins = 0; dc.EggReady = false; App.Save(); Redraw(); await Task.CompletedTask;
    }

    void TakeBack(bool first)
    {
        var gs = App.GS; var dc = gs.Daycare; var m = first ? dc.A : dc.B; if (m == null) return;
        if (gs.Party.Count < 6) gs.Party.Add(m); else gs.Box.Add(m);
        if (first) dc.A = null; else dc.B = null; dc.Wins = 0; dc.EggReady = false;
        App.Save(); App.Toast($"{m.Display} came back."); Redraw();
    }

    async void Collect()
    {
        var gs = App.GS; var dc = gs.Daycare; if (!dc.EggReady) return;
        if (gs.Eggs.Count >= 5) { App.Toast("You carry 5 eggs already.", true); return; }
        try
        {
            var probe = await Api.Build(dc.EggSpecies, 1, null, null, true);
            var info = await Api.BreedInfo(probe);
            gs.Eggs.Add(new EggInfo { Species = dc.EggSpecies, Iv = dc.EggIv, Shiny = dc.EggShiny, Need = Math.Clamp(info.hatch / 2, 4, 16), Moves = dc.EggMoves.ToList() });
            dc.EggReady = false; dc.Wins = 0; Sound.Play("catch"); App.Save(); App.Toast("You took the Egg. Win battles to hatch it."); Redraw();
        }
        catch (Exception ex) { App.Toast(ex.Message, true); }
    }
}




