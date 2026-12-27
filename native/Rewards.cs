using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace PokemonNative;

public class ChallengeState { public string Id { get; set; } public int Progress { get; set; } public bool Claimed { get; set; } }

public record ChallengeDef(string Id, string Title, string Event, int Target, int Coins, string Item, int ItemN, int Bp);

public static class Challenges
{
    public static readonly ChallengeDef[] All =
    {
        new("win", "Win battles", "win", 12, 800, null, 0, 0),
        new("catch", "Catch Pokemon", "catch", 5, 0, "greatball", 3, 0),
        new("trainer", "Beat trainers", "trainer", 3, 600, "superpotion", 3, 0),
        new("hatch", "Hatch an Egg", "hatch", 1, 0, "rarecandy", 1, 0),
        new("evolve", "Evolve a Pokemon", "evolve", 1, 1000, null, 0, 0),
        new("frontier", "Clear Frontier rounds", "frontier", 3, 0, null, 0, 6),
        new("gym", "Beat a Gym Leader", "gym", 1, 0, "ultraball", 3, 0),
        new("raid", "Fight a raid boss", "raid", 1, 700, null, 0, 0),
    };
    public static ChallengeDef Get(string id) => All.First(c => c.Id == id);
    public static string WeekId(DateTime d) { var cal = System.Globalization.CultureInfo.InvariantCulture.Calendar; int w = cal.GetWeekOfYear(d, System.Globalization.CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday); return $"{d.Year}-W{w:00}"; }
    public static string Reward(ChallengeDef c) => string.Join(" + ", new[] { c.Coins > 0 ? $"{c.Coins} coins" : null, c.Item != null ? $"{c.ItemN} x {Items.Get(c.Item).Name}" : null, c.Bp > 0 ? $"{c.Bp} BP" : null }.Where(x => x != null));
}

public partial class MainForm
{
    public void EnsureWeek()
    {
        var gs = GS; if (gs == null) return;
        var wk = Challenges.WeekId(DateTime.Now); if (gs.WeekCountId != wk) { gs.WeekCountId = wk; gs.WeekCounts = new(); }
        if (gs.ChallengeWeek == wk && gs.ChallengeList.Count == 5) return;
        var seed = wk.GetHashCode() ^ 0x5bd1e995; var rnd = new Random(seed);
        gs.ChallengeWeek = wk; gs.ChallengeBonusClaimed = false;
        gs.ChallengeList = Challenges.All.OrderBy(_ => rnd.Next()).Take(5).Select(c => new ChallengeState { Id = c.Id }).ToList();
        Save();
    }

    /// <summary>Counts an event toward this week's challenges.</summary>
    public void Track(string ev, int n = 1)
    {
        var gs = GS; if (gs == null) return; EnsureWeek(); gs.WeekCounts[ev] = (gs.WeekCounts.TryGetValue(ev, out var wc) ? wc : 0) + n;
        foreach (var cs in gs.ChallengeList)
        {
            var d = Challenges.Get(cs.Id); if (d.Event != ev || cs.Claimed || cs.Progress >= d.Target) continue;
            cs.Progress = Math.Min(d.Target, cs.Progress + n);
            if (cs.Progress >= d.Target) { Toast($"Weekly challenge done: {d.Title}! Claim it on the Rewards page."); Sound.Play("level"); }
        }
    }

    public bool DailyReady => GS != null && GS.LastLoginClaim != DateTime.Now.ToString("yyyy-MM-dd");
}

public class RewardsPage : Page
{
    readonly Card daily = new() { Left = 0, Top = 56, Width = 940, Height = 120 };
    readonly Card weekly = new() { Left = 0, Top = 190, Width = 940, Height = 430 };

    public RewardsPage()
    {
        var h = UI.H("Rewards"); h.Left = 0; h.Top = 0;
        Controls.AddRange(new Control[] { h, daily, weekly });
    }
    public override void OnShow() { App.EnsureWeek(); Redraw(); }

