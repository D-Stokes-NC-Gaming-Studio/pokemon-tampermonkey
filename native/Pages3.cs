using System.Text.Json.Nodes;

namespace PokemonNative;

public class DexTile : Control
{
    public int Id; public bool Seen, Caught; public bool Selected; public Color? Tc; Image img;
    public DexTile(int id) { Id = id; Size = new Size(88, 100); Margin = new Padding(0, 0, 8, 8); Cursor = Cursors.Hand; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
    public async void Load() { if (!Seen) return; var i = await Api.Sprite(Id); img = i; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Smooth(g); g.Clear(Parent?.BackColor ?? T.Bg);
        using (var p = T.Round(new Rectangle(0, 0, Width - 1, Height - 1), 10)) { using var b = new SolidBrush(Selected ? Color.FromArgb(60, 255, 153, 0) : T.Card); g.FillPath(b, p); using var pen = new Pen(Selected ? T.Accent : T.Border); g.DrawPath(pen, p); }
        if (Tc != null) { using var tb = new SolidBrush(Tc.Value); g.FillRectangle(tb, 12, Height - 7, Width - 24, 3); }
        if (Seen && img != null) g.DrawImage(img, new Rectangle(8, 4, 72, 72));
        else if (!Seen) g.DrawString("?", T.Big, new SolidBrush(Color.FromArgb(70, 90, 130)), 34, 22);
        g.DrawString("#" + Id.ToString("0000"), T.Small, new SolidBrush(T.Muted), 6, 78);
        if (Caught) Art.Ball(g, new Rectangle(Width - 20, Height - 22, 13, 13));
    }
}

public class DexPage : Page
{
    readonly FlowLayoutPanel flow = new() { Left = 0, Top = 132, Width = 700, Height = 500, BackColor = T.Bg, AutoScroll = true };
    readonly Card detail = new() { Left = 716, Top = 132, Width = 250, Height = 500 };
    readonly PictureBox pic = new() { Left = 45, Top = 10, Size = new Size(160, 160), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
    readonly Lbl dName = new("", T.Bold) { Left = 12, Top = 176 }, dInfo = new("", T.Small, T.Muted) { Left = 12, Top = 204, MaximumSize = new Size(230, 0) };
    readonly Lbl count = new("", T.Body, T.Muted) { Left = 0, Top = 90 };
    string zone = "kanto", sortMode = "Number", typeFilter = ""; int selId; int gen;
    readonly Btn[] tabs = new Btn[9]; readonly Btn bSort, bType;
    static readonly string[] SortModes = { "Number", "Type", "Name", "Caught first" };
    static readonly string[] Types = { "", "normal", "fire", "water", "electric", "grass", "ice", "fighting", "poison", "ground", "flying", "psychic", "bug", "rock", "ghost", "dragon", "dark", "steel", "fairy" };
    public DexPage()
    {
        var h = UI.H("Pokedex"); h.Left = 0; h.Top = 0;
        for (int i = 0; i < 9; i++) { int k = i; var b = UI.B(Api.Cap(Gyms.Zones[i].name), () => { zone = Gyms.Zones[k].name; Redraw(); }, false, 92); b.Left = i * 96; b.Top = 46; b.Height = 32; b.Font = T.F(9f, FontStyle.Bold); tabs[i] = b; Controls.Add(b); }
        bSort = UI.B("Sort: Number", () => { sortMode = SortModes[(Array.IndexOf(SortModes, sortMode) + 1) % SortModes.Length]; Redraw(); }, false, 190); bSort.Left = 0; bSort.Top = 84; bSort.Height = 32;
        bType = UI.B("Type: All", () => { typeFilter = Types[(Array.IndexOf(Types, typeFilter) + 1) % Types.Length]; Redraw(); }, false, 190); bType.Left = 200; bType.Top = 84; bType.Height = 32;
        count.Left = 410; count.Top = 90;
        detail.Controls.AddRange(new Control[] { pic, dName, dInfo });
        Controls.AddRange(new Control[] { h, bSort, bType, count, flow, detail });
        Resize += (_, _) => FitDex();
    }
    void FitDex() { int k = Math.Max(3, (ClientSize.Width - 290 - 30) / 96); flow.Width = k * 96 + 30; detail.Left = flow.Right + 10; detail.Width = Math.Max(200, ClientSize.Width - detail.Left - 4); }
    public override void OnShow() { FitDex(); Redraw(); }
    record Info(string Name, string[] Types);
    public override async void Redraw()
    {
        var gs = App.GS; if (gs == null) return;
        for (int i = 0; i < 9; i++) tabs[i].Selected = Gyms.Zones[i].name == zone;
        var z = Gyms.Zones.First(x => x.name == zone);
        bSort.Text = "Sort: " + sortMode; bType.Text = "Type: " + (typeFilter == "" ? "All" : Api.Cap(typeFilter)); bType.Tint = typeFilter == "" ? null : T.TypeColor(typeFilter);
        int regionCaught = gs.Caught.Count(id => id >= z.lo && id <= z.hi), regionSeen = gs.Seen.Count(id => id >= z.lo && id <= z.hi);
        count.Text = $"{Api.Cap(zone)}: seen {regionSeen}, caught {regionCaught} of {z.hi - z.lo + 1}      All regions: caught {gs.Caught.Count} of {Gyms.MaxId}";
        int myGen = ++gen;
        var ids = Enumerable.Range(z.lo, z.hi - z.lo + 1).ToList();
        var info = new Dictionary<int, Info>();
        bool needData = sortMode == "Type" || sortMode == "Name" || typeFilter != "";
        if (needData)
        {
            count.Text += "      (loading...)";
            await Task.WhenAll(ids.Where(id => gs.Seen.Contains(id) || gs.Caught.Contains(id)).Select(async id =>
            {
                try { var d = await Api.Get($"https://pokeapi.co/api/v2/pokemon/{id}"); lock (info) info[id] = new Info(d["name"].GetValue<string>(), d["types"].AsArray().Select(t => t["type"]["name"].GetValue<string>()).ToArray()); } catch { }
            }));
            if (myGen != gen) return;
        }
        bool Seen(int id) => gs.Seen.Contains(id) || gs.Caught.Contains(id);
        IEnumerable<int> list = ids;
        if (typeFilter != "") list = list.Where(id => info.TryGetValue(id, out var f) && f.Types.Contains(typeFilter));
        list = sortMode switch
        {
            "Type" => list.OrderBy(id => info.TryGetValue(id, out var f) ? Array.IndexOf(Types, f.Types[0]) : 99).ThenBy(id => id),
            "Name" => list.OrderBy(id => info.TryGetValue(id, out var f) ? f.Name : "~~~").ThenBy(id => id),
            "Caught first" => list.OrderByDescending(id => gs.Caught.Contains(id) ? 2 : Seen(id) ? 1 : 0).ThenBy(id => id),
            _ => list
        };
        flow.SuspendLayout(); flow.Controls.Clear();
        foreach (var id in list)
        {
            var t = new DexTile(id) { Seen = Seen(id), Caught = gs.Caught.Contains(id), Selected = id == selId };
            if (info.TryGetValue(id, out var f)) t.Tc = T.TypeColor(f.Types[0]);
            int k = id; t.Click += async (_, _) => { selId = k; await Show(k, t.Seen); foreach (DexTile x in flow.Controls) { x.Selected = x.Id == selId; x.Invalidate(); } };
            flow.Controls.Add(t); t.Load();
        }
        flow.ResumeLayout();
        if (typeFilter != "" && !flow.Controls.OfType<DexTile>().Any()) count.Text += "      No seen Pokemon of that type here.";
    }
    async Task Show(int id, bool seen)
    {
        if (!seen) { dName.Text = "#" + id.ToString("0000") + "  ???"; dInfo.Text = "You have not seen this Pokemon yet."; pic.Image = null; return; }
        try
        {
            var d = await Api.Get($"https://pokeapi.co/api/v2/pokemon/{id}");
            var types = d["types"].AsArray().Select(t => Api.Cap(t["type"]["name"].GetValue<string>()));
            var st = d["stats"].AsArray(); string[] n = { "HP", "Attack", "Defense", "Sp. Atk", "Sp. Def", "Speed" };
            dName.Text = $"#{id:0000}  {Api.Cap(d["name"].GetValue<string>())}";
            dInfo.Text = "Type: " + string.Join(" / ", types) + "\n" + string.Join("\n", Enumerable.Range(0, 6).Select(i => $"{n[i],-9} {st[i]["base_stat"]}")) +
                "\nAbilities: " + string.Join(", ", d["abilities"].AsArray().Select(a => Api.Cap(a["ability"]["name"].GetValue<string>())));
            pic.Image = await Api.Sprite(id); try { dInfo.Text += "\n\n" + await Api.DexText(id); } catch { }
        }
        catch (Exception ex) { dInfo.Text = ex.Message; }
    }
}
public class OnlinePage : Page
{
    readonly Btn[] modes = new Btn[13]; string moreView = ""; string board = "dex", cat = "cool", gview = "members";
    readonly DarkList list = new() { Left = 0, Top = 100, Width = 640, Height = 460 };
    readonly Lbl info = new("", T.Body, T.Muted) { Left = 660, Top = 100, MaximumSize = new Size(300, 0) };
    readonly FlowLayoutPanel actions = new() { Left = 660, Top = 230, Width = 310, Height = 330, BackColor = T.Bg, FlowDirection = FlowDirection.TopDown };
    string mode = "Account";
    List<JsonNode> rows = new();
    public OnlinePage()
    {
        var h = UI.H("Online (your game server)"); h.Left = 0; h.Top = 0;
        string[] m = { "Account", "GTS", "My offers", "Home box", "Friends", "Wonder", "Gifts", "Ranks", "Events", "Guild", "Contests", "PvP", "More" };
        string[] lab = { "Account", "GTS", "Offers", "Home", "Friends", "Wonder", "Gifts", "Ranks", "Events", "Guild", "Contest", "PvP", "More" };
        for (int i = 0; i < 13; i++) { var nm = m[i]; var b = UI.B(lab[i], async () => { mode = nm; if (nm == "More") moreView = ""; await Load(); }, false, 70); b.Left = i * 74; b.Top = 50; b.Font = T.F(8f, FontStyle.Bold); b.Tag = nm; modes[i] = b; Controls.Add(b); }
        Controls.AddRange(new Control[] { h, list, info, actions });
    }
    OnlineInfo On => App.GS.Online;
    public override async void OnShow() { await Load(); }

