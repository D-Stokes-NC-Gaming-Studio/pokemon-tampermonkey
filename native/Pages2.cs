using System.Drawing.Drawing2D;

namespace PokemonNative;

public partial class BattlePage : Page
{
    readonly Arena arena = new() { Left = 0, Top = 0, Width = 1000, Height = 300 };
    readonly LogList log = new() { Left = 0, Top = 310, Width = 400, Height = 280 };
    readonly Btn[] mv = new Btn[4];
    readonly Btn bBall = UI.B("Poke Ball", () => { }, false, 125), bBag = UI.B("Bag", () => { }, false, 125), bSwitch = UI.B("Switch", () => { }, false, 125), bRun = UI.B("Run", () => { }, false, 125), bWild = UI.B("Wild battle", () => { }, true, 125), bHorde = UI.B("Horde (5)", () => { }, false, 125), bZone = UI.B("", () => { }, false, 260);
    readonly Btn bMega = UI.B("Mega Evolve", () => { }, false, 260), bReplays = UI.B("Replays", () => { }, false, 260), bZ = UI.B("Z-Move", () => { }, false, 125), bDyna = UI.B("Dynamax", () => { }, false, 125), bTera = UI.B("Terastallize", () => { }, false, 125);
    bool zArmed; readonly Lbl chainLbl = new("", T.Small, T.Muted) { Left = 416, Top = 606 };
    Engine eng; bool busy; DoubleEngine deng; readonly List<DAction> picked = new(); int lastFoe2 = -1, lastMe2 = -1, lastFoe3 = -1, lastMe3 = -1;
    readonly Lbl who = new("", T.Bold, T.Accent) { Left = 0, Top = 600 };
    readonly List<(Mon, int)> pendingXp = new();
    Gym gym; int trainerCoins; bool noRewards; Action<string, int> after; int raidMulti = 1;
    int lastFoe = -1, lastMe = -1; bool noRewards2 => false; Action<string> leagueCb;

    public BattlePage()
    {
        Resize += (_, _) => arena.Width = Math.Max(600, ClientSize.Width - 6);
        for (int i = 0; i < 4; i++)
        {
            int k = i; var b = new Btn { Width = 260, Height = 50, Left = 416 + (i % 2) * 270, Top = 310 + (i / 2) * 56, Enabled = false, Text = "-" };
            b.Click += async (_, _) => await Attack(k); mv[i] = b; Controls.Add(b);
        }
        bBall.Left = 416; bBall.Top = 426; bBag.Left = 549; bBag.Top = 426; bSwitch.Left = 682; bSwitch.Top = 426; bRun.Left = 815; bRun.Top = 426;
        bWild.Left = 416; bWild.Top = 472; bHorde.Left = 549; bHorde.Top = 472; bHorde.Click += async (_, _) => await StartHorde(); bZone.Left = 686; bZone.Top = 472; bMega.Left = 416; bMega.Top = 518; bZ.Left = 416; bZ.Top = 564; bDyna.Left = 549; bDyna.Top = 564; bZ.Click += (_, _) => { zArmed = !zArmed; Sync(); }; bDyna.Click += async (_, _) => await DoDynamax(); bTera.Left = 682; bTera.Top = 564; bTera.Click += (_, _) => { if (eng != null && !eng.Over && !eng.SpecialUsed) { eng.StartTera(eng.Me); Sync(); } }; bReplays.Left = 686; bReplays.Top = 518; bReplays.Click += (_, _) => { using var rf = new ReplayForm(App); rf.ShowDialog(App); }; bMega.Click += async (_, _) => await MegaEvolve();
        bBall.Click += async (_, _) => await Ball(); bBag.Click += async (_, _) => await BagItem(); bSwitch.Click += async (_, _) => await Switch(); bRun.Click += async (_, _) => await Run();
        bWild.Click += (_, _) => FindWild();
        bZone.Click += (_, _) => { var gs = App.GS; int i = Array.FindIndex(Gyms.Zones, z => z.name == gs.Region); gs.Region = Gyms.Zones[(i + 1) % Gyms.Zones.Length].name; Sync(); };
        Controls.AddRange(new Control[] { arena, log, bBall, bBag, bSwitch, bRun, bWild, bZone, bMega, who, bReplays, bZ, bDyna, bTera, chainLbl, bHorde });
    }

    public override void OnShow() { arena.Width = Math.Max(600, ClientSize.Width - 6); Sync(); }
    public override void Redraw() => Sync();
    public bool InBattle => eng != null && !eng.Over;
    public bool Hotkey(Keys k)
    {
        if (k == Keys.W) { if (!busy && !InBattle) { FindWild(); return true; } return false; }
        if (!InBattle || busy) return false;
        switch (k)
        {
            case Keys.D1: case Keys.D2: case Keys.D3: case Keys.D4: { var b = mv[k - Keys.D1]; if (b.Enabled) { b.PerformClick(); return true; } return false; }
            case Keys.B: if (bBall.Enabled) { bBall.PerformClick(); return true; } return false;
            case Keys.I: if (bBag.Enabled) { bBag.PerformClick(); return true; } return false;
            case Keys.S: if (bSwitch.Enabled) { bSwitch.PerformClick(); return true; } return false;
            case Keys.M: if (bMega.Enabled) { bMega.PerformClick(); return true; } return false;
            case Keys.H: if (bHorde.Enabled) { bHorde.PerformClick(); return true; } return false;
            case Keys.R: if (bRun.Enabled) { bRun.PerformClick(); return true; } return false;
        }
        return false;
    }

