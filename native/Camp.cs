namespace PokemonNative;

public partial class MainForm
{
    /// <summary>Hardcore Nuzlocke: no leveling past the top level of the next Gym Leader you have not beaten.</summary>
    public int LevelCap()
    {
        var gs = GS; if (gs == null || !gs.Hardcore) return 100;
        var next = Gyms.All.FirstOrDefault(g => !gs.Badges.Contains(g.Badge));
        return next == null ? 100 : Math.Max(10, next.Team.Max(t => t.lv));
    }
}

public static class Calc
{
    /// <summary>Damage range for one move (no crit, no random roll beyond the 85-100% spread).</summary>
    public static (int min, int max, double eff, int hp) Damage(Mon a, Mon d, Move mv, string weather = "clear")
    {
        if (mv.Power <= 0) return (0, 0, 1, d.MaxHp);
        double eff = Api.Eff(mv.Type, d.Tera != null ? new[] { d.Tera } : d.Types);
        if (eff == 0) return (0, 0, 0, d.MaxHp);
        double pow = mv.Power;
        if (weather == "rain") { if (mv.Type == "water") pow *= 1.5; else if (mv.Type == "fire") pow *= 0.5; }
        if (weather == "sun") { if (mv.Type == "fire") pow *= 1.5; else if (mv.Type == "water") pow *= 0.5; }
        var held = string.IsNullOrEmpty(a.Held) ? "" : Items.Get(a.Held)?.Extra ?? "";
        if (held == "type:" + mv.Type) pow *= 1.2;
        bool tmatch = a.Tera == mv.Type, omatch = a.Types.Contains(mv.Type); double stab = (tmatch && omatch) ? 2 : (tmatch || omatch) ? 1.5 : 1;
        double atkMult = a.Status == "brn" && !mv.Special ? 0.5 : 1;
        int atk = (int)(a.Stat(mv.Special ? 3 : 1) * (mv.Special ? 1 : atkMult)), def = Math.Max(1, d.Stat(mv.Special ? 4 : 2));
        double basic = ((2.0 * a.Level / 5 + 2) * pow * atk / def / 50 + 2) * stab * eff * (held == "lifeorb" ? 1.3 : 1);
        return (Math.Max(1, (int)(basic * 0.85)), Math.Max(1, (int)basic), eff, d.MaxHp);
    }
}

public partial class BattlePage
{
    bool nuzNoCatch;

    /// <summary>A horde: five of the same wild Pokemon, one after another.</summary>
    public async Task StartHorde()
    {
        if (busy || (eng != null && !eng.Over)) return;
        var gs = App.GS; var lead = gs.Party.FirstOrDefault(p => p.CurHp > 0);
        if (lead == null) { App.Toast("All your Pokemon fainted. Use Game > Heal all.", true); return; }
        busy = true; App.Toast("A horde is coming..."); Sync();
        try
        {
            await Api.LoadTypes(); await Api.EnsureParty(gs);
            var zone = Gyms.Zones.First(z => z.name == gs.Region); int id = Api.Rng.Next(zone.lo, zone.hi + 1);
            int lv = Math.Clamp(Api.Rng.Next(Math.Max(2, lead.Level - 5), lead.Level + 1) + gs.Difficulty * 3, 2, 100);
            var foes = (await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Api.Build(id, lv)))).ToList();
            gym = null; trainerCoins = 0; noRewards = false; after = null; leagueCb = null; nuzNoCatch = false;
            Begin(new Engine(gs.Party, foes, false, "Wild"));
            Log($"A horde of 5 {foes[0].Name} is surrounding you! Beat them all, or catch one.");
        }
        catch (Exception ex) { App.Toast("Could not start the horde: " + ex.Message, true); }
        busy = false; Sync();
    }

    /// <summary>Pokerus and Nuzlocke rules that run after each normal battle.</summary>
    void AfterBattleExtras(string r)
    {
        var gs = App.GS; if (gs == null) return;
        if (r == "win" || r == "caught")
        {
            if (!gs.Party.Any(p => p.Pokerus) && Api.Rng.Next(40) == 0) { var lucky = gs.Party[Api.Rng.Next(gs.Party.Count)]; lucky.Pokerus = true; Log($"{lucky.Display} caught the Pokerus! It will earn effort points twice as fast."); }
            else for (int i = 0; i < gs.Party.Count; i++) if (gs.Party[i].Pokerus)
                foreach (var j in new[] { i - 1, i + 1 }) if (j >= 0 && j < gs.Party.Count && !gs.Party[j].Pokerus && Api.Rng.Next(100) < 25) { gs.Party[j].Pokerus = true; Log($"The Pokerus spread to {gs.Party[j].Display}!"); }
        }
        if (gs.Nuzlocke)
        {
            var dead = gs.Party.Where(p => p.CurHp <= 0).ToList();
            foreach (var p in dead) { gs.Party.Remove(p); gs.Graveyard.Add($"{p.Display} Lv{p.Level}"); Log($"{p.Display} is gone for good (Nuzlocke)."); }
            if (dead.Count > 0) Sound.Play("faint");
            if (gs.Party.Count == 0)
            {
                if (gs.Box.Count > 0) { var rescue = gs.Box[0]; gs.Box.RemoveAt(0); gs.Party.Add(rescue); Log($"{rescue.Display} joins your party from the Box."); }
                else { gs.Nuzlocke = false; Dlg.Info(App, "Nuzlocke over", "All your Pokemon fell. The run is over, so Nuzlocke mode is now off.\n\nGraveyard: " + string.Join(", ", gs.Graveyard)); }
            }
        }
    }
}

