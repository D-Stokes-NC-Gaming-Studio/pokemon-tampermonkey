using System.Text.Json;
using System.Text.Json.Nodes;

namespace PokemonNative;

public class ReplayData
{
    public string Title { get; set; } = "";
    public string Result { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Now;
    public List<string> Lines { get; set; } = new();
    [System.Text.Json.Serialization.JsonIgnore] public string File { get; set; }
    public override string ToString() => $"{Date:MMM d HH:mm}   {Title}   [{Result}]   {Lines.Count} lines";
}

public static class ReplayStore
{
    static string Dir => Path.Combine(Api.DataDir, "replays");
    public static void Save(string title, string result, IEnumerable<string> lines)
    {
        try
        {
            var l = lines.Where(x => !string.IsNullOrWhiteSpace(x)).ToList(); if (l.Count < 2) return;
            Directory.CreateDirectory(Dir);
            var safe = new string(title.Where(c => char.IsLetterOrDigit(c) || c == ' ').ToArray()).Trim().Replace(' ', '-'); if (safe.Length > 30) safe = safe[..30];
            var f = Path.Combine(Dir, $"{DateTime.Now:yyyyMMdd-HHmmss}-{safe}.json");
            File.WriteAllText(f, JsonSerializer.Serialize(new ReplayData { Title = title, Result = result, Lines = l }));
            foreach (var old in new DirectoryInfo(Dir).GetFiles("*.json").OrderByDescending(x => x.Name).Skip(60)) { try { old.Delete(); } catch { } }
        }
        catch { }
    }
    public static List<ReplayData> List()
    {
        var res = new List<ReplayData>();
        if (!Directory.Exists(Dir)) return res;
        foreach (var f in new DirectoryInfo(Dir).GetFiles("*.json").OrderByDescending(x => x.Name))
        { try { var r = JsonSerializer.Deserialize<ReplayData>(File.ReadAllText(f.FullName)); r.File = f.FullName; res.Add(r); } catch { } }
        return res;
    }
    public static string Url(string id) => Api.ServerBase + "replay.php?id=" + id;
}

/// <summary>Plays a battle log back line by line.</summary>
public class PlaybackForm : Form
{
    readonly ReplayData r; readonly LogList log = new() { Left = 16, Top = 56, Width = 628, Height = 330 };
    readonly System.Windows.Forms.Timer tm = new();
    int pos; int speed = 1; bool playing = true; readonly Btn bPlay = new() { Text = "Pause", Left = 16, Top = 398, Width = 100 };
    public PlaybackForm(ReplayData data)
    {
        r = data; Text = "Replay: " + r.Title; Width = 680; Height = 500; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        BackColor = T.Bg; ForeColor = T.Text; Font = T.Body; KeyPreview = true; HandleCreated += (_, _) => T.DarkTitleBar(this);
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); else if (e.KeyCode == Keys.Space) Toggle(); };
        Controls.Add(new Lbl($"{r.Title}   [{r.Result}]   {r.Date:g}", T.Bold, T.Accent) { Left = 16, Top = 18 });
        Controls.Add(log);
        bPlay.Click += (_, _) => Toggle(); Controls.Add(bPlay);
        var step = new Btn { Text = "Step", Left = 124, Top = 398, Width = 80 }; step.Click += (_, _) => { playing = false; bPlay.Text = "Play"; Next(); }; Controls.Add(step);
        var rs = new Btn { Text = "Restart", Left = 212, Top = 398, Width = 90 }; rs.Click += (_, _) => { log.Items.Clear(); pos = 0; playing = true; bPlay.Text = "Pause"; }; Controls.Add(rs);
        var sp = new Btn { Text = "Speed 1x", Left = 310, Top = 398, Width = 110 }; sp.Click += (_, _) => { speed = speed == 1 ? 2 : speed == 2 ? 4 : 1; sp.Text = $"Speed {speed}x"; tm.Interval = 900 / speed; }; Controls.Add(sp);
        var cl = new Btn { Text = "Close", Accent = true, Left = 544, Top = 398, Width = 100 }; cl.Click += (_, _) => Close(); Controls.Add(cl);
        tm.Interval = 900; tm.Tick += (_, _) => { if (playing) Next(); }; tm.Start();
        FormClosed += (_, _) => tm.Dispose();
    }
    void Toggle() { playing = !playing; bPlay.Text = playing ? "Pause" : "Play"; }
    void Next()
    {
        if (pos >= r.Lines.Count) { playing = false; bPlay.Text = "Play"; return; }
        var line = r.Lines[pos++]; log.Items.Add(line); log.TopIndex = Math.Max(0, log.Items.Count - log.Height / log.ItemHeight);
        if (line.Contains("damage")) Sound.Play(line.Contains("critical") ? "crit" : "hit"); else if (line.Contains("fainted")) Sound.Play("faint"); else if (line.Contains("Gotcha")) Sound.Play("catch");
    }
}

