using System.Text.Json.Nodes;

namespace PokemonNative;

/// <summary>Player-vs-player battles over your server's live_* actions. The host runs the rules, the guest sends moves and watches.
/// Native copies only: the state format below is this app's own ("native1").</summary>
public static class PvpState
{
    public const string Tag = "native1";
    static JsonObject Side(string name, List<Mon> team, Mon active)
    {
        var arr = new JsonArray();
        foreach (var m in team)
        {
            var mv = new JsonArray(m.Moves.Select(x => (JsonNode)new JsonObject { ["n"] = x.Name, ["pp"] = x.Pp, ["mx"] = x.MaxPp, ["ty"] = x.Type, ["pw"] = x.Power }).ToArray());
            arr.Add(new JsonObject
            {
                ["s"] = m.Species, ["id"] = m.Id, ["sh"] = m.Shiny ? 1 : 0, ["l"] = m.Level, ["hp"] = Math.Max(0, m.CurHp), ["mx"] = m.MaxHp, ["st"] = m.Status ?? "",
                ["t"] = new JsonArray(m.Types.Select(t => (JsonNode)t).ToArray()), ["m"] = mv, ["nm"] = m.Display
            });
        }
        return new JsonObject { ["name"] = name, ["active"] = team.IndexOf(active), ["team"] = arr };
    }
    public static JsonObject Build(Engine e, string host, string guest, int turn, bool over, string winner, List<string> log)
        => new()
        {
            ["v"] = Tag, ["turn"] = turn, ["over"] = over, ["winner"] = winner, ["weather"] = e.Weather,
            ["log"] = new JsonArray(log.TakeLast(40).Select(x => (JsonNode)x).ToArray()),
            ["host"] = Side(host, e.MyTeam, e.Me), ["guest"] = Side(guest, e.FoeTeam, e.Foe)
        };
    public static Mon ToMon(JsonNode n)
    {
        var m = new Mon
        {
            Id = n["id"].GetValue<int>(), Species = n["s"].ToString(), Name = Api.Cap(n["s"].ToString()), Level = n["l"].GetValue<int>(), CurHp = n["hp"].GetValue<int>(), HpOverride = Math.Max(1, n["mx"].GetValue<int>()),
            Status = n["st"]?.ToString() ?? "", Shiny = (n["sh"]?.GetValue<int>() ?? 0) == 1, Types = n["t"].AsArray().Select(x => x.ToString()).ToArray()
        };
        m.Nick = n["nm"]?.ToString() == m.Name ? null : n["nm"]?.ToString();
        m.Moves = n["m"].AsArray().Select(x => new Move { Name = x["n"].ToString(), Pp = x["pp"].GetValue<int>(), MaxPp = x["mx"].GetValue<int>(), Type = x["ty"].ToString(), Power = x["pw"]?.GetValue<int>() ?? 0 }).ToList();
        return m;
    }
}

public class PvpHost
{
    public int Id; public bool Ranked; public int Turn; public string HostName, GuestName; public List<string> Log = new(); public bool Ended;
}

public partial class BattlePage
{
    PvpHost pvp;

    public async Task StartPvpHost(int liveId, bool ranked, string hostName, JsonNode joined)
    {
        if (busy || (eng != null && !eng.Over)) { App.Toast("Finish your current battle first.", true); return; }
        var gs = App.GS;
        busy = true; App.Go("Battle"); App.Toast("Starting the PvP battle..."); Sync();
        try
        {
            await Api.LoadTypes();
            var foes = new List<Mon>();
            foreach (var n in joined["guestTeam"].AsArray()) foes.Add(await Api.FromServerMon(n));
            var mine = gs.Party.Where(p => p.CurHp > 0).Select(p => p.Clone()).ToList();
            foreach (var m in mine) m.Held = ""; // keep held items private to PvE
            if (mine.Count == 0 || foes.Count == 0) throw new Exception("A team is empty.");
            gym = null; trainerCoins = 0; noRewards = true;
            pvp = new PvpHost { Id = liveId, Ranked = ranked, HostName = hostName, GuestName = joined["guest"]?.ToString() ?? "Guest" }; _ = PvpPush.Start(liveId, gs);
            after = async (r, _) => await PvpFinished(r);
            var e = new Engine(mine, foes, true, $"{pvp.GuestName} (PvP)"); Begin(e);
            e.Say = s => { Log(s); pvp.Log.Add(s); };
            busy = false; Sync();
            await PvpPublish();
        }
        catch (Exception ex) { App.Toast("Could not start the PvP battle: " + ex.Message, true); try { await Api.Server("live_leave", new { id = liveId }, gs); } catch { } pvp = null; }
        busy = false; Sync();
    }