    Btn Act(string t, Func<Task> a, bool accent = false)
    {
        var b = new Btn { Text = t, Width = 290, Accent = accent, Margin = new Padding(0, 0, 0, 8) };
        b.Click += async (_, _) => { try { await a(); } catch (Exception ex) { App.Toast(ex.Message, true); } };
        actions.Controls.Add(b); return b;
    }

    async Task Load()
    {
        foreach (var b in modes) b.Selected = (string)b.Tag == mode;
        actions.Controls.Clear(); list.Items.Clear(); rows.Clear();
        var gs = App.GS;
        if (On == null)
        {
            info.Text = "Make a free online account to trade (GTS), use your Home box and add friends. It is the same server the Tampermonkey game uses.";
            Act("Create online account", Register, true); return;
        }
        info.Text = $"Signed in as {On.Name}   (id {On.Pid})" + (On.FriendCode != null ? $"\nFriend code: {On.FriendCode}" : "");
        try
        {
            switch (mode)
            {
                case "Account":
                    var me = await Api.Server("me", null, gs); On.Name = me["name"].GetValue<string>(); On.FriendCode = me["friendCode"]?.ToString();
                    info.Text = $"Signed in as {On.Name}   (id {On.Pid})\nFriend code: {On.FriendCode}\n\nThis account is shared with the Tampermonkey game.";
                    list.Items.Add("Online account is working."); App.Save();
                    Act("Rename online name", async () => { var n = Dlg.Input(App, "Online name", "Name (max 16):", On.Name); if (string.IsNullOrWhiteSpace(n)) return; var r = await Api.Server("rename", new { name = n }, gs); On.Name = r["name"].GetValue<string>(); App.Save(); await Load(); });
                    Act("Sign out of this PC", async () => { if (Dlg.Yes(App, "Sign out", "Forget this online account on this PC? You cannot sign back in without the secret key.")) { gs.Online = null; App.Save(); await Load(); } await Task.CompletedTask; });
                    break;
                case "GTS":
                    var t = await Api.Server("trade_list", new { species = "" }, gs); rows = t["trades"].AsArray().ToList(); rows = rows.OrderByDescending(r => gs.Wishlist.Contains(r["mon"]["s"].GetValue<string>())).ToList();
                    foreach (var r in rows) list.Items.Add($"{(gs.Wishlist.Contains(r["mon"]["s"].GetValue<string>()) ? "[WISH]  " : "")}{Api.Cap(r["mon"]["s"].GetValue<string>())}  Lv{r["mon"]["l"]}   from {r["owner"]}   wants {(r["want"] == null ? "anything" : Api.Cap(r["want"].GetValue<string>()))}");
                    if (rows.Count == 0) list.Items.Add("No open offers right now.");
                    Act("Refresh", Load);
                    Act("Offer one of my Pokemon", Offer, true);
                    Act("Accept selected offer", AcceptOffer);
                    Act("My wish list...", WishMenu);
                    Act("Trade chat", TradeChat);
                    Act("Matches for me", Matches);
                    info.Text += $"\nWish list: {gs.Wishlist.Count} Pokemon. [WISH] offers are on top.";
                    break;
                case "My offers":
                    var mine = await Api.Server("trade_mine", null, gs); rows = mine["trades"].AsArray().ToList();
                    foreach (var r in rows) list.Items.Add($"{Api.Cap(r["mon"]["s"].GetValue<string>())} Lv{r["mon"]["l"]}   [{r["status"]}]" + (r["status"].ToString() == "done" ? $"   traded to {r["taker"]} for {Api.Cap(r["got"]?["s"]?.ToString() ?? "?")}" : ""));
                    if (rows.Count == 0) list.Items.Add("You have no offers.");
                    Act("Collect finished trade", Collect, true);
                    Act("Cancel selected offer", Cancel);
                    break;
                case "Home box":
                    var hb = await Api.Server("home_list", null, gs); rows = hb["home"].AsArray().ToList();
                    foreach (var r in rows) list.Items.Add($"{Api.Cap(r["mon"]["s"].GetValue<string>())}  Lv{r["mon"]["l"]}" + (r["from"] != null ? $"   from {r["from"]}" : ""));
                    if (rows.Count == 0) list.Items.Add("Your Home box is empty.");
                    info.Text += $"\n{rows.Count}/{hb["max"]} stored";
                    Act("Store a Pokemon in Home", Deposit, true);
                    Act("Take selected Pokemon out", Withdraw);
                    break;
                case "Wonder":
                    var w = await Api.Server("wonder_mine", null, gs); rows = w["wonder"].AsArray().ToList();
                    foreach (var r in rows) list.Items.Add($"Sent {Api.Cap(r["mon"]["s"].GetValue<string>())} Lv{r["mon"]["l"]}   " + ((bool)r["matched"] ? $"READY: got {Api.Cap(r["got"]?["s"]?.ToString() ?? "?")} from {r["from"]}" : "waiting for a partner..."));
                    if (rows.Count == 0) list.Items.Add("Nothing in progress. Send a Pokemon to swap for a surprise one.");
                    info.Text += "\nSend one Pokemon and get a random one from another trainer.";
                    Act("Send a Pokemon (Wonder Trade)", WonderSend, true);
                    Act("Collect ready trades", WonderCollect);
                    Act("Cancel selected (not matched yet)", WonderCancel);
                    break;
                case "Gifts":
                    var gi = await Api.Server("fgift_inbox", null, gs); rows = gi["gifts"].AsArray().ToList();
                    foreach (var r in rows) list.Items.Add($"From {r["from"]}:  " + GiftText(r));
                    if (rows.Count == 0) list.Items.Add("No gifts waiting. Friends can send you coins and Pokemon.");
                    Act("Open selected gift", OpenGift, true);
                    Act("Send coins to a friend", async () => await SendGift("coins"));
                    Act("Send a Pokemon to a friend", async () => await SendGift("mon"));
                    break;
                case "Ranks":
                    if (board == "dex") await Api.Server("score_submit", new { board = "dex", score = gs.Caught.Count }, gs);
                    if (board == "shiny") await Api.Server("score_submit", new { board = "shiny", score = gs.Party.Concat(gs.Box).Count(x => x.Shiny) }, gs);
                    var top = await Api.Server("score_top", new { board }, gs); var tl = top["top"].AsArray();
                    foreach (var r in tl) list.Items.Add($"#{r["rank"]}   {r["name"]}   {r["score"]}" + ((bool)r["me"] ? "   (you)" : ""));
                    if (tl.Count == 0) list.Items.Add("No scores yet.");
                    info.Text = $"Board: {board}\nYour rank: {top["rank"]?.ToString() ?? "none"}   your score: {top["mine"]?.ToString() ?? "none"}";
                    foreach (var bd in new[] { "dex", "shiny", "front-hall", "front-factory" }) { var bb = bd; Act(bb switch { "dex" => "Pokedex board", "shiny" => "Shiny board", "front-hall" => "Frontier Hall board", _ => "Frontier Factory board" }, async () => { board = bb; await Load(); }, board == bd); }
                    break;
                case "Events":
                    await LoadEvents(gs);
                    break;
                case "Guild":
                    await LoadGuild(gs);
                    break;
                case "Contests":
                    await LoadContests(gs);
                    break;
                case "PvP":
                    await LoadPvp(gs);
                    break;
                case "More":
                    await LoadMore(gs);
                    break;
                case "Friends":
                    var f = await Api.Server("friend_list", null, gs); rows = f["friends"].AsArray().ToList(); On.FriendCode = f["code"]?.ToString();
                    foreach (var r in rows) list.Items.Add($"{r["name"]}   badges {((JsonArray)r["badges"])?.Count ?? 0}   seen {DateTimeOffset.FromUnixTimeSeconds(r["seen"].GetValue<long>()).LocalDateTime:g}");
                    if (rows.Count == 0) list.Items.Add("No friends yet. Add one with their friend code.");
                    info.Text = $"Your friend code: {On.FriendCode}";
                    Act("Add a friend by code", AddFriend, true);
                    Act("Remove selected friend", RemoveFriend);
                    Act("Report selected friend", ReportFriend);
                    Act("Copy my friend code", async () => { Clipboard.SetText(On.FriendCode ?? ""); App.Toast("Friend code copied."); await Task.CompletedTask; });
                    break;
            }
        }
        catch (Exception ex) { list.Items.Add("Problem: " + ex.Message); App.Toast(ex.Message, true); }
    }