    void Sync()
    {
        var gs = App.GS; if (gs == null) return;
        bool inB = eng != null && !eng.Over; deng = eng as DoubleEngine; bool dbl = deng != null;
        var actor = dbl ? CurActor() : eng?.Me;
        who.Text = dbl && inB && actor != null ? $"Choose a move for {actor.Display}" : "";
        for (int i = 0; i < 4; i++)
        {
            var m = inB && actor != null && i < actor.Moves.Count ? actor.Moves[i] : null;
            mv[i].Text = m == null ? "-" : $"{m.Name}   ({Api.Cap(m.Type)} {m.Power})   PP {m.Pp}/{m.MaxPp}";
            mv[i].Tint = m == null ? null : T.TypeColor(m.Type);
            mv[i].Enabled = inB && !busy && m != null && m.Pp > 0;
        }
        bool canBall = inB && !busy && !nuzNoCatch && !eng.Trainer && Items.All.Any(i => i.Kind == "ball" && gs.Item(i.Key) > 0);
        bBall.Enabled = canBall && !dbl; bBag.Enabled = inB && !busy && !noRewards && !dbl && !gs.Hardcore; bSwitch.Enabled = inB && !busy && !dbl && eng.MyTeam.Count(p => p.CurHp > 0 && p != eng.Me) > 0;
        bRun.Enabled = inB && !busy && (!eng.Trainer || pvp != null) && !dbl; bRun.Text = pvp != null ? "Forfeit" : "Run"; bSwitch.Text = eng != null && eng.Rotation ? "Rotate (free)" : "Switch"; bWild.Enabled = !inB && !busy; bHorde.Enabled = !inB && !busy && !gs.Nuzlocke;
        bZone.Text = "Area: " + Api.Cap(gs.Region); bZone.Enabled = !inB;
        bool special = inB && !busy && !dbl && !noRewards && pvp == null && !eng.SpecialUsed;
        bMega.Enabled = special && eng.Me.Held == "megastone" && !eng.Me.Mega;
        bZ.Enabled = special && eng.Me.Held == "zcrystal"; bZ.Text = zArmed ? "Z-Move ON: pick a move" : "Z-Move"; bZ.Accent = zArmed;
        bDyna.Enabled = special && gs.Item("dynaband") > 0 && eng.Me.Dyna == 0; bDyna.Text = eng != null && eng.Me.Dyna > 0 ? $"Dynamax {eng.Me.Dyna}" : "Dynamax";
        bTera.Enabled = special && gs.Item("teraorb") > 0 && eng.Me.Tera == null; bTera.Text = eng != null && eng.Me.Tera != null ? "Tera " + Api.Cap(eng.Me.Tera) : "Terastallize";
        if (!inB) zArmed = false;
        int boost = Math.Max(1, (1 + Math.Min(gs.ChainCount, 40) / 5) * (gs.Item("shinycharm") > 0 ? 2 : 1));
        chainLbl.Text = gs.ChainCount > 0 ? $"Chain: {gs.ChainName} x{gs.ChainCount}   shiny odds 1 in {256 / boost}" : $"No chain yet.   shiny odds 1 in {256 / boost}";
        arena.MeBig = inB && eng.Me.Dyna > 0; arena.FoeBig = inB && eng.Foe.Dyna > 0;
        arena.Double = dbl; arena.Foe = eng?.Foe; arena.Me = eng?.Me; arena.Foe2 = deng?.Foe2; arena.Me2 = deng?.Me2; arena.Foe3 = deng?.Foe3; arena.Me3 = deng?.Me3; if (deng == null) { arena.Foe3Img = arena.Me3Img = null; } arena.FieldText = eng?.FieldText ?? ""; arena.Weather = eng?.Weather ?? "clear";
        arena.Title = eng == null ? "" : eng.Raid ? $"RAID BOSS   turn {Math.Min(eng.Turns + 1, eng.MaxTurns)}/{eng.MaxTurns}" : eng.Trainer ? eng.FoeTitle : "Wild encounter";
        if (eng != null) LoadImages();
        arena.Invalidate();
    }