    static (string text, int coins, string item, int n) DayReward(int day) => day switch
    {
        1 => ("200 coins", 200, null, 0), 2 => ("300 coins", 300, null, 0), 3 => ("3 Great Balls", 0, "greatball", 3), 4 => ("500 coins", 500, null, 0),
        5 => ("3 Super Potions", 0, "superpotion", 3), 6 => ("800 coins", 800, null, 0), _ => ("Rare Candy + 1000 coins", 1000, "rarecandy", 1),
    };

    public override void Redraw()
    {
        var gs = App.GS; if (gs == null) return;
        daily.Controls.Clear();
        string today = DateTime.Now.ToString("yyyy-MM-dd"), yesterday = DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd");
        int streak = gs.LastLoginClaim == today || gs.LastLoginClaim == yesterday ? gs.LoginStreak : 0;
        bool ready = gs.LastLoginClaim != today; int nextDay = ((streak) % 7) + 1;
        daily.Controls.Add(new Lbl("Daily login reward", T.Big) { Left = 16, Top = 10 });
        daily.Controls.Add(new Lbl($"Streak: {streak} day{(streak == 1 ? "" : "s")}.   " + (ready ? $"Today's reward (day {nextDay} of 7): {DayReward(nextDay).text}" : "Come back tomorrow for the next one."), T.Body, T.Muted) { Left = 16, Top = 44 });
        for (int d = 1; d <= 7; d++)
        {
            int filled = streak > 0 ? (ready ? streak % 7 : (streak - 1) % 7 + 1) : 0;
            var c = new Chip("Day " + d, d == nextDay && ready ? T.Accent : d <= filled ? T.Green : T.Border) { Left = 16 + (d - 1) * 80, Top = 80, Fore = d == nextDay && ready ? Color.Black : Color.White };
            daily.Controls.Add(c);
        }
        var claim = new Btn { Text = ready ? "Claim today's reward" : "Claimed today", Accent = ready, Enabled = ready, Left = 700, Top = 60, Width = 220, Height = 44 };
        claim.Click += (_, _) =>
        {
            var r = DayReward(nextDay);
            gs.LoginStreak = gs.LastLoginClaim == yesterday ? gs.LoginStreak + 1 : 1; gs.LastLoginClaim = today;
            nextDay = ((gs.LoginStreak - 1) % 7) + 1; r = DayReward(nextDay);
            gs.Coins += r.coins; if (r.item != null) gs.Add(r.item, r.n);
            Sound.Play("badge"); App.Save(); App.UpdateHeader(); App.Toast($"Daily reward claimed: {r.text}"); Redraw();
        };
        daily.Controls.Add(claim);

        weekly.Controls.Clear();
        weekly.Controls.Add(new Lbl("Weekly challenges", T.Big) { Left = 16, Top = 10 });
        weekly.Controls.Add(new Lbl($"Week {gs.ChallengeWeek}. They reset every Monday. Finish all 5 for a bonus.", T.Body, T.Muted) { Left = 16, Top = 44 });
        int y = 78;
        foreach (var cs in gs.ChallengeList)
        {
            var d = Challenges.Get(cs.Id); bool done = cs.Progress >= d.Target;
            weekly.Controls.Add(new Lbl(d.Title, T.Bold) { Left = 16, Top = y + 6 });
            weekly.Controls.Add(new Lbl("Prize: " + Challenges.Reward(d), T.Small, T.Muted) { Left = 16, Top = y + 28 });
            weekly.Controls.Add(new Bar { Left = 330, Top = y + 12, Width = 380, Height = 18, Max = d.Target, Value = cs.Progress, Fixed = done ? T.Green : T.Blue, Text = $"{cs.Progress}/{d.Target}" });
            var b = new Btn { Text = cs.Claimed ? "Claimed" : done ? "Claim" : "In progress", Accent = done && !cs.Claimed, Enabled = done && !cs.Claimed, Left = 740, Top = y + 4, Width = 170, Height = 36 };
            var csl = cs; b.Click += (_, _) => { csl.Claimed = true; gs.Coins += d.Coins; if (d.Item != null) gs.Add(d.Item, d.ItemN); gs.BP += d.Bp; Sound.Play("badge"); App.Save(); App.UpdateHeader(); App.Toast("Prize claimed: " + Challenges.Reward(d)); Redraw(); };
            weekly.Controls.Add(b); y += 56;
        }
        bool all = gs.ChallengeList.All(c => c.Claimed);
        weekly.Controls.Add(new Lbl("Bonus for all 5: 3000 coins + 2 Rare Candies", T.Bold, T.Accent) { Left = 16, Top = y + 10 });
        var bb = new Btn { Text = gs.ChallengeBonusClaimed ? "Claimed" : all ? "Claim bonus" : "Finish all 5", Accent = all && !gs.ChallengeBonusClaimed, Enabled = all && !gs.ChallengeBonusClaimed, Left = 740, Top = y + 4, Width = 170, Height = 36 };
        bb.Click += (_, _) => { gs.ChallengeBonusClaimed = true; gs.Coins += 3000; gs.Add("rarecandy", 2); Sound.Play("win"); App.Save(); App.UpdateHeader(); App.Toast("Bonus claimed!"); Redraw(); };
        weekly.Controls.Add(bb);
    }
}

