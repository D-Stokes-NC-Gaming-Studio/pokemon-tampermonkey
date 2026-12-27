using System.Net.WebSockets;
using System.Text.Json.Nodes;

namespace PokemonNative;

/// <summary>The link to the Node server's battle room (a WebSocket). Walking, chat and requests all travel over it.</summary>
public static class RoomLink
{
    static ClientWebSocket ws; static CancellationTokenSource cts;
    public static event Action<JsonNode> Got;
    public static bool Connected => ws != null && ws.State == WebSocketState.Open;
    public static void Stop() { try { cts?.Cancel(); ws?.Dispose(); } catch { } ws = null; cts = null; }
    public static bool Available => Api.BaseUrl != Api.ServerBase && Api.BaseUrl.StartsWith("https://");

    public static async Task<string> Connect(GameState gs, string sex, string outfit, float x, float y)
    {
        Stop(); if (gs?.Online == null) return "Make an online account first (Online page).";
        if (!Available) return "The battle room needs the Node server. Set it in Settings > Server address.";
        var my = cts = new CancellationTokenSource(); var sock = ws = new ClientWebSocket();
        try
        {
            using (var t = CancellationTokenSource.CreateLinkedTokenSource(my.Token)) { t.CancelAfter(6000); await sock.ConnectAsync(new Uri("wss://" + new Uri(Api.BaseUrl).Authority + "/ws"), t.Token); }
            Send(new { t = "room", pid = gs.Online.Pid, sec = gs.Online.Sec, room = "plaza", sex, outfit, x, y });
            _ = Task.Run(async () =>
            {
                var buf = new byte[8192]; var sb = new System.Text.StringBuilder();
                try
                {
                    while (sock.State == WebSocketState.Open && !my.IsCancellationRequested)
                    {
                        var r = await sock.ReceiveAsync(buf, my.Token); if (r.MessageType == WebSocketMessageType.Close) break;
                        sb.Append(System.Text.Encoding.UTF8.GetString(buf, 0, r.Count));
                        if (r.EndOfMessage) { var txt = sb.ToString(); sb.Clear(); try { Got?.Invoke(JsonNode.Parse(txt)); } catch { } }
                    }
                }
                catch { }
                try { Got?.Invoke(new JsonObject { ["t"] = "closed" }); } catch { }
            });
            return null;
        }
        catch (Exception ex) { Stop(); return "Could not reach the battle room: " + ex.Message; }
    }
    public static void Send(object o)
    {
        var sock = ws; if (sock == null || sock.State != WebSocketState.Open) return;
        var bytes = System.Text.Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(o));
        _ = sock.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None).ContinueWith(_ => { });
    }
}

/// <summary>A walking lobby. See other trainers run around, chat, challenge them to a battle and trade.</summary>
public class OverworldPage : Page
{
    const int TS = 32, WW = 40, WH = 26; const float Scale = 1.5f;
    class RP { public int Pid; public string Name; public float X, Y, TX, TY; public int Dir = 1; public bool Run, Moving; public string Sex = "male", Outfit = "rookie"; public string Say; public long SayAt, LastMove; public int Emote = -1; public long EmoteAt; }
    readonly Dictionary<int, RP> others = new();
    readonly List<(string name, string text, long at)> chat = new();
    readonly byte[,] map = new byte[WW, WH];
    readonly Bitmap sheet;
    readonly Canvas cv = new() { Dock = DockStyle.Fill };
    readonly TextBox box = new() { Dock = DockStyle.Bottom, BackColor = T.Card2, ForeColor = T.Text, BorderStyle = BorderStyle.FixedSingle, Font = T.Body, MaxLength = 80 };
    readonly System.Windows.Forms.Timer tm = new() { Interval = 33 };
    readonly HashSet<Keys> keys = new();
    float px = 20 * TS, py = 13 * TS; int dir = 1; bool run, moved; long lastSend, lastBuzz; int me = -1; string status = "Connecting...";
    string sex = "male"; int myEmote = -1; long myEmoteAt; readonly Dictionary<string, Bitmap> sheets = new();
    readonly Dictionary<int, Mon> pendingOffer = new(), pendingGive = new(); readonly Dictionary<int, int> myOffers = new();