    async void LoadImages()
    {
        var f = eng.Foe; var m = eng.Me;
        if (deng != null)
        {
            int k2 = deng.Foe2 == null ? -1 : deng.Foe2.Id * 2 + (deng.Foe2.Shiny ? 1 : 0), k3 = deng.Me2 == null ? -1 : deng.Me2.Id * 2 + (deng.Me2.Shiny ? 1 : 0);
            if (k2 != lastFoe2) { lastFoe2 = k2; arena.Foe2Img = deng.Foe2 == null ? null : await Api.BattleSprite(deng.Foe2, false); arena.Invalidate(); }
            if (k3 != lastMe2) { lastMe2 = k3; arena.Me2Img = deng.Me2 == null ? null : await Api.BattleSprite(deng.Me2, true); arena.Invalidate(); }
            int k4 = deng.Foe3 == null ? -1 : deng.Foe3.Id * 2 + (deng.Foe3.Shiny ? 1 : 0), k5 = deng.Me3 == null ? -1 : deng.Me3.Id * 2 + (deng.Me3.Shiny ? 1 : 0);
            if (k4 != lastFoe3) { lastFoe3 = k4; arena.Foe3Img = deng.Foe3 == null ? null : await Api.BattleSprite(deng.Foe3, false); arena.Invalidate(); }
            if (k5 != lastMe3) { lastMe3 = k5; arena.Me3Img = deng.Me3 == null ? null : await Api.BattleSprite(deng.Me3, true); arena.Invalidate(); }
        }
        if (f.Id * 2 + (f.Shiny ? 1 : 0) != lastFoe) { lastFoe = f.Id * 2 + (f.Shiny ? 1 : 0); arena.FoeImg = await Api.BattleSprite(f, false); arena.Invalidate(); }
        if (m.Id * 2 + (m.Shiny ? 1 : 0) != lastMe) { lastMe = m.Id * 2 + (m.Shiny ? 1 : 0); arena.MeImg = await Api.BattleSprite(m, true); arena.Invalidate(); }
    }

    void Log(string s) { foreach (var line in s.Split('\n')) { log.Items.Add(line); replayLines.Add(line); } log.TopIndex = Math.Max(0, log.Items.Count - log.Height / log.ItemHeight); }

    public async void FindWild() => await FindWildOf(null, 1);

    /// <summary>Wild battle. A species name forces that Pokemon (outbreaks). shinyBoost raises shiny odds.</summary>
    public async Task FindWildOf(string species, int shinyBoost, int lvMin = 0, int lvMax = 0, string area = null, Action<string> done = null)
    {
        if (busy || (eng != null && !eng.Over)) return;
        var gs = App.GS;
        var lead = gs.Party.FirstOrDefault(p => p.CurHp > 0);
        if (lead == null) { App.Toast("All your Pokemon fainted. Use Game > Heal all.", true); return; }
        busy = true; App.Toast("Looking for a wild Pokemon..."); Sync();
        try
        {
            await Api.LoadTypes(); await Api.EnsureParty(App.GS);
            var zone = Gyms.Zones.First(z => z.name == gs.Region);
            int lv = Math.Clamp(Api.Rng.Next(Math.Max(2, lead.Level - 3), lead.Level + 4), 2, 100); if (lvMax > 0) lv = Api.Rng.Next(Math.Max(1, lvMin), Math.Max(lvMin, lvMax) + 1); lv = Math.Clamp(lv + gs.Difficulty * 3, 1, 100);
            Mon foe;
            if (species != null) foe = await Api.Build(species, lv);
            else
            {
                int pid = Api.Rng.Next(zone.lo, zone.hi + 1); string pick = pid.ToString(); if (gs.ChainCount > 0 && gs.ChainDex > 0 && Api.Rng.Next(100) < 55) { pid = gs.ChainDex; pick = pid.ToString(); }
                if (Api.Rng.Next(100) < 15) { try { var rf = (await Api.VarietiesOf(pid)).Where(Api.IsRegional).ToList(); if (rf.Count > 0) pick = rf[Api.Rng.Next(rf.Count)]; } catch { } }
                foe = await Api.Build(pick, lv);
            }
            int chainBoost = (1 + Math.Min(gs.ChainCount, 40) / 5) * (gs.Item("shinycharm") > 0 ? 2 : 1); int sbst = Math.Max(1, shinyBoost) * chainBoost;
            if (sbst > 1 && Api.Rng.Next(Math.Max(2, 256 / sbst)) == 0) foe.Shiny = true;
            gym = null; trainerCoins = 0; noRewards = false; after = null; leagueCb = done;
            nuzNoCatch = false; string nuzMsg = null;
            if (gs.Nuzlocke) { var ar = area ?? (Api.Cap(gs.Region) + " route " + Api.Rng.Next(1, 13)); if (gs.NuzlockeAreas.Contains(ar)) { nuzNoCatch = true; nuzMsg = "Nuzlocke: you already had an encounter in " + ar + ". No catching here."; } else { gs.NuzlockeAreas.Add(ar); nuzMsg = "Nuzlocke: this is your one chance to catch something in " + ar + "."; } }
            Begin(new Engine(gs.Party, new List<Mon> { foe }, false, "Wild"));
            if (nuzMsg != null) Log(nuzMsg);
        }
        catch (Exception ex) { App.Toast("Could not reach PokeAPI: " + ex.Message, true); }
        busy = false; Sync();
    }

