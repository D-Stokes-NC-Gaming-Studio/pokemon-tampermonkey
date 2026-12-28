using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace PokemonNative;

static class Program
{
    /// <summary>Headless self-test of the battle rules. Run with PKM_SIM=1.</summary>
    static async Task Sim()
    {
        var sb = new System.Text.StringBuilder(); Mon simMon = null;
        try
        {
            var imp = Environment.GetEnvironmentVariable("PKM_IMPORT");
            if (imp != null)
            {
                var g0 = new GameState(); var r0 = await SaveFixer.Import(g0, imp, null);
                sb.AppendLine("IMPORT: " + r0);
                sb.AppendLine($"party={g0.Party.Count} box={g0.Box.Count} seen={g0.Seen.Count} caught={g0.Caught.Count} badges={string.Join(",", g0.Badges)} online={g0.Online?.Pid} coins={g0.Coins} trainer={g0.Trainer}");
                sb.AppendLine("lead: " + g0.Party[0].Name + " Lv" + g0.Party[0].Level + " dex " + g0.Party[0].Dex);
                await Api.EnsureParty(g0); sb.AppendLine("lead moves: " + string.Join(", ", g0.Party[0].Moves.Select(x => x.Name)));
                Api.Save(g0); var back0 = Api.Load(); sb.AppendLine("reload party=" + back0.Party.Count + " box=" + back0.Box.Count);
                File.WriteAllText(Path.Combine(Path.GetTempPath(), "pkm-sim.txt"), sb.ToString()); return;
            }
            await Api.LoadTypes();
            int wins = 0, losses = 0, rounds = 0; var weathers = new HashSet<string>(); var statuses = new HashSet<string>();
            for (int k = 0; k < 12; k++)
            {
                var a = await Api.Build(k % 2 == 0 ? 4 : 25, 30); var b = await Api.Build(new[] { 1, 7, 94, 130, 143, 248, 306, 65 }[k % 8], 30);
                a.Held = k % 3 == 0 ? "leftovers" : k % 3 == 1 ? "lifeorb" : "focussash"; b.Held = k % 2 == 0 ? "sitrusheld" : "";
                var e = new Engine(new List<Mon> { a }, new List<Mon> { b }, k % 2 == 0, "Sim");
                e.Say = s => { if (k < 2) sb.AppendLine(s); }; weathers.Add(e.Weather);
                e.Start(); int guard = 0;
                while (!e.Over && guard++ < 60) { e.PlayerAttack(guard % Math.Max(1, a.Moves.Count)); if (a.Status != "") statuses.Add(a.Status); if (b.Status != "") statuses.Add(b.Status); }
                rounds += guard; if (e.Result == "win") wins++; else losses++;
                e.Finish();
            }
            sb.AppendLine($"SIM OK wins={wins} losses={losses} rounds={rounds} weathers={string.Join(",", weathers)} statuses={string.Join(",", statuses)}");
            {
                var ra = await Api.Build(4, 30); var rb = new List<Mon> { await Api.Build(1, 30), await Api.Build(7, 30), await Api.Build(25, 30) };
                var re = new Engine(new List<Mon> { ra }, rb, false, "Rot") { Rotation = true }; re.Say = _ => { }; re.Start(); int gg = 0;
                while (!re.Over && gg++ < 80) re.PlayerAttack(0);
                sb.AppendLine("ROTATION ran rounds=" + gg);
                int qok = 0; for (int q = 0; q < 30; q++) { var (qq, o, an) = GymsPage.PuzzleQ(); if (o.Length == 4 && an >= 0 && an < 4 && Api.Eff(o[an], new[] { qq.Split(' ')[3].ToLowerInvariant() }) >= 2) qok++; }
                sb.AppendLine($"PUZZLE ok={qok}/30");
                int al = Gyms.All.Count(g => g.Region == "alola"), ga = Gyms.All.Count(g => g.Region == "galar");
                bool ids = StoryData.Regions.All(rg => Enumerable.Range(1, 4).All(n => RivalData.Team(rg, n).All(t => t.id >= 1 && t.id <= 1025)));
                sb.AppendLine($"ALOLA={al} GALAR={ga} RIVAL ids ok={ids}" + (al == 8 && ga == 8 && ids && qok == 30 ? "" : " FAILED"));
            }
            {
                bool itemsOk = true; for (int t2 = 1; t2 <= 20; t2++) foreach (var rw in new[] { SeasonData.Normal(t2), SeasonData.Bonus(t2) }) if (rw.Item != null && Items.Get(rw.Item) == null) { itemsOk = false; sb.AppendLine("missing item " + rw.Item); }
                int wk = SeasonData.Weekly("2026-W52").Count; bool same = SeasonData.Weekly("2026-W52").SequenceEqual(SeasonData.Weekly("2026-W52"));
                bool lines = StoryData.Regions.All(rg => RivalData.Lines[rg].pre.Length == 4 && RivalData.Lines[rg].post.Length == 4);
                bool outfits = TrainerData.Outfits.Count(o => o.Name.EndsWith("(Season)")) == 12;
                int stormN = 0; foreach (var rg in StoryData.Regions) if (Storms.Now(rg) != null) stormN++;
                string dx = ""; try { dx = await Api.DexText(25); } catch (Exception ex) { dx = "ERR " + ex.Message; }
                sb.AppendLine($"SEASON items ok={itemsOk} missions={wk} stable={same} rivalLines={lines} outfits={outfits} storms={stormN} dex25=\"{dx}\"" + (itemsOk && wk == 5 && same && lines && outfits && dx.Length > 20 && !dx.StartsWith("ERR") ? "" : " FAILED"));
            }
            {
                var fa = await Api.Build(4, 30); var fb = await Api.Build(1, 30); fb.Moves = new List<Move> { new Move { Slug = "tackle", Name = "Tackle", Power = 40, Type = "normal", Pp = 35, MaxPp = 35 } };
                fa.Moves = new List<Move> { new Move { Slug = "trick-room", Name = "Trick Room", Type = "psychic", Pp = 5, MaxPp = 5 }, new Move { Slug = "tailwind", Name = "Tailwind", Type = "flying", Pp = 15, MaxPp = 15 } };
                var fe = new Engine(new List<Mon> { fa }, new List<Mon> { fb }, false, "Field") { Say = _ => { } }; fe.Start();
                fe.PlayerAttack(0); bool tr = fe.TrickRoom == 4; fe.PlayerAttack(1); bool tw = fe.TailwindMe == 3;
                for (int q = 0; q < 6; q++) { if (fe.Over) break; fe.PlayerAttack(0); }
                sb.AppendLine($"FIELD trickroom={tr} tailwind={tw} ended={fe.TrickRoom == 0 || fe.Over}" + (tr && tw ? "" : " FAILED"));
                var ga = await Api.Build(4, 30); var gb = await Api.Build(1, 30); ga.Moves = new List<Move> { new Move { Slug = "stealth-rock", Name = "Stealth Rock", Type = "rock", Pp = 20, MaxPp = 20 }, new Move { Slug = "reflect", Name = "Reflect", Type = "psychic", Pp = 20, MaxPp = 20 }, new Move { Slug = "light-screen", Name = "Light Screen", Type = "psychic", Pp = 20, MaxPp = 20 } };
                gb.Moves = new List<Move> { new Move { Slug = "tackle", Name = "Tackle", Power = 40, Type = "normal", Pp = 35, MaxPp = 35 } };
                var ge = new Engine(new List<Mon> { ga }, new List<Mon> { gb }, false, "Field2") { Say = _ => { } }; ge.Start();
                ge.PlayerAttack(0); ge.PlayerAttack(1); ge.PlayerAttack(2);
                bool f2 = ge.RocksFoe && ge.ReflectMe > 0 && ge.LightMe > 0 && ge.FieldText.Contains("Reflect") && fe.FieldText != null;
                sb.AppendLine($"FIELD2 rocks={ge.RocksFoe} reflect={ge.ReflectMe} light={ge.LightMe} text=\"{ge.FieldText}\"" + (f2 ? "" : " FAILED"));
                var ha = await Api.Build(143, 80); var hb = await Api.Build(143, 80);
                ha.Moves = new List<Move> { new Move { Slug = "spikes", Name = "Spikes", Type = "ground", Pp = 20, MaxPp = 20 }, new Move { Slug = "toxic-spikes", Name = "Toxic Spikes", Type = "poison", Pp = 20, MaxPp = 20 }, new Move { Slug = "sunny-day", Name = "Sunny Day", Type = "fire", Pp = 5, MaxPp = 5 } };
                hb.Moves = new List<Move> { new Move { Slug = "tackle", Name = "Tackle", Power = 40, Type = "normal", Pp = 35, MaxPp = 35 }, new Move { Slug = "tailwind", Name = "Tailwind", Type = "flying", Pp = 15, MaxPp = 15 }, new Move { Slug = "reflect", Name = "Reflect", Type = "psychic", Pp = 20, MaxPp = 20 } };
                var he = new Engine(new List<Mon> { ha }, new List<Mon> { hb }, false, "Field3") { Say = _ => { } }; he.Start();
                bool aiUsed = false; for (int q = 0; q < 12 && !he.Over; q++) { he.PlayerAttack(q % 3); if (he.TailwindFoe > 0 || he.ReflectFoe > 0) aiUsed = true; }
                bool f3 = he.SpikesFoe >= 1 && he.ToxFoe >= 1 && aiUsed;
                sb.AppendLine($"FIELD3 spikes={he.SpikesFoe} tox={he.ToxFoe} weather={he.Weather} foeAI={aiUsed}" + (f3 ? "" : " FAILED"));
            }
            {
                using var rs = typeof(OverworldPage).Assembly.GetManifestResourceStream("overworld.png"); bool okSheet = false; int opaque = 0;
                if (rs != null) { using var bm = new Bitmap(rs); okSheet = bm.Width == 384 && bm.Height == 128; for (int x = 0; x < bm.Width; x += 2) for (int y = 0; y < bm.Height; y += 2) if (bm.GetPixel(x, y).A > 0) opaque++; }
                sb.AppendLine($"ROOM sheet={okSheet} opaquePixels={opaque} available={RoomLink.Available}" + (okSheet && opaque > 500 ? "" : " FAILED"));
            }
            {
                bool mapsOk = true; var mp = new List<string>();
                foreach (var th in RoomMaps.Themes)
                {
                    var tiles = RoomMaps.Build(th.Id); int W = RoomMaps.W, H = RoomMaps.H; bool Walk(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && tiles[x, y] is 0 or 1 or 4 or 5;
                    int walkable = 0; for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) if (Walk(x, y)) walkable++;
                    var seen = new HashSet<(int, int)>(); var qq = new Queue<(int, int)>(); qq.Enqueue((20, 13)); seen.Add((20, 13));
                    while (qq.Count > 0) { var (x, y) = qq.Dequeue(); foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int nx = x + dx, ny = y + dy; if (Walk(nx, ny) && seen.Add((nx, ny))) qq.Enqueue((nx, ny)); } }
                    bool padsOk = tiles[18, 11] == 4 && tiles[19, 12] is 1 or 4 && tiles[22, 14] == 4 && tiles[23, 15] == 4;
                    bool good = Walk(20, 13) && walkable > 400 && seen.Count >= walkable * 0.9 && padsOk; if (!good) mapsOk = false; mp.Add($"{th.Id}:{seen.Count}/{walkable}{(good ? "" : "!")}");
                }
                int outOk = 0, outBad = 0; var names = new List<string>();
                using var rs2 = typeof(OverworldPage).Assembly.GetManifestResourceStream("overworld.png"); using var sh2 = new Bitmap(rs2);
                var outfits = TrainerData.Outfits; using var contact = new Bitmap(outfits.Length * 70, 140); using (var cg = Graphics.FromImage(contact))
                {
                    cg.Clear(Color.FromArgb(60, 120, 70)); cg.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor; cg.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half; int i = 0;
                    foreach (var o in outfits)
                    {
                        using var rc = o.Id == "rookie" ? (Bitmap)sh2.Clone() : OverworldPage.Recolor(sh2, o); int changed = 0;
                        for (int x = 0; x < 96; x++) for (int y = 0; y < 128; y++) if (rc.GetPixel(x, y) != sh2.GetPixel(x, y)) changed++;
                        if (o.Id == "rookie" || changed > 40) outOk++; else { outBad++; names.Add(o.Id); }
                        cg.DrawImage(rc, new Rectangle(i * 70 + 3, 2, 64, 64), 0, 32, 32, 32, GraphicsUnit.Pixel); cg.DrawImage(rc, new Rectangle(i * 70 + 3, 70, 64, 64), 192, 32, 32, 32, GraphicsUnit.Pixel); i++;
                    }
                }
                contact.Save(Path.Combine(Path.GetTempPath(), "pkm-outfits.png"));
                sb.AppendLine($"ROOMMAPS {string.Join(" ", mp)}" + (mapsOk ? "" : " FAILED"));
                sb.AppendLine($"ROOMOUTFITS ok={outOk} bad={outBad} {string.Join(",", names)}" + (outBad == 0 ? "" : " FAILED"));
            }
            // evolution + learnset lookups
            var c = await Api.Build(4, 16); var ev = await Api.NextEvolutions(c); sb.AppendLine("evo: " + string.Join(";", ev.Select(x => x.Species + "@" + x.MinLevel)));
            var l = await Api.LearnedAt(c, 17); sb.AppendLine("learn@17: " + string.Join(",", l));
            sb.AppendLine("TM flamethrower on charmander: " + await Api.CanLearn(c, "flamethrower"));
            sb.AppendLine("items=" + Items.All.Length);
            {
                var pa = new List<Mon> { await Api.Build(6, 30), await Api.Build(9, 30) }; var pb = new List<Mon> { await Api.Build(25, 30), await Api.Build(94, 30) };
                var pe = new Engine(pa, pb, true, "PvP"); var plog = new List<string>(); pe.Say = x => plog.Add(x); pe.Start();
                var js = PvpState.Build(pe, "H", "G", 0, false, "", plog); var back = PvpState.ToMon(System.Text.Json.Nodes.JsonNode.Parse(js.ToJsonString())["guest"]["team"][0]);
                sb.AppendLine($"PVP state bytes={js.ToJsonString().Length} roundtrip={back.Name} hp={back.CurHp}/{back.MaxHp} moves={back.Moves.Count}");
                pe.FoeForced = pb[0].Moves[0]; pe.PlayerAttack(0); pe.FoeSkips = true; pe.SwitchIn(pb[1], false); pe.PlayerAttack(0);
                sb.AppendLine("PVP engine ok, foe now " + pe.Foe.Name);
            }
            {
                var c2 = await Api.Build(4, 20); c2.Held = "leftovers"; simMon = c2;
                ReplayStore.Save("Sim battle", "won", new[] { "Your team: A", "Opponent: B", "A used Tackle!", "B fainted!" }); sb.AppendLine("REPLAYS saved=" + ReplayStore.List().Count);
                var big = await Api.Build(1000, 50); sb.AppendLine($"BIG id: {big.Name} dex {big.Dex}");
            }
            {
                var za = await Api.Build(6, 40); za.Held = "zcrystal"; var zb = await Api.Build(9, 40);
                var ze = new Engine(new List<Mon> { za }, new List<Mon> { zb }, true, "Z"); var zl = new List<string>(); ze.Say = x => zl.Add(x); ze.Start();
                int hp0 = zb.CurHp; ze.OverrideMove = Engine.ZMove(za.Moves[0]); ze.PlayerAttack(0); int hp1 = zb.CurHp;
                ze.StartDynamax(za); int maxd = za.MaxHp; ze.PlayerAttack(0); ze.PlayerAttack(0); ze.PlayerAttack(0); ze.PlayerAttack(0);
                sb.AppendLine($"ZDYNA foe {hp0}->{hp1}; dyna max {maxd}, after {za.MaxHp}, dyna={za.Dyna}; lines={zl.Count}; has Z/Max name: {zl.Any(x => x.Contains("Inferno Overdrive") || x.Contains("Max "))}");
                ze.Finish();
                var ca = await Api.Build(6, 20); var cb = await Api.Build(25, 20); var cc = await Api.Build(149, 20);
                sb.AppendLine($"COMPAT charizard+pikachu={await Api.Compatible(ca, cb)} charizard+dragonite={await Api.Compatible(ca, cc)}");
                var bi = await Api.BreedInfo(cc); sb.AppendLine($"BREED dragonite root={bi.root} hatch={bi.hatch} groups={string.Join(",", bi.groups)}");
                var tm = await Api.TutorMoves(ca); sb.AppendLine($"TUTOR charizard moves={tm.Count} first={tm.FirstOrDefault()?.Name}");
                var vv = await Api.Varieties(await Api.Build(6, 20)); sb.AppendLine("VARIETIES " + string.Join(",", vv));
            }
            {
                var nn = await Api.Build(4, 50); nn.Nature = "adamant"; int atkA = nn.Stat(1); nn.Nature = "modest"; int atkM = nn.Stat(1); nn.Nature = "hardy"; int atkH = nn.Stat(1);
                var egm = await Api.EggMoveSlugs("charmander"); var gens = new List<string>(); for (int q = 0; q < 40; q++) { var gm = await Api.Build(25, 5); gens.Add(gm.Gender); }
                sb.AppendLine($"NATURE adamant atk {atkA}, modest {atkM}, hardy {atkH}; text={Mon.NatureText("adamant")}; eggmoves charmander={egm.Count}; genders: male={gens.Count(x => x == "male")} female={gens.Count(x => x == "female")} none={gens.Count(x => x == "none")}; week={Challenges.WeekId(DateTime.Now)}");
            }
            {
                var rg = await Api.Get("https://pokeapi.co/api/v2/region/kanto"); var lc = await Api.Get("https://pokeapi.co/api/v2/location/viridian-forest");
                var ar = await Api.Get(lc["areas"][0]["url"].GetValue<string>());
                sb.AppendLine($"EXPLORE kanto locations={rg["locations"].AsArray().Count} viridian-forest areas={lc["areas"].AsArray().Count} encounters={ar["pokemon_encounters"].AsArray().Count}");
                var tm = await Api.Build(6, 50); int a0 = tm.Stat(1); tm.Ev[1] = 252; int a1 = tm.Stat(1);
                var te = new Engine(new List<Mon> { tm }, new List<Mon> { await Api.Build(9, 50) }, true, "T"); te.Say = x => { }; te.Start(); te.StartTera(tm); te.PlayerAttack(0);
                sb.AppendLine($"EV atk {a0}->{a1}; TERA active={tm.Tera} used={te.SpecialUsed}; yield sample={string.Join(",", (await Api.Build(25, 5)).Yield)}");
                te.Finish(); sb.AppendLine("TERA after finish=" + (tm.Tera ?? "none"));
            }
            {
                var tm1 = new List<Mon>(); var tf1 = new List<Mon>();
                foreach (var id in new[] { 6, 9, 3, 25, 59, 130 }) tm1.Add(await Api.Build(id, 40)); foreach (var id in new[] { 94, 65, 68, 130, 143, 149 }) tf1.Add(await Api.Build(id, 40));
                var t3 = new DoubleEngine(tm1, tf1, true, "Tri", true); t3.Say = x => { }; t3.Start(); int g3 = 0;
                while (!t3.Over && g3++ < 60) { t3.Turn(t3.MyActive.Select(a => new DAction(a, a.Moves[0], t3.FoeActive.First())).ToList()); int gd = 0; while (!t3.Over && gd++ < 6 && t3.OpenSlots().Count > 0) t3.SendOut(t3.OpenSlots()[0], t3.MyTeam.First(p => p.CurHp > 0 && !new[] { t3.Me, t3.Me2, t3.Me3 }.Contains(p))); }
                sb.AppendLine($"TRIPLE over={t3.Over} result={t3.Result} turns={g3} slots={t3.MyActive.Count()}");
                t3.Finish();
                var cd = Calc.Damage(tm1[0], tf1[0], tm1[0].Moves[0]); sb.AppendLine($"CALC {tm1[0].Name} {tm1[0].Moves[0].Name} vs {tf1[0].Name}: {cd.min}-{cd.max} eff {cd.eff}");
                var pe = await Api.NextEvolutions(await Api.Build(172, 5, null, null, true)); sb.AppendLine("HAPPY evo pichu: " + string.Join(";", pe.Select(x => x.Species + " happy=" + x.Happy)));
                int bad = 0; foreach (var ch in StoryData.All) foreach (var tt in ch.Team) if (tt.id < 1 || tt.id > Gyms.MaxId) bad++; sb.AppendLine($"STORY chapters={StoryData.All.Length} badIds={bad}");
                var rare = await Api.Build(793, 50, null, null, true); sb.AppendLine("WORMHOLE sample ok: " + rare.Name);
            }
            {
                var hm = new List<Mon> { await Api.Build(6, 45) }; var hf = new List<Mon>(); for (int q = 0; q < 5; q++) hf.Add(await Api.Build(16, 20));
                var he = new Engine(hm, hf, false, "Wild"); int kills = 0; he.Say = x => { if (x.Contains("fainted")) kills++; }; he.GainXp = _ => { }; he.Start(); int hg = 0;
                while (!he.Over && hg++ < 80) he.PlayerAttack(0);
                sb.AppendLine($"HORDE result={he.Result} kills={kills} foes={he.FoeTeam.Count} turns={hg}");
                var gg = new GameState(); gg.Badges.AddRange(Gyms.All.Take(8).Select(x => x.Badge)); gg.Champions.Add("kanto"); gg.Caught.AddRange(Enumerable.Range(1, 120)); gg.Coins = 150000;
                sb.AppendLine("RIBBONS earned=" + string.Join(",", TrainerData.Ribbons.Where(r => r.Test(gg)).Select(r => r.Id)) + " outfits=" + string.Join(",", TrainerData.Outfits.Where(o => o.Test(gg)).Select(o => o.Id)));
                using var bmp = new Bitmap(120, 150); using (var gr = Graphics.FromImage(bmp)) foreach (var o in TrainerData.Outfits) Avatar.Draw(gr, new Rectangle(0, 0, 120, 150), o.Id); sb.AppendLine("AVATAR drawn " + TrainerData.Outfits.Length);
            }
            for (int k = 0; k < 4; k++)
            {
                var mine = new List<Mon>(); var foes = new List<Mon>();
                foreach (var id in new[] { 6, 9, 3, 25 }) mine.Add(await Api.Build(id, 35));
                foreach (var id in new[] { 94, 65, 68, 130 }) foes.Add(await Api.Build(id, 35));
                var d = new DoubleEngine(mine, foes, true, "DSim"); int lines = 0; d.Say = s2 => { lines++; if (k == 0 && lines < 40) sb.AppendLine(s2); };
                d.Start(); int g = 0;
                while (!d.Over && g++ < 40)
                {
                    var acts = d.MyActive.Select(a => new DAction(a, a.Moves[0], d.FoeActive.First())).ToList();
                    d.Turn(acts);
                    int guard = 0; while (!d.Over && guard++ < 4 && d.OpenSlots().Count > 0) { var r = d.MyTeam.First(p => p.CurHp > 0 && p != d.Me && p != d.Me2); d.SendOut(d.OpenSlots()[0], r); }
                }
                sb.AppendLine($"DOUBLE {k}: over={d.Over} result={d.Result} turns={g}");
                d.Finish();
            }
        }
        catch (Exception ex) { sb.AppendLine("SIM FAILED " + ex); }
        try { if (simMon != null) { Environment.SetEnvironmentVariable("PKM_PAGE", "smoke"); var mf = new MainForm(); var gx = new GameState { Trainer = "Smoke" }; gx.Party.Add(simMon); gx.Party.Add(simMon.Clone()); gx.Box.Add(simMon.Clone()); gx.Items["pokeball"] = 3; mf.StartGame(gx); var smoke = mf.SmokeAll(); sb.AppendLine("PAGES " + (smoke.Length == 0 ? "all open without errors" : smoke)); } } catch (Exception ex) { sb.AppendLine("PAGES FAILED " + ex); }
        try { if (simMon != null) { using var sf = new SummaryForm(simMon); sb.AppendLine("SUMMARY form built, controls=" + sf.Controls.Count); } } catch (Exception ex) { sb.AppendLine("SUMMARY FAILED " + ex); }
        File.WriteAllText(Path.Combine(Path.GetTempPath(), "pkm-sim.txt"), sb.ToString());
    }

    [STAThread]
    static void Main()
    {
        if (Environment.GetEnvironmentVariable("PKM_SIM") != null) { Sim().GetAwaiter().GetResult(); return; }
        ApplicationConfiguration.Initialize();
        T.LoadPrefs();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => { try { File.AppendAllText(Path.Combine(Api.DataDir, "errors.log"), DateTime.Now + " " + e.Exception + "\n"); } catch { } MessageBox.Show(e.Exception.Message, "Something went wrong"); };
        Application.Run(new MainForm());
    }
}