    // ---------- Wonder Trade, gifts, events ----------
    internal static string MapItem(string key)
    {
        if (key == null) return null;
        switch (key) { case "pkm_balls": return "pokeball"; case "pkm_great_balls": return "greatball"; case "pkm_ultra_balls": return "ultraball"; case "pkm_master_balls": return "masterball"; case "pkm_potions": return "potion"; case "pkm_revive": return "revive"; }
        if (key.StartsWith("pkm_item_")) { var n = key[9..].Replace("-", ""); return Items.Get(n) != null ? n : null; }
        return null;
    }
    string GiftText(JsonNode r)
    {
        var g = r["gift"]; var k = r["kind"].ToString();
        return k == "coins" ? $"{g["coins"]} coins" : k == "item" ? $"{g["n"]} x {g["label"]}" : k == "mon" ? $"a {Api.Cap(g["mon"]["s"].ToString())} Lv{g["mon"]["l"]}" : k;
    }
    async Task ApplyGift(string kind, JsonNode g, string from)
    {
        var gs = App.GS;
        if (kind == "coins") { int c = g["coins"].GetValue<int>(); gs.Coins += c; App.Toast($"{from} sent you {c} coins!"); }
        else if (kind == "item") { var mine = MapItem(g["item"]?.ToString()); int n = g["n"]?.GetValue<int>() ?? 1; if (mine != null) { gs.Add(mine, n); App.Toast($"You got {n} x {Items.Get(mine).Name} from {from}."); } else App.Toast($"{from} sent {g["label"]}, which does not exist in this app yet."); }
        else if (kind == "mon") await Receive(g["mon"], from);
        Sound.Play("buy"); App.Save(); App.UpdateHeader();
    }
    async Task OpenGift()
    {
        int i = Idx(); if (i < 0) return;
        var r = await Api.Server("fgift_claim", new { id = rows[i]["id"].GetValue<int>() }, App.GS);
        await ApplyGift(r["kind"].ToString(), r["gift"], r["from"]?.ToString()); await Load();
    }
    async Task<JsonNode> PickFriend()
    {
        var f = await Api.Server("friend_list", null, App.GS); var fr = f["friends"].AsArray().ToList();
        if (fr.Count == 0) { App.Toast("Add a friend first (Friends tab).", true); return null; }
        var pick = Dlg.Pick(App, "Choose a friend", "Send to:", fr, x => $"{x["name"]}" + ((bool)x["canGift"] ? "" : "   (already got a gift today)"));
        return pick;
    }
    async Task SendGift(string kind)
    {
        var gs = App.GS; var f = await PickFriend(); if (f == null) return;
        if (!(bool)f["canGift"]) { App.Toast("One gift per friend per day.", true); return; }
        if (kind == "coins")
        {
            var a = Dlg.Input(App, "Send coins", $"How many coins (1-1000)? You have {gs.Coins}.", "100"); if (!int.TryParse(a, out var n) || n < 1) return;
            n = Math.Min(n, Math.Min(1000, gs.Coins)); if (n < 1) { App.Toast("Not enough coins.", true); return; }
            await Api.Server("fgift_send", new { to = f["pid"].GetValue<int>(), kind = "coins", amount = n }, gs); gs.Coins -= n; App.Save(); App.UpdateHeader(); App.Toast($"Sent {n} coins to {f["name"]}.");
        }
        else
        {
            var m = PickMine("Send as a gift"); if (m == null) return;
            if (gs.Party.Count + gs.Box.Count < 2) { App.Toast("Keep at least one Pokemon.", true); return; }
            await Api.Server("fgift_send", new { to = f["pid"].GetValue<int>(), kind = "mon", mon = Api.ToServerMon(m) }, gs); Remove(m); App.Save(); App.Toast($"{m.Display} was sent to {f["name"]}.");
        }
        await Load();
    }
    async Task WonderSend()
    {
        var gs = App.GS; var m = PickMine("Wonder Trade"); if (m == null) return;
        if (gs.Party.Count + gs.Box.Count < 2) { App.Toast("Keep at least one Pokemon.", true); return; }
        if (!Dlg.Yes(App, "Wonder Trade", $"Trade {m.Display} for a surprise Pokemon? You cannot take it back once it is matched.")) return;
        var r = await Api.Server("wonder_send", new { mon = Api.ToServerMon(m) }, gs); Remove(m); App.Save();
        if ((bool)r["matched"]) await Receive(r["mon"], r["from"]?.ToString()); else App.Toast($"{m.Display} is waiting for a partner. Check back later.");
        await Load();
    }
    async Task WonderCollect()
    {
        int n = 0;
        foreach (var r in rows.Where(x => (bool)x["matched"]).ToList()) { var c = await Api.Server("wonder_claim", new { id = r["id"].GetValue<int>() }, App.GS); await Receive(c["mon"], c["from"]?.ToString()); n++; }
        if (n == 0) App.Toast("Nothing is ready yet."); await Load();
    }
    async Task WonderCancel()
    {
        int i = Idx(); if (i < 0 || (bool)rows[i]["matched"]) return;
        var r = await Api.Server("wonder_cancel", new { id = rows[i]["id"].GetValue<int>() }, App.GS); await Receive(r["mon"], null); await Load();
    }
    JsonNode ev;
    async Task LoadEvents(GameState gs)
    {
        ev = await Api.Server("events", null, gs);
        var g = ev["gift"]; var r = ev["raid"]; var o = ev["outbreak"];
        list.Items.Add($"Weekly gift: {g["title"]}   " + ((bool)g["claimed"] ? "(opened)" : "READY to open"));
        long total = r["total"].GetValue<long>(), hp = r["hp"].GetValue<long>();
        list.Items.Add($"Raid: {Api.Cap(r["species"].ToString())} Lv{r["level"]}   team damage {total:N0} / {hp:N0}   ({r["players"]} trainers)");
        list.Items.Add($"Your raid damage: {r["mine"]:N0}   fights today: {r["hitsToday"]}/5" + ((bool)r["claimed"] ? "   (reward claimed)" : ""));
        list.Items.Add($"Safari outbreak: lots of {Api.Cap(o["species"].ToString())} and a better shiny chance this week");
        info.Text = "Weekly events from your server. The raid is shared with everyone online, 5 fights a day.";
        Act("Open weekly gift", async () => { var c = await Api.Server("gift_claim", new { id = ev["gift"]["id"].ToString() }, gs); gs.Coins += c["coins"]?.GetValue<int>() ?? 0; foreach (var it in c["items"]?.AsArray() ?? new JsonArray()) { var mine = MapItem(it[0]?.ToString()); if (mine != null) gs.Add(mine, it[1]?.GetValue<int>() ?? 1); } Sound.Play("buy"); App.Save(); App.UpdateHeader(); App.Toast("Gift opened!"); await Load(); }, true);
        Act("Fight the raid boss (10 turns)", RaidFight);
        Act("Claim raid reward", async () => { var c = await Api.Server("raid_claim", new { id = ev["raid"]["id"].ToString() }, gs); gs.Coins += c["coins"]?.GetValue<int>() ?? 0; foreach (var it in c["items"]?.AsArray() ?? new JsonArray()) { var mine = MapItem(it[0]?.ToString()); if (mine != null) gs.Add(mine, it[1]?.GetValue<int>() ?? 1); } Sound.Play("badge"); App.Save(); App.UpdateHeader(); App.Toast("Raid reward claimed!"); await Load(); });
        Act("Hunt the outbreak Pokemon", async () => { App.Go("Battle"); await App.Pages_Battle().FindWildOf(ev["outbreak"]["species"].ToString(), 8); });
    }
    async Task RaidFight()
    {
        var gs = App.GS; var r = ev["raid"];
        if (r["hitsToday"].GetValue<int>() >= 5) { App.Toast("You fought the raid 5 times today.", true); return; }
        var boss = await Api.Build(r["species"].ToString(), Math.Clamp(r["level"].GetValue<int>(), 1, 100));
        boss.Base[0] = 400; boss.CurHp = boss.MaxHp; foreach (var m in boss.Moves) { m.Pp = 99; m.MaxPp = 99; }
        string rid = r["id"].ToString();
        await App.Pages_Battle().StartRaid(boss, 10, async (res, dealt) =>
        {
            int dmg = Math.Min(60000, dealt * 40);
            try { var h = await Api.Server("raid_hit", new { id = rid, dmg }, gs); App.Track("raid"); App.Go("Online"); App.Toast($"You dealt {dmg:N0} raid damage! Team total {h["total"]:N0}."); Sound.Play("badge"); mode = "Events"; await Load(); }
            catch (Exception ex) { App.Toast(ex.Message, true); }
        });
    }

