namespace PokemonNative;

public record Ribbon(string Id, string Name, string Desc, Func<GameState, bool> Test);
public record OutfitDef(string Id, string Name, Color Hat, Color Shirt, Color Pants, string Unlock, Func<GameState, bool> Test);

public static class TrainerData
{
    static bool Champ(GameState g) => g.Champions.Count > 0;
    public static readonly Ribbon[] Ribbons =
    {
        new("badge1", "First Badge", "Win your first gym badge.", g => g.Badges.Count >= 1),
        new("badge8", "Eight Badges", "Win 8 badges.", g => g.Badges.Count >= 8),
        new("badge16", "Sixteen Badges", "Win 16 badges.", g => g.Badges.Count >= 16), new("badge32", "Thirty-two Badges", "Win 32 badges.", g => g.Badges.Count >= 32),
        new("badge24", "Badge Master", "Win every badge in the game.", g => g.Badges.Count >= Gyms.All.Length),
        new("champ-alola", "Alola Champion", "Beat the Alola League.", g => g.Champions.Contains("alola")),
        new("champ-galar", "Galar Champion", "Beat the Galar League.", g => g.Champions.Contains("galar")),
        new("rival1", "Rival Beaten", "Beat a rival's last battle.", g => StoryData.Regions.Any(r => g.StoryDone.Contains("rival" + r + "4"))),
        new("champ-kanto", "Kanto Champion", "Beat the Kanto League.", g => g.Champions.Contains("kanto")),
        new("champ-johto", "Johto Champion", "Beat the Johto League.", g => g.Champions.Contains("johto")),
        new("champ-hoenn", "Hoenn Champion", "Beat the Hoenn League.", g => g.Champions.Contains("hoenn")),
        new("dex100", "Dex 100", "Catch 100 kinds of Pokemon.", g => g.Caught.Count >= 100),
        new("dex250", "Dex 250", "Catch 250 kinds of Pokemon.", g => g.Caught.Count >= 250),
        new("dex500", "Dex 500", "Catch 500 kinds of Pokemon.", g => g.Caught.Count >= 500),
        new("shiny", "Shiny Finder", "Own a shiny Pokemon.", g => g.Party.Concat(g.Box).Any(m => m.Shiny)),
        new("wins100", "Seasoned", "Win 100 battles.", g => g.Wins + g.TrainerWins >= 100),
        new("hatch5", "Egg Keeper", "Hatch 5 Eggs.", g => g.Hatched >= 5),
        new("friend", "Best Friends", "Max a Pokemon's friendship.", g => g.Party.Concat(g.Box).Any(m => m.Friendship >= 255)),
        new("gold", "Frontier Gold", "Earn any Gold Symbol.", g => g.Symbols.Any(s => s.EndsWith("gold"))),
        new("silver", "Frontier Silver", "Earn any Silver Symbol.", g => g.Symbols.Any(s => s.EndsWith("silver"))),
        new("story1", "Villain Buster", "Finish one villain team story.", g => StoryData.Regions.Any(r => g.StoryDone.Contains(r + "4"))),
        new("story4", "Peacekeeper", "Finish 4 villain team stories.", g => StoryData.Regions.Count(r => g.StoryDone.Contains(r + "4")) >= 4),
        new("nuz", "Nuzlocke Survivor", "Win a League with Nuzlocke mode on.", g => g.NuzlockeWins > 0),
        new("rich", "Big Spender", "Hold 100,000 coins.", g => g.Coins >= 100000),
    };
    static readonly OutfitDef[] Core =
    {
        new("rookie", "Rookie", Color.FromArgb(220, 60, 60), Color.FromArgb(70, 110, 200), Color.FromArgb(60, 60, 80), "Always yours.", g => true),
        new("challenger", "Gym Challenger", Color.FromArgb(60, 160, 90), Color.FromArgb(250, 200, 60), Color.FromArgb(50, 50, 70), "Win a badge.", g => g.Badges.Count >= 1),
        new("ace", "Ace Trainer", Color.FromArgb(40, 40, 60), Color.FromArgb(220, 220, 240), Color.FromArgb(40, 40, 60), "Win 8 badges.", g => g.Badges.Count >= 8),
        new("champion", "Champion Cape", Color.FromArgb(200, 60, 60), Color.FromArgb(240, 240, 255), Color.FromArgb(60, 60, 150), "Become a League Champion.", g => g.Champions.Count > 0),
        new("explorer", "Explorer", Color.FromArgb(150, 110, 60), Color.FromArgb(90, 140, 80), Color.FromArgb(110, 90, 60), "Catch 100 kinds.", g => g.Caught.Count >= 100),
        new("breeder", "Breeder", Color.FromArgb(255, 180, 200), Color.FromArgb(255, 245, 230), Color.FromArgb(120, 150, 200), "Hatch 5 Eggs.", g => g.Hatched >= 5),
        new("frontier", "Frontier Hero", Color.FromArgb(255, 200, 40), Color.FromArgb(30, 30, 40), Color.FromArgb(120, 20, 20), "Earn a Gold Symbol.", g => g.Symbols.Any(s => s.EndsWith("gold"))),
        new("buster", "Villain Buster", Color.FromArgb(90, 40, 140), Color.FromArgb(60, 60, 70), Color.FromArgb(30, 30, 40), "Finish a villain story.", g => StoryData.Regions.Any(r => g.StoryDone.Contains(r + "4"))),
        new("tycoon", "Tycoon", Color.FromArgb(30, 30, 30), Color.FromArgb(200, 170, 60), Color.FromArgb(30, 30, 30), "Hold 100,000 coins.", g => g.Coins >= 100000),
    };
    public static readonly OutfitDef[] Outfits = Core.Concat(SeasonData.OutfitDefs()).ToArray();
    public static string TitleFor(GameState g) => string.IsNullOrEmpty(g.Title) ? "" : g.Title;
}

