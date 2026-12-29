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

    public static async Task<string> Connect(GameState gs, string sex, string outfit, string room, int pet, float x, float y)
    {
        Stop(); if (gs?.Online == null) return "Make an online account first (Online page).";
        if (!Available) return "The battle room needs the Node server. Set it in Settings > Server address.";
        var my = cts = new CancellationTokenSource(); var sock = ws = new ClientWebSocket();
        try
        {
            using (var t = CancellationTokenSource.CreateLinkedTokenSource(my.Token)) { t.CancelAfter(6000); await sock.ConnectAsync(new Uri("wss://" + new Uri(Api.BaseUrl).Authority + "/ws"), t.Token); }
            Send(new { t = "room", pid = gs.Online.Pid, sec = gs.Online.Sec, room, sex, outfit, pet, x, y });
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

/// <summary>Look of one region's room: colours, and what is built in it.</summary>
public record RoomTheme(string Id, Color G1, Color G2, Color Path, Color Stone1, Color Stone2, Color Tree, Color Trunk, Color Water, Color Wall, Color Roof, Color Deco1, Color Deco2, string TreeKind, string Layout, int Density);

public static class RoomMaps
{
    public const int W = 40, H = 26;
    // tile types: 0 ground, 1 path, 2 tree, 3 water, 4 plaza stone, 5 flower or deco (walkable), 6 building or wall, 7 rock
    public static readonly RoomTheme[] Themes =
    {
        new("kanto", Color.FromArgb(78, 160, 84), Color.FromArgb(72, 152, 78), Color.FromArgb(196, 170, 118), Color.FromArgb(150, 154, 170), Color.FromArgb(138, 142, 158), Color.FromArgb(28, 120, 56), Color.FromArgb(120, 76, 40), Color.FromArgb(52, 112, 190), Color.FromArgb(236, 230, 214), Color.FromArgb(200, 60, 60), Color.FromArgb(255, 220, 90), Color.FromArgb(250, 120, 160), "round", "town", 9),
        new("johto", Color.FromArgb(96, 150, 70), Color.FromArgb(90, 142, 64), Color.FromArgb(190, 160, 110), Color.FromArgb(160, 150, 140), Color.FromArgb(146, 136, 126), Color.FromArgb(200, 110, 40), Color.FromArgb(110, 70, 36), Color.FromArgb(60, 120, 180), Color.FromArgb(150, 90, 60), Color.FromArgb(70, 70, 120), Color.FromArgb(255, 170, 60), Color.FromArgb(220, 90, 60), "round", "shrine", 6),
        new("hoenn", Color.FromArgb(70, 170, 90), Color.FromArgb(64, 162, 84), Color.FromArgb(226, 206, 150), Color.FromArgb(190, 180, 160), Color.FromArgb(176, 166, 146), Color.FromArgb(30, 140, 70), Color.FromArgb(130, 90, 50), Color.FromArgb(40, 150, 210), Color.FromArgb(240, 236, 220), Color.FromArgb(60, 140, 200), Color.FromArgb(255, 120, 80), Color.FromArgb(255, 230, 100), "palm", "lake", 10),
        new("sinnoh", Color.FromArgb(226, 232, 242), Color.FromArgb(214, 222, 236), Color.FromArgb(180, 170, 160), Color.FromArgb(170, 180, 200), Color.FromArgb(156, 168, 190), Color.FromArgb(40, 100, 70), Color.FromArgb(90, 60, 40), Color.FromArgb(150, 200, 240), Color.FromArgb(200, 206, 220), Color.FromArgb(90, 110, 160), Color.FromArgb(180, 210, 250), Color.FromArgb(255, 255, 255), "pine", "frozen", 6),
        new("unova", Color.FromArgb(150, 154, 160), Color.FromArgb(142, 146, 152), Color.FromArgb(110, 112, 120), Color.FromArgb(170, 172, 180), Color.FromArgb(158, 160, 170), Color.FromArgb(60, 130, 80), Color.FromArgb(90, 70, 50), Color.FromArgb(60, 110, 170), Color.FromArgb(120, 130, 150), Color.FromArgb(70, 90, 130), Color.FromArgb(255, 210, 60), Color.FromArgb(200, 80, 80), "round", "city", 0),
        new("kalos", Color.FromArgb(110, 176, 110), Color.FromArgb(102, 168, 104), Color.FromArgb(214, 196, 170), Color.FromArgb(206, 200, 210), Color.FromArgb(192, 186, 198), Color.FromArgb(40, 120, 60), Color.FromArgb(120, 80, 50), Color.FromArgb(80, 150, 220), Color.FromArgb(244, 238, 230), Color.FromArgb(110, 130, 200), Color.FromArgb(240, 120, 170), Color.FromArgb(255, 235, 120), "round", "garden", 12),
        new("alola", Color.FromArgb(236, 220, 160), Color.FromArgb(228, 210, 148), Color.FromArgb(214, 190, 130), Color.FromArgb(230, 214, 176), Color.FromArgb(218, 202, 164), Color.FromArgb(40, 160, 90), Color.FromArgb(140, 100, 60), Color.FromArgb(30, 170, 220), Color.FromArgb(250, 244, 230), Color.FromArgb(240, 140, 70), Color.FromArgb(255, 110, 140), Color.FromArgb(255, 220, 80), "palm", "shore", 10),
        new("galar", Color.FromArgb(86, 150, 80), Color.FromArgb(80, 142, 74), Color.FromArgb(176, 160, 130), Color.FromArgb(158, 158, 164), Color.FromArgb(144, 144, 150), Color.FromArgb(36, 110, 56), Color.FromArgb(100, 70, 40), Color.FromArgb(70, 120, 180), Color.FromArgb(150, 148, 150), Color.FromArgb(110, 70, 60), Color.FromArgb(240, 210, 90), Color.FromArgb(200, 120, 220), "round", "fields", 8),
        new("paldea", Color.FromArgb(214, 184, 120), Color.FromArgb(206, 176, 112), Color.FromArgb(180, 146, 96), Color.FromArgb(206, 190, 150), Color.FromArgb(194, 178, 140), Color.FromArgb(70, 140, 70), Color.FromArgb(110, 90, 60), Color.FromArgb(70, 140, 190), Color.FromArgb(220, 190, 150), Color.FromArgb(180, 90, 70), Color.FromArgb(240, 120, 90), Color.FromArgb(250, 220, 100), "cactus", "desert", 7),
    };
    public static RoomTheme Get(string id) => Themes.FirstOrDefault(t => t.Id == id) ?? Themes[0];
    static int Hash(int x, int y, int salt) { unchecked { int h = x * 73856093 ^ y * 19349663 ^ salt * 83492791 ^ 0x5bd1e995; h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return h & 0x7fffffff; } }
    static void Box(byte[,] m, int x0, int y0, int x1, int y1, byte t) { for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) if (x > 0 && y > 0 && x < W - 1 && y < H - 1) m[x, y] = t; }

    public static byte[,] Build(string region)
    {
        var th = Get(region); var m = new byte[W, H]; int salt = Array.IndexOf(Themes, th) + 1;
        bool city = th.Layout == "city";
        for (int x = 0; x < W; x++) for (int y = 0; y < H; y++)
        {
            byte t = 0;
            bool border = x == 0 || y == 0 || x == W - 1 || y == H - 1;
            if (border) t = (byte)(city || th.Layout == "fields" ? 6 : 2);
            else if (x >= 16 && x <= 24 && y >= 9 && y <= 16) t = 4;
            else if (y == 12 || y == 13 || x == 19 || x == 20) t = 1;
            else
            {
                bool nearPlaza = Math.Abs(x - 20) + Math.Abs(y - 13) < 7;
                int h = Hash(x, y, salt);
                if (!nearPlaza && th.Density > 0 && h % (th.Density + 3) == 0) t = (byte)(th.Layout == "desert" && h % 2 == 0 ? 7 : 2);
                else if (h % 15 == 0) t = 5;
            }
            m[x, y] = t;
        }
        switch (th.Layout)
        {
            case "town": Box(m, 4, 3, 7, 5, 6); Box(m, 31, 19, 35, 21, 6); Box(m, 30, 3, 35, 6, 3); break;
            case "shrine": Box(m, 5, 3, 7, 6, 6); Box(m, 6, 2, 6, 2, 6); Box(m, 31, 3, 34, 5, 6); Box(m, 3, 18, 8, 22, 3); break;
            case "lake": Box(m, 2, 17, 10, 23, 3); Box(m, 28, 2, 36, 6, 3); break;
            case "frozen": Box(m, 27, 17, 36, 23, 3); Box(m, 3, 3, 8, 7, 3); Box(m, 31, 3, 34, 5, 6); break;
            case "city": Box(m, 3, 2, 8, 8, 6); Box(m, 30, 2, 36, 8, 6); Box(m, 3, 17, 8, 23, 6); Box(m, 30, 17, 36, 23, 6); Box(m, 11, 3, 14, 6, 6); Box(m, 25, 19, 28, 23, 6); break;
            case "garden": for (int x = 3; x <= 14; x++) { if (x != 8 && x != 9) m[x, 5] = 2; if (x != 8 && x != 9) m[x, 20] = 2; } for (int x = 25; x <= 36; x++) { if (x != 31 && x != 32) m[x, 5] = 2; if (x != 31 && x != 32) m[x, 20] = 2; } break;
            case "shore": Box(m, 33, 1, 38, 24, 3); Box(m, 31, 8, 32, 16, 3); Box(m, 4, 3, 7, 5, 6); break;
            case "fields": for (int x = 2; x <= 13; x++) { if (x != 7) { m[x, 4] = 6; m[x, 21] = 6; } } for (int x = 26; x <= 37; x++) { if (x != 32) { m[x, 4] = 6; m[x, 21] = 6; } } Box(m, 3, 7, 5, 9, 7); break;
            case "desert": Box(m, 3, 3, 6, 5, 7); Box(m, 30, 18, 35, 22, 7); Box(m, 31, 3, 34, 6, 3); break;
        }
        // keep the paths, plaza and spawn clear whatever was built
        for (int x = 1; x < W - 1; x++) for (int y = 1; y < H - 1; y++) { bool keep = (x >= 16 && x <= 24 && y >= 9 && y <= 16) || y == 12 || y == 13 || x == 19 || x == 20; if (keep) m[x, y] = (byte)((x >= 16 && x <= 24 && y >= 9 && y <= 16) ? 4 : 1); }
        return m;
    }
}

/// <summary>A walking lobby. See other trainers run around, chat, challenge them to a battle and trade.</summary>
public class OverworldPage : Page
{
    const int TS = 32, WW = RoomMaps.W, WH = RoomMaps.H; const float Scale = 1.5f;
    static readonly (int x, int y)[] Pads = { (18, 11), (22, 14) };
    class RP { public int Pid; public string Name; public float X, Y, TX, TY; public int Dir = 1; public bool Run, Moving; public string Sex = "male", Outfit = "rookie"; public string Say; public long SayAt, LastMove; public int Emote = -1; public long EmoteAt; public int Pet; public int PetEmote = -1; public long PetEmoteAt; public List<PointF> Trail = new(); }
    record PetOpt(int Id, string Text);
    readonly Dictionary<int, RP> others = new();
    readonly List<(string name, string text, long at)> chat = new();
    byte[,] map; RoomTheme theme; string region = "kanto";
    readonly Bitmap sheet;
    readonly Canvas cv = new() { Dock = DockStyle.Fill };
    readonly TextBox box = new() { Dock = DockStyle.Bottom, BackColor = T.Card2, ForeColor = T.Text, BorderStyle = BorderStyle.FixedSingle, Font = T.Body, MaxLength = 80 };
    readonly System.Windows.Forms.Timer tm = new() { Interval = 33 };
    readonly HashSet<Keys> keys = new();
    float px = 20 * TS, py = 13 * TS; int dir = 1; bool run, moved; long lastSend; int me = -1; string status = "Connecting...";
    string sex = "male"; int myEmote = -1; long myEmoteAt; readonly Dictionary<string, Bitmap> sheets = new(); string sayMe; long sayMeAt;
    readonly Dictionary<int, Mon> pendingOffer = new(), pendingGive = new(); readonly Dictionary<int, int> myOffers = new();
    readonly List<PointF> myTrail = new(); readonly Dictionary<int, Image> petImg = new(); readonly HashSet<int> petLoading = new();
    readonly Dictionary<int, long> padCooldown = new(); int tickN; bool chatOff; Btn bChat, bPet, bRegion, bSky;
    int myPetEmote = -1; long myPetEmoteAt; string sky = "auto";
    record Berry(int Id, float X, float Y, string K);
    readonly Dictionary<int, Berry> berries = new(); readonly Dictionary<int, long> grabTried = new(); List<(string name, int n)> berryTop = new(); long berryEnds;
    readonly Dictionary<int, string> rpsMine = new();

    class Canvas : Control
    {
        public Canvas() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true); TabStop = true; }
        // Shift+arrow must stay a game key (it is "run"), not move the focus to the chat box
        protected override bool IsInputKey(Keys k) { var c = k & Keys.KeyCode; return c is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.ShiftKey or Keys.ControlKey || base.IsInputKey(k); }
    }

    public OverworldPage()
    {
        try { var s = typeof(OverworldPage).Assembly.GetManifestResourceStream("overworld.png"); sheet = s == null ? null : new Bitmap(s); } catch { }
        SetRegion("kanto");
        var top = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = T.Bg };
        var h = UI.H("Battle room"); h.Left = 0; h.Top = 0; top.Controls.Add(h);
        var look = UI.B("Look", () => { sex = sex == "male" ? "female" : "male"; App.GS.RoomSex = sex; App.Save(); Join(); }, false, 80); look.Left = 210; look.Top = 4; look.Height = 30; top.Controls.Add(look);
        bRegion = UI.B("Region", () => PickRegion(), false, 150); bRegion.Left = 296; bRegion.Top = 4; bRegion.Height = 30; top.Controls.Add(bRegion);
        bPet = UI.B("Pet", () => PickPet(), false, 150); bPet.Left = 452; bPet.Top = 4; bPet.Height = 30; top.Controls.Add(bPet);
        bChat = UI.B("Chat: on", () => ChatMenu(), false, 100); bChat.Left = 608; bChat.Top = 4; bChat.Height = 30; top.Controls.Add(bChat);
        var card = UI.B("My card", () => { using var f = new TrainerCardForm(App.GS); f.ShowDialog(App); cv.Focus(); }, false, 90); card.Left = 714; card.Top = 4; card.Height = 30; top.Controls.Add(card);
        var games = UI.B("Mini-games", () => GamesHelp(), false, 110); games.Left = 810; games.Top = 4; games.Height = 30; top.Controls.Add(games);
        bSky = UI.B("Sky: auto", () => { sky = sky == "auto" ? "day" : sky == "day" ? "night" : "auto"; bSky.Text = "Sky: " + sky; cv.Focus(); }, false, 100); bSky.Left = 926; bSky.Top = 4; bSky.Height = 30; top.Controls.Add(bSky);
        var help = new Lbl("Arrows/WASD walk, Shift runs, Enter chats, 1-8 emotes, Ctrl+1-4 pet emotes, click a trainer. Both red pads = battle. Grab berries on the plaza!", T.Small, T.Muted) { Left = 0, Top = 38 }; top.Controls.Add(help);
        for (int i = 0; i < 8; i++) { int k = i; var eb = new Btn { Text = EmoteNames[i], Left = i * 64, Top = 52, Width = 60, Height = 20, Font = T.F(7.5f) }; eb.Click += (_, _) => { SendEmote(k); cv.Focus(); }; top.Controls.Add(eb); }
        var pl = new Lbl("Pet:", T.Small, T.Muted) { Left = 520, Top = 55 }; top.Controls.Add(pl);
        for (int i = 0; i < PetEmoteNames.Length; i++) { int k = i; var eb = new Btn { Text = PetEmoteNames[i], Left = 556 + i * 64, Top = 52, Width = 60, Height = 20, Font = T.F(7.5f) }; eb.Click += (_, _) => { SendPetEmote(k); cv.Focus(); }; top.Controls.Add(eb); }
        Controls.Add(cv); Controls.Add(box); Controls.Add(top); cv.BringToFront();
        cv.Paint += Draw; cv.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { box.Focus(); e.Handled = true; } else if (e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D8 && !e.Control) { SendEmote(e.KeyCode - Keys.D1); e.Handled = true; } else if (e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D4 && e.Control) { SendPetEmote(e.KeyCode - Keys.D1); e.Handled = true; } else keys.Add(e.KeyCode); e.SuppressKeyPress = true; }; cv.KeyUp += (_, e) => keys.Remove(e.KeyCode);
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
    void SetRegion(string r) { region = r; theme = RoomMaps.Get(r); map = RoomMaps.Build(r); }
    bool Solid(float x, float y) { int tx = (int)Math.Floor(x / TS), ty = (int)Math.Floor(y / TS); if (tx < 0 || ty < 0 || tx >= WW || ty >= WH) return true; var t = map[tx, ty]; return t is 2 or 3 or 6 or 7; }
    bool Blocked(float x, float y) => Solid(x - 8, y) || Solid(x + 8, y) || Solid(x - 8, y - 8) || Solid(x + 8, y - 8);
    static int PadAt(float x, float y) { for (int i = 0; i < Pads.Length; i++) { var (bx, by) = Pads[i]; if (x >= bx * TS && x < (bx + 2) * TS && y >= by * TS && y < (by + 2) * TS + 8) return i; } return -1; }
    List<int> Muted => App.GS.RoomMuted; List<int> Blockd => App.GS.RoomBlocked;
    bool IsBlocked(int pid) => App.GS != null && App.GS.RoomBlocked.Contains(pid);
    bool IsMuted(int pid) => chatOff || (App.GS != null && (App.GS.RoomMuted.Contains(pid) || App.GS.RoomBlocked.Contains(pid)));

    // ---------- connection ----------
    public override void OnShow()
    {
        if (Environment.GetEnvironmentVariable("PKM_SIM") != null || Environment.GetEnvironmentVariable("PKM_PAGE") != null) return;
        sex = App.GS?.RoomSex ?? "male"; var want = string.IsNullOrEmpty(App.GS?.RoomRegion) ? (App.GS?.Region ?? "kanto") : App.GS.RoomRegion; if (RoomMaps.Themes.All(t => t.Id != want)) want = "kanto";
        if (want != region || map == null) { SetRegion(want); px = 20 * TS; py = 13 * TS; }
        UpdateButtons(); Join(); tm.Start(); cv.Focus();
    }
    void UpdateButtons() { bRegion.Text = "Region: " + Api.Cap(region); var pid = App.GS?.RoomPet ?? 0; bPet.Text = pid > 0 ? "Pet: " + Api.Cap(Api.Cap(PetName(pid))) : "Pet: none"; }
    string PetName(int id) { var m = App.GS.Party.Concat(App.GS.Box).FirstOrDefault(x => x.Id == id); return m?.Name ?? "#" + id; }
    async void Join()
    {
        others.Clear(); status = "Connecting..."; myTrail.Clear();
        var err = await RoomLink.Connect(App.GS, sex, App.GS.Outfit ?? "rookie", "plaza-" + region, App.GS.RoomPet, px / TS, py / TS);
        status = err ?? "In the " + Api.Cap(region) + " room"; if (err != null) App.Toast(err, true);
    }
    void Leave() { tm.Stop(); RoomLink.Send(new { t = "leave" }); RoomLink.Stop(); others.Clear(); keys.Clear(); }
    void PickRegion()
    {
        var opts = RoomMaps.Themes.Select(t => new PetOpt(Array.IndexOf(RoomMaps.Themes, t), Api.Cap(t.Id) + (t.Id == region ? "   (here)" : ""))).ToList();
        var pick = Dlg.Pick(App, "Region room", "Pick a room. Friends in the same region room can see you.", opts, o => o.Text); if (pick == null) return;
        var id = RoomMaps.Themes[pick.Id].Id; if (id == region) return; App.GS.RoomRegion = id; App.Save(); SetRegion(id); px = 20 * TS; py = 13 * TS; myTrail.Clear(); UpdateButtons(); Join(); cv.Focus();
    }
    void PickPet()
    {
        var gs = App.GS; var opts = new List<PetOpt> { new(0, "No pet") }; opts.AddRange(gs.Party.Concat(gs.Box).Select(m => m.Id).Distinct().Take(40).Select(id => new PetOpt(id, Api.Cap(PetName(id)))));
        var pick = Dlg.Pick(App, "Pet", "A Pokemon that follows you around the room:", opts, o => o.Text); if (pick == null) return;
        gs.RoomPet = pick.Id; App.Save(); UpdateButtons(); RoomLink.Send(new { t = "pet", pet = pick.Id }); cv.Focus();
    }

    void OnMsg(JsonNode m) { try { BeginInvoke(new Action(() => Handle(m))); } catch { } }
    void Handle(JsonNode m)
    {
        var t = m?["t"]?.ToString(); if (t == null || !Visible) return;
        switch (t)
        {
            case "room": me = m["you"].GetValue<int>(); others.Clear(); foreach (var p in m["players"].AsArray()) AddOther(p); status = $"In the {Api.Cap(region)} room ({others.Count + 1} here)"; SetBerries(m["berries"], m["top"], m["ends"]); break;
            case "berries": SetBerries(m["list"], m["top"], m["ends"]); break;
            case "berry": { var b = m["b"]; berries[b["id"].GetValue<int>()] = new Berry(b["id"].GetValue<int>(), b["x"].GetValue<float>() * TS, b["y"].GetValue<float>() * TS, b["k"]?.ToString() ?? "oran"); break; }
            case "got":
                {
                    berries.Remove(m["id"].GetValue<int>()); berryTop = Top(m["top"]); int who = m["pid"].GetValue<int>(); string k = m["k"]?.ToString() ?? "oran";
                    if (who == me) { int coins = k == "golden" ? 15 : 5; App.GS.Coins += coins; App.Save(); AddChat("", $"You grabbed a{(k == "oran" ? "n" : "")} {Api.Cap(k)} berry! +{coins} coins ({m["n"]} points)"); Sound.Play("buy"); }
                    else if (!IsMuted(who) && k == "golden") AddChat("", $"{m["name"]} grabbed the golden berry!");
                    break;
                }
            case "round": { var w = m["winner"]?.ToString(); if (!string.IsNullOrEmpty(w)) AddChat("", $"Berry rush over! {w} won with {m["n"]} points. A new round starts now."); break; }
            case "join": AddOther(m["p"]); if (!IsBlocked(m["p"]["pid"].GetValue<int>())) AddChat("", $"{m["p"]["name"]} came in."); break;
            case "bye": { int id = m["pid"].GetValue<int>(); if (others.Remove(id, out var gone) && !IsBlocked(id)) AddChat("", $"{gone.Name} left."); break; }
            case "p":
                if (others.TryGetValue(m["pid"].GetValue<int>(), out var o)) { o.TX = m["x"].GetValue<float>() * TS; o.TY = m["y"].GetValue<float>() * TS; o.Dir = m["dir"].GetValue<int>(); o.Run = m["run"].GetValue<int>() == 1; o.LastMove = Environment.TickCount64; }
                break;
            case "pet": if (others.TryGetValue(m["pid"].GetValue<int>(), out var po)) po.Pet = m["pet"].GetValue<int>(); break;
            case "say":
                { int id = m["pid"].GetValue<int>(); string txt = m["text"].ToString(), nm = m["name"].ToString(); if (id != me && IsMuted(id)) break; if (chatOff && id != me) break; AddChat(nm, txt); if (id == me) { sayMe = txt; sayMeAt = Environment.TickCount64; } else if (others.TryGetValue(id, out var s)) { s.Say = txt; s.SayAt = Environment.TickCount64; } break; }
            case "emote":
                {
                    int id = m["pid"].GetValue<int>(), e = m["e"].GetValue<int>(); bool forPet = (m["pet"]?.GetValue<int>() ?? 0) == 1; if (id != me && IsMuted(id)) break; long nowE = Environment.TickCount64;
                    if (id == me) { if (forPet) { myPetEmote = e; myPetEmoteAt = nowE; } else { myEmote = e; myEmoteAt = nowE; } }
                    else if (others.TryGetValue(id, out var eo)) { if (forPet) { eo.PetEmote = e; eo.PetEmoteAt = nowE; } else { eo.Emote = e; eo.EmoteAt = nowE; } }
                    break;
                }
            case "notice": AddChat("", m["text"].ToString()); break;
            case "error": status = m["error"]?.ToString() ?? "Error"; App.Toast(status, true); break;
            case "closed": status = "Disconnected"; break;
            case "msg": { int from = m["from"].GetValue<int>(); if (IsBlocked(from)) break; _ = Incoming(from, m["name"].ToString(), m["k"].ToString(), m["data"]); break; }
        }
    }
    void AddOther(JsonNode p) { int id = p["pid"].GetValue<int>(); if (id == me) return; float x = p["x"].GetValue<float>() * TS, y = p["y"].GetValue<float>() * TS; others[id] = new RP { Pid = id, Name = p["name"].ToString(), X = x, Y = y, TX = x, TY = y, Dir = p["dir"].GetValue<int>(), Sex = p["sex"]?.ToString() ?? "male", Outfit = p["outfit"]?.ToString() ?? "rookie", Pet = p["pet"]?.GetValue<int>() ?? 0 }; }
    void AddChat(string name, string text) { chat.Add((name, text, Environment.TickCount64)); if (chat.Count > 60) chat.RemoveAt(0); }

    // ---------- walking ----------
    void Tick()
    {
        if (!Visible) return; tickN++;
        bool l = keys.Contains(Keys.Left) || keys.Contains(Keys.A), r = keys.Contains(Keys.Right) || keys.Contains(Keys.D), u = keys.Contains(Keys.Up) || keys.Contains(Keys.W), d = keys.Contains(Keys.Down) || keys.Contains(Keys.S);
        run = keys.Contains(Keys.ShiftKey) || keys.Contains(Keys.Shift); float sp = run ? 5f : 2.6f; float dx = (r ? 1 : 0) - (l ? 1 : 0), dy = (d ? 1 : 0) - (u ? 1 : 0);
        moved = false;
        if (dx != 0 || dy != 0)
        {
            if (dx != 0 && dy != 0) { dx *= .7071f; dy *= .7071f; }
            if (!Blocked(px + dx * sp, py)) { px += dx * sp; moved = true; } if (!Blocked(px, py + dy * sp)) { py += dy * sp; moved = true; }
            dir = Math.Abs(dy) >= Math.Abs(dx) && dy != 0 ? (dy < 0 ? 0 : 1) : (dx < 0 ? 2 : 3);
        }
        if (moved) { myTrail.Add(new PointF(px, py)); if (myTrail.Count > 80) myTrail.RemoveAt(0); }
        long now = Environment.TickCount64;
        if ((moved || now - lastSend > 2500) && now - lastSend > 90 && RoomLink.Connected) { lastSend = now; RoomLink.Send(new { t = "pos", x = px / TS, y = py / TS, dir, run = run && moved ? 1 : 0 }); }
        foreach (var o in others.Values)
        {
            float ox = o.X, oy = o.Y; o.X += (o.TX - o.X) * .35f; o.Y += (o.TY - o.Y) * .35f; o.Moving = now - o.LastMove < 250 && (Math.Abs(o.TX - o.X) > .5f || Math.Abs(o.TY - o.Y) > .5f || now - o.LastMove < 120);
            if (Math.Abs(o.X - ox) + Math.Abs(o.Y - oy) > .3f) { o.Trail.Add(new PointF(o.X, o.Y)); if (o.Trail.Count > 80) o.Trail.RemoveAt(0); }
        }
        if (tickN % 15 == 0) CheckPads(now);
        foreach (var b in berries.Values) if (Math.Abs(b.X - px) < TS * 1.0f && Math.Abs(b.Y - py) < TS * 1.0f && (!grabTried.TryGetValue(b.Id, out var gt) || now - gt > 400)) { grabTried[b.Id] = now; RoomLink.Send(new { t = "grab", id = b.Id }); }
        cv.Invalidate();
    }
    /// <summary>Two trainers on the two red pads = a battle. The one with the lower id sends the challenge.</summary>
    void CheckPads(long now)
    {
        int mine = PadAt(px, py); if (mine < 0 || me < 0) return;
        var foe = others.Values.FirstOrDefault(o => PadAt(o.X, o.Y) == 1 - mine && !IsBlocked(o.Pid)); if (foe == null || me > foe.Pid) return;
        if (padCooldown.TryGetValue(foe.Pid, out var at) && now - at < 30000) return; padCooldown[foe.Pid] = now;
        AddChat("", $"You and {foe.Name} are on the pads. Challenge sent!"); RoomLink.Send(new { t = "to", to = foe.Pid, k = "challenge", data = new { } });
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
    void Pet(Graphics g, int id, List<PointF> trail, float ownerX, float ownerY, float camX, float camY, long phase, int emote = -1, long emoteAt = 0)
    {
        if (id <= 0) return; if (!petImg.TryGetValue(id, out var img)) { LoadPet(id); return; }
        var p = trail.Count > 14 ? trail[trail.Count - 14] : new PointF(ownerX - 26, ownerY + 4); if (trail.Count <= 14 && trail.Count > 0) p = new PointF(trail[0].X - 4, trail[0].Y + 2);
        long age = Environment.TickCount64 - emoteAt; bool act = emote >= 0 && age < 3000;
        float hop = (float)Math.Abs(Math.Sin(phase / 180.0)) * (trail.Count > 0 && (ownerX != p.X || ownerY != p.Y) ? 5 : 1);
        if (act && emote == 0) hop = (float)Math.Abs(Math.Sin(age / 110.0)) * 22;   // Hop: big jumps
        if (act && emote == 3) hop = 0;                                                // Sleep: lies still
        int x = (int)(p.X - camX - 20), y = (int)(p.Y - camY - 38 - hop);
        if (act && emote == 1)
        {   // Spin: turns around (mirror every 120 ms)
            bool flip = (age / 120) % 2 == 1; if (flip) g.DrawImage(img, new Rectangle(x + 40, y, -40, 40)); else g.DrawImage(img, x, y, 40, 40);
        }
        else g.DrawImage(img, x, y, 40, 40);
        if (act && emote == 2) EmoteBubble(g, x + 20, y - 2, 0, emoteAt);            // Love: heart bubble
        if (act && emote == 3) EmoteBubble(g, x + 20, y - 2, 7, emoteAt);            // Sleep: Zzz bubble
        if (act && emote == 4) EmoteBubble(g, x + 20, y - 2, 6, emoteAt);            // Angry
    }
    async void LoadPet(int id) { if (!petLoading.Add(id)) return; try { var im = await Api.Sprite(id); if (im != null) petImg[id] = im; } catch { } }
    void Draw(object s, PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(theme.G1); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
        float camX = Math.Clamp(px - cv.Width / 2f, 0, Math.Max(0, WW * TS - cv.Width)), camY = Math.Clamp(py - cv.Height / 2f, 0, Math.Max(0, WH * TS - cv.Height));
        int x0 = Math.Max(0, (int)(camX / TS)), y0 = Math.Max(0, (int)(camY / TS)), x1 = Math.Min(WW - 1, (int)((camX + cv.Width) / TS)), y1 = Math.Min(WH - 1, (int)((camY + cv.Height) / TS));
        for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) DrawTile(g, x, y, (int)(x * TS - camX), (int)(y * TS - camY));
        // the two battle pads on the plaza
        var occupied = new bool[2]; occupied[0] = false; for (int i = 0; i < 2; i++) occupied[i] = PadAt(px, py) == i || others.Values.Any(o => PadAt(o.X, o.Y) == i && !IsBlocked(o.Pid));
        for (int i = 0; i < 2; i++) { var (bx, by) = Pads[i]; var r = new Rectangle((int)(bx * TS - camX), (int)(by * TS - camY), TS * 2, TS * 2); using var fill = new SolidBrush(occupied[i] ? Color.FromArgb(120, 255, 80, 80) : Color.FromArgb(50, 255, 80, 80)); g.FillEllipse(fill, r); using var pen = new Pen(Color.FromArgb(220, 255, 70, 70), 3); g.DrawEllipse(pen, r); g.DrawLine(pen, r.X + 2, r.Y + r.Height / 2, r.Right - 2, r.Y + r.Height / 2); }
        // lamp posts on the plaza corners, and the berries of Berry rush
        foreach (var (lx, ly2) in Lamps) { int sx = (int)(lx * TS - camX), sy = (int)(ly2 * TS - camY); using var pole = new SolidBrush(Color.FromArgb(60, 64, 76)); g.FillRectangle(pole, sx - 2, sy - 30, 4, 30); using var head = new SolidBrush(Night() > 0 ? Color.FromArgb(255, 236, 160) : Color.FromArgb(200, 206, 220)); g.FillEllipse(head, sx - 6, sy - 38, 12, 10); }
        foreach (var b in berries.Values) DrawBerry(g, b.X - camX, b.Y - camY, b.K);
        // people and pets, back to front
        long ph = Environment.TickCount64; var all = new List<(float y, Action a)>();
        all.Add((py, () => { Sprite(g, px, py, dir, moved, run && moved, sex, App.GS?.Outfit ?? "rookie", camX, camY); Label(g, App.GS?.Online?.Name ?? "You", px - camX, py - camY - TS * Scale + 6, sayMe, sayMeAt, true); EmoteBubble(g, px - camX, py - camY - TS * Scale - 10, myEmote, myEmoteAt); }));
        if ((App.GS?.RoomPet ?? 0) > 0) { var pp = myTrail.Count > 14 ? myTrail[myTrail.Count - 14] : new PointF(px - 26, py + 4); all.Add((pp.Y - 1, () => Pet(g, App.GS.RoomPet, myTrail, px, py, camX, camY, ph, myPetEmote, myPetEmoteAt))); }
        foreach (var o in others.Values)
        {
            if (IsBlocked(o.Pid)) continue; var oo = o; bool muted = IsMuted(o.Pid);
            all.Add((o.Y, () => { Sprite(g, oo.X, oo.Y, oo.Dir, oo.Moving, oo.Run && oo.Moving, oo.Sex, oo.Outfit, camX, camY); Label(g, oo.Name, oo.X - camX, oo.Y - camY - TS * Scale + 6, muted ? null : oo.Say, oo.SayAt, false); if (!muted) EmoteBubble(g, oo.X - camX, oo.Y - camY - TS * Scale - 10, oo.Emote, oo.EmoteAt); }));
            if (o.Pet > 0) { var pp = o.Trail.Count > 14 ? o.Trail[o.Trail.Count - 14] : new PointF(o.X - 26, o.Y + 4); all.Add((pp.Y - 1, () => Pet(g, oo.Pet, oo.Trail, oo.X, oo.Y, camX, camY, ph, muted ? -1 : oo.PetEmote, oo.PetEmoteAt))); }
        }
        foreach (var (_, a) in all.OrderBy(v => v.y)) a();
        DrawSky(g, camX, camY);
        DrawBerryBoard(g);
        // chat log and status
        long now = Environment.TickCount64; int ly = cv.Height - 12;
        foreach (var c in Enumerable.Reverse(chat.Where(c => now - c.at < 25000).TakeLast(7).ToList()))
        { string line = c.name == "" ? c.text : c.name + ": " + c.text; var sz = g.MeasureString(line, T.Small); ly -= (int)sz.Height + 2; using var bg = new SolidBrush(Color.FromArgb(150, 10, 16, 30)); g.FillRectangle(bg, 8, ly, sz.Width + 8, sz.Height); using var tx = new SolidBrush(c.name == "" ? T.Accent : Color.White); g.DrawString(line, T.Small, tx, 12, ly); }
        using (var bg = new SolidBrush(Color.FromArgb(170, 10, 16, 30))) g.FillRectangle(bg, 8, 8, 280, 24);
        using (var tx = new SolidBrush(Color.White)) g.DrawString(status, T.Small, tx, 14, 12);
    }
    void DrawTile(Graphics g, int x, int y, int sx, int sy)
    {
        var r = new Rectangle(sx, sy, TS, TS); byte t = map[x, y]; var th = theme; bool alt = (x + y) % 2 == 0;
        Color c = t switch { 1 => th.Path, 4 => alt ? th.Stone1 : th.Stone2, 3 => th.Water, 6 => th.Wall, 7 => th.G2, _ => alt ? th.G1 : th.G2 };
        if (t == 2) c = alt ? th.G1 : th.G2;
        using (var br = new SolidBrush(c)) g.FillRectangle(br, r);
        switch (t)
        {
            case 2:
                if (th.TreeKind == "pine") { using var tr = new SolidBrush(th.Trunk); g.FillRectangle(tr, sx + 14, sy + 22, 4, 9); using var lf = new SolidBrush(th.Tree); g.FillPolygon(lf, new[] { new Point(sx + 16, sy + 1), new Point(sx + 28, sy + 24), new Point(sx + 4, sy + 24) }); using var snow = new SolidBrush(Color.FromArgb(230, 240, 255)); g.FillPolygon(snow, new[] { new Point(sx + 16, sy + 1), new Point(sx + 21, sy + 11), new Point(sx + 11, sy + 11) }); }
                else if (th.TreeKind == "palm") { using var tr = new SolidBrush(th.Trunk); g.FillRectangle(tr, sx + 14, sy + 12, 4, 19); using var lf = new SolidBrush(th.Tree); g.FillEllipse(lf, sx + 2, sy + 2, 14, 8); g.FillEllipse(lf, sx + 16, sy + 2, 14, 8); g.FillEllipse(lf, sx + 9, sy - 2, 14, 9); }
                else if (th.TreeKind == "cactus") { using var lf = new SolidBrush(th.Tree); g.FillRectangle(lf, sx + 12, sy + 4, 8, 26); g.FillRectangle(lf, sx + 5, sy + 12, 7, 5); g.FillRectangle(lf, sx + 5, sy + 8, 4, 9); g.FillRectangle(lf, sx + 20, sy + 15, 7, 5); g.FillRectangle(lf, sx + 23, sy + 10, 4, 10); }
                else { using var tr = new SolidBrush(th.Trunk); g.FillRectangle(tr, sx + 13, sy + 20, 6, 12); using var lf = new SolidBrush(th.Tree); g.FillEllipse(lf, sx + 2, sy + 2, 28, 26); }
                break;
            case 3: using (var wv = new Pen(Color.FromArgb(150, 255, 255, 255))) { g.DrawLine(wv, sx + 6, sy + 12, sx + 14, sy + 12); g.DrawLine(wv, sx + 16, sy + 22, sx + 26, sy + 22); } break;
            case 5: using (var fl = new SolidBrush((x * 7 + y) % 3 == 0 ? th.Deco1 : th.Deco2)) g.FillEllipse(fl, sx + 12, sy + 12, 7, 7); break;
            case 6:
                { bool roof = y == 0 || map[x, y - 1] != 6; using var wl = new Pen(Color.FromArgb(90, 0, 0, 0)); g.DrawRectangle(wl, sx, sy, TS - 1, TS - 1);
                  if (roof) { using var rf = new SolidBrush(th.Roof); g.FillRectangle(rf, sx, sy, TS, 14); } else if ((x + y) % 2 == 0) { using var win = new SolidBrush(Color.FromArgb(150, 180, 210, 240)); g.FillRectangle(win, sx + 9, sy + 8, 14, 12); } break; }
            case 7: using (var rk = new SolidBrush(Color.FromArgb(130, 124, 118))) g.FillEllipse(rk, sx + 3, sy + 8, 26, 20); using (var hl = new SolidBrush(Color.FromArgb(170, 164, 158))) g.FillEllipse(hl, sx + 8, sy + 11, 10, 7); break;
        }
    }
    void Label(Graphics g, string name, float x, float y, string say, long sayAt, bool self)
    {
        var sz = g.MeasureString(name, T.Small); using (var bg = new SolidBrush(Color.FromArgb(150, 10, 16, 30))) g.FillRectangle(bg, x - sz.Width / 2 - 3, y - 14, sz.Width + 6, sz.Height);
        using (var tx = new SolidBrush(self ? T.Accent : Color.White)) g.DrawString(name, T.Small, tx, x - sz.Width / 2, y - 14);
        if (say != null && Environment.TickCount64 - sayAt < 6000)
        { var s2 = g.MeasureString(say, T.Small, 220); var r = new RectangleF(x - s2.Width / 2 - 5, y - 18 - s2.Height - 6, s2.Width + 10, s2.Height + 4); using var bg = new SolidBrush(Color.White); g.FillRectangle(bg, r); using var tx = new SolidBrush(Color.Black); g.DrawString(say, T.Small, tx, new RectangleF(r.X + 5, r.Y + 2, 220, s2.Height)); }
    }

    // ---------- outfits (the cap and jacket take the colours of the outfit you picked on the Trainer page) ----------
    public static Bitmap Recolor(Bitmap sheet, OutfitDef def)
    {
        var bm = new Bitmap(sheet.Width, sheet.Height);
        for (int x = 0; x < sheet.Width; x++) for (int y = 0; y < sheet.Height; y++)
        {
            var c = sheet.GetPixel(x, y); if (c.A == 0) continue;
            float hue = c.GetHue(), sat = c.GetSaturation(), lum = c.GetBrightness(); Color? tint = null;
            if ((hue < 20 || hue > 340) && sat > 0.4f && lum > 0.2f && lum < 0.75f) tint = def.Hat;
            else if (((hue > 200 && hue < 255) || (hue >= 290 && hue <= 340)) && sat > 0.28f && lum > 0.15f) tint = def.Shirt;
            if (tint == null) { bm.SetPixel(x, y, c); continue; }
            float f = Math.Clamp(lum / 0.42f, 0.35f, 1.45f); var tc = tint.Value;
            bm.SetPixel(x, y, Color.FromArgb(c.A, (int)Math.Clamp(tc.R * f, 0, 255), (int)Math.Clamp(tc.G * f, 0, 255), (int)Math.Clamp(tc.B * f, 0, 255)));
        }
        return bm;
    }
    Bitmap SheetFor(string outfit)
    {
        if (sheet == null) return null; outfit = string.IsNullOrEmpty(outfit) ? "rookie" : outfit;
        if (outfit == "rookie") return sheet;
        if (sheets.TryGetValue(outfit, out var have)) return have;
        var def = TrainerData.Outfits.FirstOrDefault(o => o.Id == outfit); if (def == null) return sheets[outfit] = sheet;
        return sheets[outfit] = Recolor(sheet, def);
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

    // ---------- pet emotes ----------
    static readonly string[] PetEmoteNames = { "Hop", "Spin", "Love", "Sleep" };
    void SendPetEmote(int e)
    {
        if ((App.GS?.RoomPet ?? 0) <= 0) { App.Toast("Pick a pet first (Pet button)."); return; }
        RoomLink.Send(new { t = "emote", e, pet = 1 }); myPetEmote = e; myPetEmoteAt = Environment.TickCount64;
    }

    // ---------- day and night (follows your PC clock; the Sky button forces day or night) ----------
    static readonly (int x, int y)[] Lamps = { (16, 9), (25, 9), (16, 17), (25, 17) };
    /// <summary>0 = day, 1 = evening, 2 = night.</summary>
    int Night()
    {
        if (sky == "day") return 0; if (sky == "night") return 2;
        int h = DateTime.Now.Hour; return h >= 7 && h < 17 ? 0 : (h >= 17 && h < 20) || h == 6 ? 1 : 2;
    }
    void DrawSky(Graphics g, float camX, float camY)
    {
        int n = Night(); if (n == 0) return;
        var full = new Rectangle(0, 0, cv.Width, cv.Height);
        using var path = new System.Drawing.Drawing2D.GraphicsPath { FillMode = System.Drawing.Drawing2D.FillMode.Alternate };
        path.AddRectangle(full);
        if (n == 2)
        {   // holes of light around the lamps and every trainer
            foreach (var (lx, ly) in Lamps) path.AddEllipse(lx * TS - camX - 70, ly * TS - camY - 90, 140, 120);
            path.AddEllipse(px - camX - 55, py - camY - 75, 110, 100);
            foreach (var o in others.Values) if (!IsBlocked(o.Pid)) path.AddEllipse(o.X - camX - 45, o.Y - camY - 65, 90, 85);
        }
        using var shade = new SolidBrush(n == 2 ? Color.FromArgb(150, 8, 14, 46) : Color.FromArgb(60, 255, 120, 40));
        g.FillPath(shade, path);
        if (n == 2)
        {
            using var glow = new SolidBrush(Color.FromArgb(40, 255, 220, 120));
            foreach (var (lx, ly) in Lamps) g.FillEllipse(glow, lx * TS - camX - 70, ly * TS - camY - 90, 140, 120);
            // lit windows on the buildings
            using var win = new SolidBrush(Color.FromArgb(200, 255, 214, 110));
            int x0 = Math.Max(0, (int)(camX / TS)), y0 = Math.Max(1, (int)(camY / TS)), x1 = Math.Min(WW - 1, (int)((camX + cv.Width) / TS)), y1 = Math.Min(WH - 1, (int)((camY + cv.Height) / TS));
            for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) if (map[x, y] == 6 && map[x, y - 1] == 6 && (x + y) % 2 == 0) g.FillRectangle(win, x * TS - camX + 9, y * TS - camY + 8, 14, 12);
        }
        string label = n == 2 ? "Night" : "Evening"; var sz = g.MeasureString(label, T.Small);
        using (var bg = new SolidBrush(Color.FromArgb(170, 10, 16, 30))) g.FillRectangle(bg, 296, 8, sz.Width + 12, 24);
        using (var tx = new SolidBrush(n == 2 ? Color.FromArgb(180, 200, 255) : Color.FromArgb(255, 190, 120))) g.DrawString(label, T.Small, tx, 302, 12);
    }

    // ---------- mini-games: Berry rush (server) and rock paper scissors (trainer to trainer) ----------
    void SetBerries(JsonNode list, JsonNode top, JsonNode ends)
    {
        berries.Clear(); if (list is JsonArray a) foreach (var b in a) berries[b["id"].GetValue<int>()] = new Berry(b["id"].GetValue<int>(), b["x"].GetValue<float>() * TS, b["y"].GetValue<float>() * TS, b["k"]?.ToString() ?? "oran");
        berryTop = Top(top); berryEnds = ends?.GetValue<long>() ?? 0;
    }
    static List<(string, int)> Top(JsonNode t) => t is JsonArray a ? a.Select(x => (x["name"]?.ToString() ?? "?", x["n"]?.GetValue<int>() ?? 0)).ToList() : new();
    void DrawBerry(Graphics g, float x, float y, string k)
    {
        float bob = (float)Math.Sin(Environment.TickCount64 / 220.0 + x) * 2; var c = k switch { "sitrus" => Color.FromArgb(250, 210, 60), "pecha" => Color.FromArgb(250, 150, 190), "rawst" => Color.FromArgb(90, 200, 120), "golden" => Color.FromArgb(255, 200, 0), _ => Color.FromArgb(70, 130, 240) };
        using var sh = new SolidBrush(Color.FromArgb(70, 0, 0, 0)); g.FillEllipse(sh, x - 8, y - 3, 16, 6);
        using var br = new SolidBrush(c); g.FillEllipse(br, x - 8, y - 20 + bob, 16, 16);
        using var lf = new SolidBrush(Color.FromArgb(40, 150, 60)); g.FillEllipse(lf, x - 2, y - 25 + bob, 9, 6);
        if (k == "golden") { using var sp = new Pen(Color.FromArgb(200, 255, 255, 255), 2); int s = (int)(Environment.TickCount64 / 150 % 4); g.DrawLine(sp, x - 12 + s, y - 22 + bob, x - 8 + s, y - 26 + bob); g.DrawLine(sp, x + 10 - s, y - 10 + bob, x + 14 - s, y - 14 + bob); }
    }
    void DrawBerryBoard(Graphics g)
    {
        var lines = new List<string> { "Berry rush" + (berryEnds > 0 ? $"  ({Math.Max(0, (berryEnds - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) / 60000)} min left)" : "") };
        if (berryTop.Count == 0) lines.Add("Walk over a berry to grab it!"); else lines.AddRange(berryTop.Take(5).Select((v, i) => $"{i + 1}. {v.name}  {v.n}"));
        int w = 200, h = lines.Count * 16 + 10, x = cv.Width - w - 10, y = 10;
        using (var bg = new SolidBrush(Color.FromArgb(170, 10, 16, 30))) g.FillRectangle(bg, x, y, w, h);
        for (int i = 0; i < lines.Count; i++) { using var tx = new SolidBrush(i == 0 ? T.Accent : Color.White); g.DrawString(lines[i], T.Small, tx, x + 8, y + 5 + i * 16); }
    }
    void GamesHelp() => Dlg.Info(App, "Plaza mini-games",
        "Berry rush: berries pop up on the plaza. Walk over one to grab it. Normal berries are 1 point and 5 coins, the golden berry is 3 points and 15 coins. Each round lasts 10 minutes, and the top trainer wins.\n\n" +
        "Rock paper scissors: click a trainer and pick Play rock paper scissors.\n\nBattle pads: stand on one red pad while another trainer stands on the other one.");

    /// <summary>What another trainer sees when they ask for my card (kept small: the room only passes 600 bytes).</summary>
    object MyCard()
    {
        var gs = App.GS; var badges = string.Concat(Gyms.All.Select(gy => gs.Badges.Contains(gy.Badge) ? '1' : '0'));
        return new
        {
            n = gs.Online?.Name ?? gs.Trainer, ti = gs.Title ?? "", o = gs.Outfit ?? "rookie", b = badges, c = gs.Caught.Count, r = gs.Ribbons.Count, w = gs.Wins + gs.TrainerWins,
            s = gs.Symbols.Count, f = gs.FrontierBest.Count == 0 ? 0 : gs.FrontierBest.Values.Max(), fc = gs.Online?.FriendCode ?? "",
            p = gs.Party.Take(6).Select(m => new[] { m.Id, m.Level, m.Shiny ? 1 : 0 }).ToArray(), pn = gs.Party.Take(6).Select(m => (m.Display ?? "").Length > 12 ? m.Display[..12] : m.Display ?? "").ToArray(),
        };
    }
    void ShowCard(JsonNode d, string name)
    {
        if (d == null) return;
        var g = new GameState { Trainer = d["n"]?.ToString() ?? name, Title = d["ti"]?.ToString() ?? "", Outfit = d["o"]?.ToString() ?? "rookie", Wins = d["w"]?.GetValue<int>() ?? 0 };
        var b = d["b"]?.ToString() ?? ""; for (int i = 0; i < Gyms.All.Length && i < b.Length; i++) if (b[i] == '1') g.Badges.Add(Gyms.All[i].Badge);
        g.Caught.AddRange(Enumerable.Range(1, Math.Clamp(d["c"]?.GetValue<int>() ?? 0, 0, 5000)));
        for (int i = 0; i < Math.Clamp(d["r"]?.GetValue<int>() ?? 0, 0, 200); i++) g.Ribbons.Add("r" + i);
        for (int i = 0; i < Math.Clamp(d["s"]?.GetValue<int>() ?? 0, 0, 50); i++) g.Symbols.Add("s" + i);
        var fb = d["f"]?.GetValue<int>() ?? 0; if (fb > 0) g.FrontierBest["best"] = fb;
        var fc = d["fc"]?.ToString(); if (!string.IsNullOrEmpty(fc)) g.Online = new OnlineInfo { Name = g.Trainer, FriendCode = fc };
        var names = d["pn"] as JsonArray; int pi = -1;
        if (d["p"] is JsonArray party) foreach (var m in party.Take(6))
        {
            pi++; int id = m[0]?.GetValue<int>() ?? 0; if (id <= 0 || id > 1025) continue; var nm = names != null && pi < names.Count ? names[pi]?.ToString() : null;
            g.Party.Add(new Mon { Id = id, Species = "#" + id, Name = string.IsNullOrWhiteSpace(nm) ? "#" + id : nm, Level = Math.Clamp(m[1]?.GetValue<int>() ?? 1, 1, 100), Shiny = (m[2]?.GetValue<int>() ?? 0) == 1 });
        }
        using var f = new TrainerCardForm(g); f.ShowDialog(App); cv.Focus();
    }

    static readonly string[] Rps = { "Rock", "Paper", "Scissors" };
    string PickRps(string vs) { var p = Dlg.Pick(App, "Rock paper scissors", "Pick one against " + vs + ":", Rps, s => s); cv.Focus(); return p; }
    void RpsResult(string vs, string mine, string theirs)
    {
        if (theirs == null || Array.IndexOf(Rps, theirs) < 0 || mine == null) return;
        int a = Array.IndexOf(Rps, mine), b = Array.IndexOf(Rps, theirs); int r = (a - b + 3) % 3;
        string res = r == 0 ? "It's a tie!" : r == 1 ? "You win!" : $"{vs} wins!";
        AddChat("", $"Rock paper scissors: you picked {mine}, {vs} picked {theirs}. {res}");
        SendEmote(r == 1 ? 3 : r == 2 ? 4 : 2);
    }

    // ---------- clicking a trainer ----------
    void Click(Point p)
    {
        float camX = Math.Clamp(px - cv.Width / 2f, 0, Math.Max(0, WW * TS - cv.Width)), camY = Math.Clamp(py - cv.Height / 2f, 0, Math.Max(0, WH * TS - cv.Height));
        float wx = p.X + camX, wy = p.Y + camY; var hit = others.Values.Where(o => !IsBlocked(o.Pid)).OrderBy(o => Math.Abs(o.X - wx) + Math.Abs(o.Y - 20 - wy)).FirstOrDefault(o => Math.Abs(o.X - wx) < 26 && wy > o.Y - 52 && wy < o.Y + 8);
        if (hit == null) return; var gs = App.GS;
        var menu = new ContextMenuStrip { BackColor = T.Card2, ForeColor = T.Text };
        menu.Items.Add(new ToolStripLabel(hit.Name + (Math.Abs(hit.X - px) + Math.Abs(hit.Y - py) > 260 ? "  (far away)" : "")) { ForeColor = T.Accent });
        menu.Items.Add("Challenge to a friendly battle", null, (_, _) => { RoomLink.Send(new { t = "to", to = hit.Pid, k = "challenge", data = new { } }); App.Toast($"Challenge sent to {hit.Name}."); });
        menu.Items.Add("Offer a trade", null, async (_, _) => await StartTrade(hit));
        menu.Items.Add("See trainer card", null, (_, _) => { RoomLink.Send(new { t = "to", to = hit.Pid, k = "card_req", data = new { } }); App.Toast($"Asking {hit.Name} for their trainer card..."); });
        menu.Items.Add("Play rock paper scissors", null, (_, _) => { RoomLink.Send(new { t = "to", to = hit.Pid, k = "rps_req", data = new { } }); App.Toast($"Rock paper scissors request sent to {hit.Name}."); });
        menu.Items.Add(new ToolStripSeparator());
        bool muted = gs.RoomMuted.Contains(hit.Pid);
        menu.Items.Add(muted ? "Unmute chat" : "Mute chat", null, (_, _) => { if (muted) gs.RoomMuted.Remove(hit.Pid); else gs.RoomMuted.Add(hit.Pid); App.Save(); App.Toast(muted ? $"{hit.Name} is unmuted." : $"{hit.Name} is muted."); });
        menu.Items.Add("Block (hide, no requests)", null, (_, _) => { if (!gs.RoomBlocked.Contains(hit.Pid)) gs.RoomBlocked.Add(hit.Pid); App.Save(); App.Toast($"{hit.Name} is blocked. Manage blocks with the Chat button."); });
        menu.Show(cv, p);
    }
    void ChatMenu()
    {
        var gs = App.GS; var menu = new ContextMenuStrip { BackColor = T.Card2, ForeColor = T.Text };
        menu.Items.Add(chatOff ? "Turn chat on" : "Turn chat off (hide all chat and emotes)", null, (_, _) => { chatOff = !chatOff; bChat.Text = "Chat: " + (chatOff ? "off" : "on"); cv.Focus(); });
        menu.Items.Add($"Clear mutes ({gs.RoomMuted.Count}) and blocks ({gs.RoomBlocked.Count})", null, (_, _) => { gs.RoomMuted.Clear(); gs.RoomBlocked.Clear(); App.Save(); App.Toast("Mutes and blocks cleared."); cv.Focus(); });
        menu.Show(bChat, new Point(0, bChat.Height));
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
                case "card_req": RoomLink.Send(new { t = "to", to = from, k = "card", data = MyCard() }); break;
                case "card": ShowCard(data, name); break;
                case "rps_req":
                    {
                        if (!Dlg.Yes(App, "Rock paper scissors", $"{name} wants to play rock paper scissors. Play?")) { RoomLink.Send(new { t = "to", to = from, k = "rps_no", data = new { } }); break; }
                        var pick = PickRps(name); if (pick == null) { RoomLink.Send(new { t = "to", to = from, k = "rps_no", data = new { } }); break; }
                        rpsMine[from] = pick; RoomLink.Send(new { t = "to", to = from, k = "rps_yes", data = new { } }); App.Toast($"Waiting for {name} to pick..."); break;
                    }
                case "rps_no": App.Toast($"{name} did not want to play."); break;
                case "rps_yes": { var pick = PickRps(name); if (pick == null) break; rpsMine[from] = pick; RoomLink.Send(new { t = "to", to = from, k = "rps_pick", data = new { p = pick } }); break; }
                case "rps_pick":
                    {   // the one who asked picked: send our pick back, both sides show the result
                        if (!rpsMine.Remove(from, out var mineP)) break; var theirs = data?["p"]?.ToString();
                        RoomLink.Send(new { t = "to", to = from, k = "rps_res", data = new { p = mineP } }); RpsResult(name, mineP, theirs); break;
                    }
                case "rps_res": { if (!rpsMine.Remove(from, out var mineP)) break; RpsResult(name, mineP, data?["p"]?.ToString()); break; }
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
                        var r = await Api.Server("trade_create", new { mon = Api.ToServerMon(mon), want }, gs); Online.Remove(mon); App.Save(); int tid = r["id"].GetValue<int>(); myOffers[from] = tid; pendingOffer.Remove(from);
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