    public async Task StartTrainer(List<(int id, int lv)> team, string title, Gym g, int coins, Action<string> done = null, bool rotation = false)
    {
        if (busy || (eng != null && !eng.Over)) { App.Toast("Finish your current battle first.", true); return; }
        var gs = App.GS;
        if (!gs.Party.Any(p => p.CurHp > 0)) { App.Toast("All your Pokemon fainted. Use Game > Heal all.", true); return; }
        busy = true; App.Go("Battle"); App.Toast("Getting ready..."); Sync();
        try
        {
            await Api.LoadTypes(); await Api.EnsureParty(App.GS);
            var foes = await Task.WhenAll(team.Select(t => Api.Build(t.id, Math.Clamp(t.lv + gs.Difficulty * 3, 1, 100))));
            gym = g; trainerCoins = coins; noRewards = false; after = null; leagueCb = done;
            Begin(new Engine(rotation ? gs.Party.Where(p => p.CurHp > 0).Take(3).ToList() : gs.Party, foes.ToList(), true, title) { Rotation = rotation });
        }
        catch (Exception ex) { App.Toast("Could not load the trainer: " + ex.Message, true); }
        busy = false; Sync();
    }

    /// <summary>Frontier round: your team and the foes are copies. No XP or coins; the caller gets the result.</summary>
    public async Task StartFrontier(List<Mon> mine, List<Mon> foes, string title, Action<string, int> done, Action<Engine> setup = null)
    {
        if (busy || (eng != null && !eng.Over)) { App.Toast("Finish your current battle first.", true); return; }
        busy = true; App.Go("Battle"); Sync();
        try
        {
            await Api.LoadTypes(); await Api.EnsureParty(App.GS);
            gym = null; trainerCoins = 0; noRewards = true; after = done;
            var e = new Engine(mine, foes, true, title); setup?.Invoke(e); Begin(e);
        }
        catch (Exception ex) { App.Toast(ex.Message, true); }
        busy = false; Sync();
    }

    public async Task StartDouble(List<(int id, int lv)> team, string title, int coins, bool triple = false)
    {
        if (busy || (eng != null && !eng.Over)) { App.Toast("Finish your current battle first.", true); return; }
        var gs = App.GS;
        if (gs.Party.Count(p => p.CurHp > 0) < (triple ? 3 : 2)) { App.Toast($"You need {(triple ? "three" : "two")} healthy Pokemon for a {(triple ? "triple" : "double")} battle.", true); return; }
        busy = true; App.Go("Battle"); App.Toast("Getting ready..."); Sync();
        try
        {
            await Api.LoadTypes(); await Api.EnsureParty(App.GS);
            var foes = await Task.WhenAll(team.Select(t => Api.Build(t.id, t.lv)));
            gym = null; trainerCoins = coins; noRewards = false; after = null; picked.Clear(); lastFoe2 = lastMe2 = lastFoe3 = lastMe3 = -1; arena.Foe2Img = arena.Me2Img = arena.Foe3Img = arena.Me3Img = null;
            var e = new DoubleEngine(gs.Party, foes.ToList(), true, title, triple);
            Begin(e);
        }
        catch (Exception ex) { App.Toast("Could not load the trainers: " + ex.Message, true); }
        busy = false; Sync();
    }

    public async Task StartRaid(Mon boss, int maxTurns, Action<string, int> done)
    {
        if (busy || (eng != null && !eng.Over)) { App.Toast("Finish your current battle first.", true); return; }
        var gs = App.GS; if (!gs.Party.Any(p => p.CurHp > 0)) { App.Toast("All your Pokemon fainted. Use Game > Heal all.", true); return; }
        busy = true; App.Go("Battle"); Sync();
        try
        {
            await Api.LoadTypes(); await Api.EnsureParty(App.GS);
            gym = null; trainerCoins = 0; noRewards = true; after = done;
            var team = gs.Party.Select(p => p.Clone()).ToList();
            var e = new Engine(team, new List<Mon> { boss }, true, "Raid boss") { Raid = true, MaxTurns = maxTurns, BossStart = boss.CurHp, Weather = "clear" };
            Begin(e);
        }
        catch (Exception ex) { App.Toast(ex.Message, true); }
        busy = false; Sync();
    }

    void Begin(Engine e)
    {
        eng = e; picked.Clear(); lastFoe2 = lastMe2 = -1; if (e is not DoubleEngine) { arena.Foe2Img = arena.Me2Img = null; } pendingXp.Clear(); lastFoe = lastMe = -1; arena.FoeImg = arena.MeImg = null;
        log.Items.Clear(); replayLines.Clear(); replayLines.Add("Your team: " + string.Join(", ", e.MyTeam.Select(x => $"{x.Display} Lv{x.Level}"))); replayLines.Add("Opponent: " + string.Join(", ", e.FoeTeam.Select(x => $"{x.Display} Lv{x.Level}")));
        e.Say = Log; e.Changed = () => { Sync(); }; e.Anim = (k, onFoe, amt) => arena.Fx(k, onFoe, amt);
        e.GainXp = foe => { if (!noRewards) pendingXp.Add((foe, foe.Level * (e.Trainer ? 18 : 12))); };
        App.NoteSeen(e.Foe);
        e.Start();
        Sync();
    }

