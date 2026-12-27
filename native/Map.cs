namespace PokemonNative;

/// <summary>A drawn world map. Click a region to pick it.</summary>
public class WorldMap : Control
{
    public record Node(string Name, float X, float Y);
    public static readonly Node[] Nodes =
    {
        new("unova", 0.00f, 0.05f), new("sinnoh", 0.45f, 0.00f), new("galar", 0.78f, 0.05f),
        new("kanto", 0.30f, 0.34f), new("johto", 0.06f, 0.40f), new("kalos", 0.62f, 0.38f), new("paldea", 0.90f, 0.40f),
        new("hoenn", 0.20f, 0.74f), new("alola", 0.55f, 0.76f),
    };
    static readonly (string a, string b)[] Links = { ("unova", "kanto"), ("sinnoh", "kanto"), ("johto", "kanto"), ("kanto", "kalos"), ("kanto", "hoenn"), ("johto", "hoenn"), ("kalos", "galar"), ("galar", "paldea"), ("kalos", "alola"), ("hoenn", "alola"), ("sinnoh", "galar"), ("kalos", "paldea") };
    public string Sel = "kanto"; public Action<string> Picked;
    public WorldMap() { DoubleBuffered = true; ResizeRedraw = true; BackColor = T.Bg; Cursor = Cursors.Hand; }
    Rectangle R(Node n) => new((int)(n.X * Math.Max(1, Width - 170)), (int)(n.Y * Math.Max(1, Height - 90)), 160, 80);
    Point C(string name) { var r = R(Nodes.First(n => n.Name == name)); return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(T.Bg); T.Smooth(g);
        using (var pen = new Pen(T.Border, 2) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash }) foreach (var (a, b) in Links) g.DrawLine(pen, C(a), C(b));
        var gs = (FindForm() as MainForm)?.GS; if (gs == null) return;
        foreach (var n in Nodes)
        {
            var r = R(n); var z = Gyms.Zones.First(x => x.name == n.Name);
            bool here = gs.Region == n.Name, sel = Sel == n.Name; int caught = gs.Caught.Count(id => id >= z.lo && id <= z.hi), total = z.hi - z.lo + 1;
            int gyms = Gyms.All.Count(x => x.Region == n.Name), badges = Gyms.All.Count(x => x.Region == n.Name && gs.Badges.Contains(x.Badge));
            using (var br = new SolidBrush(sel ? T.Card2 : T.Card)) g.FillRectangle(br, r);
            using (var pen = new Pen(sel ? T.Accent : here ? T.Green : T.Border, sel ? 3 : 2)) g.DrawRectangle(pen, r);
            using (var br = new SolidBrush(T.Text)) g.DrawString(Api.Cap(n.Name), T.Bold, br, r.X + 8, r.Y + 6);
            using (var br = new SolidBrush(T.Muted))
            {
                g.DrawString($"Caught {caught} / {total}", T.Small, br, r.X + 8, r.Y + 30);
                g.DrawString(gyms > 0 ? $"Badges {badges} / {gyms}" : "No gyms", T.Small, br, r.X + 8, r.Y + 46);
            }
            var st = Storms.Now(n.Name);
            using (var br = new SolidBrush(T.Accent)) { if (st != null) g.DrawString(st.Name, T.Small, br, r.X + 8, r.Y + 62 - 2); }
            if (here) using (var br = new SolidBrush(T.Green)) g.DrawString("YOU", T.Small, br, r.Right - 38, r.Y + 6);
        }
    }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        foreach (var n in Nodes) if (R(n).Contains(e.Location)) { Sel = n.Name; Picked?.Invoke(n.Name); Invalidate(); return; }
    }
}

