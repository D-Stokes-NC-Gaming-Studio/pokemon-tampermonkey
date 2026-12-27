using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace PokemonNative;

/// <summary>SNOW Desk look: navy header, orange accent, dark cards.</summary>
public static class T
{
    public static Color Bg = Color.FromArgb(14, 20, 36);
    public static Color Side = Color.FromArgb(11, 16, 30);
    public static Color Header = Color.FromArgb(22, 34, 64);
    public static Color Card = Color.FromArgb(24, 35, 62);
    public static Color Card2 = Color.FromArgb(32, 46, 80);
    public static Color Border = Color.FromArgb(46, 62, 102);
    public static Color Text = Color.FromArgb(230, 236, 255);
    public static Color Muted = Color.FromArgb(143, 160, 200);
    public static readonly Color Accent = Color.FromArgb(255, 153, 0);
    public static readonly Color AccentDark = Color.FromArgb(214, 124, 0);
    public static readonly Color Green = Color.FromArgb(61, 220, 132);
    public static readonly Color Red = Color.FromArgb(255, 92, 92);
    public static readonly Color Blue = Color.FromArgb(77, 163, 255);
    public static readonly Color Yellow = Color.FromArgb(255, 213, 79);

    public static bool Light;
    static string PrefsFile => Path.Combine(Api.DataDir, "prefs.json");
    public static void LoadPrefs()
    {
        try { if (File.Exists(PrefsFile)) { var root = System.Text.Json.JsonDocument.Parse(File.ReadAllText(PrefsFile)).RootElement; Apply(root.TryGetProperty("light", out var l) && l.GetBoolean()); if (root.TryGetProperty("anim", out var a)) Anim = a.GetBoolean(); if (root.TryGetProperty("speed", out var sp)) Speed = Math.Clamp((float)sp.GetDouble(), 1f, 8f); } } catch { }
    }
    public static bool Anim = true;
    /// <summary>Battle animation speed: 1 = normal, 2 = fast, 4 = very fast, 8 = almost instant.</summary>
    public static float Speed = 1f;
    public static string SpeedName => Speed >= 8 ? "8x" : Speed >= 4 ? "4x" : Speed >= 2 ? "2x" : "1x";
    public static void NextSpeed() { Speed = Speed >= 8 ? 1f : Speed * 2f; SavePrefs(); }
    public static void SavePrefs(bool? light = null, bool? anim = null) { Directory.CreateDirectory(Api.DataDir); File.WriteAllText(PrefsFile, "{\"light\":" + ((light ?? Light) ? "true" : "false") + ",\"anim\":" + ((anim ?? Anim) ? "true" : "false") + ",\"speed\":" + Speed.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}"); if (anim != null) Anim = anim.Value; }
    public static void Apply(bool light)
    {
        Light = light;
        if (light)
        {
            Bg = Color.FromArgb(238, 242, 250); Side = Color.FromArgb(226, 232, 245); Header = Color.FromArgb(22, 34, 64);
            Card = Color.FromArgb(255, 255, 255); Card2 = Color.FromArgb(230, 236, 249); Border = Color.FromArgb(196, 207, 230);
            Text = Color.FromArgb(20, 28, 52); Muted = Color.FromArgb(84, 98, 134);
        }
        else
        {
            Bg = Color.FromArgb(14, 20, 36); Side = Color.FromArgb(11, 16, 30); Header = Color.FromArgb(22, 34, 64);
            Card = Color.FromArgb(24, 35, 62); Card2 = Color.FromArgb(32, 46, 80); Border = Color.FromArgb(46, 62, 102);
            Text = Color.FromArgb(230, 236, 255); Muted = Color.FromArgb(143, 160, 200);
        }
    }

    public static Font F(float size, FontStyle st = FontStyle.Regular) => new("Segoe UI", size, st);
    public static readonly Font Body = F(10f), Bold = F(10f, FontStyle.Bold), Small = F(8.5f), Big = F(16f, FontStyle.Bold), Huge = F(34f, FontStyle.Bold), Title = F(20f, FontStyle.Bold);

    public static GraphicsPath Round(Rectangle r, int rad)
    {
        var p = new GraphicsPath(); int d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
    public static void Smooth(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit; g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; }

    public static Color TypeColor(string t) => t switch
    {
        "fire" => Color.FromArgb(240, 128, 48), "water" => Color.FromArgb(104, 144, 240), "grass" => Color.FromArgb(120, 200, 80),
        "electric" => Color.FromArgb(248, 208, 48), "ice" => Color.FromArgb(152, 216, 216), "fighting" => Color.FromArgb(192, 48, 40),
        "poison" => Color.FromArgb(160, 64, 160), "ground" => Color.FromArgb(224, 192, 104), "flying" => Color.FromArgb(168, 144, 240),
        "psychic" => Color.FromArgb(248, 88, 136), "bug" => Color.FromArgb(168, 184, 32), "rock" => Color.FromArgb(184, 160, 56),
        "ghost" => Color.FromArgb(112, 88, 152), "dragon" => Color.FromArgb(112, 56, 248), "dark" => Color.FromArgb(112, 88, 72),
        "steel" => Color.FromArgb(184, 184, 208), "fairy" => Color.FromArgb(238, 153, 172), _ => Color.FromArgb(168, 168, 120)
    };

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    public static void DarkTitleBar(Form f) { try { int v = 1; DwmSetWindowAttribute(f.Handle, 20, ref v, 4); } catch { } }
}

public class Btn : Control
{
    bool hot, down;
    public bool Accent { get; set; }
    public bool Selected { get; set; }
    public bool Flat { get; set; }
    public Color? Tint { get; set; }
    public ContentAlignment Align { get; set; } = ContentAlignment.MiddleCenter;
    public Btn() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); Height = 36; Width = 140; Font = T.Bold; Cursor = Cursors.Hand; }
    protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { PerformClick(); e.Handled = true; } base.OnKeyDown(e); }
    public void PerformClick() => OnClick(EventArgs.Empty);
    protected override void OnClick(EventArgs e) { if (Enabled) { Sound.Click(); base.OnClick(e); } }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Smooth(g); g.Clear(Parent?.BackColor ?? T.Bg);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        Color fill, fore = T.Text;
        if (!Enabled) { fill = Color.FromArgb(28, 38, 64); fore = Color.FromArgb(90, 104, 140); }
        else if (Accent) { fill = down ? T.AccentDark : hot ? Color.FromArgb(255, 176, 51) : T.Accent; fore = Color.FromArgb(20, 20, 30); }
        else if (Selected) { fill = Color.FromArgb(60, 255, 153, 0); fore = T.Accent; }
        else if (Tint != null) { fill = down ? Tint.Value : hot ? ControlPaint.Light(Tint.Value, .15f) : Color.FromArgb(Tint.Value.R * 3 / 4, Tint.Value.G * 3 / 4, Tint.Value.B * 3 / 4); }
        else { fill = Flat ? (hot ? T.Card2 : Color.Transparent) : (down ? T.Border : hot ? T.Card2 : T.Card); }
        using (var path = T.Round(r, 8)) { using (var b = new SolidBrush(fill)) g.FillPath(b, path); if (!Flat && !Accent && !Selected) using (var pen = new Pen(T.Border)) g.DrawPath(pen, path); }
        if (Selected) { using var b = new SolidBrush(T.Accent); g.FillRectangle(b, 0, 8, 3, Height - 16); }
        if (Focused && Enabled) { using var fp = new Pen(T.Accent, 2); using var fpath = T.Round(new Rectangle(1, 1, Width - 3, Height - 3), 8); g.DrawPath(fp, fpath); }
        var sf = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = Align == ContentAlignment.MiddleLeft ? StringAlignment.Near : StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        var tr = new RectangleF(Align == ContentAlignment.MiddleLeft ? 14 : 4, 0, Width - 8, Height);
        using var tb = new SolidBrush(fore); g.DrawString(Text, Font, tb, tr, sf);
    }
}