    // ---------- Guilds ----------
    static readonly string[] Phrases = {
        "Hello everyone!", "Looking for {x}!", "Offering {x} on the GTS.", "Anyone up for a live battle?", "Join my guild! Tag: {x}", "Thanks for the trade!", "GG!", "Who wants to Wonder Trade?",
        "The shared raid boss is almost down!", "Just caught a shiny {x}!", "Need help with our guild raid!", "Good luck, trainers!", "Raid time! Everyone fight the guild boss", "Welcome to the guild!", "Thanks for the help!", "Saving guild points for {x}." };
    static readonly int[] PhraseKind = { 0, 1, 1, 0, 2, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1 }; // 0 none, 1 species, 2 tag
    JsonNode guild;
    async Task LoadGuild(GameState gs)
    {
        guild = await Api.Server("guild_info", null, gs);
        if (gview == "top")
        {
            var t = await Api.Server("guild_top", null, gs);
            foreach (var r in t["top"].AsArray()) list.Items.Add($"#{r["rank"]}  [{r["tag"]}] {r["name"]}   {r["score"]:N0} pts   {r["members"]} members" + ((bool)r["me"] ? "   (your guild)" : ""));
            info.Text = "Guild ranking this week.";
        }
        if (guild["guild"] == null || guild["guild"].GetValueKind() == System.Text.Json.JsonValueKind.Null)
        {
            if (gview != "top") { list.Items.Add("You are not in a guild."); info.Text = "Join a guild with its tag, or make your own."; }
            Act("Create a guild", async () => { var n = Dlg.Input(App, "New guild", "Guild name:", ""); if (string.IsNullOrWhiteSpace(n)) return; var tg = Dlg.Input(App, "New guild", "Tag (2-4 letters or numbers):", ""); if (string.IsNullOrWhiteSpace(tg)) return; await Api.Server("guild_create", new { name = n, tag = tg }, gs); gview = "members"; await Load(); }, true);
            Act("Join a guild by tag", async () => { var tg = Dlg.Input(App, "Join guild", "Guild tag:", ""); if (string.IsNullOrWhiteSpace(tg)) return; await Api.Server("guild_join", new { tag = tg }, gs); gview = "members"; await Load(); });
            Act(gview == "top" ? "Back" : "Top guilds", async () => { gview = gview == "top" ? "members" : "top"; await Load(); });
            return;
        }
        var g = guild["guild"]; var raid = guild["raid"];
        if (gview == "members") { foreach (var m in guild["members"].AsArray()) list.Items.Add($"{(m["role"]?.ToString() is "leader" ? "[leader] " : m["role"]?.ToString() is "officer" ? "[officer] " : "")}{m["name"]}   boss damage {m["dmg"]:N0}"); }
        else if (gview == "chat")
        {
            var c = await Api.Server("guild_chat_list", null, gs);
            foreach (var r in c["chat"].AsArray()) { int k = r["msg"].GetValue<int>(); var txt = k >= 0 && k < Phrases.Length ? Phrases[k].Replace("{x}", r["sp"] == null ? "?" : Api.Cap(r["sp"].ToString())) : "."; list.Items.Add($"{r["name"]}: {txt}"); }
            if (list.Items.Count == 0) list.Items.Add("No messages yet.");
            list.TopIndex = Math.Max(0, list.Items.Count - 12);
        }
        long total = raid["total"].GetValue<long>(), hp = raid["hp"].GetValue<long>();
        info.Text = $"[{g["tag"]}] {g["name"]}\nBoss: {Api.Cap(raid["species"].ToString())} Lv{raid["level"]}\nGuild damage {total:N0} / {hp:N0}\nYours: {raid["mine"]:N0}   fights today {raid["hitsToday"]}/3" + ((bool)raid["claimed"] ? "\n(reward claimed)" : "");
        Act("Fight the guild boss (10 turns)", async () => await GuildFight(), true);
        Act("Claim guild boss reward", async () => { var r = await Api.Server("guild_raid_claim", new { id = raid["id"].ToString() }, gs); gs.Coins += r["coins"]?.GetValue<int>() ?? 0; foreach (var it in r["items"]?.AsArray() ?? new JsonArray()) { var mine = MapItem(it[0]?.ToString()); if (mine != null) gs.Add(mine, it[1]?.GetValue<int>() ?? 1); } Sound.Play("badge"); App.Save(); App.UpdateHeader(); App.Toast("Guild reward claimed!"); await Load(); });
        Act("Members", async () => { gview = "members"; await Load(); });
        Act("Guild chat", async () => { gview = "chat"; await Load(); });
        Act("Say something in chat", async () =>
        {
            var pick = Dlg.Pick(App, "Guild chat", "Choose a message:", Enumerable.Range(0, Phrases.Length).Select(i => new Phrase(i, Phrases[i])).ToList(), x => x.Text); if (pick == null) return;
            string sp = ""; if (PhraseKind[pick.Idx] > 0) { sp = Dlg.Input(App, "Guild chat", PhraseKind[pick.Idx] == 2 ? "Guild tag:" : "Pokemon name:", "") ?? ""; sp = sp.Trim().ToLowerInvariant().Replace(' ', '-'); if (sp == "") return; }
            await Api.Server("guild_chat_post", new { msg = pick.Idx, sp }, gs); gview = "chat"; await Load();
        });
        Act("Top guilds", async () => { gview = "top"; await Load(); });
        Act("Leave guild", async () => { if (Dlg.Yes(App, "Leave guild", "Leave your guild?")) { await Api.Server("guild_leave", null, gs); gview = "members"; await Load(); } });
    }
    async Task Matches()
    {
        var gs = App.GS; var have = gs.Party.Concat(gs.Box).Select(m => m.Species).Distinct().Take(300).ToList();
        var r = await Api.Server("trade_match", new { have, wish = gs.Wishlist.Take(20).ToList() }, gs);
        string Line(JsonNode o) => $"{Api.Cap(o["mon"]["s"].ToString())} Lv{o["mon"]["l"]} from {o["owner"]}, wants {Api.Cap(o["want"]?.ToString() ?? "?")}";
        var fill = r["fill"].AsArray().Select(Line).Take(8).ToList(); var wish = r["wish"].AsArray().Select(Line).Take(8).ToList();
        Dlg.Info(App, "GTS matches", "Offers you can fill (they want something you own):\n" + (fill.Count == 0 ? "none" : string.Join("\n", fill)) + "\n\nYour wish list:\n" + (wish.Count == 0 ? "none" : string.Join("\n", wish)));
    }
    async Task TradeChat()
    {
        var gs = App.GS;
        while (true)
        {
            var c = await Api.Server("chat_list", new { since = 0 }, gs);
            var lines = new List<string>();
            foreach (var r in c["chat"].AsArray()) { int k = r["msg"].GetValue<int>(); var txt = k >= 0 && k < Phrases.Length ? Phrases[k].Replace("{x}", r["sp"] == null ? "?" : Api.Cap(r["sp"].ToString())) : "."; lines.Add($"{r["name"]}: {txt}"); }
            if (lines.Count == 0) lines.Add("No messages yet.");
            var shown = lines.Skip(Math.Max(0, lines.Count - 10)).ToList();
            if (!Dlg.Yes(App, "Trade chat", string.Join("\n", shown) + "\n\nSay something?")) return;
            var pick = Dlg.Pick(App, "Trade chat", "Choose a message:", Enumerable.Range(0, 12).Select(i => new Phrase(i, Phrases[i])).ToList(), x => x.Text); if (pick == null) continue;
            string sp = ""; if (PhraseKind[pick.Idx] > 0) { sp = Dlg.Input(App, "Trade chat", PhraseKind[pick.Idx] == 2 ? "Guild tag:" : "Pokemon name:", "") ?? ""; sp = sp.Trim().ToLowerInvariant().Replace(' ', '-'); if (sp == "") continue; }
            try { await Api.Server("chat_post", new { msg = pick.Idx, sp }, gs); } catch (Exception ex) { App.Toast(ex.Message, true); }
        }
    }
    async Task GuildFight()