public abstract class Page : Panel
{
    protected MainForm App => (MainForm)FindForm();
    public Page() { BackColor = T.Bg; ForeColor = T.Text; Dock = DockStyle.Fill; Padding = new Padding(0); AutoScroll = false; Visible = false; }
    public virtual void OnShow() { }
    public virtual void Redraw() { }
}

/// <summary>A Pokemon tile: sprite, name, level, types, HP bar, status.</summary>
public class MonCard : Control
{
    public Mon Mon { get; private set; }
    public bool Selected { get; set; }
    Image img;
    bool hot;
    public MonCard(Mon m)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Size = new Size(240, 104); Cursor = Cursors.Hand; Margin = new Padding(0, 0, 10, 10);
        Set(m);
    }
    public async void Set(Mon m) { Mon = m; img = null; Invalidate(); var i = await Api.Sprite(m); if (Mon == m) { img = i; Invalidate(); } }
    protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Smooth(g); g.Clear(Parent?.BackColor ?? T.Bg);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var p = T.Round(r, 12))
        {
            using (var b = new SolidBrush(Selected ? Color.FromArgb(50, 255, 153, 0) : hot ? T.Card2 : T.Card)) g.FillPath(b, p);
            using var pen = new Pen(Selected ? T.Accent : T.Border, Selected ? 2 : 1); g.DrawPath(pen, p);
        }
        if (Mon == null) return;
        if (img != null) g.DrawImage(img, new Rectangle(6, 8, 88, 88));
        using var tb = new SolidBrush(T.Text); using var mb = new SolidBrush(T.Muted);
        g.DrawString(Mon.Display + (Mon.Shiny ? " *" : ""), T.Bold, tb, 98, 8);
        g.DrawString("Lv " + Mon.Level, T.Small, mb, 98, 28);
        int x = 98;
        foreach (var t in Mon.Types)
        {
            var s = Api.Cap(t); var sz = TextRenderer.MeasureText(s, T.Small); var tr = new Rectangle(x, 46, sz.Width + 10, 17);
            using (var p = T.Round(tr, 8)) { using var b = new SolidBrush(T.TypeColor(t)); g.FillPath(b, p); }
            g.DrawString(s, T.Small, Brushes.Black, x + 5, 47); x += tr.Width + 4;
        }
        if (Mon.Status != "")
        {
            var s = Mon.Status.ToUpper(); var col = Mon.Status switch { "brn" => T.Accent, "par" => T.Yellow, "psn" => Color.MediumOrchid, "slp" => T.Blue, _ => Color.Cyan };
            var tr = new Rectangle(Width - 46, 8, 38, 17); using (var p = T.Round(tr, 8)) { using var b = new SolidBrush(col); g.FillPath(b, p); }
            g.DrawString(s, T.Small, Brushes.Black, Width - 42, 9);
        }
        var bar = new Rectangle(98, 72, Width - 112, 14);
        using (var p = T.Round(bar, 7)) { using var b = new SolidBrush(Color.FromArgb(10, 15, 28)); g.FillPath(b, p); }
        double f = Mon.MaxHp == 0 ? 0 : (double)Mon.CurHp / Mon.MaxHp;
        if (f > 0) { var fr = new Rectangle(bar.X, bar.Y, Math.Max(14, (int)(bar.Width * f)), bar.Height); using var p = T.Round(fr, 7); using var b = new SolidBrush(f > .5 ? T.Green : f > .2 ? T.Yellow : T.Red); g.FillPath(b, p); }
        g.DrawString($"{Mon.CurHp}/{Mon.MaxHp}", T.Small, Brushes.White, bar.X + 6, bar.Y - 1);
    }
}