/// <summary>A picture of your trainer card that you can copy or save and share.</summary>
public class TrainerCardForm : Form
{
    readonly GameState gs; readonly PictureBox pic = new() { Left = 16, Top = 16, Width = 640, Height = 360, SizeMode = PictureBoxSizeMode.Zoom };
    readonly Dictionary<int, Image> sprites = new(); int palette;
    static readonly (Color a, Color b)[] Palettes = { (Color.FromArgb(28, 44, 82), Color.FromArgb(255, 153, 0)), (Color.FromArgb(70, 20, 30), Color.FromArgb(255, 92, 92)), (Color.FromArgb(14, 60, 50), Color.FromArgb(61, 220, 132)), (Color.FromArgb(40, 30, 90), Color.FromArgb(160, 130, 255)) };
    Bitmap bmp;

    public TrainerCardForm(GameState g)
    {
        gs = g; Text = "Trainer card"; Width = 700; Height = 490; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        BackColor = T.Bg; ForeColor = T.Text; Font = T.Body; KeyPreview = true; HandleCreated += (_, _) => T.DarkTitleBar(this);
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        Controls.Add(pic);
        Btn B(string t, int x, Action a, bool acc = false) { var b = new Btn { Text = t, Left = x, Top = 394, Width = 150, Height = 38, Accent = acc }; b.Click += (_, _) => a(); Controls.Add(b); return b; }
        B("Copy picture", 16, () => { if (bmp != null) { Clipboard.SetImage(bmp); Sound.Play("buy"); } }, true);
        B("Save as PNG...", 176, Save); B("Change color", 336, () => { palette = (palette + 1) % Palettes.Length; Draw(); });
        var cl = new Btn { Text = "Close", Left = 526, Top = 394, Width = 130, Height = 38 }; cl.Click += (_, _) => Close(); Controls.Add(cl);
        Shown += async (_, _) => { await Load(); Draw(); };
        Draw();
    }

    async Task Load()
    {
        foreach (var m in gs.Party.Take(6)) { try { sprites[m.Id * 2 + (m.Shiny ? 1 : 0)] = await Api.Sprite(m); } catch { } }
    }

    void Save()
    {
        if (bmp == null) return;
        using var d = new SaveFileDialog { Filter = "PNG picture (*.png)|*.png", FileName = $"trainer-card-{gs.Trainer}.png" };
        if (d.ShowDialog(this) == DialogResult.OK) { bmp.Save(d.FileName, ImageFormat.Png); }
    }