    {
        var gs = App.GS; var raid = guild["raid"];
        if (raid["hitsToday"].GetValue<int>() >= 3) { App.Toast("You fought the guild boss 3 times today.", true); return; }
        var boss = await Api.Build(raid["species"].ToString(), Math.Clamp(raid["level"].GetValue<int>(), 1, 100));
        boss.Base[0] = 400; boss.CurHp = boss.MaxHp; foreach (var m in boss.Moves) { m.Pp = 99; m.MaxPp = 99; }
        string rid = raid["id"].ToString();
        await App.Pages_Battle().StartRaid(boss, 10, async (res, dealt) =>
        {
            int dmg = Math.Min(60000, dealt * 40);
            try { var h = await Api.Server("guild_raid_hit", new { id = rid, dmg }, gs); App.Track("raid"); App.Go("Online"); App.Toast($"You dealt {dmg:N0} guild damage!"); Sound.Play("badge"); mode = "Guild"; gview = "members"; await Load(); }
            catch (Exception ex) { App.Toast(ex.Message, true); }
        });
    }

    // ---------- History, rating, community goal ----------
    async Task LoadMore(GameState gs)
    {
        if (moreView == "history")
        {
            var h = await Api.Server("trade_history", null, gs);
            foreach (var r in h["history"].AsArray()) list.Items.Add($"{r["kind"]}:  gave {Api.Cap(r["gave"]?["s"]?.ToString() ?? "?")} Lv{r["gave"]?["l"]}  got {Api.Cap(r["got"]?["s"]?.ToString() ?? "?")} Lv{r["got"]?["l"]}   with {r["partner"]}");
            if (list.Items.Count == 0) list.Items.Add("No trades yet.");
            info.Text = "Your last trades (GTS, Wonder and gifts).";
        }
        else if (moreView == "rating")
        {
            var t = await Api.Server("rating_top", null, gs);
            foreach (var r in t["top"].AsArray()) list.Items.Add($"#{r["rank"]}   {r["name"]}   rating {r["score"]}   {r["wl"]}" + ((bool)r["me"] ? "   (you)" : ""));
            if (list.Items.Count == 0) list.Items.Add("No ranked battles yet.");
            info.Text = $"Ranked ladder.\nYour rating: {t["mine"]}   rank {t["rank"]}";
        }
        else if (moreView == "profile")
        {
            var allm = gs.Party.Concat(gs.Box).ToList();
            list.Items.Add("Public profile: " + (gs.ProfilePublic ? "on" : "off"));
            list.Items.Add($"Background: {gs.ProfileBg + 1} of 8");
            list.Items.Add("Favorites: " + (gs.ProfileFavs.Count == 0 ? "none" : string.Join(", ", gs.ProfileFavs.Select(u => allm.FirstOrDefault(m => m.Uid == u)?.Display ?? "?"))));
            info.Text = "Your trainer profile. Friends open it with your friend code and can like it.";
            try
            {
                var lk = await Api.Server("profile_likes", null, gs); list.Items.Add($"Likes: {lk["likes"]}");
                foreach (var w in lk["who"].AsArray()) list.Items.Add($"   liked by {w["name"]}   {DateTimeOffset.FromUnixTimeSeconds(w["created"].GetValue<long>()).LocalDateTime:d}");
            }
            catch { list.Items.Add("Likes: upload the new server file extra.php to see who liked you."); }
            Act("Turn public on / off", async () => { gs.ProfilePublic = !gs.ProfilePublic; await PushProfile(); await Load(); }, true);
            Act("Next background", async () => { gs.ProfileBg = (gs.ProfileBg + 1) % 8; await PushProfile(); await Load(); });
            Act("Pick 3 favorites", async () => { await ProfileFavs(); await Load(); });
            Act("Like a profile by friend code", async () =>
            {
                var c = Dlg.Input(App, "Like a profile", "Friend code:", ""); if (string.IsNullOrWhiteSpace(c)) return;
                var r = await Api.Server("profile_like", new { code = c }, gs); App.Toast($"Liked! That profile has {r["likes"]} like(s).");
            });
            Act("Back", async () => { moreView = ""; await Load(); });
            return;
        }
        else if (moreView == "goal")
        {
            var c = (await Api.Server("community", null, gs))["community"];
            string sp = c["species"]?.ToString() ?? "?"; long total = c["total"]?.GetValue<long>() ?? 0, goal = c["goal"]?.GetValue<long>() ?? 0;
            list.Items.Add($"Community goal: catch {Api.Cap(sp)}");
            list.Items.Add($"Everyone together: {total:N0} / {goal:N0}   ({c["players"]} trainers)");
            list.Items.Add($"Your catches counted: {c["mine"]}" + ((bool)c["claimed"] ? "   (reward claimed)" : ""));
            list.Items.Add($"Reward: a {Api.Cap(sp)} with a special move ({Api.Cap(c["move"]?.ToString() ?? "?")}) and 2000 coins.");
            info.Text = "When the goal is reached, every helper can claim a prize.";
            Act("Report one catch of " + Api.Cap(sp), async () =>
            {
                var own = gs.Party.Concat(gs.Box).FirstOrDefault(m => m.Species == sp);
                if (own == null) { App.Toast($"You need to own a {Api.Cap(sp)} first.", true); return; }
                var r = await Api.Server("community_catch", new { id = c["id"].ToString(), species = sp }, gs); App.Toast($"Counted! Team total {r["total"]:N0} / {r["goal"]:N0}."); await Load();
            }, true);
            Act("Claim the reward", async () =>
            {
                var r = await Api.Server("community_claim", new { id = c["id"].ToString() }, gs); gs.Coins += r["coins"]?.GetValue<int>() ?? 0; await Receive(r["mon"], null); Sound.Play("badge"); App.Save(); App.UpdateHeader(); await Load();
            });
            Act("Back", async () => { moreView = ""; await Load(); });
            return;
        }
        else
        {
            list.Items.Add("Trade history: your last 50 trades.");
            list.Items.Add("Ranked ladder: the live battle rating board.");
            list.Items.Add("Community goal: everyone catches one species together.");
            info.Text = "More online things from your server.";
        }
        if (moreView != "goal")
        {
            Act("Trade history", async () => { moreView = "history"; await Load(); }, moreView == "history");
            Act("Ranked ladder", async () => { moreView = "rating"; await Load(); }, moreView == "rating");
            Act("Community goal", async () => { moreView = "goal"; await Load(); });
            Act("My profile", async () => { moreView = "profile"; await Load(); });
        }
    }
    async Task WishMenu()
    {
        var gs = App.GS; var opts = new[] { "Add a Pokemon I want...", "Remove one from my wish list", "Show my wish list" };
        var pick = Dlg.Pick(App, "Wish list", "Offers for these Pokemon are marked [WISH] on the GTS.", opts, x => x); if (pick == null) return;
        if (pick == opts[0])
        {
            var n = Dlg.Input(App, "Wish list", "Pokemon name (e.g. dratini):", ""); if (string.IsNullOrWhiteSpace(n)) return; n = n.Trim().ToLowerInvariant().Replace(' ', '-');
            try { await Api.Get($"https://pokeapi.co/api/v2/pokemon-species/{n}"); } catch { App.Toast("I do not know a Pokemon called " + n + ".", true); return; }
            if (!gs.Wishlist.Contains(n)) gs.Wishlist.Add(n); App.Save(); App.Toast(Api.Cap(n) + " added to your wish list."); await Load();
        }
        else if (pick == opts[1])
        {
            if (gs.Wishlist.Count == 0) { App.Toast("Your wish list is empty.", true); return; }
            var w = Dlg.Pick(App, "Wish list", "Remove which one?", gs.Wishlist, x => Api.Cap(x)); if (w == null) return; gs.Wishlist.Remove(w); App.Save(); await Load();
        }
        else Dlg.Info(App, "Wish list", gs.Wishlist.Count == 0 ? "Your wish list is empty." : string.Join(", ", gs.Wishlist.Select(Api.Cap)));
    }