    Mon CurActor() => deng == null ? null : deng.MyActive.Skip(picked.Count).FirstOrDefault();

    async Task AttackDouble(int i)
    {
        var actor = CurActor(); if (actor == null || i >= actor.Moves.Count) return;
        var mv = actor.Moves[i];
        var foes = deng.FoeActive.ToList(); Mon target = foes.FirstOrDefault();
        if (foes.Count > 1)
        {
            var pk = Dlg.Pick(App, "Target", $"{actor.Display} uses {mv.Name} on:", foes, f => $"{f.Display} Lv{f.Level}   HP {f.CurHp}/{f.MaxHp}"); if (pk == null) return; target = pk;
        }
        picked.Add(new DAction(actor, mv.Pp > 0 ? mv : null, target));
        if (picked.Count < deng.MyActive.Count()) { Sync(); return; }
        busy = true; Sync();
        var acts = picked.Select(p => p with { Move = p.Move ?? Struggle2 }).ToList(); picked.Clear();
        deng.Turn(acts);
        await After();
    }
    static readonly Move Struggle2 = new() { Slug = "struggle", Name = "Struggle", Power = 50, Type = "normal", Pp = 1, MaxPp = 1 };
    async Task Attack(int i)
    {
        if (deng != null && !busy && eng != null && !eng.Over) { await AttackDouble(i); return; }
        if (busy || eng == null || eng.Over) return;
        busy = true; Sync();
        if (pvp != null && !await PvpPrepare()) { busy = false; Sync(); return; }
        if (zArmed && eng.Me.Held == "zcrystal" && !eng.SpecialUsed && i >= 0 && i < eng.Me.Moves.Count && eng.Me.Moves[i].Power > 0)
        {
            var zb = eng.Me.Moves[i]; zb.Pp = Math.Max(0, zb.Pp - 1); eng.OverrideMove = Engine.ZMove(zb); eng.SpecialUsed = true; Log($"{eng.Me.Display} unleashes its Z-Power!"); Sound.Play("evolve");
        }
        zArmed = false;
        eng.PlayerAttack(eng.Me.Moves.All(m => m.Pp <= 0) ? -1 : i);
        await After();
    }

    async Task After()
    {
        try
        {
            await ApplyXp();
            if (deng != null)
            {
                int guard = 0;
                while (!eng.Over && guard++ < 4 && deng.OpenSlots().Count > 0)
                {
                    int slot = deng.OpenSlots()[0]; var res = deng.MyTeam.Where(p => p.CurHp > 0 && p != deng.Me && p != deng.Me2).ToList();
                    var m2 = Dlg.Pick(App, "Send out", "Choose your next Pokemon:", res, p => $"{p.Display} Lv{p.Level}   HP {p.CurHp}/{p.MaxHp}") ?? res[0];
                    deng.SendOut(slot, m2);
                }
            }            while (deng == null && !eng.Over && eng.NeedsSwitch)
            {
                var alive = eng.MyTeam.Where(p => p.CurHp > 0).ToList();
                var m = Dlg.Pick(App, "Send out", $"{eng.Me.Display} fainted. Choose your next Pokemon:", alive, p => $"{p.Display} Lv{p.Level}   HP {p.CurHp}/{p.MaxHp}") ?? alive[0];
                Log($"Go, {m.Display}!"); eng.SwitchIn(m, true);
            }
            if (eng.Over) await End();
        }
        catch (Exception ex) { App.Toast(ex.Message, true); }
        if (pvp != null && eng != null && !eng.Over) await PvpAfterTurn();
        busy = false; Sync();
    }

    async Task ApplyXp()
    {
        if (pendingXp.Count == 0) return;
        var total = pendingXp.Sum(x => x.Item2); var beaten = pendingXp.Select(x => x.Item1).ToList(); pendingXp.Clear();
        var party = eng.MyTeam.Where(p => p.CurHp > 0 && p.Used).ToList();
        if (party.Count == 0) return;
        int each = Math.Max(1, total / party.Count);
        foreach (var pm in party) foreach (var bf in beaten) for (int si = 0; si < 6; si++) { int gain = bf.Yield[si] * (pm.Pokerus ? 2 : 1); if (gain <= 0 || pm.Ev.Sum() >= 510) continue; pm.Ev[si] = Math.Min(252, pm.Ev[si] + Math.Min(gain, 510 - pm.Ev.Sum())); }
        Log($"Your Pokemon gain {each} XP each.");
        foreach (var m in party) foreach (var s in await App.GiveXp(m, each)) Log(s);
        App.Save();
    }