public class CalcForm : Form
{
    public CalcForm(MainForm app)
    {
        Text = "Damage calculator"; Width = 560; Height = 430; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        BackColor = T.Bg; ForeColor = T.Text; Font = T.Body; KeyPreview = true; HandleCreated += (_, _) => T.DarkTitleBar(this);
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        var gs = app.GS;
        var res = new Lbl("Pick your Pokemon, then type the other Pokemon's name.", T.Body, T.Muted) { Left = 20, Top = 120, MaximumSize = new Size(500, 0) };
        var go = new Btn { Text = "Calculate", Accent = true, Left = 20, Top = 20, Width = 160, Height = 40 };
        var cl = new Btn { Text = "Close", Left = 400, Top = 340, Width = 120, Height = 38 }; cl.Click += (_, _) => Close();
        var speciesBox = new TextBox { Left = 200, Top = 28, Width = 170, BackColor = T.Card2, ForeColor = T.Text, BorderStyle = BorderStyle.FixedSingle, Font = T.Body, PlaceholderText = "other Pokemon, e.g. gyarados" };
        var lvl = new NumericUpDown { Left = 380, Top = 28, Width = 60, Minimum = 1, Maximum = 100, Value = 50, BackColor = T.Card2, ForeColor = T.Text };
        var weather = new ComboBox { Left = 20, Top = 76, Width = 160, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = T.Card2, ForeColor = T.Text }; weather.Items.AddRange(new object[] { "clear", "rain", "sun" }); weather.SelectedIndex = 0;
        go.Click += async (_, _) =>
        {
            try
            {
                var all = gs.Party.Concat(gs.Box).ToList(); var a = Dlg.Pick(app, "Calculator", "Your attacking Pokemon:", all.Take(60).ToList(), p => $"{p.Display} Lv{p.Level}"); if (a == null) return;
                await Api.EnsureMoves(a); var mv = Dlg.Pick(app, "Calculator", "Move:", a.Moves, x => $"{x.Name}  ({Api.Cap(x.Type)} {x.Power})"); if (mv == null) return;
                if (string.IsNullOrWhiteSpace(speciesBox.Text)) { res.Text = "Type the other Pokemon's name first."; return; }
                res.Text = "Looking up...";
                await Api.LoadTypes();
                var d = await Api.Build(speciesBox.Text.Trim().ToLowerInvariant().Replace(' ', '-'), (int)lvl.Value, null, null, true);
                var (min, max, eff, hp) = Calc.Damage(a, d, mv, weather.SelectedItem.ToString());
                var back = Calc.Damage(d, a, mv.Power > 0 ? mv : a.Moves[0], weather.SelectedItem.ToString());
                res.Text = $"{a.Display} Lv{a.Level} uses {mv.Name} on {d.Name} Lv{d.Level} (HP {hp}):\n\n" +
                    (eff == 0 ? "It has no effect." : $"Damage: {min} to {max}   ({100 * min / hp}% to {100 * max / hp}%)\nEffect: " + (eff > 1 ? $"super effective x{eff:0.##}" : eff < 1 ? $"not very effective x{eff:0.##}" : "normal") + $"\nKnocks out in {Math.Ceiling((double)hp / max)} to {Math.Ceiling((double)hp / Math.Max(1, min))} hits.") +
                    $"\n\nFor comparison, if {d.Name} used the same move on {a.Display}: {back.min} to {back.max} damage ({100 * back.min / Math.Max(1, a.MaxHp)}% to {100 * back.max / Math.Max(1, a.MaxHp)}% of its {a.MaxHp} HP).";
            }
            catch (Exception ex) { res.Text = "Could not calculate: " + ex.Message; }
        };
        Controls.AddRange(new Control[] { go, speciesBox, lvl, weather, res, cl });
        Controls.Add(new Lbl("Lv", T.Small, T.Muted) { Left = 446, Top = 32 }); Controls.Add(new Lbl("Weather", T.Small, T.Muted) { Left = 190, Top = 82 });
    }
}