    /// <summary>Waits for the guest's move for this turn and loads it into the engine. False when the match ended.</summary>
    async Task<bool> PvpPrepare()
    {
        var gs = App.GS; DateTime t0 = DateTime.Now;
        who.Text = "Waiting for " + pvp.GuestName + "..."; Sync();
        while ((DateTime.Now - t0).TotalSeconds < 150)
        {
            JsonNode g = null;
            try { g = await Api.Server("live_get", new { id = pvp.Id }, gs); } catch { await Task.Delay(1500); continue; }
            if (g["status"]?.ToString() == "over") { await PvpEnd("host", "Your opponent left the battle. You win!"); return false; }
            var gm = g["guestMove"];
            if (gm != null && gm["turn"]?.GetValue<int>() == pvp.Turn)
            {
                var mv = gm["move"];
                string s = mv?.ToString() ?? "";
                if (s == "forfeit") { await PvpEnd("host", $"{pvp.GuestName} gave up. You win!"); return false; }
                if (s.StartsWith("s") && int.TryParse(s[1..], out var idx) && idx >= 0 && idx < eng.FoeTeam.Count && eng.FoeTeam[idx].CurHp > 0 && eng.FoeTeam[idx] != eng.Foe)
                { Log($"{pvp.GuestName} calls back {eng.Foe.Display}!"); pvp.Log.Add($"{pvp.GuestName} calls back {eng.Foe.Display}!"); eng.SwitchIn(eng.FoeTeam[idx], false); eng.FoeSkips = true; }
                else if (int.TryParse(s, out var k) && k >= 0 && k < eng.Foe.Moves.Count && eng.Foe.Moves[k].Pp > 0) eng.FoeForced = eng.Foe.Moves[k];
                else eng.FoeForced = null;
                who.Text = ""; return true;
            }
            await PvpPush.Wait(1200, 6000);
        }
        await PvpEnd("host", $"{pvp.GuestName} took too long. You win!");
        return false;
    }

    async Task PvpPublish()
    {
        if (pvp == null || eng == null) return;
        var gs = App.GS;
        string winner = eng.Over ? (eng.Result == "win" ? "host" : eng.Result == "lose" ? "guest" : "") : "";
        var st = PvpState.Build(eng, pvp.HostName, pvp.GuestName, pvp.Turn, eng.Over, winner, pvp.Log);
        try { await Api.Server("live_state", new { id = pvp.Id, turn = pvp.Turn, state = st }, gs); }
        catch (Exception ex) { App.Toast("Could not send the battle state: " + ex.Message, true); }
        pvp.Log.Clear();
    }

    /// <summary>Called after each resolved turn.</summary>
    async Task PvpAfterTurn() { if (pvp == null) return; pvp.Turn++; await PvpPublish(); }

    async Task PvpEnd(string winner, string message)
    {
        PvpPush.Stop();
        if (pvp == null) return;
        var p = pvp; pvp = null;
        eng.Result = winner == "host" ? "win" : "lose"; eng.Over = true;
        try { var st = PvpState.Build(eng, p.HostName, p.GuestName, p.Turn + 1, true, winner, p.Log); await Api.Server("live_state", new { id = p.Id, turn = p.Turn + 1, state = st }, App.GS); } catch { }
        after = null; noRewards = false; eng.Finish(); SaveReplay(winner == "host" ? "won" : "lost");
        if (winner == "host") Sound.Play("win");
        App.Toast(message); Dlg.Info(App, "PvP finished", message + (p.Ranked ? "\nThis was a ranked battle. Your server updates the ratings." : ""));
        App.Go("Online");
        busy = false; Sync();
    }

    async Task PvpFinished(string r)
    {
        if (pvp == null) return;
        var p = pvp; pvp = null;
        string winner = r == "win" ? "host" : "guest";
        try { var st = PvpState.Build(eng, p.HostName, p.GuestName, p.Turn + 1, true, winner, p.Log); await Api.Server("live_state", new { id = p.Id, turn = p.Turn + 1, state = st }, App.GS); } catch { }
        SaveReplay(winner == "host" ? "won" : "lost"); Sound.Play(winner == "host" ? "win" : "faint");
        Dlg.Info(App, "PvP finished", winner == "host" ? $"You beat {p.GuestName}!" : $"{p.GuestName} won this time.");
        App.Go("Online");
    }

    async Task PvpForfeit()
    {
        if (pvp == null) return;
        if (!Dlg.Yes(App, "Forfeit", "Give up this PvP battle?")) return;
        await PvpEnd("guest", "You gave up the battle.");
    }
}