    async Task End()
    {
        var gs = App.GS; var r = eng.Result; eng.Finish();
        if (noRewards)
        {
            int dealt = Math.Max(0, eng.BossStart - eng.Foe.CurHp);
            if (r == "win" || r == "lose" || r == "raid" || r == "ran") Log(r == "win" ? "You won the round!" : r == "ran" ? "You left." : "The round is over.");
            if (r == "win") Sound.Play("win");
            var cb = after; after = null; noRewards = false;
            SaveReplay(r); App.Save(); App.UpdateHeader(); cb?.Invoke(r, dealt);
            await Task.CompletedTask; return;
        }
        if (!eng.Trainer && !eng.Raid)
        {
            if (r == "win" || r == "caught")
            {
                int fd = eng.Foe.Dex > 0 ? eng.Foe.Dex : eng.Foe.Id;
                if (r == "caught" && eng.Foe.Shiny) { gs.ChainCount = 0; gs.ChainDex = 0; Log("A shiny! Your chain is over."); }
                else if (fd == gs.ChainDex) gs.ChainCount++;
                else { gs.ChainDex = fd; gs.ChainName = eng.Foe.Name; gs.ChainCount = 1; }
            }
            else if (r == "lose" || r == "ran") gs.ChainCount = 0;
        }
        if (r == "win" || r == "caught") { _ = App.EggStep(); if (r == "caught") App.Track("catch"); else { App.Track("win"); if (eng.Trainer) App.Track("trainer"); if (gym != null) App.Track("gym"); } }
        switch (r)
        {
            case "win":
                int coins = eng.Trainer ? (trainerCoins > 0 ? trainerCoins : eng.FoeTeam.Sum(f => f.Level) * 12) : (20 + eng.Foe.Level * 3) * eng.FoeTeam.Count;
                gs.Coins += coins; if (eng.Trainer) gs.TrainerWins++; else gs.Wins++;
                Log($"You won! +{coins} coins."); Sound.Play("win");
                if (gym != null && !gs.Badges.Contains(gym.Badge)) { gs.Badges.Add(gym.Badge); Log($"You earned the {gym.Badge} Badge!"); Sound.Play("badge"); Dlg.Info(App, "Badge earned", $"You defeated {gym.Leader} and won the {gym.Badge} Badge!"); }
                break;
            case "lose":
                int lost = gs.Coins / 10; gs.Coins -= lost; Log($"You blacked out and lost {lost} coins. Heal your Pokemon (Game > Heal all)."); break;
            case "caught":
                var c = eng.Foe; c.CurHp = Math.Max(1, c.CurHp); c.Status = "";
                App.NoteCaught(c);
                if (gs.Party.Count < 6) gs.Party.Add(c); else { gs.Box.Add(c); Log($"{c.Display} was sent to your box."); }
                gs.Wins++; gs.Coins += 5; break;
            case "ran": Log("You got away safely."); break;
        }
        SaveReplay(r); App.Save(); App.UpdateHeader();
        AfterBattleExtras(r);
        var lcb = leagueCb; leagueCb = null; lcb?.Invoke(r);
        await Task.CompletedTask;
    }

    async Task Ball()
    {
        if (busy || eng == null || eng.Over) return;
        var gs = App.GS; var balls = Items.All.Where(i => i.Kind == "ball" && gs.Item(i.Key) > 0).ToList();
        var b = Dlg.Pick(App, "Throw a ball", "Choose a ball:", balls, i => $"{i.Name} x{gs.Item(i.Key)}"); if (b == null) return;
        busy = true; Sync(); gs.Add(b.Key, -1);
        if (!eng.TryCatch(b)) eng.FoeFreeTurn();
        await After();
    }

    async Task BagItem()
    {
        if (busy || eng == null || eng.Over) return;
        var gs = App.GS; var its = Items.All.Where(i => gs.Item(i.Key) > 0 && i.Kind is "heal" or "healpct" or "revive" or "cure").ToList();
        if (its.Count == 0) { App.Toast("No usable items. Visit the shop.", true); return; }
        var it = Dlg.Pick(App, "Bag", "Use an item:", its, i => $"{i.Name} x{gs.Item(i.Key)}   {i.Desc}"); if (it == null) return;
        var m = Dlg.Pick(App, it.Name, "Use on:", eng.MyTeam, p => $"{p.Display} Lv{p.Level}   HP {p.CurHp}/{p.MaxHp}   {p.Status.ToUpper()}"); if (m == null) return;
        busy = true; Sync();
        if (await ItemUse.Use(App, it, m)) { Log($"You used a {it.Name} on {m.Display}."); arena.Fx("heal", false, 0); eng.FoeFreeTurn(); await After(); }
        else { busy = false; Sync(); }
    }

    async Task Switch()
    {
        if (busy || eng == null || eng.Over) return;
        var alive = eng.MyTeam.Where(p => p.CurHp > 0 && p != eng.Me).ToList(); if (alive.Count == 0) return;
        var m = Dlg.Pick(App, "Switch", "Switch to:", alive, p => $"{p.Display} Lv{p.Level}   HP {p.CurHp}/{p.MaxHp}"); if (m == null) return;
        busy = true; if (pvp != null && !await PvpPrepare()) { busy = false; Sync(); return; } Log($"Come back, {eng.Me.Display}! Go, {m.Display}!"); eng.SwitchIn(m, true); if (!eng.Rotation) eng.FoeFreeTurn(); await After();
    }

