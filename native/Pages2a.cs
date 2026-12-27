using System.Drawing.Drawing2D;

namespace PokemonNative;

public class Arena : Control
{
    public bool MeBig, FoeBig; public Mon Foe, Me, Foe2, Me2, Foe3, Me3; public Image FoeImg, MeImg, Foe2Img, Me2Img, Foe3Img, Me3Img; public bool Double; public string Title = ""; public string Weather = "clear"; public string FieldText = "";
    float t, foeShake, meShake, foeLunge, meLunge, foeFlash, meFlash;
    float foeShown = -1, meShown = -1; Mon lastFoe, lastMe;
    class Float { public string Text; public float X, Y, Life; public Color C; public float Size; }
    readonly List<Float> floats = new();
    readonly List<(float x, float y, float vx, float vy, float life, Color c)> sparks = new();
    readonly System.Windows.Forms.Timer tm = new() { Interval = 30 };
    public Arena()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        tm.Tick += (_, _) =>
        {
            if (!Visible) return;
            float k = T.Speed; t += .06f;
            foeShake = Math.Max(0, foeShake - .06f * k); meShake = Math.Max(0, meShake - .06f * k); foeLunge = Math.Max(0, foeLunge - .05f * k); meLunge = Math.Max(0, meLunge - .05f * k);
            foeFlash = Math.Max(0, foeFlash - .08f * k); meFlash = Math.Max(0, meFlash - .08f * k);
            foreach (var f in floats) { f.Y -= 1.4f * k; f.Life -= .02f * k; }
            floats.RemoveAll(f => f.Life <= 0);
            for (int i = 0; i < sparks.Count; i++) { var s = sparks[i]; sparks[i] = (s.x + s.vx, s.y + s.vy, s.vx * .96f, s.vy * .96f + .15f, s.life - .03f * k, s.c); }
            sparks.RemoveAll(s => s.life <= 0);
            if (Foe != null) { if (lastFoe != Foe || foeShown < 0) { lastFoe = Foe; foeShown = Foe.CurHp; } else foeShown += (Foe.CurHp - foeShown) * Math.Min(1f, .14f * k); }
            if (Me != null) { if (lastMe != Me || meShown < 0) { lastMe = Me; meShown = Me.CurHp; } else meShown += (Me.CurHp - meShown) * Math.Min(1f, .14f * k); }
            Invalidate();
        };
        tm.Start();
    }
    public void Fx(string kind, bool onFoe, int amt)
    {
        float cx = onFoe ? Width - 145 : 165, cy = onFoe ? 70 : Height - 130;
        switch (kind)
        {
            case "lunge": if (onFoe) foeLunge = 1; else meLunge = 1; break;
            case "hit":
            case "crit":
                if (onFoe) { foeShake = 1; foeFlash = 1; } else { meShake = 1; meFlash = 1; }
                floats.Add(new Float { Text = "-" + amt, X = cx, Y = cy, Life = 1.2f, C = kind == "crit" ? T.Accent : T.Red, Size = kind == "crit" ? 20 : 15 });
                var rnd = Api.Rng; int n = kind == "crit" ? 16 : 8;
                for (int i = 0; i < n; i++) sparks.Add((cx, cy, (float)(rnd.NextDouble() * 6 - 3), (float)(rnd.NextDouble() * -4), 1, kind == "crit" ? T.Accent : Color.White));
                break;
            case "heal": floats.Add(new Float { Text = "+" + amt, X = cx, Y = cy, Life = 1.2f, C = T.Green, Size = 15 }); break;
            case "miss": floats.Add(new Float { Text = "Miss", X = cx, Y = cy, Life = 1f, C = T.Muted, Size = 14 }); break;
        }
    }
    void Plate(Graphics g, Mon m, float shown, Rectangle r, bool mine)
    {
        using (var p = T.Round(r, 10)) { using var b = new SolidBrush(Color.FromArgb(220, 16, 24, 46)); g.FillPath(b, p); using var pen = new Pen(T.Border); g.DrawPath(pen, p); }
        g.DrawString(m.Display + (m.Shiny ? " *" : ""), T.Bold, Brushes.White, r.X + 10, r.Y + 6);
        g.DrawString("Lv" + m.Level, T.Bold, new SolidBrush(T.Muted), r.Right - 52, r.Y + 6);
        int x = r.X + 10;
        foreach (var ty in m.Tera != null ? new[] { m.Tera } : m.Types) { var s = (m.Tera != null ? "Tera " : "") + Api.Cap(ty); var tr = new Rectangle(x, r.Y + 30, TextRenderer.MeasureText(s, T.Small).Width + 8, 15); using (var p = T.Round(tr, 7)) { using var b = new SolidBrush(T.TypeColor(ty)); g.FillPath(b, p); } g.DrawString(s, T.Small, Brushes.Black, x + 4, r.Y + 30); x += tr.Width + 3; }
        if (m.Status != "") { var col = m.Status switch { "brn" => T.Accent, "par" => T.Yellow, "psn" => Color.MediumOrchid, "slp" => T.Blue, _ => Color.Cyan }; var tr = new Rectangle(x + 4, r.Y + 30, 34, 15); using (var p = T.Round(tr, 7)) { using var b = new SolidBrush(col); g.FillPath(b, p); } g.DrawString(m.Status.ToUpper(), T.Small, Brushes.Black, x + 8, r.Y + 30); }
        if (!string.IsNullOrEmpty(m.Held)) g.DrawString("[" + (Items.Get(m.Held)?.Name ?? "") + "]", T.Small, new SolidBrush(T.Muted), r.X + 10, r.Y + 70 - 2);
        var bar = new Rectangle(r.X + 10, r.Y + 52, r.Width - 20, 14);
        using (var p = T.Round(bar, 7)) { using var b = new SolidBrush(Color.FromArgb(8, 12, 22)); g.FillPath(b, p); }
        double f = m.MaxHp == 0 ? 0 : Math.Clamp(shown / m.MaxHp, 0, 1);
        if (f > 0.002) { var fr = new Rectangle(bar.X, bar.Y, Math.Max(14, (int)(bar.Width * f)), bar.Height); using var p = T.Round(fr, 7); using var b = new SolidBrush(f > .5 ? T.Green : f > .2 ? T.Yellow : T.Red); g.FillPath(b, p); }
        if (mine) g.DrawString($"{m.CurHp}/{m.MaxHp}", T.Small, Brushes.White, bar.X + 6, bar.Y - 1);
        else g.DrawString($"{(int)Math.Round((double)m.CurHp / Math.Max(1, m.MaxHp) * 100)}%", T.Small, Brushes.White, bar.X + 6, bar.Y - 1);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        System.Drawing.ImageAnimator.UpdateFrames();
        var g = e.Graphics; T.Smooth(g);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        Color top = Weather switch { "rain" => Color.FromArgb(40, 56, 90), "sun" => Color.FromArgb(120, 80, 40), "sand" => Color.FromArgb(110, 90, 60), "hail" => Color.FromArgb(70, 100, 130), _ => Color.FromArgb(40, 70, 120) };
        using (var p = T.Round(r, 14)) { using var lg = new LinearGradientBrush(r, top, Color.FromArgb(18, 28, 52), 90f); g.FillPath(lg, p); using var pen = new Pen(T.Border); g.DrawPath(pen, p); g.SetClip(p); }
        if (Weather == "rain") { var rnd = new Random(3); using var pen = new Pen(Color.FromArgb(120, 160, 200, 255)); for (int i = 0; i < 70; i++) { float x = (float)(rnd.NextDouble() * Width), y = (float)((rnd.NextDouble() * Height + t * 380) % Height); g.DrawLine(pen, x, y, x - 4, y + 12); } }
        if (Weather == "hail" || Weather == "sand") { var rnd = new Random(5); using var b = new SolidBrush(Weather == "hail" ? Color.FromArgb(180, 255, 255, 255) : Color.FromArgb(110, 220, 190, 120)); for (int i = 0; i < 60; i++) { float x = (float)((rnd.NextDouble() * Width + t * (Weather == "sand" ? 300 : 60)) % Width), y = (float)((rnd.NextDouble() * Height + t * (Weather == "sand" ? 20 : 120)) % Height); g.FillEllipse(b, x, y, 3, 3); } }
        if (Weather == "sun") { using var b = new SolidBrush(Color.FromArgb(50, 255, 220, 120)); g.FillEllipse(b, Width - 120, -60, 160, 160); }
        g.ResetClip();
        using (var b = new SolidBrush(Color.FromArgb(40, 0, 0, 0))) { g.FillEllipse(b, Width - 240, 130, 190, 34); g.FillEllipse(b, 50, Height - 50, 210, 36); }
        if (Foe == null) { var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }; g.DrawString("Find a wild Pokemon or challenge a trainer", T.Big, new SolidBrush(T.Muted), new RectangleF(0, 0, Width, Height), sf); return; }
        float bob = (float)Math.Sin(t * 2) * 4;
        float fdx = foeLunge > 0 ? -(float)Math.Sin(foeLunge * Math.PI) * 60 : 0, fdy = foeLunge > 0 ? (float)Math.Sin(foeLunge * Math.PI) * 30 : 0;
        float mdx = meLunge > 0 ? (float)Math.Sin(meLunge * Math.PI) * 70 : 0, mdy = meLunge > 0 ? -(float)Math.Sin(meLunge * Math.PI) * 30 : 0;
        float fs = foeShake > 0 ? (float)Math.Sin(foeShake * 40) * 8 * foeShake : 0, ms = meShake > 0 ? (float)Math.Sin(meShake * 40) * 8 * meShake : 0;
        if (FoeImg != null && Foe.CurHp > 0) Draw(g, FoeImg, FoeBig ? new RectangleF(Width - 270 + fdx + fs, -10 + bob + fdy, 240, 240) : new RectangleF(Width - 230 + fdx + fs, 14 + bob + fdy, 170, 170), foeFlash);
        if (MeImg != null && Me != null && Me.CurHp > 0) Draw(g, MeImg, MeBig ? new RectangleF(50 + mdx + ms, Height - 250 - bob + mdy, 270, 270) : new RectangleF(70 + mdx + ms, Height - 190 - bob + mdy, 190, 190), meFlash);
        Plate(g, Foe, foeShown < 0 ? Foe.CurHp : foeShown, new Rectangle(18, 16, 270, 72), false);
        if (Me != null) Plate(g, Me, meShown < 0 ? Me.CurHp : meShown, new Rectangle(Width - 300, Height - 92, 280, 72), true);
        if (Title != "") g.DrawString(Title, T.Bold, new SolidBrush(T.Accent), 20, 100);
        if (Weather != "clear") g.DrawString(Engine.WeatherName(Weather), T.Small, new SolidBrush(Color.FromArgb(220, 255, 255, 255)), 20, 120);
        if (FieldText != "") g.DrawString(FieldText, T.Small, new SolidBrush(Color.FromArgb(235, 255, 214, 120)), 20, 138);
        foreach (var s in sparks) { using var b = new SolidBrush(Color.FromArgb((int)Math.Clamp(s.life * 255, 0, 255), s.c)); g.FillEllipse(b, s.x, s.y, 5, 5); }
        foreach (var f in floats) { using var font = T.F(f.Size, FontStyle.Bold); int a = (int)Math.Clamp(f.Life * 255, 0, 255); g.DrawString(f.Text, font, new SolidBrush(Color.FromArgb(a, 0, 0, 0)), f.X + 1, f.Y + 1); g.DrawString(f.Text, font, new SolidBrush(Color.FromArgb(a, f.C)), f.X, f.Y); }
    }
    void PaintDouble(Graphics g)
    {
        float bob = (float)Math.Sin(t * 2) * 4; float fs = foeShake > 0 ? (float)Math.Sin(foeShake * 40) * 6 * foeShake : 0, ms = meShake > 0 ? (float)Math.Sin(meShake * 40) * 6 * meShake : 0;
        if (Foe2Img != null && Foe2 != null && Foe2.CurHp > 0) Draw(g, Foe2Img, new RectangleF(Width - 190 + fs, 50 + bob, 130, 130), foeFlash);
        if (FoeImg != null && Foe != null && Foe.CurHp > 0) Draw(g, FoeImg, new RectangleF(Width - 340 + fs, 14 - bob, 130, 130), foeFlash);
        if (Me2Img != null && Me2 != null && Me2.CurHp > 0) Draw(g, Me2Img, new RectangleF(230 + ms, Height - 150 - bob, 150, 150), meFlash);
        if (MeImg != null && Me != null && Me.CurHp > 0) Draw(g, MeImg, new RectangleF(50 + ms, Height - 175 + bob, 160, 160), meFlash);
        if (Foe3 != null || Me3 != null || Foe3Img != null)
        {
            float b3 = (float)Math.Sin(t * 2) * 4;
            if (Foe3Img != null && Foe3 != null && Foe3.CurHp > 0) Draw(g, Foe3Img, new RectangleF(Width - 520 + fs, 20 + b3, 110, 110), foeFlash);
            if (Me3Img != null && Me3 != null && Me3.CurHp > 0) Draw(g, Me3Img, new RectangleF(400 + ms, Height - 130 - b3, 120, 120), meFlash);
            if (Foe3 != null) Plate(g, Foe3, Foe3.CurHp, new Rectangle(18, 170, 270, 72), false);
            if (Me3 != null) Plate(g, Me3, Me3.CurHp, new Rectangle(Width - 300, Height - 252, 280, 72), true);
        }        if (Foe != null) Plate(g, Foe, Foe.CurHp, new Rectangle(18, 14, 270, 72), false);
        if (Foe2 != null) Plate(g, Foe2, Foe2.CurHp, new Rectangle(18, 92, 270, 72), false);
        if (Me2 != null) Plate(g, Me2, Me2.CurHp, new Rectangle(Width - 300, Height - 172, 280, 72), true);
        if (Me != null) Plate(g, Me, Me.CurHp, new Rectangle(Width - 300, Height - 92, 280, 72), true);
        if (Title != "") g.DrawString(Title, T.Bold, new SolidBrush(T.Accent), 20, 172);
        if (Weather != "clear") g.DrawString(Engine.WeatherName(Weather), T.Small, new SolidBrush(Color.FromArgb(220, 255, 255, 255)), 20, 192);
        if (FieldText != "") g.DrawString(FieldText, T.Small, new SolidBrush(Color.FromArgb(235, 255, 214, 120)), 20, 210);
        foreach (var s in sparks) { using var b = new SolidBrush(Color.FromArgb((int)Math.Clamp(s.life * 255, 0, 255), s.c)); g.FillEllipse(b, s.x, s.y, 5, 5); }
        foreach (var f in floats) { using var font = T.F(f.Size, FontStyle.Bold); int al = (int)Math.Clamp(f.Life * 255, 0, 255); g.DrawString(f.Text, font, new SolidBrush(Color.FromArgb(al, f.C)), f.X, f.Y); }
    }
    static void Draw(Graphics g, Image img, RectangleF dest, float flash)
    {
        // Sprites are scaled from a 96px canvas, bottom-centered, so animated and still pictures line up.
        float sc = dest.Width / 96f; if (System.Drawing.ImageAnimator.CanAnimate(img)) sc = Math.Min(sc * 1.9f, dest.Height * 1.25f / img.Height);
        float w = img.Width * sc, h = img.Height * sc;
        var rect = new Rectangle((int)(dest.X + (dest.Width - w) / 2), (int)(dest.Bottom - h - 4 * sc), (int)w, (int)h);
        if (flash <= 0.05f) { g.DrawImage(img, rect); return; }
        var cm = new System.Drawing.Imaging.ColorMatrix(new float[][] { new float[] { 1, 0, 0, 0, 0 }, new float[] { 0, 1, 0, 0, 0 }, new float[] { 0, 0, 1, 0, 0 }, new float[] { 0, 0, 0, 1, 0 }, new float[] { flash * .9f, flash * .3f, flash * .3f, 0, 1 } });
        using var ia = new System.Drawing.Imaging.ImageAttributes(); ia.SetColorMatrix(cm);
        g.DrawImage(img, rect, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
    }}