/// <summary>The guest's side of a PvP battle: shows the host's state and sends moves.</summary>
public class PvpPage : Page
{
    readonly Arena arena = new() { Left = 0, Top = 0, Width = 960, Height = 300 };
    readonly LogList log = new() { Left = 0, Top = 310, Width = 400, Height = 280 };
    readonly Btn[] mv = new Btn[4];
    readonly Btn bSwitch = UI.B("Switch", () => { }, false, 125), bForfeit = UI.B("Forfeit", () => { }, false, 125);
    readonly Lbl status = new("", T.Bold, T.Accent) { Left = 416, Top = 440 };
    readonly System.Windows.Forms.Timer timer = new() { Interval = 1200 };
    int id = -1, lastTurn = -1; bool sent, busy, ended; JsonNode state; string hostName = "Host";
    int lastFoe = -1, lastMe = -1;

    public PvpPage()
    {
        for (int i = 0; i < 4; i++)
        {
            int k = i; var b = new Btn { Width = 260, Height = 52, Left = 416 + (i % 2) * 270, Top = 310 + (i / 2) * 60, Enabled = false, Text = "-" };
            b.Click += async (_, _) => await Send(k.ToString()); mv[i] = b; Controls.Add(b);
        }
        bSwitch.Left = 416; bSwitch.Top = 436 + 30; bForfeit.Left = 549; bForfeit.Top = 436 + 30; status.Top = 500;
        bSwitch.Click += async (_, _) => await Switch(); bForfeit.Click += async (_, _) => await Forfeit();
        Controls.AddRange(new Control[] { arena, log, bSwitch, bForfeit, status });
        timer.Tick += async (_, _) => await Poll(); PvpPush.Tick += () => { try { BeginInvoke(new Action(async () => { if (id >= 0 && !ended) await Poll(); })); } catch { } };
        Resize += (_, _) => arena.Width = Math.Max(600, ClientSize.Width - 6);
    }

    public void Begin(int liveId, string host)
    {
        id = liveId; hostName = host; lastTurn = -1; sent = false; ended = false; state = null; log.Items.Clear(); lastFoe = lastMe = -1;
        arena.Foe = arena.Me = null; status.Text = "Waiting for the host to start..."; timer.Start(); _ = PvpPush.Start(liveId, App.GS); Sync();
    }
    public override void OnShow() { arena.Width = Math.Max(600, ClientSize.Width - 6); Sync(); }

    void Sync()
    {
        bool can = state != null && !ended && !sent && !busy && !(state["over"]?.GetValue<bool>() ?? false);
        var me = MyEntry();
        for (int i = 0; i < 4; i++)
        {
            var m = me != null && i < me["m"].AsArray().Count ? me["m"][i] : null;
            mv[i].Text = m == null ? "-" : $"{m["n"]}   ({Api.Cap(m["ty"].ToString())} {m["pw"]})   PP {m["pp"]}/{m["mx"]}";
            mv[i].Tint = m == null ? null : T.TypeColor(m["ty"].ToString());
            mv[i].Enabled = can && m != null && m["pp"].GetValue<int>() > 0;
        }
        bSwitch.Enabled = can; bForfeit.Enabled = !ended && state != null;
    }
    JsonNode MyEntry() { if (state == null) return null; var g = state["guest"]; int a = g["active"].GetValue<int>(); return a >= 0 ? g["team"][a] : null; }

    async Task Poll()
    {
        timer.Interval = PvpPush.Connected ? 6000 : 1200;
        if (busy || ended || id < 0) return;
        busy = true;
        try
        {
            var g = await Api.Server("live_get", new { id }, App.GS);
            var st = g["state"];
            if (st == null || st.GetValueKind() == System.Text.Json.JsonValueKind.Null)
            {
                if (g["status"]?.ToString() == "over") { Finish("The host left before the battle began."); return; }
                status.Text = "Waiting for the host to start...";
            }
            else if (st["v"]?.ToString() != PvpState.Tag) { status.Text = "This battle is hosted by a different game version. Leave it."; Finish("That battle was started by a different game (not this app), so it can't be shown here."); return; }
            else if (st["turn"].GetValue<int>() != lastTurn)
            {
                state = st; lastTurn = st["turn"].GetValue<int>(); sent = false;
                foreach (var l in st["log"].AsArray()) { log.Items.Add(l.ToString()); }
                log.TopIndex = Math.Max(0, log.Items.Count - log.Height / log.ItemHeight);
                await Render();
                if (st["over"].GetValue<bool>()) { string w = st["winner"]?.ToString(); Finish(w == "guest" ? "You won the battle!" : w == "host" ? $"{hostName} won this time." : "The battle ended."); if (w == "guest") Sound.Play("win"); else Sound.Play("faint"); return; }
                status.Text = "Your move!"; Sound.Play("click");
            }
        }
        catch (Exception ex) { status.Text = "Connection problem: " + ex.Message; }
        finally { busy = false; Sync(); }
    }