public class CampPage : Page
{
    readonly FlowLayoutPanel flow = new() { Left = 0, Top = 56, Width = 520, Height = 380, BackColor = T.Bg, AutoScroll = true };
    readonly Card side = new() { Left = 540, Top = 56, Width = 400, Height = 560 };
    readonly AnimBox pic = new() { Left = 100, Top = 14, Width = 200, Height = 180 };
    readonly Lbl name = new("", T.Big) { Left = 14, Top = 200 }, mood = new("", T.Body, T.Accent) { Left = 14, Top = 232 }, left = new("", T.Small, T.Muted) { Left = 14, Top = 330, MaximumSize = new Size(370, 0) };
    readonly Bar bar = new() { Left = 14, Top = 262, Width = 370, Height = 18, Fixed = T.Green };
    Mon sel;

    public CampPage()
    {
        var h = UI.H("Pokemon Camp"); h.Left = 0; h.Top = 0;
        var info = UI.M("Pet, feed and play with your Pokemon to raise friendship. 150: more critical hits. 220: it can hang on at 1 HP, and some Pokemon evolve."); info.Left = 160; info.Top = 10; info.MaximumSize = new Size(780, 0);
        Controls.AddRange(new Control[] { h, info, flow, side });
        side.Controls.AddRange(new Control[] { pic, name, mood, bar, left });
        Btn A(string t, int y, Action a, bool acc = false) { var b = new Btn { Text = t, Left = 14, Top = y, Width = 370, Height = 40, Accent = acc }; b.Click += (_, _) => a(); side.Controls.Add(b); return b; }
        A("Pet", 372, () => Act("pet"), true); A("Feed a berry", 418, () => Act("feed")); A("Play", 464, () => Act("play"));
    }

    public override void OnShow() { var gs = App.GS; if (sel == null || !gs.Party.Contains(sel)) sel = gs.Party.FirstOrDefault(); Daily(); Redraw(); }
    void Daily() { var gs = App.GS; var today = DateTime.Now.ToString("yyyy-MM-dd"); if (gs.CampDay != today) { gs.CampDay = today; gs.CampPets = gs.CampFeeds = gs.CampPlays = 0; } }

    public override async void Redraw()
    {
        var gs = App.GS; if (gs == null) return; Daily();
        flow.Controls.Clear();
        foreach (var m in gs.Party) { var c = new MonCard(m) { Selected = m == sel }; var mm = m; c.Click += (_, _) => { sel = mm; Redraw(); }; flow.Controls.Add(c); }
        if (sel == null) return;
        name.Text = sel.Display; bar.Max = 255; bar.Value = Math.Clamp(sel.Friendship, 0, 255); bar.Text = $"Friendship {sel.Friendship}/255";
        mood.Text = sel.Friendship < 50 ? "It keeps its distance." : sel.Friendship < 100 ? "It is curious about you." : sel.Friendship < 150 ? "It looks happy." : sel.Friendship < 220 ? "It is very friendly!" : "It adores you!";
        left.Text = $"Today: petted {gs.CampPets}/10   fed {gs.CampFeeds}/6   played {gs.CampPlays}/6";
        pic.Img = await Api.BattleSprite(sel, false);
    }

    void Act(string kind)
    {
        var gs = App.GS; if (sel == null) return; Daily();
        if (kind == "pet") { if (gs.CampPets >= 10) { App.Toast("It has been petted enough today.", true); return; } gs.CampPets++; Gain(3); App.Toast($"{sel.Display} enjoys the petting."); }
        else if (kind == "play") { if (gs.CampPlays >= 6) { App.Toast("It is tired of playing today.", true); return; } gs.CampPlays++; Gain(5); App.Toast($"{sel.Display} plays happily."); }
        else
        {
            if (gs.CampFeeds >= 6) { App.Toast("It is full for today.", true); return; }
            var berries = Items.All.Where(i => i.Key.EndsWith("berry") && gs.Item(i.Key) > 0).ToList(); if (berries.Count == 0) { App.Toast("You have no berries. Grow some in the Garden.", true); return; }
            var b = Dlg.Pick(App, "Feed", $"Give {sel.Display} which berry?", berries, i => $"{i.Name} x{gs.Item(i.Key)}"); if (b == null) return;
            gs.Add(b.Key, -1); gs.CampFeeds++; Gain(8); sel.CurHp = Math.Min(sel.MaxHp, sel.CurHp + sel.MaxHp / 6); App.Toast($"{sel.Display} loved the {b.Name}!");
        }
        Sound.Play("heal"); App.Save(); Redraw();
    }
    void Gain(int n) { App.Track("camp"); sel.Friendship = Math.Min(255, sel.Friendship + n); }
}