public class Bar : Control
{
    public int Value { get; set; }
    public int Max { get; set; } = 100;
    public bool ShowText { get; set; } = true;
    public Color? Fixed { get; set; }
    public Bar() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); Height = 16; Width = 200; Font = T.Small; }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Smooth(g); g.Clear(Parent?.BackColor ?? T.Bg);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var p = T.Round(r, Height / 2)) { using var b = new SolidBrush(Color.FromArgb(10, 15, 28)); g.FillPath(b, p); }
        double f = Max <= 0 ? 0 : Math.Clamp((double)Value / Max, 0, 1);
        if (f > 0)
        {
            var col = Fixed ?? (f > .5 ? T.Green : f > .2 ? T.Yellow : T.Red);
            int w = Math.Max(Height, (int)(r.Width * f));
            var fr = new Rectangle(0, 0, w, r.Height);
            using var p = T.Round(fr, Height / 2); using var b = new SolidBrush(col); g.FillPath(b, p);
        }
        if (ShowText) { var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }; using var tb = new SolidBrush(Color.White); g.DrawString(Text, Font, tb, new RectangleF(0, 0, Width, Height), sf); }
    }
}

public class Card : Panel
{
    public int Radius { get; set; } = 12;
    public Color Fill { get; set; } = T.Card;
    public Color Edge { get; set; } = T.Border;
    public Card() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true); BackColor = T.Card; ForeColor = T.Text; Padding = new Padding(12); }
    protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(Parent?.BackColor ?? T.Bg); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Smooth(g);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using var p = T.Round(r, Radius); using var b = new SolidBrush(Fill); g.FillPath(b, p);
        using var pen = new Pen(Edge); g.DrawPath(pen, p);
    }
}