    async Task Render()
    {
        var h = state["host"]; var g = state["guest"];
        var foe = PvpState.ToMon(h["team"][h["active"].GetValue<int>()]);
        var me = PvpState.ToMon(g["team"][g["active"].GetValue<int>()]);
        arena.Foe = foe; arena.Me = me; arena.Weather = state["weather"]?.ToString() ?? "clear"; arena.Title = $"{hostName} (host)";
        int kf = foe.Id * 2 + (foe.Shiny ? 1 : 0), km = me.Id * 2 + (me.Shiny ? 1 : 0);
        if (kf != lastFoe) { lastFoe = kf; arena.FoeImg = await Api.BattleSprite(foe, false); }
        if (km != lastMe) { lastMe = km; arena.MeImg = await Api.BattleSprite(me, true); }
        arena.Invalidate();
    }

    async Task Send(string move)
    {
        if (sent || ended) return;
        sent = true; Sync(); status.Text = "Waiting for " + hostName + "...";
        try { await Api.Server("live_move", new { id, turn = lastTurn, move = int.TryParse(move, out var n) ? n : (object)move }, App.GS); }
        catch (Exception ex) { sent = false; status.Text = ex.Message; Sync(); }
    }

    async Task Switch()
    {
        var g = state["guest"]; int act = g["active"].GetValue<int>();
        var opts = g["team"].AsArray().Select((t, i) => (t, i)).Where(x => x.i != act && x.t["hp"].GetValue<int>() > 0).Select(x => new SwitchOpt(x.i, $"{x.t["nm"]} Lv{x.t["l"]}   HP {x.t["hp"]}/{x.t["mx"]}")).ToList();
        if (opts.Count == 0) { App.Toast("No other healthy Pokemon.", true); return; }
        var pick = Dlg.Pick(App, "Switch", "Switch to:", opts, o => o.Text); if (pick == null) return;
        await Send("s" + pick.Idx);
    }

    async Task Forfeit()
    {
        if (!Dlg.Yes(App, "Forfeit", "Give up this battle?")) return;
        try { await Api.Server("live_move", new { id, turn = lastTurn < 0 ? 0 : lastTurn, move = "forfeit" }, App.GS); } catch { }
        Finish("You gave up the battle.");
    }

    void Finish(string message)
    {
        if (ended) return; ended = true; timer.Stop(); PvpPush.Stop(); status.Text = message; App.Toast(message); Sync();
        Dlg.Info(App, "PvP finished", message); App.Go("Online");
    }
}

public record SwitchOpt(int Idx, string Text);

/// <summary>Push messages from the Node server over a WebSocket, so PvP does not have to poll every second.
/// It is only a nudge: the battle still lives on the server. With the PHP server (or if the socket drops) the game polls as before.</summary>
public static class PvpPush
{
    static System.Net.WebSockets.ClientWebSocket ws; static CancellationTokenSource cts; static readonly SemaphoreSlim sig = new(0, 100);
    public static event Action Tick;
    public static bool Connected => ws != null && ws.State == System.Net.WebSockets.WebSocketState.Open;
    public static void Stop() { try { cts?.Cancel(); ws?.Dispose(); } catch { } ws = null; cts = null; }
    public static async Task Start(int liveId, GameState gs)
    {
        Stop();
        if (gs?.Online == null || Api.BaseUrl == Api.ServerBase || !Api.BaseUrl.StartsWith("https://")) return;
        var my = cts = new CancellationTokenSource(); var sock = ws = new System.Net.WebSockets.ClientWebSocket();
        try
        {
            var uri = new Uri("wss://" + new Uri(Api.BaseUrl).Authority + "/ws");
            using (var t = CancellationTokenSource.CreateLinkedTokenSource(my.Token)) { t.CancelAfter(5000); await sock.ConnectAsync(uri, t.Token); }
            var hello = System.Text.Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(new { t = "sub", id = liveId, pid = gs.Online.Pid, sec = gs.Online.Sec }));
            await sock.SendAsync(hello, System.Net.WebSockets.WebSocketMessageType.Text, true, my.Token);
            _ = Task.Run(async () =>
            {
                var buf = new byte[1024];
                try
                {
                    while (sock.State == System.Net.WebSockets.WebSocketState.Open && !my.IsCancellationRequested)
                    {
                        var r = await sock.ReceiveAsync(buf, my.Token); if (r.MessageType == System.Net.WebSockets.WebSocketMessageType.Close) break;
                        if (System.Text.Encoding.UTF8.GetString(buf, 0, r.Count).Contains("\"tick\"")) { try { sig.Release(); } catch { } Tick?.Invoke(); }
                    }
                }
                catch { }
            });
        }
        catch { Stop(); }
    }
    /// <summary>Waits for a push or the fallback time. Without a socket it just waits the short time.</summary>
    public static async Task Wait(int fastMs, int slowMs)
    {
        if (!Connected) { await Task.Delay(fastMs); return; }
        await sig.WaitAsync(slowMs);
    }
}