    void Draw()
    {
        bmp?.Dispose(); bmp = new Bitmap(960, 540);
        using var g = Graphics.FromImage(bmp); T.Smooth(g);
        var (a, b) = Palettes[palette]; var r = new Rectangle(0, 0, 959, 539);
        using (var lg = new LinearGradientBrush(r, a, Color.FromArgb(10, 14, 28), 60f)) g.FillRectangle(lg, r);
        using (var ob = new SolidBrush(b)) g.FillRectangle(ob, 0, 0, 960, 10);
        Art.Ball(g, new Rectangle(36, 34, 70, 70));
        using var big = T.F(30, FontStyle.Bold); using var mid = T.F(15, FontStyle.Bold); using var sm = T.F(12); using var tiny = T.F(10);
        g.DrawString("TRAINER CARD", mid, new SolidBrush(b), 124, 38); g.DrawString(gs.Trainer, big, Brushes.White, 122, 60); if (!string.IsNullOrEmpty(gs.Title)) g.DrawString(gs.Title, sm, new SolidBrush(b), 126, 104);
        Avatar.Draw(g, new Rectangle(820, 24, 110, 140), gs.Outfit); int rbn = gs.Ribbons.Count; g.DrawString($"{rbn} ribbons", sm, Brushes.White, 826, 170);
        int caught = gs.Caught.Count, shinies = gs.Party.Concat(gs.Box).Count(m => m.Shiny);
        var stats = new[] { ("Pokemon caught", $"{caught} / {Gyms.MaxId}"), ("Gym badges", $"{gs.Badges.Count} / {Gyms.All.Length}"), ("Frontier symbols", gs.Symbols.Count.ToString()), ("Battles won", (gs.Wins + gs.TrainerWins).ToString()), ("Shiny Pokemon", shinies.ToString()), ("Best Frontier streak", (gs.FrontierBest.Count == 0 ? 0 : gs.FrontierBest.Values.Max()).ToString()) };
        int y = 140; foreach (var (k, v) in stats) { g.DrawString(k, sm, new SolidBrush(Color.FromArgb(170, 190, 230)), 40, y); g.DrawString(v, mid, Brushes.White, 250, y - 3); y += 36; }
        // badges
        int gi = 0; foreach (var gym in Gyms.All) { bool has = gs.Badges.Contains(gym.Badge); using var bb = new SolidBrush(has ? T.TypeColor(gym.Type) : Color.FromArgb(50, 60, 90)); g.FillEllipse(bb, 40 + (gi % 20) * 21, 366 + (gi / 20) * 24, 17, 17); gi++; }
        // team
        g.DrawString("My team", mid, new SolidBrush(b), 480, 120);
        int tx = 480, ty = 150, i = 0;
        foreach (var m in gs.Party.Take(6))
        {
            var rect = new Rectangle(tx, ty, 130, 150); using (var p = T.Round(rect, 10)) { using var fb = new SolidBrush(Color.FromArgb(60, 255, 255, 255)); g.FillPath(fb, p); }
            if (sprites.TryGetValue(m.Id * 2 + (m.Shiny ? 1 : 0), out var im)) g.DrawImage(im, tx + 15, ty + 4, 100, 100);
            g.DrawString(m.Display, tiny, Brushes.White, tx + 8, ty + 108); g.DrawString($"Lv{m.Level}{(m.Shiny ? "  *shiny" : "")}", tiny, new SolidBrush(Color.FromArgb(190, 205, 235)), tx + 8, ty + 126);
            i++; tx += 140; if (i == 3) { tx = 480; ty += 160; }
        }
        g.DrawString(gs.Online?.FriendCode != null ? "Friend code: " + gs.Online.FriendCode : "Pokemon Battle", sm, Brushes.White, 40, 500);
        g.DrawString(DateTime.Now.ToString("MMM d, yyyy"), tiny, new SolidBrush(Color.FromArgb(150, 170, 210)), 840, 506);
        pic.Image = null; pic.Image = bmp;
    }
    protected override void Dispose(bool disposing) { if (disposing) bmp?.Dispose(); base.Dispose(disposing); }
}