    class Canvas : Control
    {
        public Canvas() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true); TabStop = true; }
        protected override bool IsInputKey(Keys k) => k is Keys.Up or Keys.Down or Keys.Left or Keys.Right || base.IsInputKey(k);
    }

    public OverworldPage()
    {
        try { var s = typeof(OverworldPage).Assembly.GetManifestResourceStream("overworld.png"); sheet = s == null ? null : new Bitmap(s); } catch { }
        BuildMap();
        var top = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = T.Bg };
        var h = UI.H("Battle room"); h.Left = 0; h.Top = 0; top.Controls.Add(h);
        var look = UI.B("Change look", () => { sex = sex == "male" ? "female" : "male"; App.GS.RoomSex = sex; App.Save(); Join(); }, false, 130); look.Left = 230; look.Top = 4; look.Height = 34; top.Controls.Add(look);
        var help = new Lbl("Arrows/WASD walk, Shift runs, Enter chats, keys 1-8 emotes, click a trainer.", T.Small, T.Muted) { Left = 370, Top = 4 }; top.Controls.Add(help);
        for (int i = 0; i < 8; i++) { int k = i; var eb = new Btn { Text = EmoteNames[i], Left = 370 + i * 62, Top = 22, Width = 58, Height = 20, Font = T.F(7.5f) }; eb.Click += (_, _) => { SendEmote(k); cv.Focus(); }; top.Controls.Add(eb); }
        Controls.Add(cv); Controls.Add(box); Controls.Add(top); cv.BringToFront();
        cv.Paint += Draw; cv.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { box.Focus(); e.Handled = true; } else if (e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D8 && !e.Control) { SendEmote(e.KeyCode - Keys.D1); e.Handled = true; } else keys.Add(e.KeyCode); }; cv.KeyUp += (_, e) => keys.Remove(e.KeyCode);
        cv.LostFocus += (_, _) => keys.Clear(); cv.MouseDown += (_, e) => { cv.Focus(); if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right) Click(e.Location); };
        box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { var t = box.Text.Trim(); if (t != "") RoomLink.Send(new { t = "say", text = t }); box.Text = ""; cv.Focus(); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Escape) { box.Text = ""; cv.Focus(); e.SuppressKeyPress = true; }
        };
        tm.Tick += (_, _) => Tick(); RoomLink.Got += OnMsg;
        VisibleChanged += (_, _) => { if (!Visible) Leave(); };
    }

    // ---------- the world ----------
    static int H(int x, int y) { unchecked { int h = x * 73856093 ^ y * 19349663 ^ 0x5bd1e995; h ^= h >> 13; h *= 0x5bd1e995; return h & 0x7fffffff; } }
    void BuildMap()
    {
        for (int x = 0; x < WW; x++) for (int y = 0; y < WH; y++)
        {
            byte t = 0;
            if (x == 0 || y == 0 || x == WW - 1 || y == WH - 1) t = 2;
            else if (x >= 2 && x <= 7 && y >= 2 && y <= 6) t = (byte)((x == 2 || x == 7 || y == 2 || y == 6) && H(x, y) % 3 == 0 ? 5 : 3);
            else if (x >= 16 && x <= 24 && y >= 9 && y <= 16) t = 4;
            else if (y == 12 || y == 13 || x == 19 || x == 20) t = 1;
            else if (H(x, y) % 9 == 0 && Math.Abs(x - 20) + Math.Abs(y - 13) > 5) t = 2;
            else if (H(x, y) % 17 == 0) t = 5;
            map[x, y] = t;
        }
    }
    bool Solid(float x, float y) { int tx = (int)Math.Floor(x / TS), ty = (int)Math.Floor(y / TS); if (tx < 0 || ty < 0 || tx >= WW || ty >= WH) return true; var t = map[tx, ty]; return t == 2 || t == 3; }
    bool Blocked(float x, float y) => Solid(x - 8, y) || Solid(x + 8, y) || Solid(x - 8, y - 8) || Solid(x + 8, y - 8);

    // ---------- connection ----------
    public override void OnShow() { if (Environment.GetEnvironmentVariable("PKM_SIM") != null || Environment.GetEnvironmentVariable("PKM_PAGE") != null) return; sex = App.GS?.RoomSex ?? "male"; Join(); tm.Start(); cv.Focus(); }
    async void Join()
    {
        others.Clear(); status = "Connecting...";
        var err = await RoomLink.Connect(App.GS, sex, App.GS.Outfit ?? "rookie", px / TS, py / TS);
        status = err ?? "In the room"; if (err != null) App.Toast(err, true);
    }
    void Leave() { tm.Stop(); RoomLink.Send(new { t = "leave" }); RoomLink.Stop(); others.Clear(); keys.Clear(); }

    void OnMsg(JsonNode m)
    {
        try { BeginInvoke(new Action(() => Handle(m))); } catch { }
    }
    void Handle(JsonNode m)
    {
        var t = m?["t"]?.ToString(); if (t == null || !Visible) return;
        switch (t)
        {
            case "room": me = m["you"].GetValue<int>(); others.Clear(); foreach (var p in m["players"].AsArray()) AddOther(p); status = $"In the room ({others.Count + 1} here)"; break;
            case "join": AddOther(m["p"]); AddChat("", $"{m["p"]["name"]} came in."); break;
            case "bye": { int id = m["pid"].GetValue<int>(); if (others.Remove(id, out var gone)) AddChat("", $"{gone.Name} left."); break; }
            case "p":
                if (others.TryGetValue(m["pid"].GetValue<int>(), out var o)) { o.TX = m["x"].GetValue<float>() * TS; o.TY = m["y"].GetValue<float>() * TS; o.Dir = m["dir"].GetValue<int>(); o.Run = m["run"].GetValue<int>() == 1; o.LastMove = Environment.TickCount64; }
                break;
            case "say":
                { int id = m["pid"].GetValue<int>(); string txt = m["text"].ToString(); string nm = m["name"].ToString(); AddChat(nm, txt); if (id == me) { sayMe = txt; sayMeAt = Environment.TickCount64; } else if (others.TryGetValue(id, out var s)) { s.Say = txt; s.SayAt = Environment.TickCount64; } break; }
            case "notice": AddChat("", m["text"].ToString()); break;
            case "emote": { int id = m["pid"].GetValue<int>(), e = m["e"].GetValue<int>(); if (id == me) { myEmote = e; myEmoteAt = Environment.TickCount64; } else if (others.TryGetValue(id, out var eo)) { eo.Emote = e; eo.EmoteAt = Environment.TickCount64; } break; }
            case "error": status = m["error"]?.ToString() ?? "Error"; App.Toast(status, true); break;
            case "closed": status = "Disconnected"; break;
            case "msg": _ = Incoming(m["from"].GetValue<int>(), m["name"].ToString(), m["k"].ToString(), m["data"]); break;
        }
    }
    string sayMe; long sayMeAt;
    void AddOther(JsonNode p) { int id = p["pid"].GetValue<int>(); if (id == me) return; others[id] = new RP { Pid = id, Name = p["name"].ToString(), X = p["x"].GetValue<float>() * TS, Y = p["y"].GetValue<float>() * TS, TX = p["x"].GetValue<float>() * TS, TY = p["y"].GetValue<float>() * TS, Dir = p["dir"].GetValue<int>(), Sex = p["sex"]?.ToString() ?? "male", Outfit = p["outfit"]?.ToString() ?? "rookie" }; }
    void AddChat(string name, string text) { chat.Add((name, text, Environment.TickCount64)); if (chat.Count > 60) chat.RemoveAt(0); }

    // ---------- walking ----------
    void Tick()
    {
        if (!Visible) return;
        bool l = keys.Contains(Keys.Left) || keys.Contains(Keys.A), r = keys.Contains(Keys.Right) || keys.Contains(Keys.D), u = keys.Contains(Keys.Up) || keys.Contains(Keys.W), d = keys.Contains(Keys.Down) || keys.Contains(Keys.S);
        run = keys.Contains(Keys.ShiftKey) || keys.Contains(Keys.Shift); float sp = run ? 5f : 2.6f; float dx = (r ? 1 : 0) - (l ? 1 : 0), dy = (d ? 1 : 0) - (u ? 1 : 0);
        moved = false;
        if (dx != 0 || dy != 0)
        {
            if (dx != 0 && dy != 0) { dx *= .7071f; dy *= .7071f; }
            if (!Blocked(px + dx * sp, py)) { px += dx * sp; moved = true; } if (!Blocked(px, py + dy * sp)) { py += dy * sp; moved = true; }
            dir = Math.Abs(dy) >= Math.Abs(dx) && dy != 0 ? (dy < 0 ? 0 : 1) : (dx < 0 ? 2 : 3);
        }
        long now = Environment.TickCount64;
        if ((moved || now - lastSend > 2500) && now - lastSend > 90 && RoomLink.Connected) { lastSend = now; RoomLink.Send(new { t = "pos", x = px / TS, y = py / TS, dir, run = run && moved ? 1 : 0 }); }
        foreach (var o in others.Values) { o.X += (o.TX - o.X) * .35f; o.Y += (o.TY - o.Y) * .35f; o.Moving = now - o.LastMove < 250 && (Math.Abs(o.TX - o.X) > .5f || Math.Abs(o.TY - o.Y) > .5f || now - o.LastMove < 120); }
        cv.Invalidate();
    }

    // ---------- drawing ----------
    static readonly int[] Cycle = { 1, 0, 2, 0 };
    void Sprite(Graphics g, float x, float y, int d, bool moving, bool running, string sx, string outfit, float camX, float camY)
    {
        int set = (sx == "female" ? 2 : 0) + (running ? 1 : 0); int col = moving ? Cycle[(int)(Environment.TickCount64 / (running ? 90 : 140)) % 4] : 0;
        int w = (int)(TS * Scale); var dest = new Rectangle((int)(x - camX - w / 2), (int)(y - camY - w + 6), w, w);
        var sh = SheetFor(outfit); if (sh != null) g.DrawImage(sh, dest, set * 96 + col * 32, d * 32, 32, 32, GraphicsUnit.Pixel);
        else { using var br = new SolidBrush(T.Accent); g.FillEllipse(br, dest); }
    }
    void Draw(object s, PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Color.FromArgb(40, 96, 60)); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
        float camX = Math.Clamp(px - cv.Width / 2f, 0, Math.Max(0, WW * TS - cv.Width)), camY = Math.Clamp(py - cv.Height / 2f, 0, Math.Max(0, WH * TS - cv.Height));
        int x0 = Math.Max(0, (int)(camX / TS)), y0 = Math.Max(0, (int)(camY / TS)), x1 = Math.Min(WW - 1, (int)((camX + cv.Width) / TS)), y1 = Math.Min(WH - 1, (int)((camY + cv.Height) / TS));
        for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++)
        {
            var r = new Rectangle((int)(x * TS - camX), (int)(y * TS - camY), TS, TS); byte t = map[x, y];
            Color c = t switch { 1 => Color.FromArgb(196, 170, 118), 2 => Color.FromArgb(40, 96, 60), 3 => Color.FromArgb(52, 112, 190), 4 => ((x + y) % 2 == 0 ? Color.FromArgb(150, 154, 170) : Color.FromArgb(138, 142, 158)), _ => ((x + y) % 2 == 0 ? Color.FromArgb(78, 160, 84) : Color.FromArgb(72, 152, 78)) };
            using (var br = new SolidBrush(c)) g.FillRectangle(br, r);
            if (t == 2) { using var tr = new SolidBrush(Color.FromArgb(120, 76, 40)); g.FillRectangle(tr, r.X + 13, r.Y + 20, 6, 12); using var lf = new SolidBrush(Color.FromArgb(28, 120, 56)); g.FillEllipse(lf, r.X + 2, r.Y + 2, 28, 26); }
            else if (t == 3) { using var wv = new Pen(Color.FromArgb(120, 190, 240)); g.DrawLine(wv, r.X + 6, r.Y + 12, r.X + 14, r.Y + 12); g.DrawLine(wv, r.X + 16, r.Y + 22, r.X + 26, r.Y + 22); }
            else if (t == 5) { using var fl = new SolidBrush((x * 7 + y) % 3 == 0 ? Color.FromArgb(255, 220, 90) : Color.FromArgb(250, 120, 160)); g.FillEllipse(fl, r.X + 12, r.Y + 12, 7, 7); }
        }
        // two battle pads on the stone plaza
        foreach (var (bx, by) in new[] { (18, 11), (22, 14) }) { var r = new Rectangle((int)(bx * TS - camX), (int)(by * TS - camY), TS * 2, TS * 2); using var pen = new Pen(Color.FromArgb(200, 255, 80, 80), 3); g.DrawEllipse(pen, r); g.DrawLine(pen, r.X, r.Y + r.Height / 2, r.Right, r.Y + r.Height / 2); }
        // people, back to front
        var all = new List<(float y, Action a)>();
        all.Add((py, () => { Sprite(g, px, py, dir, moved, run && moved, sex, App.GS?.Outfit ?? "rookie", camX, camY); EmoteBubble(g, px - camX, py - camY - TS * Scale - 10, myEmote, myEmoteAt); Label(g, App.GS?.Online?.Name ?? "You", px - camX, py - camY - TS * Scale + 6, sayMe, sayMeAt, true); }));
        foreach (var o in others.Values) { var oo = o; all.Add((o.Y, () => { Sprite(g, oo.X, oo.Y, oo.Dir, oo.Moving, oo.Run && oo.Moving, oo.Sex, oo.Outfit, camX, camY); EmoteBubble(g, oo.X - camX, oo.Y - camY - TS * Scale - 10, oo.Emote, oo.EmoteAt); Label(g, oo.Name, oo.X - camX, oo.Y - camY - TS * Scale + 6, oo.Say, oo.SayAt, false); })); }
        foreach (var (_, a) in all.OrderBy(v => v.y)) a();
        // chat log and status
        long now = Environment.TickCount64; int ly = cv.Height - 12;
        foreach (var c in Enumerable.Reverse(chat.Where(c => now - c.at < 25000).TakeLast(7).ToList()))
        { string line = c.name == "" ? c.text : c.name + ": " + c.text; var sz = g.MeasureString(line, T.Small); ly -= (int)sz.Height + 2; using var bg = new SolidBrush(Color.FromArgb(150, 10, 16, 30)); g.FillRectangle(bg, 8, ly, sz.Width + 8, sz.Height); using var tx = new SolidBrush(c.name == "" ? T.Accent : Color.White); g.DrawString(line, T.Small, tx, 12, ly); }
        using (var bg = new SolidBrush(Color.FromArgb(170, 10, 16, 30))) g.FillRectangle(bg, 8, 8, 260, 24);
        using (var tx = new SolidBrush(Color.White)) g.DrawString(status, T.Small, tx, 14, 12);
    }
    void Label(Graphics g, string name, float x, float y, string say, long sayAt, bool self)
    {
        var sz = g.MeasureString(name, T.Small); using (var bg = new SolidBrush(Color.FromArgb(150, 10, 16, 30))) g.FillRectangle(bg, x - sz.Width / 2 - 3, y - 14, sz.Width + 6, sz.Height);
        using (var tx = new SolidBrush(self ? T.Accent : Color.White)) g.DrawString(name, T.Small, tx, x - sz.Width / 2, y - 14);
        if (say != null && Environment.TickCount64 - sayAt < 6000)
        { var s2 = g.MeasureString(say, T.Small, 220); var r = new RectangleF(x - s2.Width / 2 - 5, y - 18 - s2.Height - 6, s2.Width + 10, s2.Height + 4); using var bg = new SolidBrush(Color.White); g.FillRectangle(bg, r); using var tx = new SolidBrush(Color.Black); g.DrawString(say, T.Small, tx, new RectangleF(r.X + 5, r.Y + 2, 220, s2.Height)); }
    }

    // ---------- outfits (the cap and jacket take the colours of the outfit you picked on the Trainer page) ----------
    Bitmap SheetFor(string outfit)
    {
        if (sheet == null) return null; outfit = string.IsNullOrEmpty(outfit) ? "rookie" : outfit;
        if (outfit == "rookie") return sheet;
        if (sheets.TryGetValue(outfit, out var have)) return have;
        var def = TrainerData.Outfits.FirstOrDefault(o => o.Id == outfit); if (def == null) return sheets[outfit] = sheet;
        var bm = new Bitmap(sheet.Width, sheet.Height);
        for (int x = 0; x < sheet.Width; x++) for (int y = 0; y < sheet.Height; y++)
        {
            var c = sheet.GetPixel(x, y); if (c.A == 0) continue;
            float hue = c.GetHue(), sat = c.GetSaturation(), lum = c.GetBrightness(); Color? tint = null;
            if ((hue < 20 || hue > 340) && sat > 0.4f && lum > 0.2f && lum < 0.75f) tint = def.Hat;
            else if (hue > 200 && hue < 255 && sat > 0.3f && lum > 0.15f) tint = def.Shirt;
            if (tint == null) { bm.SetPixel(x, y, c); continue; }
            float f = Math.Clamp(lum / 0.42f, 0.35f, 1.45f); var tc = tint.Value;
            bm.SetPixel(x, y, Color.FromArgb(c.A, (int)Math.Clamp(tc.R * f, 0, 255), (int)Math.Clamp(tc.G * f, 0, 255), (int)Math.Clamp(tc.B * f, 0, 255)));
        }
        return sheets[outfit] = bm;
    }

    // ---------- emotes ----------
    static readonly string[] EmoteNames = { "Heart", "Wow", "Huh?", "Smile", "Sad", "Music", "Angry", "Zzz" };
    void SendEmote(int e) { RoomLink.Send(new { t = "emote", e }); myEmote = e; myEmoteAt = Environment.TickCount64; }
    void EmoteBubble(Graphics g, float x, float y, int e, long at)
    {
        if (e < 0 || Environment.TickCount64 - at > 3000) return; float bob = (float)Math.Sin((Environment.TickCount64 - at) / 160.0) * 2; y -= 14 + bob;
        using var bg = new SolidBrush(Color.White); using var ink = new SolidBrush(Color.Black); using var pen = new Pen(Color.Black, 2);
        g.FillEllipse(bg, x - 15, y - 15, 30, 30); g.DrawEllipse(pen, x - 15, y - 15, 30, 30);
        using var big = T.F(13f, FontStyle.Bold);
        switch (e)
        {
            case 0: using (var r = new SolidBrush(Color.FromArgb(230, 40, 80))) { g.FillEllipse(r, x - 9, y - 8, 10, 10); g.FillEllipse(r, x - 1, y - 8, 10, 10); g.FillPolygon(r, new[] { new PointF(x - 9, y - 1), new PointF(x + 9, y - 1), new PointF(x, y + 10) }); } break;
            case 1: using (var red = new SolidBrush(Color.FromArgb(220, 30, 30))) g.DrawString("!", big, red, x - 4, y - 11); break;
            case 2: g.DrawString("?", big, ink, x - 6, y - 11); break;
            case 3: g.FillEllipse(ink, x - 7, y - 7, 3, 3); g.FillEllipse(ink, x + 4, y - 7, 3, 3); g.DrawArc(pen, x - 8, y - 6, 16, 12, 20, 140); break;
            case 4: g.FillEllipse(ink, x - 7, y - 7, 3, 3); g.FillEllipse(ink, x + 4, y - 7, 3, 3); g.DrawArc(pen, x - 8, y + 1, 16, 12, 200, 140); using (var tr = new SolidBrush(Color.FromArgb(70, 140, 230))) g.FillEllipse(tr, x + 5, y - 2, 4, 6); break;
            case 5: g.DrawString("\u266A", big, ink, x - 7, y - 12); break;
            case 6: g.DrawLine(pen, x - 8, y - 6, x - 2, y - 3); g.DrawLine(pen, x + 8, y - 6, x + 2, y - 3); g.DrawLine(pen, x - 7, y + 6, x + 7, y + 6); break;
            default: g.DrawString("Zz", T.F(10f, FontStyle.Bold), ink, x - 10, y - 8); break;
        }
    }
    // ---------- clicking a trainer ----------
    void Click(Point p)
    {
        float camX = Math.Clamp(px - cv.Width / 2f, 0, Math.Max(0, WW * TS - cv.Width)), camY = Math.Clamp(py - cv.Height / 2f, 0, Math.Max(0, WH * TS - cv.Height));
        float wx = p.X + camX, wy = p.Y + camY; var hit = others.Values.OrderBy(o => Math.Abs(o.X - wx) + Math.Abs(o.Y - 20 - wy)).FirstOrDefault(o => Math.Abs(o.X - wx) < 26 && wy > o.Y - 52 && wy < o.Y + 8);
        if (hit == null) return;
        var menu = new ContextMenuStrip { BackColor = T.Card2, ForeColor = T.Text };
        menu.Items.Add(new ToolStripLabel(hit.Name + (Math.Abs(hit.X - px) + Math.Abs(hit.Y - py) > 260 ? "  (far away)" : "")) { ForeColor = T.Accent });
        menu.Items.Add("Challenge to a friendly battle", null, (_, _) => { RoomLink.Send(new { t = "to", to = hit.Pid, k = "challenge", data = new { } }); App.Toast($"Challenge sent to {hit.Name}."); });
        menu.Items.Add("Offer a trade", null, async (_, _) => await StartTrade(hit));
        menu.Show(cv, p);
    }

    OnlinePage Online => App.Pages_Online();
    async Task Incoming(int from, string name, string k, JsonNode data)
    {
        try
        {
            var gs = App.GS;
            switch (k)
            {
                case "challenge":
                    if (Dlg.Yes(App, "Battle request", $"{name} challenges you to a friendly battle. Accept?")) RoomLink.Send(new { t = "to", to = from, k = "accept", data = new { } });
                    else RoomLink.Send(new { t = "to", to = from, k = "decline", data = new { } });
                    break;
                case "decline": App.Toast($"{name} said no to the battle."); break;
                case "accept":
                    {
                        await Api.EnsureParty(gs); var team = Online.MyTeamJson(); if (team.Count == 0) { App.Toast("Heal your Pokemon first.", true); RoomLink.Send(new { t = "to", to = from, k = "decline", data = new { } }); return; }
                        var r = await Api.Server("live_create", new { team, ranked = false }, gs); int id = r["id"].GetValue<int>(); string code = r["code"].ToString();
                        RoomLink.Send(new { t = "to", to = from, k = "battle", data = new { code } });
                        var joined = Online.WaitForGuest(id, code);
                        if (joined == null) { try { await Api.Server("live_leave", new { id }, gs); } catch { } App.Toast("The battle did not start."); return; }
                        await App.Pages_Battle().StartPvpHost(id, false, gs.Online?.Name ?? gs.Trainer, joined);
                        break;
                    }
                case "battle":
                    {
                        await Api.EnsureParty(gs); var team = Online.MyTeamJson(); string code = data?["code"]?.ToString();
                        var r = await Api.Server("live_join", new { code, team }, gs); App.Pages_Pvp().Begin(r["id"].GetValue<int>(), r["host"]?.ToString() ?? name); App.Go("Pvp"); break;
                    }
                case "trade_req":
                    {
                        string what = $"{Api.Cap(data?["sp"]?.ToString() ?? "?")} Lv{data?["l"]}";
                        if (!Dlg.Yes(App, "Trade request", $"{name} wants to trade you {what}. Pick one of yours to give back?")) { RoomLink.Send(new { t = "to", to = from, k = "trade_no", data = new { } }); return; }
                        var mine = Online.PickMine("Trade with " + name); if (mine == null || gs.Party.Count + gs.Box.Count < 2) { RoomLink.Send(new { t = "to", to = from, k = "trade_no", data = new { } }); return; }
                        pendingGive[from] = mine; RoomLink.Send(new { t = "to", to = from, k = "trade_ok", data = new { sp = mine.Species, l = mine.Level } }); App.Toast("Waiting for " + name + " to confirm..."); break;
                    }
                case "trade_no": pendingOffer.Remove(from); App.Toast($"{name} did not want to trade."); break;
                case "trade_ok":
                    {
                        if (!pendingOffer.TryGetValue(from, out var mon)) return; string want = data?["sp"]?.ToString();
                        if (!Dlg.Yes(App, "Confirm trade", $"{name} gives you {Api.Cap(want ?? "?")} Lv{data?["l"]} for your {mon.Display} Lv{mon.Level}. Trade?")) { pendingOffer.Remove(from); RoomLink.Send(new { t = "to", to = from, k = "trade_no", data = new { } }); return; }
                        var r = await Api.Server("trade_create", new { mon = Api.ToServerMon(mon), want }, gs); Online.Remove(mon); gs.Party.Remove(mon); App.Save(); int tid = r["id"].GetValue<int>(); myOffers[from] = tid; pendingOffer.Remove(from);
                        RoomLink.Send(new { t = "to", to = from, k = "trade_id", data = new { id = tid } }); break;
                    }
                case "trade_id":
                    {
                        if (!pendingGive.TryGetValue(from, out var give)) return; pendingGive.Remove(from);
                        var r = await Api.Server("trade_accept", new { id = data["id"].GetValue<int>(), mon = Api.ToServerMon(give) }, gs); Online.Remove(give); await Online.Receive(r["mon"], name);
                        RoomLink.Send(new { t = "to", to = from, k = "trade_done", data = new { } }); break;
                    }
                case "trade_done":
                    if (myOffers.Remove(from, out var oid)) { var c = await Api.Server("trade_claim", new { id = oid }, gs); await Online.Receive(c["mon"], c["from"]?.ToString()); }
                    break;
            }
        }
        catch (Exception ex) { App.Toast(ex.Message, true); }
    }
    async Task StartTrade(RP who)
    {
        var gs = App.GS; if (gs.Party.Count + gs.Box.Count < 2) { App.Toast("Keep at least one Pokemon.", true); return; }
        var mon = Online.PickMine("Offer to " + who.Name); if (mon == null) return;
        pendingOffer[who.Pid] = mon; RoomLink.Send(new { t = "to", to = who.Pid, k = "trade_req", data = new { sp = mon.Species, l = mon.Level } }); App.Toast($"Trade offer sent to {who.Name}.");
        await Task.CompletedTask;
    }
}