/// <summary>Small dark dialogs.</summary>
public static class Dlg
{
    static Form Base(string title, int w, int h)
    {
        var f = new Form { Text = title, Width = w, Height = h, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, BackColor = T.Bg, ForeColor = T.Text, Font = T.Body };
        f.HandleCreated += (_, _) => T.DarkTitleBar(f);
        f.KeyPreview = true;
        f.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { f.DialogResult = DialogResult.Cancel; e.Handled = true; } else if (e.KeyCode == Keys.Enter && f.ActiveControl is not TextBox) { foreach (Control c in f.Controls) if (c is Btn b && b.Accent) { b.PerformClick(); e.Handled = true; break; } } };
        return f;
    }
    public static T2 Pick<T2>(IWin32Window owner, string title, string prompt, IList<T2> items, Func<T2, string> text) where T2 : class
    {
        using var f = Base(title, 440, 150 + Math.Min(items.Count, 9) * 34);
        var lb = new Lbl(prompt, T.Body, T.Muted) { Left = 16, Top = 12 };
        var list = new DarkList { Left = 16, Top = 40, Width = 392, Height = Math.Min(items.Count, 9) * 34 + 2 };
        foreach (var i in items) list.Items.Add(text(i));
        var ok = new Btn { Text = "OK", Accent = true, Left = 220, Top = list.Bottom + 12, Width = 90 };
        var cancel = new Btn { Text = "Cancel", Left = 318, Top = list.Bottom + 12, Width = 90 };
        T2 res = null;
        ok.Click += (_, _) => { if (list.SelectedIndex >= 0) { res = items[list.SelectedIndex]; f.DialogResult = DialogResult.OK; } };
        cancel.Click += (_, _) => f.DialogResult = DialogResult.Cancel;
        list.DoubleClick += (_, _) => ok.PerformClick();
        f.Controls.AddRange(new Control[] { lb, list, ok, cancel });
        if (items.Count > 0) list.SelectedIndex = 0;
        f.ShowDialog(owner);
        return res;
    }
    public static bool Yes(IWin32Window owner, string title, string msg)
    {
        using var f = Base(title, 420, 170);
        var lb = new Lbl(msg, T.Body) { Left = 18, Top = 18, MaximumSize = new Size(380, 0) };
        var y = new Btn { Text = "Yes", Accent = true, Left = 200, Top = 90, Width = 90 }; var n = new Btn { Text = "No", Left = 300, Top = 90, Width = 90 };
        y.Click += (_, _) => f.DialogResult = DialogResult.Yes; n.Click += (_, _) => f.DialogResult = DialogResult.No;
        f.Controls.AddRange(new Control[] { lb, y, n });
        return f.ShowDialog(owner) == DialogResult.Yes;
    }
    public static string Input(IWin32Window owner, string title, string prompt, string def = "")
    {
        using var f = Base(title, 420, 180);
        var lb = new Lbl(prompt, T.Body, T.Muted) { Left = 18, Top = 14 };
        var tb = new TextBox { Left = 18, Top = 44, Width = 366, Text = def, BackColor = T.Card2, ForeColor = T.Text, BorderStyle = BorderStyle.FixedSingle, Font = T.Body };
        var ok = new Btn { Text = "OK", Accent = true, Left = 200, Top = 90, Width = 90 }; var c = new Btn { Text = "Cancel", Left = 300, Top = 90, Width = 90 };
        string res = null;
        ok.Click += (_, _) => { res = tb.Text.Trim(); f.DialogResult = DialogResult.OK; }; c.Click += (_, _) => f.DialogResult = DialogResult.Cancel;
        f.AcceptButton = null; tb.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { ok.PerformClick(); e.SuppressKeyPress = true; } };
        f.Controls.AddRange(new Control[] { lb, tb, ok, c });
        f.ShowDialog(owner);
        return res;
    }
    public static void Info(IWin32Window owner, string title, string msg)
    {
        using var f = Base(title, 460, 220);
        var lb = new Lbl(msg, T.Body) { Left = 18, Top = 18, MaximumSize = new Size(420, 100) };
        var ok = new Btn { Text = "OK", Accent = true, Left = 340, Top = 130, Width = 90 }; ok.Click += (_, _) => f.DialogResult = DialogResult.OK;
        f.Controls.AddRange(new Control[] { lb, ok });
        f.ShowDialog(owner);
    }
}

