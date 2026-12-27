using System.Drawing.Drawing2D;

namespace PokemonNative;

/// <summary>Shows a picture; GIFs animate.</summary>
public class AnimBox : Control
{
    public Image Img { get => img; set { img = value; if (value != null) Api.StartAnim(value); Invalidate(); } }
    Image img; readonly System.Windows.Forms.Timer tm = new() { Interval = 60 };
    public AnimBox() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; tm.Tick += (_, _) => { if (Visible && img != null) Invalidate(); }; tm.Start(); }
    protected override void Dispose(bool disposing) { if (disposing) tm.Dispose(); base.Dispose(disposing); }
    protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(Parent?.BackColor ?? T.Card); }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (img == null) return;
        System.Drawing.ImageAnimator.UpdateFrames();
        var g = e.Graphics; g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
        float sc = Math.Min((float)Width / img.Width, (float)Height / img.Height); sc = Math.Max(1, (float)Math.Floor(sc * 2) / 2);
        float w = img.Width * sc, h = img.Height * sc;
        g.DrawImage(img, (Width - w) / 2, Height - h, w, h);
    }
}

public class SummaryForm : Form
{
    readonly Mon m; readonly Panel body = new() { Left = 296, Top = 64, Width = 456, Height = 440, BackColor = T.Bg };
    readonly Btn[] tabs = new Btn[3]; readonly Lbl evo = new("", T.Body, T.Muted) { Left = 20, Top = 520, MaximumSize = new Size(720, 0) };
    string tab = "Stats";

    public SummaryForm(Mon mon)
    {
        m = mon; Text = "Summary: " + m.Display; Width = 780; Height = 620; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; BackColor = T.Bg; ForeColor = T.Text; Font = T.Body; KeyPreview = true;
        HandleCreated += (_, _) => T.DarkTitleBar(this);
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        var left = new Card { Left = 16, Top = 16, Width = 264, Height = 490 };
        var box = new AnimBox { Left = 32, Top = 14, Width = 200, Height = 200 };
        left.Controls.Add(box);
        left.Controls.Add(new Lbl(m.Display + (m.Shiny ? "  *" : ""), T.Big) { Left = 14, Top = 222 });
        left.Controls.Add(new Lbl($"{m.Name}   #{(m.Dex > 0 ? m.Dex : m.Id):0000}   Lv {m.Level}   {(m.Gender == "male" ? "Male" : m.Gender == "female" ? "Female" : m.Gender == "none" ? "No gender" : "")}", T.Body, T.Muted) { Left = 14, Top = 252 });
        int x = 14; foreach (var t in m.Types) { var c = new Chip(Api.Cap(t), T.TypeColor(t)) { Left = x, Top = 280, Fore = Color.Black }; left.Controls.Add(c); x += c.Width + 6; }
        if (m.Pokerus) { var pc = new Chip("Pokerus", Color.MediumOrchid) { Left = x, Top = 280, Fore = Color.Black }; left.Controls.Add(pc); x += pc.Width + 6; }
        if (!string.IsNullOrEmpty(m.Status)) left.Controls.Add(new Chip(m.Status.ToUpper(), T.Accent) { Left = x, Top = 280, Fore = Color.Black });
        var xp = new Bar { Left = 14, Top = 316, Width = 236, Height = 14, Max = m.NeedXp, Value = m.Xp, Fixed = T.Blue, Text = $"XP {m.Xp}/{m.NeedXp}" }; left.Controls.Add(xp);
        var hp = new Bar { Left = 14, Top = 340, Width = 236, Height = 14, Max = Math.Max(1, m.MaxHp), Value = m.CurHp, Text = $"HP {m.CurHp}/{m.MaxHp}" }; left.Controls.Add(hp);
        left.Controls.Add(new Lbl("Ability: " + Api.Cap(m.Ability ?? "-"), T.Bold, T.Accent) { Left = 14, Top = 370 });
        left.Controls.Add(new Lbl(Engine.AbilityInfo.TryGetValue(m.Ability ?? "", out var ad) ? ad : "No special effect in this app yet.", T.Small, T.Muted) { Left = 14, Top = 392, MaximumSize = new Size(236, 0) });
        left.Controls.Add(new Lbl("Holding: " + (string.IsNullOrEmpty(m.Held) ? "nothing" : Items.Get(m.Held)?.Name) + $"     IV {m.Iv}/31", T.Body) { Left = 14, Top = 440 });
        left.Controls.Add(new Lbl("Nature: " + Mon.NatureText(m.Nature), T.Small, T.Muted) { Left = 14, Top = 464 });
        Controls.Add(left); Controls.Add(body); Controls.Add(evo);
        string[] names = { "Stats", "Moves", "Matchups" };
        for (int i = 0; i < 3; i++) { var n = names[i]; var b = new Btn { Text = n, Left = 296 + i * 112, Top = 16, Width = 104, Height = 36 }; b.Click += (_, _) => { tab = n; Fill(); }; tabs[i] = b; Controls.Add(b); }
        var close = new Btn { Text = "Close", Accent = true, Left = 640, Top = 540, Width = 112, Height = 36 }; close.Click += (_, _) => Close(); Controls.Add(close);
        Shown += async (_, _) => { box.Img = await Api.BattleSprite(m, false); Fill(); await LoadEvo(); };
        Fill();
    }

