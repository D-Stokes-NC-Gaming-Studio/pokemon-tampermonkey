using System.Diagnostics;

namespace PokemonNative;

public static class UI
{
    public static Lbl H(string t) => new(t, T.Title);
    public static Lbl M(string t) => new(t, T.Body, T.Muted);
    public static Btn B(string t, Action a, bool accent = false, int w = 150, Color? tint = null)
    { var b = new Btn { Text = t, Accent = accent, Width = w, Tint = tint }; b.Click += (_, _) => a(); return b; }
    public static Lbl Section(string t) => new(t, T.F(11f, FontStyle.Bold), T.Accent);
}

public static class ItemUse
{
    public static bool NeedsTarget(ItemDef it) => it.Kind is "heal" or "healpct" or "revive" or "cure" or "candy" or "stone" or "tm" or "held" or "ev" or "mint" or "ability";

    /// <summary>Applies an item to a Pokemon. Returns true when it was used up.</summary>
    public static async Task<bool> Use(MainForm app, ItemDef it, Mon m)
    {
        var gs = app.GS;
        switch (it.Kind)
        {
            case "heal":
            case "healpct":
                if (m.CurHp <= 0) { app.Toast($"{m.Display} has fainted. Use a Revive.", true); return false; }
                if (m.CurHp >= m.MaxHp) { app.Toast($"{m.Display} is already at full HP.", true); return false; }
                int amt = it.Kind == "heal" ? it.Val : m.MaxHp * it.Val / 100;
                m.CurHp = Math.Min(m.MaxHp, m.CurHp + amt); Sound.Play("heal"); app.Toast($"{m.Display} healed.");
                break;
            case "revive":
                if (m.CurHp > 0) { app.Toast($"{m.Display} has not fainted.", true); return false; }
                m.CurHp = Math.Max(1, m.MaxHp * it.Val / 100); m.Status = ""; Sound.Play("heal"); app.Toast($"{m.Display} is back on its feet.");
                break;
            case "cure":
                if (m.Status == "" || (it.Extra != "all" && it.Extra != m.Status)) { app.Toast("That would have no effect.", true); return false; }
                m.Status = ""; Sound.Play("heal"); app.Toast($"{m.Display} was cured.");
                break;
            case "candy":
                if (m.Level >= 100) { app.Toast("Already at Lv100.", true); return false; }
                m.Level++; m.Xp = 0; Sound.Play("level");
                var msgs = new List<string> { $"{m.Display} grew to Lv{m.Level}!" };
                try { await app.CheckEvolve(m, msgs); } catch { }
                app.Toast(string.Join("  ", msgs));
                break;
            case "stone":
                var l = new List<string>();
                try { await app.CheckEvolve(m, l, it.Extra); } catch (Exception ex) { app.Toast(ex.Message, true); return false; }
                if (l.Count == 0 || l.All(x => x.Contains("did not"))) { app.Toast("It had no effect.", l.Count == 0); return false; }
                app.Toast(string.Join("  ", l));
                break;
            case "tm":
                if (m.Moves.Any(x => x.Slug == it.Extra)) { app.Toast($"{m.Display} already knows that move.", true); return false; }
                if (!await Api.CanLearn(m, it.Extra)) { app.Toast($"{m.Display} can't learn {Api.Cap(it.Extra)}.", true); return false; }
                var ms = new List<string>(); await app.LearnMove(m, it.Extra, ms);
                if (!ms.Any(x => x.Contains("learned"))) { app.Toast(string.Join("  ", ms)); return false; }
                Sound.Play("level"); app.Toast(string.Join("  ", ms));
                break;
            case "ev":
                { int s = it.Val; if (m.Ev[s] >= 100 || m.Ev.Sum() >= 510) { app.Toast("It won't have any effect.", true); return false; } m.Ev[s] = Math.Min(100, m.Ev[s] + 10); Sound.Play("heal"); app.Toast($"{m.Display}'s {Mon.StatNames[s]} effort grew."); break; }
            case "mint":
                { var nat = Dlg.Pick(app, "Nature Mint", "Choose a new nature:", Mon.Natures.Keys.ToList(), k => Mon.NatureText(k)); if (nat == null) return false; m.Nature = nat; Sound.Play("level"); app.Toast($"{m.Display} now has the {Mon.NatureText(nat)} nature."); break; }
            case "ability":
                {
                    var d = await Api.Get($"https://pokeapi.co/api/v2/pokemon/{m.Id}");
                    var normal = d["abilities"].AsArray().Where(x => !x["is_hidden"].GetValue<bool>()).Select(x => x["ability"]["name"].GetValue<string>()).Distinct().ToList();
                    var hidden = d["abilities"].AsArray().Where(x => x["is_hidden"].GetValue<bool>()).Select(x => x["ability"]["name"].GetValue<string>()).FirstOrDefault();
                    string next = it.Extra == "capsule" ? normal.FirstOrDefault(x => x != m.Ability) : (hidden != null && hidden != m.Ability ? hidden : null);
                    if (next == null) { app.Toast("It won't have any effect.", true); return false; }
                    m.Ability = next; Sound.Play("evolve"); app.Toast($"{m.Display}'s ability is now {Api.Cap(next)}."); break;
                }            case "held":
                if (!string.IsNullOrEmpty(m.Held)) gs.Add(m.Held, 1);
                m.Held = it.Key; Sound.Play("heal"); app.Toast($"{m.Display} now holds {it.Name}.");
                break;
            default: return false;
        }
        gs.Add(it.Key, -1); app.Save(); app.UpdateHeader();
        return true;
    }
}