public partial class MainForm : Form
{
    public GameState GS;
    readonly Panel header = new() { Dock = DockStyle.Top, Height = 60, BackColor = T.Header };
    readonly Panel side = new() { Dock = DockStyle.Left, Width = 190, BackColor = T.Side, Padding = new Padding(10, 14, 10, 10) };
    readonly Panel content = new() { Dock = DockStyle.Fill, BackColor = T.Bg, Padding = new Padding(22, 16, 0, 0) };
    readonly Panel footer = new() { Dock = DockStyle.Bottom, Height = 26, BackColor = T.Side };
    readonly Label footText = new() { AutoSize = false, Dock = DockStyle.Fill, ForeColor = T.Muted, Font = T.Small, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(12, 0, 0, 0) };
    readonly Label coins = new() { AutoSize = true, ForeColor = T.Accent, Font = T.Bold, BackColor = Color.Transparent };
    readonly Label sub = new() { AutoSize = true, ForeColor = T.Muted, Font = T.Small, BackColor = Color.Transparent };
    readonly Dictionary<string, Page> pages = new();
    readonly Dictionary<string, Btn> navs = new();
    TitlePage title;
    public Page Current;
    public static Icon AppIcon;

    public MainForm()
    {
        Text = "Pokemon Battle"; Shown += (_, _) => { srvTimer.Tick += (_, _) => ServerPing(); srvTimer.Start(); ServerPing(); };
        ClientSize = new Size(1180, 760); MinimumSize = new Size(1000, 680);
        StartPosition = FormStartPosition.CenterScreen; BackColor = T.Bg; Font = T.Body; DoubleBuffered = true;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        Sound.On = true;
        BuildShell();
        title = new TitlePage { Dock = DockStyle.Fill };
        Controls.Add(title);
        title.BringToFront();
        HandleCreated += (_, _) => T.DarkTitleBar(this);
        FormClosing += (_, _) => { if (GS != null) Api.Save(GS); };
        Shown += async (_, _) => { _ = Api.LoadTypes(); await AutoTest(); };
        Menu();
        title.Setup(this);
        StartPad();
    }