/// <summary>World map and Habitat map.</summary>
public class MapPage : Page
{
    readonly Btn bWorld, bHab;
    readonly WorldMap map = new() { Left = 0, Top = 100, Width = 950, Height = 330 };
    readonly Lbl wInfo = new("", T.Body, T.Muted) { Left = 0, Top = 438, MaximumSize = new Size(940, 0) };
    readonly Btn bTravel, bExplore, bGyms;
    readonly DarkList habs = new() { Left = 0, Top = 100, Width = 220, Height = 440 };
    readonly DarkList spp = new() { Left = 236, Top = 100, Width = 420, Height = 440 };
    readonly Lbl hInfo = new("", T.Body, T.Muted) { Left = 672, Top = 100, MaximumSize = new Size(280, 0) };
    readonly Btn bHunt, bRandom;
    readonly List<(int id, string name)> list = new(); List<string> habNames = new(); string habSel = ""; bool world = true;

    public MapPage()
    {
        var h = UI.H("Maps"); h.Left = 0; h.Top = 0;
        bWorld = UI.B("World map", () => { world = true; Redraw(); }, false, 140); bWorld.Left = 0; bWorld.Top = 48; bWorld.Height = 34;
        bHab = UI.B("Habitat map", async () => { world = false; Redraw(); await LoadHabs(); }, false, 140); bHab.Left = 150; bHab.Top = 48; bHab.Height = 34;
        bTravel = UI.B("Travel here", Travel, true, 170); bTravel.Left = 0; bTravel.Top = 548; bTravel.Height = 38;
        bExplore = UI.B("Explore here", () => App.Go("Explore"), false, 170); bExplore.Left = 180; bExplore.Top = 548; bExplore.Height = 38;
        bGyms = UI.B("Gyms", () => App.Go("Gyms"), false, 120); bGyms.Left = 360; bGyms.Top = 548; bGyms.Height = 38;
        bHunt = UI.B("Hunt selected", async () => await Hunt(false), true, 200); bHunt.Left = 672; bHunt.Top = 480; bHunt.Height = 38;
        bRandom = UI.B("Hunt a random one", async () => await Hunt(true), false, 200); bRandom.Left = 672; bRandom.Top = 526; bRandom.Height = 38;
        map.Picked = _ => Redraw();
        habs.SelectedIndexChanged += async (_, _) => await LoadSpecies();
        spp.SelectedIndexChanged += (_, _) => ShowOne();
        Controls.AddRange(new Control[] { h, bWorld, bHab, map, wInfo, bTravel, bExplore, bGyms, habs, spp, hInfo, bHunt, bRandom });
    }
    public override void OnShow() { Redraw(); }
    public override void Redraw()
    {
        var gs = App.GS; if (gs == null) return;
        bWorld.Selected = world; bHab.Selected = !world;
        foreach (var c in new Control[] { map, wInfo, bTravel, bExplore, bGyms }) c.Visible = world;
        foreach (var c in new Control[] { habs, spp, hInfo, bHunt, bRandom }) c.Visible = !world;
        if (world)
        {
            var z = Gyms.Zones.First(x => x.name == map.Sel); var st = Storms.Now(map.Sel);
            int caught = gs.Caught.Count(id => id >= z.lo && id <= z.hi), seen = gs.Seen.Count(id => id >= z.lo && id <= z.hi);
            var gl = Gyms.All.Where(x => x.Region == map.Sel).ToList();
            string gtxt = gl.Count == 0 ? "No gyms here." : "Gyms: " + string.Join(", ", gl.Select(x => x.Leader + (gs.Badges.Contains(x.Badge) ? " (won)" : "")));
            string rtxt = "";
            if (RivalData.R.TryGetValue(map.Sel, out var rv)) { int rd = Enumerable.Range(1, 4).Count(n => gs.StoryDone.Contains("rival" + map.Sel + n)); rtxt = $"\nRival: {rv.name}, {rd} of 4 rounds won. Villains: {StoryData.Teams[map.Sel]}, {Enumerable.Range(1, 4).Count(n => gs.StoryDone.Contains(map.Sel + n))} of 4 chapters."; }
            wInfo.Text = gtxt + rtxt + "\n" + $"{Api.Cap(map.Sel)}: seen {seen}, caught {caught} of {z.hi - z.lo + 1}.   " + (st == null ? "Weather: calm." : $"Weather event: {st.Name} ({st.Kind} Pokemon).") + (gs.Region == map.Sel ? "   You are here." : "");
            map.Invalidate(); bTravel.Enabled = gs.Region != map.Sel;
        }
    }
    void Travel()
    {
        var gs = App.GS; gs.Region = map.Sel; App.Save(); App.Toast("You travelled to " + Api.Cap(map.Sel) + ". Wild Pokemon now come from there."); Redraw();
    }
    async Task LoadHabs()
    {
        if (habNames.Count > 0) return;
        try
        {
            var j = await Api.Get("https://pokeapi.co/api/v2/pokemon-habitat");
            habNames = j["results"].AsArray().Select(x => x["name"].GetValue<string>()).ToList();
            habs.Items.Clear(); foreach (var n in habNames) habs.Items.Add(Api.Cap(n));
            hInfo.Text = "Pick a habitat to see who lives there.";
        }
        catch (Exception ex) { hInfo.Text = "Could not load: " + ex.Message; }
    }
    async Task LoadSpecies()
    {
        int i = habs.SelectedIndex; if (i < 0 || i >= habNames.Count) return; habSel = habNames[i];
        spp.Items.Clear(); list.Clear(); hInfo.Text = "Loading...";
        try
        {
            var j = await Api.Get($"https://pokeapi.co/api/v2/pokemon-habitat/{habSel}"); var gs = App.GS;
            foreach (var s in j["pokemon_species"].AsArray())
            {
                var url = s["url"].GetValue<string>().TrimEnd('/'); if (!int.TryParse(url[(url.LastIndexOf('/') + 1)..], out int id)) continue;
                list.Add((id, s["name"].GetValue<string>()));
            }
            list.Sort((a, b) => a.id.CompareTo(b.id));
            foreach (var (id, name) in list) spp.Items.Add($"#{id:0000}  {Api.Cap(name)}" + (gs.Caught.Contains(id) ? "   [caught]" : gs.Seen.Contains(id) ? "   [seen]" : ""));
            int c = list.Count(x => gs.Caught.Contains(x.id));
            hInfo.Text = $"{Api.Cap(habSel)}: {list.Count} species, you caught {c}. Pick one and hunt it.";
        }
        catch (Exception ex) { hInfo.Text = "Could not load: " + ex.Message; }
    }
    void ShowOne()
    {
        int i = spp.SelectedIndex; if (i < 0 || i >= list.Count) return; var (id, name) = list[i]; var gs = App.GS;
        hInfo.Text = $"{Api.Cap(name)} (#{id}) lives in the {Api.Cap(habSel)} habitat.\n" + (gs.Caught.Contains(id) ? "You already caught this one." : "Not caught yet. Hunt it!") + (gs.HabSpecies == id && gs.HabStreak > 0 ? $"\nHunt streak: {gs.HabStreak}. Keep hunting this one for better shiny odds." : "\nHunt the same Pokemon again and again to build a streak.");
    }
    async Task Hunt(bool random)
    {
        if (list.Count == 0) { App.Toast("Pick a habitat first.", true); return; }
        int i = random ? Api.Rng.Next(list.Count) : spp.SelectedIndex; if (i < 0) { App.Toast("Pick a Pokemon in the list.", true); return; }
        var gs = App.GS; var lead = gs.Party.FirstOrDefault(p => p.CurHp > 0); if (lead == null) { App.Toast("All your Pokemon fainted.", true); return; }
        int id = list[i].id; int lv = lead.Level;
        gs.HabStreak = (gs.HabSpecies == id && !random) ? gs.HabStreak + 1 : 1; gs.HabSpecies = random ? 0 : id; int boost = 1 + Math.Min(gs.HabStreak - 1, 10) / 2;
        App.Save(); if (gs.HabStreak > 1) App.Toast($"Hunt streak {gs.HabStreak}: shiny odds x{boost}."); App.Go("Battle");
        await App.Pages_Battle().FindWildOf(id.ToString(), boost, Math.Max(2, lv - 4), lv + 2, Api.Cap(habSel) + " habitat");
    }
}