public class HomePage : Page
{
    readonly FlowLayoutPanel lead = new() { Left = 0, Top = 130, Width = 300, Height = 120, BackColor = T.Bg };
    readonly Lbl hello = new("", T.Huge), stats = new("", T.Body, T.Muted);
    readonly FlowLayoutPanel badges = new() { Left = 0, Top = 330, Width = 900, Height = 110, BackColor = T.Bg };
    public HomePage()
    {
        hello.Font = T.F(24, FontStyle.Bold); hello.Left = 0; hello.Top = 0; stats.Left = 0; stats.Top = 50;
        var b1 = UI.B("Wild battle", () => { App.Go("Battle"); ((BattlePage)App.Current).FindWild(); }, true, 170); b1.Left = 0; b1.Top = 90; b1.Height = 40;
        var b2 = UI.B("Challenge a gym", () => App.Go("Gyms"), false, 170); b2.Left = 180; b2.Top = 90; b2.Height = 40;
        var b3 = UI.B("Heal all (10 coins)", () => App.HealAll(), false, 170); b3.Left = 360; b3.Top = 90; b3.Height = 40;
        lead.Top = 145;
        var s1 = UI.Section("Lead Pokemon"); s1.Left = 0; s1.Top = 142; lead.Top = 170;
        var s2 = UI.Section("Badge case"); s2.Left = 0; s2.Top = 296; badges.Top = 322;
        var b4 = UI.B("Trainer card", () => { using var f = new TrainerCardForm(App.GS); f.ShowDialog(App); }, false, 150); b4.Left = 540; b4.Top = 90; b4.Height = 40;
        Controls.AddRange(new Control[] { hello, stats, b1, b2, b3, b4, s1, lead, s2, badges });
    }
    public override void OnShow() => Redraw();
    public override void Redraw()
    {
        var gs = App.GS; if (gs == null) return;
        hello.Text = $"Welcome back, {gs.Trainer}!";
        stats.Text = $"{gs.Wins} wild wins     {gs.TrainerWins} trainer wins     {gs.Badges.Count} badges     {gs.Caught.Count} caught     {gs.Coins} coins";
        lead.Controls.Clear(); foreach (var m in gs.Party.Take(1)) lead.Controls.Add(new MonCard(m));
        badges.Controls.Clear();
        foreach (var g in Gyms.All)
        {
            bool has = gs.Badges.Contains(g.Badge);
            var c = new Chip(has ? g.Badge : "?", has ? T.TypeColor(g.Type) : Color.FromArgb(40, 52, 86)) { Fore = has ? Color.Black : T.Muted, Margin = new Padding(0, 0, 6, 6) };
            badges.Controls.Add(c);
        }
        foreach (var s in gs.Symbols) badges.Controls.Add(new Chip(Api.Cap(s.Replace("-", " ")) + " Symbol", s.EndsWith("gold") ? T.Yellow : Color.Silver) { Fore = Color.Black, Margin = new Padding(0, 0, 6, 6) });
    }
}