    // ---------- shell ----------
    void BuildShell()
    {
        // header: navy with orange line, like SNOW Desk
        header.Paint += (_, e) =>
        {
            var g = e.Graphics; T.Smooth(g);
            using var lg = new LinearGradientBrush(header.ClientRectangle, Color.FromArgb(28, 44, 82), Color.FromArgb(16, 26, 50), 0f); g.FillRectangle(lg, header.ClientRectangle);
            using var ob = new SolidBrush(T.Accent); g.FillRectangle(ob, 0, header.Height - 3, header.Width, 3);
            Art.Ball(g, new Rectangle(16, 12, 34, 34));
            g.DrawString("POKEMON BATTLE", T.F(15, FontStyle.Bold), Brushes.White, 58, 10);
            g.DrawString("Full Edition", T.Small, new SolidBrush(T.Accent), 60, 36);
        };
        coins.Parent = header; sub.Parent = header;
        header.Resize += (_, _) => { coins.Left = header.Width - coins.Width - 20; coins.Top = 12; sub.Left = header.Width - sub.Width - 20; sub.Top = 34; };
        footer.Controls.Add(footText);
        string[] names = { "Home", "Party", "Battle", "Gyms", "Explore", "Map", "Room", "Story", "Frontier", "Daycare", "Camp", "Rewards", "Season", "Trainer", "Garden", "Bag", "Shop", "Pokedex", "Online", "Settings" };
        int y = 10;
        foreach (var n in names)
        {
            var b = new Btn { Text = n, Left = 10, Top = y, Width = 170, Height = 27, Flat = true, Align = ContentAlignment.MiddleLeft, Font = T.F(10.5f, FontStyle.Bold) };
            b.BackColor = T.Side;
            var nn = n; b.Click += (_, _) => Go(nn);
            side.Controls.Add(b); navs[n] = b; y += 28;
        }
        side.Controls.Add(new Lbl("v" + Api.Version, T.Small, T.Muted) { Left = 14, Top = 600, Anchor = AnchorStyles.Bottom | AnchorStyles.Left });
        pages["Home"] = new HomePage(); pages["Party"] = new PartyPage(); pages["Battle"] = new BattlePage(); pages["Gyms"] = new GymsPage(); pages["Frontier"] = new FrontierPage(); pages["Pvp"] = new PvpPage(); pages["Daycare"] = new DaycarePage(); pages["Rewards"] = new RewardsPage(); pages["Season"] = new SeasonPage(); pages["Map"] = new MapPage(); pages["Room"] = new OverworldPage(); pages["Explore"] = new ExplorePage(); pages["Garden"] = new GardenPage(); pages["Camp"] = new CampPage(); pages["Story"] = new StoryPage(); pages["Trainer"] = new TrainerPage();
        pages["Bag"] = new BagPage(); pages["Shop"] = new ShopPage(); pages["Pokedex"] = new DexPage(); pages["Online"] = new OnlinePage(); pages["Settings"] = new SettingsPage();
        foreach (var p in pages.Values) content.Controls.Add(p);
        Controls.Add(content); Controls.Add(side); Controls.Add(footer); Controls.Add(header);
        header.Visible = side.Visible = content.Visible = footer.Visible = false;
    }