/// <summary>Battle log with colored lines.</summary>
public class LogList : DarkList
{
    public LogList() { ItemHeight = 22; }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var g = e.Graphics; T.Smooth(g);
        using (var b = new SolidBrush(T.Card)) g.FillRectangle(b, e.Bounds);
        var s = Items[e.Index]?.ToString() ?? "";
        Color c = T.Text;
        if (s.Contains("super effective") || s.Contains("Gotcha") || s.Contains("You won")) c = T.Green;
        else if (s.Contains("critical") || s.Contains("grew") || s.Contains("learned") || s.Contains("evolved") || s.Contains("Badge")) c = T.Accent;
        else if (s.Contains("fainted") || s.Contains("blacked out") || s.Contains("hurt") || s.Contains("burn") || s.Contains("poison")) c = T.Red;
        else if (s.Contains("not very effective") || s.Contains("no effect") || s.Contains("missed") || s.Contains("broke free")) c = T.Muted;
        else if (s.Contains("used ")) c = T.Blue;
        using var tb = new SolidBrush(c); var f = s.Contains("used ") ? T.Bold : T.Body;
        g.DrawString(s, f, tb, new RectangleF(e.Bounds.X + 8, e.Bounds.Y + 2, e.Bounds.Width - 10, e.Bounds.Height), new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter });
    }
}