public class PartyPage : Page
{
    readonly FlowLayoutPanel partyFlow = new() { Left = 0, Top = 40, Width = 510, Height = 344, BackColor = T.Bg };
    readonly FlowLayoutPanel boxFlow = new() { Left = 0, Top = 410, Width = 524, Height = 220, BackColor = T.Bg, AutoScroll = true };
    readonly Card detail = new() { Left = 538, Top = 40, Width = 438, Height = 590 };
    readonly PictureBox pic = new() { Left = 14, Top = 14, Size = new Size(140, 140), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
    readonly Lbl dName = new("", T.Big) { Left = 164, Top = 14 }, dSub = new("", T.Body, T.Muted) { Left = 164, Top = 46 }, dAbility = new("", T.Body, T.Accent) { Left = 164, Top = 70 }, dAbDesc = new("", T.Small, T.Muted) { Left = 164, Top = 94 };
    readonly Bar[] bars = new Bar[6]; readonly Lbl[] barNames = new Lbl[6];
    readonly Lbl dMoves = new("", T.Body) { Left = 14, Top = 330 }, dXp = new("", T.Small, T.Muted) { Left = 164, Top = 118, MaximumSize = new Size(256, 0) };
    readonly TextBox boxSearch = new() { Left = 106, Top = 381, Width = 96, BackColor = T.Card2, ForeColor = T.Text, BorderStyle = BorderStyle.FixedSingle, Font = T.Body, PlaceholderText = "search" };
    string boxSort = "Newest"; int boxViewCount; readonly Btn bSortBox = UI.B("Sort: Newest", () => { }, false, 132), bBoxSel = UI.B("All boxes", () => { }, false, 100); string boxSel = "";
    static readonly string[] BoxSorts = { "Newest", "Oldest", "Level", "Name", "Type", "Dex number" };
    Mon sel; bool selBox; int boxPage; const int BoxPageSize = 12; readonly Lbl boxLbl = new("", T.Small, T.Muted);
    public PartyPage()
    {
        var h = UI.H("Party"); h.Left = 0; h.Top = 0;
        var h2 = UI.Section(""); h2.Left = 0; h2.Top = 384;
        bBoxSel.Left = 0; bBoxSel.Top = 380; bBoxSel.Height = 28; bBoxSel.Font = T.F(9f, FontStyle.Bold); bBoxSel.Click += (_, _) => { var gs = App.GS; var names = new List<string> { "" }.Concat(gs.BoxNames).ToList(); boxSel = names[(names.IndexOf(boxSel) + 1) % names.Count]; boxPage = 0; Redraw(); }; Controls.Add(bBoxSel);
        var pv = UI.B("<", () => { if (boxPage > 0) { boxPage--; Redraw(); } }, false, 36); pv.Left = 346; pv.Top = 380; pv.Height = 28;
        var nx = UI.B(">", () => { if ((boxPage + 1) * BoxPageSize < boxViewCount) { boxPage++; Redraw(); } }, false, 36); nx.Left = 490; nx.Top = 380; nx.Height = 28;
        boxLbl.Left = 386; boxLbl.Top = 384; Controls.Add(pv); Controls.Add(nx); Controls.Add(boxLbl);
        bSortBox.Left = 208; bSortBox.Top = 380; bSortBox.Height = 28; bSortBox.Click += (_, _) => { boxSort = BoxSorts[(Array.IndexOf(BoxSorts, boxSort) + 1) % BoxSorts.Length]; bSortBox.Text = "Sort: " + boxSort; boxPage = 0; Redraw(); };
        boxSearch.TextChanged += (_, _) => { boxPage = 0; Redraw(); }; Controls.Add(bSortBox); Controls.Add(boxSearch);
        Controls.AddRange(new Control[] { h, partyFlow, h2, boxFlow, detail });
        detail.Controls.AddRange(new Control[] { pic, dName, dSub, dAbility, dAbDesc, dXp, dMoves });
        string[] n = { "HP", "Attack", "Defense", "Sp. Atk", "Sp. Def", "Speed" };
        for (int i = 0; i < 6; i++)
        {
            barNames[i] = new Lbl(n[i], T.Small, T.Muted) { Left = 14, Top = 168 + i * 24 };
            bars[i] = new Bar { Left = 80, Top = 168 + i * 24, Width = 340, Height = 14, Max = 200, Fixed = T.Blue };
            detail.Controls.Add(barNames[i]); detail.Controls.Add(bars[i]);
        }
        int x = 14, y = 470;
        void A(string t, Action a, bool acc = false) { var b = UI.B(t, a, acc, 96); b.Left = x; b.Top = y; b.Height = 32; detail.Controls.Add(b); x += 102; if (x + 96 > 428) { x = 14; y += 38; } }
        A("Summary", () => { if (sel != null) { using var f = new SummaryForm(sel); f.ShowDialog(App); } }, true);
        A("Use item", async () => await UseItem());
        A("Make lead", () => { if (sel == null || selBox) return; App.GS.Party.Remove(sel); App.GS.Party.Insert(0, sel); App.Save(); Redraw(); });
        A("To box", () => Move(false));
        A("To party", () => Move(true));
        A("Evolve?", async () => await TryEvolve());
        A("Move tutor", async () => await Tutor());
        A("Boxes", () => BoxMenu());
        A("Take item", () => { if (sel == null || string.IsNullOrEmpty(sel.Held)) return; App.GS.Add(sel.Held, 1); sel.Held = ""; App.Save(); Redraw(); });
        A("Nickname", () => { if (sel == null) return; var n2 = Dlg.Input(App, "Nickname", "Nickname (empty to clear):", sel.Nick ?? ""); if (n2 != null) { sel.Nick = n2.Length > 14 ? n2[..14] : n2; App.Save(); Redraw(); } });
        A("Release", () => { if (sel == null) return; if (!selBox && App.GS.Party.Count < 2) { App.Toast("Keep at least one Pokemon in your party.", true); return; } if (Dlg.Yes(App, "Release", $"Release {sel}? This cannot be undone.")) { App.GS.Party.Remove(sel); App.GS.Box.Remove(sel); sel = null; App.Save(); Redraw(); } });
    }
    public override void OnShow() { if (sel == null || (!App.GS.Party.Contains(sel) && !App.GS.Box.Contains(sel))) sel = App.GS.Party.FirstOrDefault(); Redraw(); }
    public override void Redraw()
    {
        var gs = App.GS; if (gs == null) return;
        partyFlow.Controls.Clear(); boxFlow.Controls.Clear();
        foreach (var m in gs.Party) partyFlow.Controls.Add(Card(m, false));
        bBoxSel.Text = boxSel == "" ? "All boxes" : boxSel; bBoxSel.Tint = boxSel == "" ? null : T.Blue;
        var view = BoxView(gs).ToList(); boxViewCount = view.Count;
        if (boxPage * BoxPageSize >= view.Count) boxPage = Math.Max(0, (view.Count - 1) / BoxPageSize);
        boxLbl.Text = gs.Box.Count == 0 ? "empty" : $"page {boxPage + 1} of {Math.Max(1, (view.Count + BoxPageSize - 1) / BoxPageSize)}   ({view.Count}/{gs.Box.Count})";
        foreach (var m in view.Skip(boxPage * BoxPageSize).Take(BoxPageSize)) boxFlow.Controls.Add(Card(m, true));
        Show(sel);
    }
    static string BoxOf(Mon m, GameState gs) => !string.IsNullOrEmpty(m.BoxName) && gs.BoxNames.Contains(m.BoxName) ? m.BoxName : gs.BoxNames[0];
    void SavePreset()
    {
        var gs = App.GS; var n = Dlg.Input(App, "Party preset", "Name this team:", "Team " + (gs.Presets.Count + 1)); if (string.IsNullOrWhiteSpace(n)) return; n = n.Trim(); if (n.Length > 20) n = n[..20];
        foreach (var m in gs.Party) m.Uid ??= Guid.NewGuid().ToString("N");
        gs.Presets.RemoveAll(p => p.Name == n); gs.Presets.Add(new Preset { Name = n, Uids = gs.Party.Select(m => m.Uid).ToList() });
        if (gs.Presets.Count > 12) gs.Presets.RemoveAt(0);
        App.Save(); App.Toast($"Saved the team \"{n}\".");
    }
    void LoadPreset()
    {
        var gs = App.GS; if (gs.Presets.Count == 0) { App.Toast("No presets yet. Save one first.", true); return; }
        var p = Dlg.Pick(App, "Party preset", "Load which team?", gs.Presets, x => $"{x.Name}   ({x.Uids.Count} Pokemon)"); if (p == null) return;
        var all = gs.Party.Concat(gs.Box).ToList(); var team = new List<Mon>(); int missing = 0;
        foreach (var uid in p.Uids) { var m = all.FirstOrDefault(x => x.Uid == uid); if (m != null && !team.Contains(m)) team.Add(m); else missing++; }
        if (team.Count == 0) { App.Toast("None of those Pokemon are here anymore.", true); return; }
        var old = gs.Party.Where(m => !team.Contains(m)).ToList();
        foreach (var m in team) gs.Box.Remove(m);
        gs.Party = team.Take(6).ToList(); foreach (var m in team.Skip(6)) gs.Box.Add(m);
        foreach (var m in old) { m.BoxName = null; gs.Box.Add(m); }
        sel = gs.Party[0]; App.Save(); App.Toast($"Loaded \"{p.Name}\"" + (missing > 0 ? $" ({missing} Pokemon are missing)." : ".")); Redraw();
    }
    void DeletePreset()
    {
        var gs = App.GS; if (gs.Presets.Count == 0) { App.Toast("No presets to delete.", true); return; }
        var p = Dlg.Pick(App, "Party preset", "Delete which team?", gs.Presets, x => x.Name); if (p == null) return; gs.Presets.Remove(p); App.Save(); App.Toast("Preset deleted.");
    }
    void BoxMenu()
    {
        var gs = App.GS;
        var opts = new[] { "Move the selected Pokemon to a box...", "Rename the shown box", "Add a new box", "Delete the shown box (must be empty)", "Save my party as a preset...", "Load a party preset...", "Delete a party preset..." };
        var pick = Dlg.Pick(App, "Boxes and teams", "What do you want to do?", opts, x => x); if (pick == null) return;
        if (pick == opts[4]) { SavePreset(); return; } if (pick == opts[5]) { LoadPreset(); return; } if (pick == opts[6]) { DeletePreset(); return; }
        if (pick == opts[0])
        {
            if (sel == null || !selBox) { App.Toast("Pick a Pokemon in the Box first.", true); return; }
            var b = Dlg.Pick(App, "Boxes", $"Move {sel.Display} to:", gs.BoxNames, x => $"{x}   ({gs.Box.Count(m => BoxOf(m, gs) == x)} inside)"); if (b == null) return; sel.BoxName = b; App.Save(); Redraw();
        }
        else if (pick == opts[1])
        {
            if (boxSel == "") { App.Toast("Choose one box with the box button first.", true); return; }
            var n = Dlg.Input(App, "Rename box", "New name:", boxSel); if (string.IsNullOrWhiteSpace(n) || gs.BoxNames.Contains(n.Trim())) return; n = n.Trim(); if (n.Length > 16) n = n[..16];
            int i = gs.BoxNames.IndexOf(boxSel); foreach (var m in gs.Box.Where(m => BoxOf(m, gs) == boxSel)) m.BoxName = n; gs.BoxNames[i] = n; boxSel = n; App.Save(); Redraw();
        }
        else if (pick == opts[2])
        {
            if (gs.BoxNames.Count >= 12) { App.Toast("You have 12 boxes already.", true); return; }
            var n = Dlg.Input(App, "New box", "Name:", "Box " + (gs.BoxNames.Count + 1)); if (string.IsNullOrWhiteSpace(n) || gs.BoxNames.Contains(n.Trim())) return; gs.BoxNames.Add(n.Trim().Length > 16 ? n.Trim()[..16] : n.Trim()); App.Save(); Redraw();
        }
        else
        {
            if (boxSel == "") { App.Toast("Choose one box with the box button first.", true); return; }
            if (gs.Box.Any(m => BoxOf(m, gs) == boxSel)) { App.Toast("That box is not empty.", true); return; }
            if (gs.BoxNames.Count < 2) { App.Toast("Keep at least one box.", true); return; }
            gs.BoxNames.Remove(boxSel); boxSel = ""; App.Save(); Redraw();
        }
    }
    IEnumerable<Mon> BoxView(GameState gs)
    {
        IEnumerable<Mon> q = gs.Box; var t = boxSearch.Text.Trim().ToLowerInvariant();
        if (boxSel != "") q = q.Where(m => BoxOf(m, gs) == boxSel);
        if (t != "") q = q.Where(m => (m.Display + " " + m.Name + " " + m.Species + " " + string.Join(" ", m.Types) + " " + m.Ability).ToLowerInvariant().Contains(t));
        return boxSort switch
        {
            "Oldest" => q,
            "Level" => q.OrderByDescending(m => m.Level).ThenBy(m => m.Name),
            "Name" => q.OrderBy(m => m.Display),
            "Type" => q.OrderBy(m => m.Types.FirstOrDefault() ?? "zzz").ThenBy(m => m.Name),
            "Dex number" => q.OrderBy(m => m.Dex > 0 ? m.Dex : m.Id),
            _ => q.Reverse(),
        };
    }

    MonCard Card(Mon m, bool box)
    {
        var c = new MonCard(m) { Selected = m == sel };
        c.Click += (_, _) => { sel = m; selBox = box; Redraw(); };
        c.DoubleClick += (_, _) => { sel = m; using var f = new SummaryForm(m); f.ShowDialog(App); };
        return c;
    }
    async void Show(Mon m)
    {
        if (m != null) await Api.EnsureMoves(m);
        if (m == null) { dName.Text = "No Pokemon selected"; return; }
        selBox = App.GS.Box.Contains(m);
        dName.Text = m.Display + (m.Shiny ? "  (shiny)" : ""); dSub.Text = $"{m.Name}   Lv{m.Level}   {string.Join(" / ", m.Types.Select(Api.Cap))}   HP {m.CurHp}/{m.MaxHp}" + (m.Status != "" ? "   [" + m.Status.ToUpper() + "]" : "");
        dAbility.Text = "Ability: " + Api.Cap(m.Ability ?? "");
        dAbDesc.Text = Engine.AbilityInfo.TryGetValue(m.Ability ?? "", out var d) ? d : "";
        dXp.Text = $"XP {m.Xp}/{m.NeedXp}     IV {m.Iv}     {Mon.NatureText(m.Nature).Split(' ')[0]}{(m.Gender == "male" ? "  Male" : m.Gender == "female" ? "  Female" : "")}     Holding: {(string.IsNullOrEmpty(m.Held) ? "nothing" : Items.Get(m.Held)?.Name)}";
        for (int i = 0; i < 6; i++) { int v = i == 0 ? m.MaxHp : m.Stat(i); bars[i].Value = v; bars[i].Text = v.ToString(); }
        dMoves.Text = "Moves\n" + string.Join("\n", m.Moves.Select(x => $"  {x.Name}   {Api.Cap(x.Type)}   Power {x.Power}   PP {x.Pp}/{x.MaxPp}" + (x.Ailment is "" or "none" ? "" : $"   ({x.Ailment} {x.AilChance}%)")));
        var im = await Api.Sprite(m); if (sel == m) pic.Image = im;
    }
    void Move(bool toParty)
    {
        var gs = App.GS; if (sel == null) return;
        if (toParty) { if (!selBox) return; if (gs.Party.Count >= 6) { App.Toast("Party is full (6).", true); return; } gs.Box.Remove(sel); gs.Party.Add(sel); }
        else { if (selBox) return; if (gs.Party.Count < 2) { App.Toast("Keep at least one Pokemon in your party.", true); return; } gs.Party.Remove(sel); sel.BoxName = boxSel == "" ? null : boxSel; gs.Box.Add(sel); }
        App.Save(); Redraw();
    }
    async Task UseItem()
    {
        if (sel == null) return;
        var gs = App.GS;
        var owned = Items.All.Where(i => gs.Item(i.Key) > 0 && ItemUse.NeedsTarget(i)).ToList();
        if (owned.Count == 0) { App.Toast("No usable items in your bag. Visit the shop.", true); return; }
        var it = Dlg.Pick(App, "Use item", $"Use on {sel.Display}:", owned, i => $"{i.Name} x{gs.Item(i.Key)}   {i.Desc}");
        if (it != null) { await ItemUse.Use(App, it, sel); Redraw(); }
    }
    static readonly (string slug, int price)[] TutorMoves = {
        ("body-slam",250),("double-edge",300),("swords-dance",300),("seismic-toss",200),("counter",200),("mega-punch",200),("mega-kick",250),("rock-slide",250),
        ("thunder-wave",150),("softboiled",250),("dream-eater",250),("substitute",200),("flamethrower",400),("ice-beam",400),("thunderbolt",400),("earthquake",400),("surf",400),("psychic",400),("shadow-ball",350),("drill-peck",250) };
    async Task Tutor()
    {
        if (sel == null) return; var gs = App.GS;
        App.Toast($"The move tutor checks what {sel.Display} can learn...");
        List<Move> list;
        try { list = await Api.TutorMoves(sel); } catch (Exception ex) { App.Toast("Tutor problem: " + ex.Message, true); return; }
        if (list.Count == 0) { App.Toast($"The tutor has nothing new for {sel.Display}.", true); return; }
        var offers = list.Select(mv => new TutorOffer(mv, mv.Power == 0 ? 150 : 150 + mv.Power * 3)).ToList();
        var pick = Dlg.Pick(App, "Move tutor", $"Moves {sel.Display} can learn. You have {gs.Coins} coins.", offers, t => $"{t.Mv.Name}   {Api.Cap(t.Mv.Type)}   {(t.Mv.Power == 0 ? "status" : "power " + t.Mv.Power)}   PP {t.Mv.MaxPp}    {t.Price} coins"); if (pick == null) return;
        if (gs.Coins < pick.Price) { App.Toast("Not enough coins.", true); return; }
        var ms = new List<string>(); await App.LearnMove(sel, pick.Mv.Slug, ms);
        if (ms.Any(x => x.Contains("learned"))) { gs.Coins -= pick.Price; Sound.Play("level"); App.Save(); App.UpdateHeader(); }
        App.Toast(string.Join("  ", ms)); Redraw();
    }
    async Task TryEvolve()
    {
        if (sel == null) return;
        var l = new List<string>(); 
        var evo = await Api.NextEvolutions(sel);
        if (evo.Count == 0) { App.Toast($"{sel.Display} does not evolve any further.", false); return; }
        var lv = evo.Where(e => e.MinLevel > 0).ToList();
        if ((lv.Count > 0 && sel.Level >= lv.Min(e => e.MinLevel)) || (evo.Any(e => e.Happy) && sel.Friendship >= 220)) { await App.CheckEvolve(sel, l); App.Toast(string.Join("  ", l)); }
        else App.Toast(string.Join("   ", evo.Select(e => e.MinLevel > 0 ? $"{Api.Cap(e.Species)} at Lv{e.MinLevel}" : e.Happy ? $"{Api.Cap(e.Species)} with high friendship (Camp)" : $"{Api.Cap(e.Species)} with {Api.Cap(e.Item ?? "")}")));
        App.Save(); Redraw();
    }
}

public class BagPage : Page
{
    readonly DarkList list = new() { Left = 0, Top = 50, Width = 640, Height = 500 };
    readonly Lbl desc = new("", T.Body, T.Muted) { Left = 660, Top = 56 };
    public BagPage()
    {
        var h = UI.H("Bag"); h.Left = 0; h.Top = 0;
        var use = UI.B("Use on a Pokemon", async () => await Use(), true, 190); use.Left = 660; use.Top = 110;
        list.SelectedIndexChanged += (_, _) => { var it = Sel(); desc.Text = it == null ? "" : it.Desc; };
        bSort = UI.B("Sort: Name", () => { sortMode = BagSorts[(Array.IndexOf(BagSorts, sortMode) + 1) % BagSorts.Length]; Redraw(); }, false, 150); bSort.Left = 120; bSort.Top = 4; bSort.Height = 32;
        bCat = UI.B("Show: All", () => { cat = BagCats[(Array.IndexOf(BagCats, cat) + 1) % BagCats.Length]; Redraw(); }, false, 190); bCat.Left = 280; bCat.Top = 4; bCat.Height = 32;
        Controls.AddRange(new Control[] { h, list, desc, use, bSort, bCat });
    }
    Btn bSort, bCat; string sortMode = "Name", cat = "All";
    static readonly string[] BagSorts = { "Name", "Kind", "Count", "Price" };
    static readonly string[] BagCats = { "All", "Balls", "Healing", "Held items", "TMs", "Stones and candy", "Key items" };
    static string CatOf(ItemDef i) => i.Kind switch { "ball" => "Balls", "heal" or "healpct" or "revive" or "cure" => "Healing", "held" => "Held items", "tm" => "TMs", "stone" or "candy" => "Stones and candy", _ => "Key items" };
    List<ItemDef> shown = new();
    ItemDef Sel() => list.SelectedIndex >= 0 && list.SelectedIndex < shown.Count ? shown[list.SelectedIndex] : null;
    public override void OnShow() => Redraw();
    public override void Redraw()
    {
        var gs = App.GS; if (gs == null) return;
        int s = Math.Max(0, list.SelectedIndex);
        bSort.Text = "Sort: " + sortMode; bCat.Text = "Show: " + cat;
        IEnumerable<ItemDef> q = Items.All.Where(i => gs.Item(i.Key) > 0 && (cat == "All" || CatOf(i) == cat));
        q = sortMode switch { "Kind" => q.OrderBy(i => CatOf(i)).ThenBy(i => i.Name), "Count" => q.OrderByDescending(i => gs.Item(i.Key)).ThenBy(i => i.Name), "Price" => q.OrderByDescending(i => i.Price).ThenBy(i => i.Name), _ => q.OrderBy(i => i.Name) };
        shown = q.ToList();
        list.Items.Clear(); foreach (var i in shown) list.Items.Add($"{i.Name}   x{gs.Item(i.Key)}");
        if (list.Items.Count > 0) list.SelectedIndex = Math.Min(s, list.Items.Count - 1);
        if (shown.Count == 0) desc.Text = "Your bag is empty. Visit the shop.";
    }
    async Task Use()
    {
        var it = Sel(); if (it == null) return;
        if (!ItemUse.NeedsTarget(it)) { App.Toast("Balls are thrown during wild battles.", false); return; }
        var gs = App.GS;
        var m = Dlg.Pick(App, "Use " + it.Name, "Choose a Pokemon:", gs.Party, p => $"{p.Display} Lv{p.Level}   HP {p.CurHp}/{p.MaxHp}   {p.Status.ToUpper()}");
        if (m != null) { await ItemUse.Use(App, it, m); Redraw(); }
    }
}

public class ShopPage : Page
{
    readonly DarkList list = new() { Left = 0, Top = 50, Width = 640, Height = 500 };
    readonly Lbl info = new("", T.Body, T.Muted) { Left = 660, Top = 56 };
    public ShopPage()
    {
        var h = UI.H("Shop"); h.Left = 0; h.Top = 0;
        foreach (var i in Items.All) list.Items.Add($"{i.Name}     {i.Price} coins     {i.Desc}");
        list.SelectedIndex = 0;
        var b1 = UI.B("Buy 1", () => Buy(1), true, 120); b1.Left = 660; b1.Top = 110;
        var b5 = UI.B("Buy 5", () => Buy(5), false, 120); b5.Left = 790; b5.Top = 110;
        var sell = UI.B("Sell 1 (half price)", () => Sell(), false, 250); sell.Left = 660; sell.Top = 156;
        Controls.AddRange(new Control[] { h, list, info, b1, b5, sell });
    }
    public override void OnShow() => Redraw();
    public override void Redraw() { var gs = App.GS; if (gs == null) return; var it = Items.All[Math.Max(0, list.SelectedIndex)]; info.Text = $"You have {gs.Coins} coins.\nYou own {gs.Item(it.Key)} x {it.Name}."; }
    void Buy(int n)
    {
        var gs = App.GS; var it = Items.All[list.SelectedIndex]; int cost = it.Price * n;
        if (gs.Coins < cost) { App.Toast("Not enough coins.", true); return; }
        gs.Coins -= cost; gs.Add(it.Key, n); Sound.Play("buy"); App.Toast($"Bought {n} {it.Name}."); App.Save(); App.UpdateHeader(); Redraw();
    }
    void Sell()
    {
        var gs = App.GS; var it = Items.All[list.SelectedIndex];
        if (gs.Item(it.Key) < 1) { App.Toast("You have none to sell.", true); return; }
        gs.Add(it.Key, -1); gs.Coins += it.Price / 2; Sound.Play("buy"); App.Save(); App.UpdateHeader(); Redraw();
    }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); }
}