    async Task DoDynamax()
    {
        if (busy || eng == null || eng.Over || eng.SpecialUsed) return;
        var me = eng.Me; busy = true; Sync();
        try
        {
            string g = null;
            try { g = (await Api.Varieties(me)).FirstOrDefault(v => v.EndsWith("-gmax")); } catch { }
            if (g != null) { me.MegaBackup = me.Clone(); await Api.ApplyForm(me, g); me.Mega = true; Log($"{me.Display} is surging with Gigantamax energy!"); lastMe = -1; }
            eng.StartDynamax(me);
        }
        catch (Exception ex) { App.Toast(ex.Message, true); }
        busy = false; Sync();
    }

    async Task MegaEvolve()
    {
        if (busy || eng == null || eng.Over) return;
        var me = eng.Me; busy = true; Sync();
        try
        {
            var forms = await Api.MegaForms(me);
            if (forms.Count == 0) { App.Toast($"{me.Display} has no Mega form.", true); busy = false; Sync(); return; }
            string f = forms.Count == 1 ? forms[0] : Dlg.Pick(App, "Mega Evolution", "Choose a form:", forms, x => Api.Cap(x));
            if (f == null) { busy = false; Sync(); return; }
            me.MegaBackup = me.Clone(); await Api.ApplyForm(me, f); me.Mega = true; eng.SpecialUsed = true; me.Types = me.Types;
            Log($"{me.Display} Mega Evolved into {Api.Cap(f)}!"); Sound.Play("evolve");
            lastMe = -1; Sync();
        }
        catch (Exception ex) { App.Toast(ex.Message, true); }
        busy = false; Sync();
    }

    async Task Run()
    {
        if (pvp != null) { await PvpForfeit(); return; }
        if (busy || eng == null || eng.Over || eng.Trainer) return;
        busy = true;
        double chance = Math.Clamp(0.5 + (eng.Me.Stat(5) - eng.Foe.Stat(5)) / 100.0, 0.25, 0.95);
        if (Api.Rng.NextDouble() < chance) { eng.Result = "ran"; eng.Over = true; await End(); busy = false; Sync(); return; }
        Log("You couldn't get away!"); eng.FoeFreeTurn(); await After();
    }
}