public class ReplayForm : Form
{
    readonly MainForm app; readonly DarkList list = new() { Left = 16, Top = 52, Width = 548, Height = 300 }; List<ReplayData> items;
    public ReplayForm(MainForm owner)
    {
        app = owner; Text = "Battle replays"; Width = 600; Height = 470; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        BackColor = T.Bg; ForeColor = T.Text; Font = T.Body; KeyPreview = true; HandleCreated += (_, _) => T.DarkTitleBar(this);
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        Controls.Add(new Lbl("Your last 60 battles are saved here. Pick one to watch or share.", T.Body, T.Muted) { Left = 16, Top = 16 });
        Controls.Add(list);
        int x = 16;
        Btn B(string t, Action a, bool acc = false, int w = 100) { var b = new Btn { Text = t, Left = x, Top = 364, Width = w, Height = 34, Accent = acc }; b.Click += (_, _) => { try { a(); } catch (Exception ex) { app.Toast(ex.Message, true); } }; x += w + 6; Controls.Add(b); return b; }
        B("Watch", Watch, true, 84); B("Share online", async () => await Share(), false, 110); B("Copy text", () => { var r = Sel(); if (r != null) { Clipboard.SetText(string.Join("\r\n", r.Lines)); app.Toast("Copied."); } }, false, 96);
        B("Save file", Export, false, 90); B("Delete", Delete, false, 80);
        var open = new Btn { Text = "Open a shared replay by code...", Left = 16, Top = 406, Width = 260, Height = 34 }; open.Click += async (_, _) => await OpenShared(); Controls.Add(open);
        var close = new Btn { Text = "Close", Left = 464, Top = 406, Width = 100, Height = 34 }; close.Click += (_, _) => Close(); Controls.Add(close);
        list.DoubleClick += (_, _) => Watch();
        Reload();
    }
    void Reload() { items = ReplayStore.List(); list.Items.Clear(); foreach (var r in items) list.Items.Add(r.ToString()); if (items.Count > 0) list.SelectedIndex = 0; else list.Items.Add("No replays yet. Finish a battle and it appears here."); }
    ReplayData Sel() => list.SelectedIndex >= 0 && list.SelectedIndex < items.Count ? items[list.SelectedIndex] : null;
    void Watch() { var r = Sel(); if (r == null) return; using var f = new PlaybackForm(r); f.ShowDialog(this); }
    void Export()
    {
        var r = Sel(); if (r == null) return;
        using var d = new SaveFileDialog { Filter = "Text file (*.txt)|*.txt", FileName = $"battle-{r.Date:yyyyMMdd-HHmm}.txt" };
        if (d.ShowDialog(this) == DialogResult.OK) { File.WriteAllLines(d.FileName, new[] { r.Title + "  [" + r.Result + "]  " + r.Date }.Concat(r.Lines)); app.Toast("Saved " + d.FileName); }
    }
    void Delete() { var r = Sel(); if (r == null) return; if (Dlg.Yes(this, "Delete", "Delete this replay?")) { try { File.Delete(r.File); } catch { } Reload(); } }
    async Task Share()
    {
        var r = Sel(); if (r == null) return;
        var gs = app.GS; if (gs.Online == null) { app.Toast("Make an online account first (Online > Account).", true); return; }
        var lines = r.Lines.Select(x => x.Length > 190 ? x[..190] : x).Take(300).ToList();
        var j = await Api.Server("replay_share", new { title = r.Title.Length > 70 ? r.Title[..70] : r.Title, result = r.Result.Length > 18 ? r.Result[..18] : r.Result, lines }, gs);
        var id = j["id"].ToString(); var url = ReplayStore.Url(id); Clipboard.SetText(url);
        Dlg.Info(this, "Shared", $"Your replay is online.\n\nLink (copied): {url}\nCode: {id}\n\nAnyone can open the link in a browser. In this app they can use \"Open a shared replay by code\".");
    }
    async Task OpenShared()
    {
        var code = Dlg.Input(this, "Shared replay", "Replay code (10 letters) or link:", ""); if (string.IsNullOrWhiteSpace(code)) return;
        var m = System.Text.RegularExpressions.Regex.Match(code, @"[a-z0-9]{10}"); if (!m.Success) { app.Toast("That is not a replay code.", true); return; }
        var j = await Api.Server("replay_get", new { id = m.Value }, app.GS);
        var data = new ReplayData { Title = j["title"]?.ToString() ?? "Shared battle", Result = j["result"]?.ToString() ?? "", Lines = j["lines"].AsArray().Select(x => x.ToString()).ToList(), Date = DateTimeOffset.FromUnixTimeSeconds(j["created"]?.GetValue<long>() ?? 0).LocalDateTime };
        data.Title += "  (by " + j["owner"] + ")";
        using var f = new PlaybackForm(data); f.ShowDialog(this);
    }
}

public partial class BattlePage
{
    readonly List<string> replayLines = new();
    void SaveReplay(string result)
    {
        if (eng == null) return;
        string title = eng.Raid ? "Raid boss " + eng.Foe.Display : eng.Trainer ? eng.FoeTitle : "Wild " + eng.Foe.Display;
        ReplayStore.Save(title, result switch { "win" => "won", "lose" => "lost", "caught" => "caught", "ran" => "ran", "raid" => "raid", _ => result }, replayLines);
    }
}