public static class Avatar
{
    public static void Draw(Graphics g, Rectangle r, string outfitId)
    {
        var o = TrainerData.Outfits.FirstOrDefault(x => x.Id == outfitId) ?? TrainerData.Outfits[0]; T.Smooth(g);
        int cx = r.X + r.Width / 2; float u = r.Height / 120f;
        using var skin = new SolidBrush(Color.FromArgb(240, 200, 160)); using var hat = new SolidBrush(o.Hat); using var shirt = new SolidBrush(o.Shirt); using var pants = new SolidBrush(o.Pants); using var dark = new SolidBrush(Color.FromArgb(30, 30, 40));
        g.FillRectangle(pants, cx - 20 * u, r.Y + 78 * u, 18 * u, 38 * u); g.FillRectangle(pants, cx + 2 * u, r.Y + 78 * u, 18 * u, 38 * u);
        g.FillRectangle(dark, cx - 22 * u, r.Y + 110 * u, 22 * u, 8 * u); g.FillRectangle(dark, cx, r.Y + 110 * u, 22 * u, 8 * u);
        g.FillRectangle(shirt, cx - 26 * u, r.Y + 42 * u, 52 * u, 40 * u);
        g.FillRectangle(shirt, cx - 38 * u, r.Y + 44 * u, 12 * u, 34 * u); g.FillRectangle(shirt, cx + 26 * u, r.Y + 44 * u, 12 * u, 34 * u);
        g.FillEllipse(skin, cx - 38 * u, r.Y + 74 * u, 12 * u, 12 * u); g.FillEllipse(skin, cx + 26 * u, r.Y + 74 * u, 12 * u, 12 * u);
        g.FillEllipse(skin, cx - 20 * u, r.Y + 8 * u, 40 * u, 40 * u);
        g.FillPie(hat, cx - 22 * u, r.Y + 2 * u, 44 * u, 40 * u, 180, 180); g.FillRectangle(hat, cx - 26 * u, r.Y + 22 * u, 52 * u, 6 * u);
        g.FillEllipse(dark, cx - 11 * u, r.Y + 28 * u, 5 * u, 5 * u); g.FillEllipse(dark, cx + 6 * u, r.Y + 28 * u, 5 * u, 5 * u);
        using var pen = new Pen(Color.FromArgb(160, 80, 60), Math.Max(1.5f, u * 1.5f)); g.DrawArc(pen, cx - 6 * u, r.Y + 32 * u, 12 * u, 8 * u, 20, 140);
    }
}