public class SettingsPage : Page
{
    public override void OnShow() { _ = status.Check(); }
    readonly StatusLight status = new() { Left = 660, Top = 56 };
    public SettingsPage()
    {
        var h = UI.H("Settings"); h.Left = 0; h.Top = 0;
        int y = 56, col = 0;
        Btn Row(string t, Action a, bool acc = false) { if (y > 500) { y = 56; col = 330; } var b = UI.B(t, a, acc, 310); b.Left = col; b.Top = y; y += 46; Controls.Add(b); return b; }
        Controls.Add(h);
        Controls.Add(status); var chk = UI.B("Check the server now", async () => await status.Check(), false, 300); chk.Left = 660; chk.Top = 160; Controls.Add(chk);
        Row("Switch light / dark theme (restarts)", () => { App.Save(); T.SavePrefs(!T.Light); if (Dlg.Yes(App, "Theme", "Restart now to use the " + (T.Light ? "dark" : "light") + " theme?")) { Process.Start("explorer.exe", "\"" + Application.ExecutablePath + "\""); Application.Exit(); } }, false);
        Row("Animated sprites on / off", () => { T.SavePrefs(null, !T.Anim); App.Toast("Animated sprites " + (T.Anim ? "on" : "off") + ". Takes effect in the next battle."); });
        Row("Server address (PHP or Node)...", () => { var u = Dlg.Input(App, "Server address", "https://... (empty = the default Node server, with PHP as backup; type php = PHP only). Now: " + Api.BaseUrl, ""); if (u == null) return; try { Api.SetServer(u); App.Toast("Server: " + Api.BaseUrl); App.ServerPing(); } catch (Exception ex) { App.Toast(ex.Message, true); } });
        Row("Battle speed: " + T.SpeedName + " (click to change)", () => { T.NextSpeed(); App.Toast("Battle speed " + T.SpeedName + ". Takes effect in the next battle."); });
        Row("Gym puzzles on / off", () => { App.GS.NoPuzzles = !App.GS.NoPuzzles; App.Save(); App.Toast("Gym puzzles " + (App.GS.NoPuzzles ? "off" : "on")); });
        Row("Sound on / off", () => { Sound.On = !Sound.On; App.GS.SoundOn = Sound.On; App.Toast("Sound " + (Sound.On ? "on" : "off")); Sound.Play("start"); });
        Row("Rename trainer", () => { var n = Dlg.Input(App, "Trainer name", "Your name:", App.GS.Trainer); if (!string.IsNullOrWhiteSpace(n)) { App.GS.Trainer = n; App.Save(); App.UpdateHeader(); } });
        Row("Back up save now", () => { App.Backup(); App.Toast("Backup saved in the backups folder."); });
        Row("Restore a backup...", () =>
        {
            using var d = new OpenFileDialog { InitialDirectory = Path.Combine(Api.DataDir, "backups"), Filter = "Backup (*.json)|*.json" };
            if (d.ShowDialog() != DialogResult.OK) return;
            if (SaveFixer.LooksForeign(d.FileName)) { App.FixSave(d.FileName); return; }
            if (!Dlg.Yes(App, "Restore", "Replace your current save with this backup? The current save is backed up first.")) return;
            App.Backup(); File.Copy(d.FileName, Api.SaveFile, true); var gs = Api.Load(); if (gs != null) { App.StartGame(gs); App.Toast("Backup restored."); }
        });
        Row("Fix my save / import Tampermonkey data...", () => App.FixSave(), true);
        Row("Check for updates", async () => await Updater.Check(App, false));
        Row("Difficulty (Easy / Normal / Hard)", () => { var gs = App.GS; gs.Difficulty = gs.Difficulty >= 1 ? -1 : gs.Difficulty + 1; App.Save(); App.Toast("Difficulty: " + (gs.Difficulty < 0 ? "Easy (enemies 3 levels lower)" : gs.Difficulty == 0 ? "Normal" : "Hard (enemies 3 levels higher)")); });
        Row("Copy my save code", () =>
        {
            App.Save(); var json = File.ReadAllBytes(Api.SaveFile); using var ms = new MemoryStream();
            using (var gz = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal, true)) gz.Write(json, 0, json.Length);
            Clipboard.SetText("PKMN1:" + Convert.ToBase64String(ms.ToArray())); App.Toast("Save code copied. Paste it somewhere safe.");
        });
        Row("Restore from a save code...", () =>
        {
            var code = Dlg.Input(App, "Save code", "Paste your save code:", ""); if (string.IsNullOrWhiteSpace(code)) return;
            try
            {
                code = code.Trim(); if (!code.StartsWith("PKMN1:")) throw new Exception("That is not a save code from this app.");
                using var src = new MemoryStream(Convert.FromBase64String(code[6..])); using var gz = new System.IO.Compression.GZipStream(src, System.IO.Compression.CompressionMode.Decompress); using var outMs = new MemoryStream(); gz.CopyTo(outMs);
                var text = System.Text.Encoding.UTF8.GetString(outMs.ToArray()); var test = System.Text.Json.JsonSerializer.Deserialize<GameState>(text); if (test == null || test.Party.Count == 0) throw new Exception("The code holds no Pokemon.");
                if (!Dlg.Yes(App, "Restore", "Replace your current save with this code? The current save is backed up first.")) return;
                App.Backup(); File.WriteAllText(Api.SaveFile, text); App.StartGame(Api.Load()); App.Toast("Save restored from code.");
            }
            catch (Exception ex) { App.Toast("Could not use that code: " + ex.Message, true); }
        });                Row("Nuzlocke mode on / off", () => { var gs = App.GS; gs.Nuzlocke = !gs.Nuzlocke; if (gs.Nuzlocke) gs.NuzlockeAreas.Clear(); App.Save(); App.Toast(gs.Nuzlocke ? "Nuzlocke ON: one catch per area, and fainted Pokemon are gone for good." : "Nuzlocke off."); });
        Row("Hardcore on / off (no battle items, level cap)", () => { var gs = App.GS; gs.Hardcore = !gs.Hardcore; App.Save(); App.Toast(gs.Hardcore ? "Hardcore ON: no items in battle. You cannot level past the next Gym Leader's top level." : "Hardcore off."); });
        Row("Show the Nuzlocke graveyard", () => Dlg.Info(App, "Graveyard", App.GS.Graveyard.Count == 0 ? "Nobody has fallen yet." : string.Join("\n", App.GS.Graveyard.TakeLast(15))));
        Row("Open save folder", () => Process.Start("explorer.exe", Api.DataDir));
        Row("Clear picture and data cache", () => { try { Directory.Delete(Path.Combine(Api.DataDir, "cache"), true); Directory.Delete(Path.Combine(Api.DataDir, "img"), true); } catch { } App.Toast("Cache cleared. It downloads again when needed."); });
        Row("Heal everything (free, cheat)", () => { foreach (var p in App.GS.Party) { p.CurHp = p.MaxHp; p.Status = ""; foreach (var m in p.Moves) m.Pp = m.MaxPp; } App.Save(); App.Toast("Healed."); });
        var info = UI.M("Server: " + Api.BaseUrl + "\nPHP backup: " + Api.ServerBase + "\nSaves: " + Api.DataDir); info.Left = 660; info.Top = 212; info.MaximumSize = new Size(560, 0); info.AutoSize = true; Controls.Add(info);
    }
}




public record TutorOffer(Move Mv, int Price);
