    void Menu()
    {
        var m = new MenuStrip { BackColor = T.Side, ForeColor = T.Text, Renderer = new ToolStripProfessionalRenderer(new DarkColors()), Font = T.Body };
        ToolStripMenuItem I(string t, Action a, Keys k = Keys.None) { var i = new ToolStripMenuItem(t) { ShortcutKeys = k, BackColor = T.Side, ForeColor = T.Text }; i.Click += (_, _) => { try { a(); } catch (Exception ex) { Toast(ex.Message, true); } }; return i; }
        var file = new ToolStripMenuItem("&File") { ForeColor = T.Text };
        file.DropDownItems.Add(I("Save", () => { Save(); Toast("Saved"); }, Keys.Control | Keys.S));
        file.DropDownItems.Add(I("Back up save", () => { Backup(); Toast("Backup made"); }));
        file.DropDownItems.Add(I("Open save folder", () => Process.Start("explorer.exe", Api.DataDir)));
        file.DropDownItems.Add(I("Fix my save / import Tampermonkey data...", () => FixSave()));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(I("Back to title screen", () => ShowTitle()));
        file.DropDownItems.Add(I("Exit", Close, Keys.Alt | Keys.F4));
        var game = new ToolStripMenuItem("&Game") { ForeColor = T.Text };
        game.DropDownItems.Add(I("Wild battle", () => { if (GS != null) { Go("Battle"); ((BattlePage)pages["Battle"]).FindWild(); } }, Keys.F5));
        game.DropDownItems.Add(I("Damage calculator...", () => { if (GS != null) { using var cf = new CalcForm(this); cf.ShowDialog(this); } }));
        game.DropDownItems.Add(I("Heal all Pokemon (10 coins)", () => HealAll()));
        foreach (var n in new[] { "Party", "Gyms", "Explore", "Map", "Room", "Story", "Frontier", "Daycare", "Camp", "Rewards", "Season", "Trainer", "Garden", "Bag", "Shop", "Pokedex", "Online" }) { var nn = n; game.DropDownItems.Add(I("Go to " + n, () => { if (GS != null) Go(nn); })); }
        var view = new ToolStripMenuItem("&View") { ForeColor = T.Text };
        view.DropDownItems.Add(I("Full screen", () => { if (FormBorderStyle == FormBorderStyle.None) { FormBorderStyle = FormBorderStyle.Sizable; WindowState = FormWindowState.Normal; } else { FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Maximized; } }, Keys.F11));
        var tp = I("Always on top", () => { }); tp.CheckOnClick = true; tp.CheckedChanged += (_, _) => TopMost = tp.Checked; view.DropDownItems.Add(tp);
        var snd = I("Sound", () => { }); snd.CheckOnClick = true; snd.Checked = true; snd.CheckedChanged += (_, _) => { Sound.On = snd.Checked; if (GS != null) GS.SoundOn = snd.Checked; }; view.DropDownItems.Add(snd);
        soundItem = snd;
        var server = new ToolStripMenuItem("&Server") { ForeColor = T.Text };
        server.DropDownItems.Add(I("Check connection", async () => { Toast("Checking..."); try { var j = await Api.Server("hello"); Toast("Server OK: " + j["name"]); } catch (Exception ex) { Toast("Server problem: " + ex.Message, true); } }));
        var help = new ToolStripMenuItem("&Help") { ForeColor = T.Text };
        help.DropDownItems.Add(I("Keyboard and controller shortcuts", () => ShortcutHelp(), Keys.F1));
        help.DropDownItems.Add(I("Check for updates", async () => await Updater.Check(this, false)));
        help.DropDownItems.Add(I("About", () => Dlg.Info(this, "About", "Pokemon Battle (native) v" + Api.Version + "\nSaves: " + Api.DataDir)));
        m.Items.AddRange(new ToolStripItem[] { file, game, view, server, help });
        Controls.Add(m); MainMenuStrip = m;
        m.SendToBack(); m.Dock = DockStyle.Top;
    }
    ToolStripMenuItem soundItem;
    async Task AutoTest()
    {
        var pg = Environment.GetEnvironmentVariable("PKM_PAGE"); if (pg == null) return;
        if (pg == "starters") { await title.ShowStartersForTest(); return; }
        await Api.LoadTypes();
        var gs = new GameState { Trainer = "Test" };
        var m = await Api.Build(4, 20); gs.Party.Add(m); gs.Party.Add(await Api.Build(25, 15)); gs.Seen.AddRange(new[] { 4, 25 }); gs.Caught.AddRange(new[] { 4, 25 });
        gs.Badges.Add("Boulder"); gs.Items["greatball"] = 2; gs.Items["oranberry"] = 3; gs.Items["zcrystal"] = 1; gs.Items["dynaband"] = 1; gs.Items["megastone"] = 1; gs.Items["shinycharm"] = 1; gs.Symbols.Add("hall-silver"); gs.BP = 12;
        for (int bi = 1; bi <= 15; bi++) { var bc = gs.Party[bi % 2].Clone(); bc.Level = 5 + bi * 3; gs.Box.Add(bc); }
        gs.Eggs.Add(new EggInfo { Species = "pichu", Progress = 3, Need = 8 }); gs.Daycare.A = gs.Party[0].Clone(); gs.Daycare.B = gs.Party[1].Clone(); gs.Daycare.Wins = 2; gs.ChainDex = 25; gs.ChainName = "Pikachu"; gs.ChainCount = 7; m.Held = "zcrystal";
        if (Environment.GetEnvironmentVariable("PKM_ANIMTEST") != null) { var im = await Api.BattleSprite(m, false); var im2 = await Api.BattleSprite(gs.Party[1], true); File.WriteAllText(Path.Combine(Path.GetTempPath(), "pkm-anim.txt"), $"front {im.Width}x{im.Height} anim={System.Drawing.ImageAnimator.CanAnimate(im)}; back {im2.Width}x{im2.Height} anim={System.Drawing.ImageAnimator.CanAnimate(im2)}"); }
        StartGame(gs); Go(pg == "card" || pg == "summary" ? "Home" : pg);
        if (pg == "Battle") Pages_Battle().FindWild();
        if (pg == "card") { await Task.Delay(500); using var cf = new TrainerCardForm(gs); cf.ShowDialog(this); }
        if (pg == "summary") { using var sf2 = new SummaryForm(gs.Party[0]); sf2.ShowDialog(this); }
    }