    void Fill()
    {
        foreach (var b in tabs) b.Selected = b.Text == tab;
        body.Controls.Clear();
        if (tab == "Stats")
        {
            string[] n = { "HP", "Attack", "Defense", "Sp. Atk", "Sp. Def", "Speed" };
            int total = 0;
            for (int i = 0; i < 6; i++)
            {
                int now = i == 0 ? m.MaxHp : m.Stat(i); total += now;
                body.Controls.Add(new Lbl(n[i], T.Bold) { Left = 4, Top = 10 + i * 46 });
                body.Controls.Add(new Lbl($"base {m.Base[i]}   EV {(m.Ev != null ? m.Ev[i] : 0)}", T.Small, T.Muted) { Left = 4, Top = 28 + i * 46 });
                body.Controls.Add(new Bar { Left = 110, Top = 16 + i * 46, Width = 330, Height = 18, Max = i == 0 ? 500 : 300, Value = now, Fixed = T.Blue, Text = now.ToString() });
            }
            body.Controls.Add(new Lbl($"Total   {total}", T.Bold, T.Accent) { Left = 4, Top = 10 + 6 * 46 + 6 });
        }
        else if (tab == "Moves")
        {
            if (m.Moves.Count == 0) body.Controls.Add(new Lbl("No moves yet. They are picked when this Pokemon first fights.", T.Body, T.Muted) { Left = 4, Top = 10 });
            int y = 0;
            foreach (var mv in m.Moves)
            {
                var c = new Card { Left = 0, Top = y, Width = 450, Height = 84, Padding = new Padding(0) };
                c.Controls.Add(new Lbl(mv.Name, T.Bold) { Left = 12, Top = 8 });
                c.Controls.Add(new Chip(Api.Cap(mv.Type), T.TypeColor(mv.Type)) { Left = 250, Top = 8, Fore = Color.Black });
                c.Controls.Add(new Chip(mv.Special ? "Special" : "Physical", T.Border) { Left = 340, Top = 8 });
                c.Controls.Add(new Lbl($"Power {(mv.Power == 0 ? "-" : mv.Power.ToString())}     Accuracy {(mv.Acc == 0 ? "-" : mv.Acc.ToString())}     PP {mv.Pp}/{mv.MaxPp}", T.Body, T.Muted) { Left = 12, Top = 36 });
                c.Controls.Add(new Lbl(string.IsNullOrEmpty(mv.Ailment) || mv.Ailment == "none" ? "No extra effect" : $"{Api.Cap(mv.Ailment)} {(mv.AilChance == 0 ? "" : mv.AilChance + "%")}", T.Small, T.Muted) { Left = 12, Top = 60 });
                body.Controls.Add(c); y += 92;
            }
        }
        else
        {
            var weak = new List<(string t, double e)>(); var res = new List<(string, double)>(); var imm = new List<string>();
            foreach (var t in new[] { "normal", "fire", "water", "electric", "grass", "ice", "fighting", "poison", "ground", "flying", "psychic", "bug", "rock", "ghost", "dragon", "dark", "steel", "fairy" })
            {
                double e = Api.Eff(t, m.Types);
                if (e == 0) imm.Add(t); else if (e > 1) weak.Add((t, e)); else if (e < 1) res.Add((t, e));
            }
            int y = 4;
            void Section(string title, IEnumerable<(string t, double e)> items)
            {
                body.Controls.Add(new Lbl(title, T.Bold, T.Accent) { Left = 4, Top = y }); y += 28; int x = 4;
                var list = items.ToList();
                if (list.Count == 0) { body.Controls.Add(new Lbl("none", T.Small, T.Muted) { Left = 4, Top = y }); y += 30; return; }
                foreach (var (t, e) in list) { var c = new Chip($"{Api.Cap(t)}  x{e:0.##}", T.TypeColor(t)) { Left = x, Top = y, Fore = Color.Black }; if (x + c.Width > 440) { x = 4; y += 28; c.Left = x; c.Top = y; } body.Controls.Add(c); x += c.Width + 6; }
                y += 40;
            }
            Section("Weak to (takes extra damage)", weak); Section("Resists (takes less damage)", res); Section("Immune (no damage)", imm.Select(t => (t, 0.0)));
            if (Api.Eff("normal", new[] { "normal" }) == 1 && weak.Count == 0 && res.Count == 0 && imm.Count == 0) body.Controls.Add(new Lbl("Type chart is still loading. Close and open again.", T.Small, T.Muted) { Left = 4, Top = y });
        }
    }

    async Task LoadEvo()
    {
        try
        {
            await Api.LoadTypes(); Fill();
            var e = await Api.NextEvolutions(m);
            evo.Text = e.Count == 0 ? "Evolution: this Pokemon does not evolve any further." : "Evolution: " + string.Join("   or   ", e.Select(x => x.MinLevel > 0 ? $"{Api.Cap(x.Species)} at Lv{x.MinLevel}" : x.Happy ? $"{Api.Cap(x.Species)} with high friendship" : $"{Api.Cap(x.Species)} with {Api.Cap(x.Item ?? "an item")}"));
        }
        catch { evo.Text = "Evolution info could not be loaded."; }
    }
}