    // ---------- PvP ----------
    async Task LoadPvp(GameState gs)
    {
        list.Items.Add("Battle another player with this app. You use your party.");
        list.Items.Add("Host: you get a code and send it to your friend.");
        list.Items.Add("Join: type the code your friend sent you.");
        list.Items.Add("Both players need this native app (v2.1 or newer).");
        list.Items.Add("Ranked battles change both players' rating on your server.");
        info.Text = "Player vs player over your game server. The host's PC runs the rules, so keep the app open during the battle.";
        Act("Host a friendly battle", () => HostPvp(false), true);
        Act("Host a ranked battle", () => HostPvp(true));
        Act("Join with a code", JoinPvp);
        bool node = Api.BaseUrl != Api.ServerBase;
        if (node)
        {
            try { var qs = await Api.Server("queue_size", null, gs); list.Items.Add($"Quick match: {qs["waiting"]} waiting now, {qs["battles"]} battles in progress."); } catch { list.Items.Add("Quick match: the server did not answer."); }
            Act("Quick match (ranked)", QuickMatch, true);
            Act("Refresh the queue size", async () => await Load());
        }
        else list.Items.Add("Quick match needs the Node server (Settings > Server address).");
    }
    async Task QuickMatch()
    {
        var gs = App.GS; await Api.EnsureParty(gs); var team = MyTeamJson();
        if (team.Count == 0) { App.Toast("Heal your Pokemon first.", true); return; }
        var r = await Api.Server("queue_join", new { team, app = "native1" }, gs);
        if (!(r["matched"]?.GetValue<bool>() ?? false))
        {
            r = WaitForQuickMatch();
            if (r == null) { try { await Api.Server("queue_leave", null, gs); } catch { } App.Toast("No opponent found. You left the queue."); return; }
        }
        int id = r["id"].GetValue<int>();
        if (r["role"]?.ToString() == "guest") { App.Pages_Pvp().Begin(id, r["host"]?.ToString() ?? "Host"); App.Go("Pvp"); return; }
        var g = await Api.Server("live_get", new { id }, gs);
        await App.Pages_Battle().StartPvpHost(id, true, gs.Online?.Name ?? gs.Trainer, g);
    }