public class Lbl : Label
{
    public Lbl(string text = "", Font f = null, Color? c = null) { Text = text; Font = f ?? T.Body; ForeColor = c ?? T.Text; BackColor = Color.Transparent; AutoSize = true; }
}

public class DarkList : ListBox
{
    public DarkList() { DrawMode = DrawMode.OwnerDrawFixed; ItemHeight = 34; BackColor = T.Card; ForeColor = T.Text; BorderStyle = BorderStyle.None; Font = T.Body; }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var g = e.Graphics; T.Smooth(g);
        bool sel = (e.State & DrawItemState.Selected) != 0;
        using (var b = new SolidBrush(sel ? Color.FromArgb(70, 255, 153, 0) : (e.Index % 2 == 0 ? T.Card : T.Card2))) g.FillRectangle(b, e.Bounds);
        if (sel) using (var b = new SolidBrush(T.Accent)) g.FillRectangle(b, e.Bounds.X, e.Bounds.Y, 3, e.Bounds.Height);
        var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        using var tb = new SolidBrush(T.Text);
        g.DrawString(Items[e.Index]?.ToString() ?? "", Font, tb, new RectangleF(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 14, e.Bounds.Height), sf);
    }
}

public class Chip : Control
{
    public Color Fill { get; set; } = T.Border;
    public Color Fore { get; set; } = Color.White;
    public Chip(string text, Color fill) { Text = text; Fill = fill; Font = F(); Height = 22; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); var s = TextRenderer.MeasureText(text, Font); Width = s.Width + 18; }
    static Font F() => T.F(8.5f, FontStyle.Bold);
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Smooth(g); g.Clear(Parent?.BackColor ?? T.Bg);
        using var p = T.Round(new Rectangle(0, 0, Width - 1, Height - 1), 10); using var b = new SolidBrush(Fill); g.FillPath(b, p);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var tb = new SolidBrush(Fore); g.DrawString(Text, Font, tb, new RectangleF(0, 0, Width, Height), sf);
    }
}