    class DarkColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected => T.Card2; public override Color MenuItemBorder => T.Border;
        public override Color ToolStripDropDownBackground => T.Side; public override Color ImageMarginGradientBegin => T.Side;
        public override Color ImageMarginGradientMiddle => T.Side; public override Color ImageMarginGradientEnd => T.Side;
        public override Color MenuBorder => T.Border; public override Color MenuItemSelectedGradientBegin => T.Card2; public override Color MenuItemSelectedGradientEnd => T.Card2;
        public override Color MenuItemPressedGradientBegin => T.Card2; public override Color MenuItemPressedGradientEnd => T.Card2;
        public override Color MenuStripGradientBegin => T.Side; public override Color MenuStripGradientEnd => T.Side;
        public override Color SeparatorDark => T.Border; public override Color CheckBackground => T.Card2;
    }

    // ---------- navigation ----------
    readonly System.Windows.Forms.Timer srvTimer = new() { Interval = 60000 };
    /// <summary>Shows which server answers (Node or PHP, or the PHP backup) in the title bar.</summary>
    public async void ServerPing()
    {
        try
        {
            if (Environment.GetEnvironmentVariable("PKM_SIM") != null || Environment.GetEnvironmentVariable("PKM_PAGE") != null) return;
            var m = await Api.Ping(Api.BaseUrl); string t;
            if (m.ok) t = $"{m.who} server, {m.ms} ms";
            else if (Api.BaseUrl != Api.ServerBase && (await Api.Ping(Api.ServerBase)).ok) t = "PHP backup (Node is down)";
            else t = "offline";
            Text = "Pokemon Battle   -   " + t;
        }
        catch { }
    }
    public void StartGame(GameState gs)
    {
        GS = gs; Sound.On = gs.SoundOn; soundItem.Checked = gs.SoundOn;
        title.Visible = false;
        header.Visible = side.Visible = content.Visible = footer.Visible = true;
        header.BringToFront(); footer.SendToBack();
        content.BringToFront();
        Go("Home");
        UpdateHeader();
        EnsureWeek(); if (DailyReady) Toast("Your daily reward is ready on the Rewards page.");
        var today = DateTime.Now.ToString("yyyy-MM-dd");
        if (gs.LastUpdateCheck != today && Environment.GetEnvironmentVariable("PKM_PAGE") == null) { gs.LastUpdateCheck = today; _ = Updater.Check(this, true); }
    }

    public void ShowTitle()
    {
        if (GS != null) Api.Save(GS);
        header.Visible = side.Visible = content.Visible = footer.Visible = false;
        title.Visible = true; title.BringToFront(); title.Setup(this);
    }

    public void Go(string name)
    {
        if (GS == null) return;
        foreach (var kv in navs) kv.Value.Selected = kv.Key == name;
        foreach (var kv in navs) kv.Value.Invalidate();
        foreach (var p in pages.Values) p.Visible = false;
        Current = pages[name]; Current.Visible = true; Current.BringToFront(); Current.OnShow();
        UpdateHeader();
    }

    public void UpdateHeader()
    {
        if (GS == null) return;
        coins.Text = $"{GS.Coins} coins"; sub.Text = $"{GS.Trainer}   |   {GS.Badges.Count} badges   |   Dex {GS.Caught.Count}/1025";
        header.Invalidate(); header.PerformLayout();
        coins.Left = header.Width - coins.Width - 20; sub.Left = header.Width - sub.Width - 20;
    }

    public OnlinePage Pages_Online() => (OnlinePage)pages["Online"];
    public BattlePage Pages_Battle() => (BattlePage)pages["Battle"];
    public PvpPage Pages_Pvp() => (PvpPage)pages["Pvp"];
    public void Save() { if (GS != null) { CheckRibbons(); Api.Save(GS); } }
    public void Backup()
    {
        if (GS == null) return; Save();
        var dir = Path.Combine(Api.DataDir, "backups"); Directory.CreateDirectory(dir);
        File.Copy(Api.SaveFile, Path.Combine(dir, $"save2-{DateTime.Now:yyyyMMdd-HHmmss}.json"));
    }
    public void Toast(string text, bool bad = false) { footText.ForeColor = bad ? T.Red : T.Muted; footText.Text = "  " + text; if (bad) Sound.Play("error"); }

    public void HealAll()
    {
        if (GS.Coins < 10) { Toast("Not enough coins", true); return; }
        GS.Coins -= 10; foreach (var p in GS.Party) { p.CurHp = p.MaxHp; p.Status = ""; foreach (var m in p.Moves) m.Pp = m.MaxPp; }
        Sound.Play("heal"); Toast("Your Pokemon are fully healed."); Save(); UpdateHeader(); Current?.Redraw();
    }

    public async void FixSave(string given = null)
    {
        var gs = GS; if (gs == null) return;
        var old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PokemonBattle", "gm-storage.json");
        string path = given;
        if (path == null && File.Exists(old) && Dlg.Yes(this, "Fix my save", "Found the save from the old web-window app:\n" + old + "\nImport it?")) path = old;
        if (path == null)
        {
            var pick = Dlg.Pick(this, "Fix my save", "What do you want to do?", new[] { "Import a Tampermonkey / old app backup file...", "Repair the current save" }, x => x);
            if (pick == null) return;
            if (pick.StartsWith("Repair")) { Toast("Repairing..."); int n = await SaveFixer.Repair(this); Toast(n == 0 ? "Your save looks fine. Nothing to fix." : $"Fixed {n} things."); Current?.Redraw(); return; }
            using var d = new OpenFileDialog { Filter = "Save or backup (*.json)|*.json|All files|*.*", Title = "Choose your Tampermonkey export or pokemon_save.json" };
            if (d.ShowDialog(this) != DialogResult.OK) return; path = d.FileName;
        }
        try
        {
            Backup(); Toast("Importing...");
            var r = await SaveFixer.Import(gs, path, p => { try { BeginInvoke(() => Toast(p)); } catch { } });
            Save(); UpdateHeader(); Go("Home"); Current?.Redraw();
            Dlg.Info(this, "Import finished", r); Toast("Import finished.");
        }
        catch (Exception ex) { Toast("Import failed: " + ex.Message, true); }
    }
    public async Task LearnMove(Mon m, string slug, List<string> msgs)
    {
        Move mv; try { mv = await Api.GetMove(slug); } catch { return; }
        if (m.Moves.Any(x => x.Slug == slug)) return;
        if (m.Moves.Count < 4) { m.Moves.Add(mv); msgs.Add($"{m.Display} learned {mv.Name}!"); return; }
        var forget = Dlg.Pick(this, "New move", $"{m.Display} wants to learn {mv.Name} (Power {mv.Power}, {Api.Cap(mv.Type)}). Forget which move?", m.Moves.Concat(new[] { new Move { Name = "Do not learn " + mv.Name, Slug = "" } }).ToList(), x => x.Slug == "" ? x.Name : $"{x.Name}  ({Api.Cap(x.Type)} {x.Power})");
        if (forget == null || forget.Slug == "") { msgs.Add($"{m.Display} did not learn {mv.Name}."); return; }
        int i = m.Moves.IndexOf(forget); m.Moves[i] = mv; msgs.Add($"{m.Display} forgot {forget.Name} and learned {mv.Name}!");
    }

    /// <summary>Headless check: opens every page once and reports errors.</summary>
    public string SmokeAll()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var n in pages.Keys.ToList()) { try { Go(n); } catch (Exception ex) { sb.AppendLine(n + ": " + ex.GetType().Name + " " + ex.Message + " @ " + (ex.StackTrace ?? "").Split('\n').FirstOrDefault()?.Trim()); } }
        try
        {
            var bp = Pages_Battle(); var f = typeof(BattlePage).GetField("eng", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var foe = GS.Party[0].Clone(); foe.Ability = ""; var e = new Engine(GS.Party, new List<Mon> { foe }, false, "Wild"); e.Say = _ => { };
            f.SetValue(bp, e); Go("Battle"); bp.Redraw();
            var e2 = new DoubleEngine(GS.Party.Concat(new[] { GS.Party[0].Clone() }).ToList(), new List<Mon> { GS.Party[0].Clone(), GS.Party[1].Clone() }, true, "T"); e2.Say = _ => { }; f.SetValue(bp, e2); bp.Redraw();
            f.SetValue(bp, null);
        }
        catch (Exception ex) { sb.AppendLine("Battle with engine: " + ex.GetType().Name + " " + ex.Message + " @ " + (ex.StackTrace ?? "").Split('\n').FirstOrDefault()?.Trim()); }
        return sb.ToString();
    }

    public void NoteSeen(Mon m) { int id = m.Dex > 0 ? m.Dex : m.Id; if (!GS.Seen.Contains(id)) GS.Seen.Add(id); }
    public void NoteCaught(Mon m) { NoteSeen(m); int id = m.Dex > 0 ? m.Dex : m.Id; if (!GS.Caught.Contains(id)) GS.Caught.Add(id); }

    /// <summary>Raises level, asks about evolution, refreshes moves. Returns messages.</summary>
    public async Task<List<string>> GiveXp(Mon m, int xp)
    {
        var msgs = new List<string>();
        m.Xp += xp;
        int cap = LevelCap(); if (m.Level >= cap) m.Xp = Math.Min(m.Xp, m.NeedXp - 1);
        while (m.Level < cap && m.Xp >= m.NeedXp)
        {
            m.Xp -= m.NeedXp; m.Level++; msgs.Add($"{m.Display} grew to Lv{m.Level}!"); Sound.Play("level");
            try { foreach (var slug in await Api.LearnedAt(m, m.Level)) await LearnMove(m, slug, msgs); } catch { }
            try { await CheckEvolve(m, msgs); } catch { }
        }
        return msgs;
    }

    public async Task CheckEvolve(Mon m, List<string> msgs, string stone = null)
    {
        var evo = await Api.NextEvolutions(m);
        var ok = evo.Where(e => stone != null ? e.Item == stone : ((e.MinLevel > 0 && m.Level >= e.MinLevel) || (e.Happy && m.Friendship >= 220))).ToList();
        if (ok.Count == 0) return;
        var e0 = ok[Api.Rng.Next(ok.Count)];
        if (!Dlg.Yes(this, "Evolution", $"{m.Display} is evolving into {Api.Cap(e0.Species)}! Let it evolve?")) { msgs.Add($"{m.Display} did not evolve."); return; }
        string old = m.Display; bool defName = string.IsNullOrEmpty(m.Nick);
        await Api.Evolve(m, e0.Species);
        Sound.Play("evolve"); NoteCaught(m); Track("evolve");
        msgs.Add($"{old} evolved into {m.Name}!");
        Current?.Redraw();
    }
}

public static class Art
{
    public static void Ball(Graphics g, Rectangle r)
    {
        T.Smooth(g);
        using (var top = new SolidBrush(Color.FromArgb(235, 60, 60))) g.FillPie(top, r, 180, 180);
        using (var bot = new SolidBrush(Color.FromArgb(245, 245, 250))) g.FillPie(bot, r, 0, 180);
        using (var pen = new Pen(Color.FromArgb(25, 25, 35), Math.Max(2, r.Width / 12f))) { g.DrawEllipse(pen, r); g.DrawLine(pen, r.X, r.Y + r.Height / 2, r.Right, r.Y + r.Height / 2); }
        int c = r.Width / 4; var cr = new Rectangle(r.X + r.Width / 2 - c / 2, r.Y + r.Height / 2 - c / 2, c, c);
        using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, cr);
        using (var pen = new Pen(Color.FromArgb(25, 25, 35), Math.Max(2, r.Width / 14f))) g.DrawEllipse(pen, cr);
    }
}