    JsonNode WaitForQuickMatch()
    {
        JsonNode got = null; bool busy2 = false;
        using var f = new Form { Text = "Quick match", Width = 460, Height = 210, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, BackColor = T.Bg, ForeColor = T.Text, Font = T.Body };
        f.HandleCreated += (_, _) => T.DarkTitleBar(f);
        var l1 = new Lbl("Looking for an opponent...", T.Big) { Left = 20, Top = 18 };
        var l2 = new Lbl("Ranked battle with a player of a similar rating.", T.Body, T.Muted) { Left = 20, Top = 60 };
        var cancel = new Btn { Text = "Cancel", Left = 310, Top = 110, Width = 120 }; cancel.Click += (_, _) => f.DialogResult = DialogResult.Cancel;
        f.Controls.AddRange(new Control[] { l1, l2, cancel });
        var tm = new System.Windows.Forms.Timer { Interval = 2000 }; var started = DateTime.Now;
        tm.Tick += async (_, _) =>
        {
            if (busy2) return; busy2 = true;
            try
            {
                var s = await Api.Server("queue_status", null, App.GS);
                if (s["matched"]?.GetValue<bool>() == true) { got = s; f.DialogResult = DialogResult.OK; }
                else { l2.Text = $"{s["waiting"]} waiting. Time: {(int)(DateTime.Now - started).TotalSeconds} s"; if ((DateTime.Now - started).TotalSeconds > 110) f.DialogResult = DialogResult.Cancel; }
            }
            catch { }
            busy2 = false;
        };
        tm.Start(); f.ShowDialog(App); tm.Stop();
        return got;
    }
    internal List<JsonNode> MyTeamJson() => App.GS.Party.Where(p => p.CurHp > 0).Take(6).Select(p => (JsonNode)Api.ToServerMon(p)).ToList();

    async Task HostPvp(bool ranked)
    {
        var gs = App.GS; await Api.EnsureParty(gs); var team = MyTeamJson();
        if (team.Count == 0) { App.Toast("Heal your Pokemon first.", true); return; }
        var r = await Api.Server("live_create", new { team = team, ranked }, gs);
        int id = r["id"].GetValue<int>(); string code = r["code"].ToString();
        var joined = WaitForGuest(id, code);
        if (joined == null) { try { await Api.Server("live_leave", new { id }, gs); } catch { } App.Toast("Nobody joined. The battle was closed."); return; }
        await App.Pages_Battle().StartPvpHost(id, ranked, gs.Online?.Name ?? gs.Trainer, joined);
    }

    internal JsonNode WaitForGuest(int id, string code)
    {
        JsonNode got = null; bool busy2 = false;
        using var f = new Form { Text = "Waiting for your opponent", Width = 460, Height = 230, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, BackColor = T.Bg, ForeColor = T.Text, Font = T.Body };
        f.HandleCreated += (_, _) => T.DarkTitleBar(f);
        var l1 = new Lbl("Send this code to your friend:", T.Body, T.Muted) { Left = 20, Top = 16 };
        var l2 = new Lbl(code, T.F(30, FontStyle.Bold), T.Accent) { Left = 20, Top = 44 };
        var l3 = new Lbl("Waiting for them to join...", T.Body, T.Muted) { Left = 20, Top = 104 };
        var copy = new Btn { Text = "Copy code", Left = 20, Top = 140, Width = 130 }; copy.Click += (_, _) => Clipboard.SetText(code);
        var cancel = new Btn { Text = "Cancel", Left = 310, Top = 140, Width = 120 }; cancel.Click += (_, _) => f.DialogResult = DialogResult.Cancel;
        f.Controls.AddRange(new Control[] { l1, l2, l3, copy, cancel });
        var tm = new System.Windows.Forms.Timer { Interval = 2000 }; var started = DateTime.Now;
        tm.Tick += async (_, _) =>
        {
            if (busy2) return; busy2 = true;
            try
            {
                var g = await Api.Server("live_get", new { id }, App.GS);
                if (g["status"]?.ToString() == "live") { got = g; f.DialogResult = DialogResult.OK; }
                else if ((DateTime.Now - started).TotalMinutes > 10) f.DialogResult = DialogResult.Cancel;
            }
            catch { }
            busy2 = false;
        };
        tm.Start(); f.ShowDialog(App); tm.Stop();
        return got;
    }

    async Task JoinPvp()
    {
        var gs = App.GS; await Api.EnsureParty(gs); var team = MyTeamJson();
        if (team.Count == 0) { App.Toast("Heal your Pokemon first.", true); return; }
        var code = Dlg.Input(App, "Join a battle", "Battle code from your friend:", ""); if (string.IsNullOrWhiteSpace(code)) return;
        var r = await Api.Server("live_join", new { code, team = team }, gs);
        App.Pages_Pvp().Begin(r["id"].GetValue<int>(), r["host"]?.ToString() ?? "Host");
        App.Go("Pvp");
    }

    // ---------- Contests ----------
    static readonly string[] Cats = { "cool", "beauty", "cute", "smart", "tough" };
    int ContestScore(Mon m, string c, List<string> appeals)
    {
        int a = c switch { "cool" => m.Stat(1) + m.Stat(3), "beauty" => m.Stat(4) + m.Stat(0), "cute" => m.Stat(2) + m.Stat(4), "smart" => m.Stat(3) + m.Stat(5), _ => m.Stat(1) + m.Stat(2) };
        string[] types = c switch { "cool" => new[] { "fire", "fighting", "dragon" }, "beauty" => new[] { "water", "fairy", "ice" }, "cute" => new[] { "normal", "fairy", "electric" }, "smart" => new[] { "psychic", "ghost", "dark" }, _ => new[] { "rock", "ground", "steel", "fighting" } };
        int score = a / 2 * 3;
        foreach (var mv in m.Moves) { int roll = Api.Rng.Next(10, 90); bool fit = types.Contains(mv.Type); int pts = roll + (fit ? 25 : 0); score += pts; appeals.Add($"{mv.Name}: {pts} points" + (fit ? " (fits the contest!)" : "")); }
        return Math.Clamp(score, 0, 999);
    }
    async Task LoadContests(GameState gs)
    {
        var r = await Api.Server("contest_board", new { cat }, gs);
        foreach (var e in r["entries"].AsArray()) list.Items.Add($"#{e["rank"]}   {e["name"]}   {Api.Cap(e["mon"]["s"].ToString())} Lv{e["mon"]["l"]}   {e["score"]} pts" + ((bool)e["me"] ? "   (you)" : ""));
        if (r["entries"].AsArray().Count == 0) list.Items.Add("No entries this week yet. Be the first!");
        info.Text = $"Contest: {Api.Cap(cat)}   week {r["week"]}\nYour Pokemon's stats and moves make the score. Moves that fit the theme score extra.";
        Act($"Category: {Api.Cap(cat)} (tap to change)", async () => { cat = Cats[(Array.IndexOf(Cats, cat) + 1) % Cats.Length]; await Load(); });
        Act("Enter a Pokemon", async () =>
        {
            var m = PickMine("Enter the contest"); if (m == null) return;
            var ap = new List<string>(); int score = ContestScore(m, cat, ap);
            await Api.Server("contest_enter", new { cat, mon = Api.ToServerMon(m), score }, gs); Sound.Play("badge");
            Dlg.Info(App, "Contest result", $"{m.Display} appeals in the {Api.Cap(cat)} contest!\n\n" + string.Join("\n", ap) + $"\n\nTotal: {score} points"); await Load();
        }, true);
        Act("Collect last week's prize", async () => { var c = await Api.Server("contest_claim", new { cat }, gs); gs.Coins += c["coins"].GetValue<int>(); Sound.Play("badge"); App.Save(); App.UpdateHeader(); App.Toast($"You placed #{c["rank"]} and won {c["coins"]} coins!"); await Load(); });
    }