public partial class MainForm
{
    public void CheckRibbons()
    {
        var gs = GS; if (gs == null) return;
        foreach (var r in TrainerData.Ribbons)
            if (!gs.Ribbons.Contains(r.Id) && r.Test(gs)) { gs.Ribbons.Add(r.Id); Toast($"New ribbon: {r.Name}!"); Sound.Play("badge"); }
    }
}

public class AvatarBox : Control
{
    public string Outfit = "rookie";
    public AvatarBox() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(Parent?.BackColor ?? T.Card); Avatar.Draw(e.Graphics, new Rectangle(0, 0, Width, Height), Outfit); }
}

public class TrainerPage : Page
{
    readonly Card left = new() { Left = 0, Top = 56, Width = 300, Height = 540 };
    readonly AvatarBox av = new() { Left = 60, Top = 16, Width = 180, Height = 220 };
    readonly Lbl name = new("", T.Big) { Left = 14, Top = 246 }, title = new("", T.Body, T.Accent) { Left = 14, Top = 278 }, outfit = new("", T.Body, T.Muted) { Left = 14, Top = 304 };
    readonly DarkList ribbons = new() { Left = 320, Top = 96, Width = 640, Height = 500, ItemHeight = 30 };
    readonly Lbl count = new("", T.Body, T.Muted) { Left = 320, Top = 62 };

    public TrainerPage()
    {
        var h = UI.H("Trainer: outfit, title and ribbons"); h.Left = 0; h.Top = 0;
        left.Controls.AddRange(new Control[] { av, name, title, outfit });
        Btn A(string t, int y, Action a, bool acc = false) { var b = new Btn { Text = t, Left = 14, Top = y, Width = 270, Height = 38, Accent = acc }; b.Click += (_, _) => a(); left.Controls.Add(b); return b; }
        A("Change outfit", 350, ChangeOutfit, true); A("Change title", 396, ChangeTitle);
        A("Trainer card (share)", 442, () => { using var f = new TrainerCardForm(App.GS); f.ShowDialog(App); });
        Controls.AddRange(new Control[] { h, left, count, ribbons });
    }
    public override void OnShow() => Redraw();
    public override void Redraw()
    {
        var gs = App.GS; if (gs == null) return;
        av.Outfit = gs.Outfit; av.Invalidate(); name.Text = gs.Trainer; title.Text = string.IsNullOrEmpty(gs.Title) ? "No title yet" : gs.Title;
        outfit.Text = "Outfit: " + (TrainerData.Outfits.FirstOrDefault(o => o.Id == gs.Outfit)?.Name ?? "Rookie");
        ribbons.Items.Clear();
        foreach (var r in TrainerData.Ribbons) ribbons.Items.Add((gs.Ribbons.Contains(r.Id) ? "[earned]   " : "[locked]   ") + r.Name + "   -   " + r.Desc);
        count.Text = $"Ribbons: {gs.Ribbons.Count} of {TrainerData.Ribbons.Length}";
    }
    void ChangeOutfit()
    {
        var gs = App.GS;
        var pick = Dlg.Pick(App, "Outfit", "Choose your outfit:", TrainerData.Outfits, o => o.Test(gs) ? o.Name : $"{o.Name}   (locked: {o.Unlock})"); if (pick == null) return;
        if (!pick.Test(gs)) { App.Toast("Locked: " + pick.Unlock, true); return; }
        gs.Outfit = pick.Id; App.Save(); Redraw();
    }
    void ChangeTitle()
    {
        var gs = App.GS; var opts = new List<string> { "(no title)" };
        foreach (var r in TrainerData.Ribbons.Where(r => gs.Ribbons.Contains(r.Id))) opts.Add(r.Name);
        foreach (var c in gs.Champions) opts.Add(Api.Cap(c) + " Champion");
        var pick = Dlg.Pick(App, "Title", "Your title on the trainer card:", opts.Distinct().ToList(), x => x); if (pick == null) return;
        gs.Title = pick == "(no title)" ? "" : pick; App.Save(); Redraw();
    }
}