public class TitlePage : Panel
{
    MainForm app;
    float t; readonly System.Windows.Forms.Timer timer = new() { Interval = 33 };
    readonly Btn bCont = new() { Text = "Continue", Accent = true, Width = 260, Height = 46 };
    readonly Btn bNew = new() { Text = "New Game", Width = 260, Height = 46 };
    readonly Btn bImport = new() { Text = "Import my old save", Width = 260, Height = 46 };
    readonly Btn bQuit = new() { Text = "Quit", Width = 260, Height = 46 };
    readonly Lbl info = new("", T.Small, T.Muted);
    FlowLayoutPanel starters;
    readonly Lbl pickLbl = new("Choose your starter", T.Title, T.Text);
    public TitlePage()
    {
        DoubleBuffered = true; BackColor = T.Bg;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        timer.Tick += (_, _) => { if (pickLbl.Visible) return; t += 0.03f; if (Visible) Invalidate(); };
        timer.Start();
        Controls.AddRange(new Control[] { bCont, bNew, bImport, bQuit, info, pickLbl });
        pickLbl.Visible = false;
        bQuit.Click += (_, _) => FindForm()?.Close();
        bImport.Click += (_, _) => { var gs = new GameState(); Api.Save(gs); app.StartGame(gs); app.FixSave(); };
        bCont.Click += (_, _) => { var gs = Api.Load(); if (gs != null) { Sound.Play("start"); app.StartGame(Fix(gs)); if (gs.Party.Count == 0 && gs.Box.Count == 0 && Dlg.Yes(app, "Empty save", "This save has no Pokemon. Import your old web-game save now?")) app.FixSave(); } };
        bNew.Click += async (_, _) => { await ShowStarters(); };
        Resize += (_, _) => Layout2();
    }
    GameState Fix(GameState gs)
    {
        foreach (var m in gs.Party.Concat(gs.Box)) { m.Species ??= m.Name?.ToLowerInvariant(); m.Ability ??= ""; m.Status ??= ""; }
        gs.Items ??= new(); gs.Seen ??= new(); gs.Caught ??= new(); gs.Badges ??= new(); gs.Box ??= new();
        return gs;
    }
    public void Setup(MainForm a)
    {
        app = a; bCont.Enabled = File.Exists(Api.SaveFile);
        starters?.Dispose(); starters = null; pickLbl.Visible = false; bCont.Visible = bNew.Visible = bImport.Visible = bQuit.Visible = info.Visible = true;
        info.Text = "v" + Api.Version + "     Saves: " + Api.DataDir; Layout2();
    }
    void Layout2()
    {
        int cx = Width / 2;
        bCont.Left = bNew.Left = bImport.Left = bQuit.Left = cx - 130;
        bCont.Top = Height / 2 + 4; bNew.Top = bCont.Top + 54; bImport.Top = bNew.Top + 54; bQuit.Top = bImport.Top + 54;
        info.Left = 16; info.Top = Height - 28;
        pickLbl.Left = cx - pickLbl.Width / 2; pickLbl.Top = 90;
        if (starters != null) { starters.Left = Math.Max(10, cx - starters.Width / 2); starters.Top = 150; }
    }
    public Task ShowStartersForTest() => ShowStarters();
    async Task ShowStarters()
    {
        bCont.Visible = bNew.Visible = bImport.Visible = bQuit.Visible = false; pickLbl.Visible = true;
        starters = new FlowLayoutPanel { Width = 3 * 230 + 20, Height = 500, BackColor = Color.FromArgb(18, 28, 52), WrapContents = true };
        Invalidate();
        Controls.Add(starters);
        foreach (var (id, name) in new[] { (1, "Bulbasaur"), (4, "Charmander"), (7, "Squirtle"), (152, "Chikorita"), (155, "Cyndaquil"), (158, "Totodile"), (252, "Treecko"), (255, "Torchic"), (258, "Mudkip") })
        {
            var c = new Card { Width = 214, Height = 140, Margin = new Padding(8), Cursor = Cursors.Hand };
            var pic = new PictureBox { Left = 55, Top = 6, Size = new Size(104, 104), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent, Enabled = false };
            var l = new Lbl(name, T.Bold) { Top = 112 }; l.Left = (214 - TextRenderer.MeasureText(name, T.Bold).Width) / 2;
            c.BackColor = T.Card; c.Controls.AddRange(new Control[] { pic, l });
            int pid = id; string nn = name;
            c.Click += async (_, _) => await Choose(pid, nn);
            foreach (Control x in c.Controls) x.Click += async (_, _) => await Choose(pid, nn);
            starters.Controls.Add(c);
            _ = Task.Run(async () => { var im = await Api.Sprite(id); try { BeginInvoke(() => pic.Image = im); } catch { } });
        }
        Layout2();
        await Task.CompletedTask;
    }
    async Task Choose(int id, string name)
    {
        var tn = Dlg.Input(FindForm(), "Trainer name", "What is your name, trainer?", Environment.UserName);
        if (string.IsNullOrWhiteSpace(tn)) return;
        if (File.Exists(Api.SaveFile)) { try { app.GS ??= Api.Load(); app.Backup(); } catch { } }
        pickLbl.Text = "Loading..."; starters.Enabled = false;
        try
        {
            await Api.LoadTypes();
            var gs = new GameState { Trainer = tn };
            var m = await Api.Build(id, 5);
            gs.Party.Add(m); gs.Seen.Add(m.Id); gs.Caught.Add(m.Id);
            Api.Save(gs); Sound.Play("start"); pickLbl.Text = "Choose your starter";
            app.StartGame(gs);
        }
        catch (Exception ex) { MessageBox.Show("Could not load from PokeAPI: " + ex.Message); pickLbl.Text = "Choose your starter"; starters.Enabled = true; }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; T.Smooth(g);
        if (pickLbl.Visible) { g.Clear(Color.FromArgb(18, 28, 52)); return; }
        using (var lg = new LinearGradientBrush(ClientRectangle, Color.FromArgb(30, 48, 92), Color.FromArgb(10, 14, 28), 90f)) g.FillRectangle(lg, ClientRectangle);
        var rnd = new Random(7);
        for (int i = 0; i < 70; i++)
        {
            float x = (float)(rnd.NextDouble() * Width), y = (float)(rnd.NextDouble() * Height), s = 1 + (float)rnd.NextDouble() * 2;
            int a = (int)(90 + 80 * Math.Sin(t * 2 + i));
            using var b = new SolidBrush(Color.FromArgb(Math.Clamp(a, 20, 200), 255, 255, 255)); g.FillEllipse(b, x, y, s, s);
        }
        int cx = Width / 2, size = 150, by = (int)(Height / 2 - 270 + Math.Sin(t * 2) * 10);
        g.TranslateTransform(cx, by + size / 2); g.RotateTransform((float)(Math.Sin(t) * 12)); g.TranslateTransform(-cx, -(by + size / 2));
        Art.Ball(g, new Rectangle(cx - size / 2, by, size, size));
        g.ResetTransform();
        var sf = new StringFormat { Alignment = StringAlignment.Center };
        g.DrawString("POKEMON BATTLE", T.F(40, FontStyle.Bold), new SolidBrush(Color.FromArgb(0, 0, 0)), new RectangleF(3, Height / 2 - 100 + 3, Width, 70), sf);
        g.DrawString("POKEMON BATTLE", T.F(40, FontStyle.Bold), Brushes.White, new RectangleF(0, Height / 2 - 100, Width, 70), sf);
        using var ab = new SolidBrush(T.Accent); g.FillRectangle(ab, cx - 90, Height / 2 - 28, 180, 3);
    }
}










