public partial class GymsPage : Page
{
    readonly FlowLayoutPanel flow = new() { Left = 0, Top = 100, Width = 1000, Height = 520, BackColor = T.Bg, AutoScroll = true };
    readonly Btn[] tabs = new Btn[5];
    string region = "kanto";
    public GymsPage()
    {
        var h = UI.H("Gyms and trainers"); h.Left = 0; h.Top = 0;
        for (int i = 0; i < 5; i++) { int k = i; var b = UI.B(Api.Cap(Gyms.Regions[i]), () => { region = Gyms.Regions[k]; Redraw(); }, false, 80); b.Left = i * 85; b.Font = T.F(9f, FontStyle.Bold); b.Top = 48; tabs[i] = b; Controls.Add(b); }
        var rnd = UI.B("Random trainer", async () => await Random(), true, 140); rnd.Left = 440; rnd.Top = 48;
        var dbl = UI.B("Double battle", async () => await Double(), false, 170); dbl.Left = 586; dbl.Top = 48;
        var lg = UI.B("League", async () => await League(), false, 100); lg.Left = 864; lg.Top = 48; Controls.Add(lg);
        var tri = UI.B("Triple", async () => await Triple(), false, 100); tri.Left = 682; tri.Top = 48; tri.Width = 80; Controls.Add(tri); dbl.Width = 90; var rot = UI.B("Rotation", async () => await Rotation(), false, 90); rot.Left = 768; rot.Top = 48; Controls.Add(rot);
        Controls.AddRange(new Control[] { h, rnd, dbl, flow });
        Resize += (_, _) => flow.Width = Math.Max(500, ClientSize.Width - 6);
    }
    public override void OnShow() { flow.Width = Math.Max(500, ClientSize.Width - 6); Redraw(); }
    public override void Redraw()
    {
        var gs = App.GS; if (gs == null) return;
        for (int i = 0; i < 5; i++) tabs[i].Selected = Gyms.Regions[i] == region;
        flow.Controls.Clear();
        var list = Gyms.All.Where(g => g.Region == region).ToList();
        for (int i = 0; i < list.Count; i++)
        {
            var g = list[i]; bool beaten = gs.Badges.Contains(g.Badge); bool open = i == 0 || gs.Badges.Contains(list[i - 1].Badge);
            var c = new Card { Width = 290, Height = 150, Margin = new Padding(0, 0, 12, 12), Edge = beaten ? T.Green : open ? T.Border : Color.FromArgb(34, 44, 72) };
            c.Controls.Add(new Lbl(g.Leader, T.Big) { Left = 14, Top = 10 });
            c.Controls.Add(new Lbl($"{g.City}   {g.Badge} Badge", T.Small, T.Muted) { Left = 14, Top = 40 });
            c.Controls.Add(new Chip(Api.Cap(g.Type), T.TypeColor(g.Type)) { Left = 14, Top = 62, Fore = Color.Black });
            c.Controls.Add(new Lbl($"{g.Team.Length} Pokemon, Lv {g.Team.Min(t => t.lv)}-{g.Team.Max(t => t.lv)}", T.Small, T.Muted) { Left = 90, Top = 65 });
            var b = new Btn { Left = 14, Top = 96, Width = 262, Height = 38, Text = !open ? "Locked: beat the gym before" : beaten ? "Rematch (coins only)" : "Challenge", Accent = open && !beaten, Enabled = open };
            b.Click += async (_, _) => { if (!beaten && !App.GS.NoPuzzles && !await Puzzle(g)) return; await App.Pages_Battle().StartTrainer(g.Team.ToList(), $"Leader {g.Leader}", g, g.Team.Sum(t => t.lv) * (beaten ? 10 : 25)); };
            c.Controls.Add(b);
            if (beaten) c.Controls.Add(new Chip("BADGE", T.Green) { Left = 220, Top = 12, Fore = Color.Black });
            flow.Controls.Add(c);
        }
    }
    async Task Triple()
    {
        var gs = App.GS; var lead = gs.Party.Where(p => p.CurHp > 0).ToList();
        if (lead.Count < 3) { App.Toast("You need three healthy Pokemon for a triple battle.", true); return; }
        var zone = Gyms.Zones.First(z => z.name == gs.Region); int lv = lead.Take(3).Max(p => p.Level);
        var team = Enumerable.Range(0, 6).Select(_ => (Api.Rng.Next(zone.lo, zone.hi + 1), Math.Clamp(lv + Api.Rng.Next(-3, 3), 3, 100))).ToList();
        var name = Gyms.TrainerClasses[Api.Rng.Next(Gyms.TrainerClasses.Length)] + " " + Gyms.TrainerNames[Api.Rng.Next(Gyms.TrainerNames.Length)];
        await App.Pages_Battle().StartDouble(team, name, team.Sum(t => t.Item2) * 22, true);
    }
    async Task Double()
    {
        var gs = App.GS; var lead = gs.Party.Where(p => p.CurHp > 0).ToList();
        if (lead.Count < 2) { App.Toast("You need two healthy Pokemon for a double battle.", true); return; }
        var zone = Gyms.Zones.First(z => z.name == gs.Region); int lv = lead.Take(2).Max(p => p.Level);
        var team = Enumerable.Range(0, 4).Select(_ => (Api.Rng.Next(zone.lo, zone.hi + 1), Math.Clamp(lv + Api.Rng.Next(-3, 3), 3, 100))).ToList();
        var name = Gyms.TrainerClasses[Api.Rng.Next(Gyms.TrainerClasses.Length)] + " " + Gyms.TrainerNames[Api.Rng.Next(Gyms.TrainerNames.Length)] + " & " + Gyms.TrainerNames[Api.Rng.Next(Gyms.TrainerNames.Length)];
        await App.Pages_Battle().StartDouble(team, name, team.Sum(t => t.Item2) * 18);
    }
    async Task Rotation()
    {
        var gs = App.GS; var lead = gs.Party.Where(p => p.CurHp > 0).ToList();
        if (lead.Count < 3) { App.Toast("You need three healthy Pokemon for a rotation battle.", true); return; }
        var zone = Gyms.Zones.First(z => z.name == gs.Region); int lv = lead.Take(3).Max(p => p.Level);
        var team = Enumerable.Range(0, 3).Select(_ => (Api.Rng.Next(zone.lo, zone.hi + 1), Math.Clamp(lv + Api.Rng.Next(-3, 3), 3, 100))).ToList();
        var name = Gyms.TrainerClasses[Api.Rng.Next(Gyms.TrainerClasses.Length)] + " " + Gyms.TrainerNames[Api.Rng.Next(Gyms.TrainerNames.Length)];
        await App.Pages_Battle().StartTrainer(team, name, null, team.Sum(t => t.Item2) * 20, null, true);
    }
    async Task Random()
    {
        var gs = App.GS; var lead = gs.Party.FirstOrDefault(p => p.CurHp > 0);
        if (lead == null) { App.Toast("All your Pokemon fainted.", true); return; }
        var zone = Gyms.Zones.First(z => z.name == gs.Region);
        int n = Math.Clamp(1 + lead.Level / 15 + Api.Rng.Next(0, 2), 1, 4);
        var team = Enumerable.Range(0, n).Select(_ => (Api.Rng.Next(zone.lo, zone.hi + 1), Math.Clamp(lead.Level + Api.Rng.Next(-3, 3), 3, 100))).ToList();
        var name = Gyms.TrainerClasses[Api.Rng.Next(Gyms.TrainerClasses.Length)] + " " + Gyms.TrainerNames[Api.Rng.Next(Gyms.TrainerNames.Length)];
        await App.Pages_Battle().StartTrainer(team, name, null, team.Sum(t => t.Item2) * 14);
    }
}
