    async Task Register()
    {
        var gs = App.GS;
        var name = Dlg.Input(App, "Online account", "Pick an online name (max 16 letters):", gs.Trainer); if (string.IsNullOrWhiteSpace(name)) return;
        var r = await Api.Server("register", new { name });
        gs.Online = new OnlineInfo { Pid = r["pid"].GetValue<int>(), Sec = r["sec"].GetValue<string>(), Name = r["name"].GetValue<string>() };
        App.Save(); App.Backup(); App.Toast("Online account created."); Sound.Play("start"); await Load();
    }

    int Idx() => list.SelectedIndex >= 0 && list.SelectedIndex < rows.Count ? list.SelectedIndex : -1;

    internal async Task Receive(JsonNode monJson, string from)
    {
        var m = await Api.FromServerMon(monJson); var gs = App.GS;
        if (gs.Party.Count < 6) gs.Party.Add(m); else gs.Box.Add(m);
        App.NoteCaught(m); App.Save(); App.UpdateHeader();
        Sound.Play("catch"); App.Toast($"You received {m.Display} Lv{m.Level}" + (from != null ? " from " + from : "") + ".");
    }

    internal Mon PickMine(string title)
    {
        var gs = App.GS; var all = gs.Party.Concat(gs.Box).ToList();
        return Dlg.Pick(App, title, "Choose one of your Pokemon:", all, p => $"{p.Display} Lv{p.Level}   ({p.Name})");
    }
    internal void Remove(Mon m) { var gs = App.GS; gs.Party.Remove(m); gs.Box.Remove(m); if (gs.Party.Count == 0 && gs.Box.Count > 0) { gs.Party.Add(gs.Box[0]); gs.Box.RemoveAt(0); } }

    async Task Offer()
    {
        var gs = App.GS; var m = PickMine("Offer on GTS"); if (m == null) return;
        if (gs.Party.Count + gs.Box.Count < 2) { App.Toast("Keep at least one Pokemon.", true); return; }
        var want = Dlg.Input(App, "GTS", "Which species do you want back? (e.g. pikachu; empty = anything)", ""); if (want == null) return;
        await Api.Server("trade_create", new { mon = Api.ToServerMon(m), want = want.ToLowerInvariant().Replace(' ', '-') }, gs);
        Remove(m); App.Save(); App.Toast($"{m.Display} is on the GTS."); await Load();
    }
    async Task AcceptOffer()
    {
        int i = Idx(); if (i < 0) return; var gs = App.GS;
        var m = PickMine("Offer your Pokemon"); if (m == null) return;
        var r = await Api.Server("trade_accept", new { id = rows[i]["id"].GetValue<int>(), mon = Api.ToServerMon(m) }, gs);
        Remove(m); await Receive(r["mon"], rows[i]["owner"]?.ToString()); await Load();
    }
    async Task Collect()
    {
        var gs = App.GS; int n = 0;
        foreach (var r in rows.Where(x => x["status"].ToString() == "done").ToList())
        { var c = await Api.Server("trade_claim", new { id = r["id"].GetValue<int>() }, gs); await Receive(c["mon"], c["from"]?.ToString()); n++; }
        if (n == 0) App.Toast("Nothing to collect yet."); await Load();
    }
    async Task Cancel()
    {
        int i = Idx(); if (i < 0 || rows[i]["status"].ToString() != "open") return;
        var r = await Api.Server("trade_cancel", new { id = rows[i]["id"].GetValue<int>() }, App.GS); await Receive(r["mon"], null); await Load();
    }
    async Task Deposit()
    {
        var gs = App.GS; var m = PickMine("Store in Home"); if (m == null) return;
        if (gs.Party.Count + gs.Box.Count < 2) { App.Toast("Keep at least one Pokemon.", true); return; }
        await Api.Server("home_deposit", new { mon = Api.ToServerMon(m) }, gs); Remove(m); App.Save(); await Load();
    }
    async Task Withdraw()
    {
        int i = Idx(); if (i < 0) return;
        var r = await Api.Server("home_withdraw", new { id = rows[i]["id"].GetValue<int>() }, App.GS); await Receive(r["mon"], null); await Load();
    }
    async Task AddFriend()
    {
        var code = Dlg.Input(App, "Add friend", "Friend code (12 digits):", ""); if (string.IsNullOrWhiteSpace(code)) return;
        await Api.Server("friend_add", new { code }, App.GS); App.Toast("Friend added."); await Load();
    }
    async Task ReportFriend()
    {
        int i = Idx(); if (i < 0) return;
        var reasons = new[] { "cheating", "bad-name", "spam", "scam", "other" };
        var why = Dlg.Pick(App, "Report " + rows[i]["name"], "Why do you report this player?", reasons, x => x); if (why == null) return;
        var detail = Dlg.Input(App, "Report", "Details (optional, max 120):", "") ?? "";
        await Api.Server("report", new { target = rows[i]["pid"].GetValue<int>(), reason = why, detail }, App.GS); App.Toast("Report sent. Thank you.");
    }
    async Task PushProfile()
    {
        var gs = App.GS; var all = gs.Party.Concat(gs.Box).ToList();
        var favs = gs.ProfileFavs.Select(u => all.FirstOrDefault(m => m.Uid == u)).Where(m => m != null).Select(m => Api.ToServerMon(m)).ToList();
        var team = gs.Party.Take(6).Select(m => Api.ToServerMon(m)).ToList();
        await Api.Server("profile_full", new { @public = gs.ProfilePublic, team, favs, bg = gs.ProfileBg, look = new { sprite = "red", color = 0, title = gs.Title ?? "" },
            stats = new { dex = gs.Seen.Count, badges = gs.Badges.Count, champs = gs.Champions.Count, shinies = all.Count(m => m.Shiny), caught = gs.Caught.Count } }, gs);
        App.Save();
    }
    async Task ProfileFavs()
    {
        var gs = App.GS; var all = gs.Party.Concat(gs.Box).ToList(); var chosen = new List<string>();
        for (int k = 0; k < 3; k++)
        {
            var left = all.Where(m => !chosen.Contains(m.Uid)).ToList();
            var pick = Dlg.Pick(App, "Favorites", $"Favorite {k + 1} of 3 (Cancel to stop):", left, m => m.Display + " Lv" + m.Level); if (pick == null) break; chosen.Add(pick.Uid);
        }
        gs.ProfileFavs = chosen; await PushProfile();
    }
    async Task RemoveFriend()
    {
        int i = Idx(); if (i < 0) return;
        if (!Dlg.Yes(App, "Remove friend", $"Remove {rows[i]["name"]}?")) return;
        await Api.Server("friend_remove", new { target = rows[i]["pid"].GetValue<int>() }, App.GS); await Load();
    }
}



public record Phrase(int Idx, string Text);









