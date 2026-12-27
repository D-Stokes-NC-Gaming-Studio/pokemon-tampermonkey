namespace PokemonNative;

public record Chapter(string Region, int N, string Title, string Text, int Lv, (int id, int lv)[] Team, int Coins, string Item);

public static class StoryData
{
    public static readonly string[] Regions = { "kanto", "johto", "hoenn", "sinnoh", "unova", "kalos", "alola", "galar" };
    public static readonly Dictionary<string, string> Teams = new() { ["kanto"] = "Team Rocket", ["johto"] = "Team Rocket", ["hoenn"] = "Team Magma", ["sinnoh"] = "Team Galactic", ["unova"] = "Team Plasma", ["kalos"] = "Team Flare", ["alola"] = "Team Skull", ["galar"] = "Macro Cosmos" };
    static Chapter C(string r, int n, string t, string text, int lv, (int, int)[] team, int coins, string item = null) => new(r, n, t, text, lv, team, coins, item);
    public static readonly Chapter[] All =
    {
        C("kanto",1,"Trouble in Mt. Moon","Rocket grunts are digging for fossils in Mt. Moon. Stop them before the cave is ruined.",12,new[]{(19,10),(41,10),(23,12)},800),
        C("kanto",2,"The Silph Co. takeover","Team Rocket has taken over Silph Co. in Saffron City. Fight your way to the top floor.",28,new[]{(88,26),(109,26),(24,28),(42,28)},1800,"hyperpotion"),
        C("kanto",3,"The Game Corner hideout","Behind the Game Corner is a secret base. A Rocket executive guards the stairs.",40,new[]{(111,40),(51,40),(31,42),(110,42)},3000,"ultraball"),
        C("kanto",4,"Giovanni's last stand","Giovanni, the Boss of Team Rocket, waits at the end of the hideout.",52,new[]{(112,52),(34,52),(31,52),(53,50),(51,52)},6000,"rarecandy"),
        C("johto",1,"The Slowpoke Well","Rocket grunts are cutting off Slowpoke tails. Chase them out of the well.",16,new[]{(19,15),(41,15),(88,16)},900),
        C("johto",2,"The Radio Tower","Team Rocket has returned and taken the Goldenrod Radio Tower. Climb to the top.",26,new[]{(109,24),(42,26),(24,26),(20,27)},2000,"hyperpotion"),
        C("johto",3,"Executive Ariana","Ariana guards the Rocket hideout under Mahogany Town.",36,new[]{(110,34),(45,34),(229,36),(169,36)},3200,"ultraball"),
        C("johto",4,"Archer's broadcast","Archer wants to bring Giovanni back. Stop the broadcast.",44,new[]{(229,40),(169,42),(42,42),(110,43),(24,44)},6500,"rarecandy"),
        C("hoenn",1,"Magma at Mt. Chimney","Team Magma raids the Meteorite Falls. Face their grunts.",18,new[]{(322,16),(261,16),(41,16)},900),
        C("hoenn",2,"The Weather Institute","Magma has taken over the Weather Institute. Fight Courtney.",28,new[]{(322,26),(324,26),(262,27),(228,28)},2000,"hyperpotion"),
        C("hoenn",3,"The Magma hideout","Tabitha leads the way into the volcano hideout.",36,new[]{(323,32),(228,34),(262,34),(324,35)},3200,"ultraball"),
        C("hoenn",4,"Maxie awakens Groudon","Maxie wants to expand the land. Stop him at the Cave of Origin.",46,new[]{(323,43),(229,42),(262,42),(169,44),(324,44)},6500,"rarecandy"),
        C("sinnoh",1,"Galactic at Lake Verity","Team Galactic grunts are after the lake's secret. Drive them away.",22,new[]{(434,22),(41,22),(88,22)},1200),
        C("sinnoh",2,"Commander Mars","Mars guards the Galactic Veilstone building.",38,new[]{(435,38),(169,38),(24,40),(42,40)},2600,"hyperpotion"),
        C("sinnoh",3,"Commander Jupiter","Jupiter blocks the way in the Galactic HQ.",46,new[]{(435,45),(110,45),(229,45),(169,46)},3800,"ultraball"),
        C("sinnoh",4,"Cyrus and the new world","Cyrus wants to remake the world. Stop him on Spear Pillar.",54,new[]{(169,50),(262,48),(24,48),(430,50),(461,52)},7500,"rarecandy"),
        C("unova",1,"Plasma in Accumula Town","Team Plasma speaks about freeing Pokemon. Their grunts want yours.",14,new[]{(509,12),(504,12),(568,14)},900),
        C("unova",2,"The Plasma frigate","A ship full of Plasma grunts. Fight your way aboard.",30,new[]{(510,28),(569,30),(559,30),(571,30)},2200,"hyperpotion"),
        C("unova",3,"Ghetsis speaks","The Seven Sages open Castelia's gates. Break through.",44,new[]{(625,42),(553,42),(569,43),(571,44)},4200,"ultraball"),
        C("unova",4,"N's Castle","Ghetsis waits in the castle with a dark plan.",56,new[]{(625,52),(635,56),(571,54),(553,54),(635,58)},8000,"rarecandy"),
        C("kalos",1,"Flare in Santalune Forest","Team Flare's grunts look for Mega energy in the forest.",16,new[]{(228,14),(318,14),(262,16)},1000),
        C("kalos",2,"The Flare lab","A hidden lab under Lumiose City. Defeat Flare's scientist.",32,new[]{(262,30),(668,32),(687,32),(229,32)},2400,"hyperpotion"),
        C("kalos",3,"Aliana's Flare","Aliana protects the Geosenge secrets.",44,new[]{(687,42),(668,44),(229,44),(262,44)},4000,"ultraball"),
        C("kalos",4,"Lysandre's plan","Lysandre wants to use the ultimate weapon. Stop him.",58,new[]{(229,54),(668,54),(687,56),(130,56),(405,58)},8500,"rarecandy"),
        C("alola",1,"Skull in Hau'oli City","Team Skull is stealing Pokemon from trainers. Teach them a lesson.",14,new[]{(41,12),(757,14),(435,14)},1000),
        C("alola",2,"Plumeria's gang","Plumeria and her crew guard the Skull base at Po Town.",30,new[]{(42,28),(758,30),(435,30),(169,30)},2400,"hyperpotion"),
        C("alola",3,"Guzma at Po Town","Guzma, Team Skull's boss, blocks the mansion.",42,new[]{(169,40),(435,42),(758,42),(212,42)},4000,"ultraball"),
        C("alola",4,"Aether Foundation","Lusamine's secret: stop the plan at the Aether Paradise.",56,new[]{(169,52),(758,54),(212,54),(791,56),(792,56)},8500,"rarecandy"),
        C("galar",1,"Macro Cosmos at the Stadium","Macro Cosmos grunts are in the Wyndon stadium.",30,new[]{(823,28),(858,28),(815,30)},1800),
        C("galar",2,"Rose's plan","Chairman Rose seems to want more than energy.",46,new[]{(823,44),(858,44),(815,46),(884,46)},3600,"hyperpotion"),
        C("galar",3,"The Energy Plant","Oleana guards the Energy Plant in Hammerlocke.",58,new[]{(858,56),(884,56),(823,58),(815,58)},5200,"ultraball"),
        C("galar",4,"Eternatus awakens","Rose awakens Eternatus. Stop the Darkest Day.",70,new[]{(884,66),(858,66),(823,68),(815,68),(890,70)},10000,"rarecandy"),
    };
}

public static class RivalData
{
    public static readonly Dictionary<string, (string name, int[] early, int[] late, int lv)> R = new()
    {
        ["kanto"] = ("Blue", new[] { 16, 133, 63 }, new[] { 18, 65, 112, 130, 59, 103 }, 9),
        ["johto"] = ("Silver", new[] { 158, 41, 92 }, new[] { 160, 169, 196, 178, 215, 229 }, 12),
        ["hoenn"] = ("May", new[] { 255, 263, 280 }, new[] { 254, 330, 282, 350, 334, 319 }, 14),
        ["sinnoh"] = ("Barry", new[] { 393, 396, 401 }, new[] { 392, 398, 405, 424, 448, 466 }, 18),
        ["unova"] = ("Cheren", new[] { 506, 519, 509 }, new[] { 508, 521, 553, 534, 626, 500 }, 12),
        ["kalos"] = ("Calem", new[] { 653, 659, 661 }, new[] { 655, 658, 663, 668, 678, 701 }, 14),
        ["alola"] = ("Hau", new[] { 725, 734, 731 }, new[] { 727, 745, 738, 741, 730, 764 }, 12),
        ["galar"] = ("Hop", new[] { 810, 819, 827 }, new[] { 812, 823, 830, 832, 849, 835 }, 22),
    };
    public static readonly Dictionary<string, (string[] pre, string[] post)> Lines = new()
    {
        ["kanto"] = (new[] { "Hey! Smell that? That's the scent of a loser. Let's battle!", "My Pokemon are way stronger now. Gramps says I am the best!", "You keep up, huh? I will not lose to you again!", "This is it. Only one of us will be the top trainer." },
            new[] { "What? I picked the wrong Pokemon... Next time!", "Hmph. Lucky. I'll train harder than you.", "How? I trained every single day...", "...You win. You earned it. I'll cheer for you." }),
        ["johto"] = (new[] { "...You. Your Pokemon look weak. Show me otherwise.", "I will not hold back. Strength is all that matters.", "Your bond with your Pokemon... it annoys me. Fight!", "One more time. I need to know who is stronger." },
            new[] { "...Tch. You got lucky.", "Hmph. I still have a lot to learn.", "Why do you win with such soft ways?", "Fine. Maybe there is more than raw power. Well done." }),
        ["hoenn"] = (new[] { "Hi! I'm so happy to see you! Let's battle!", "I've been training so hard. I want to show you!", "My team is stronger now. Don't go easy on me!", "This is our big fight. I'll give it everything!" },
            new[] { "Wow, you're so good! I need more practice.", "Aww, I lost! But that was fun!", "You're amazing! I want to beat you one day.", "You win! I'm proud to have you as my rival." }),
        ["sinnoh"] = (new[] { "I'm gonna be fast! Let's battle, right now, right here!", "Hurry up! I'm way ahead of you this time!", "My team is quick and strong! Try to keep up!", "This is the one that counts! Ready, set, go!" },
            new[] { "Oh no, I lost! I need to be faster!", "What?! I blinked and lost!", "Again?! Your team is too good!", "Okay, okay, you win! Wait for me, I'll catch up!" }),
        ["unova"] = (new[] { "I won't take it easy. Show me your ideals.", "A trainer must stay strong. Let's see if you are.", "I've studied my mistakes. I'll beat you with them.", "I will prove myself in this battle. Please do the same." },
            new[] { "Hm. You are stronger than I thought.", "I see. I need to think more about my strategy.", "Your team is well trained. I'll learn from this.", "You win. And I've found my own answer. Thank you." }),
        ["kalos"] = (new[] { "Hello! Ready to battle? Let's both do our best!", "We have both grown! Let's see how much!", "I want to be the best, and so do you. Fight!", "Our last battle as rivals! Give me your best!" },
            new[] { "Wow, you really are something!", "I lost, but I learned a lot!", "Incredible! You keep getting better!", "That was great. Thank you for being my rival." }),
        ["alola"] = (new[] { "Hey, hey! Battle me! It'll be so much fun!", "I got stronger since the last time! Alola!", "Let's go! The island challenge makes us strong!", "Here it comes! My biggest battle! Give it all!" },
            new[] { "Whoa! You're so strong! That was awesome!", "Ahh, I lost! Let's try again soon!", "You're tough! I can learn a lot from you!", "I lost! But I'm so happy. You're the best!" }),
        ["galar"] = (new[] { "Let's have a battle! I'm still learning, but I'll try my best!", "I've been training with my team. Let's see how we do!", "Lee told me about your battles. I want to fight you!", "This is it! I'll show you how far I've come!" },
            new[] { "Wow! That was great! You win!", "I lost, but I'll be back stronger!", "You're really good! I need to catch up!", "You are my best rival. Thanks for the battle!" }),
    };
    static readonly int[] Need = { 1, 3, 6, 8 };
    public static (int id, int lv)[] Team(string region, int n)
    {
        var r = R[region]; int lv = Math.Min(100, r.lv + new[] { 0, 12, 26, 40 }[n - 1]);
        int[] ids = n == 1 ? r.early.Take(2).ToArray() : n == 2 ? r.early : n == 3 ? r.late.Take(5).ToArray() : r.late;
        return ids.Select((id, i) => (id, lv + (i == ids.Length - 1 ? 2 : 0))).ToArray();
    }
    public static int Coins(string region, int n) => 1000 * n * (1 + Array.IndexOf(StoryData.Regions, region) / 2);
    public static bool Open(GameState gs, string region, int n)
    {
        if (gs.StoryDone.Contains("rival" + region + n) == false && n > 1 && !gs.StoryDone.Contains("rival" + region + (n - 1))) return false;
        int badges = Gyms.All.Count(g => g.Region == region && gs.Badges.Contains(g.Badge));
        return badges >= Need[n - 1] || gs.StoryDone.Contains(region + n);
    }
}

public class StoryPage : Page
{
    readonly Btn[] tabs = new Btn[8]; string region = "kanto";
    readonly FlowLayoutPanel flow = new() { Left = 0, Top = 90, Width = 960, Height = 530, BackColor = T.Bg, AutoScroll = true };
    public StoryPage()
    {
        var h = UI.H("Story: villain teams"); h.Left = 0; h.Top = 0;
        for (int i = 0; i < 8; i++) { int k = i; var b = UI.B(Api.Cap(StoryData.Regions[i]), () => { region = StoryData.Regions[k]; Redraw(); }, false, 112); b.Left = i * 118; b.Top = 44; b.Height = 32; b.Font = T.F(9f, FontStyle.Bold); tabs[i] = b; Controls.Add(b); }
        Controls.AddRange(new Control[] { h, flow });
    }
    public override void OnShow() => Redraw();
    public override void Redraw()
    {
        var gs = App.GS; if (gs == null) return;
        for (int i = 0; i < 8; i++) tabs[i].Selected = StoryData.Regions[i] == region;
        flow.Controls.Clear();
        var list = StoryData.All.Where(c => c.Region == region).ToList();
        flow.Controls.Add(new Lbl($"{StoryData.Teams[region]} is causing trouble in {Api.Cap(region)}. Finish each chapter in order.", T.Body, T.Muted) { Margin = new Padding(0, 0, 0, 10), MaximumSize = new Size(900, 0) });
        flow.SetFlowBreak(flow.Controls[0], true);
        foreach (var c in list)
        {
            string id = c.Region + c.N; bool done = gs.StoryDone.Contains(id); bool open = c.N == 1 || gs.StoryDone.Contains(c.Region + (c.N - 1));
            var card = new Card { Width = 450, Height = 160, Margin = new Padding(0, 0, 14, 12), Edge = done ? T.Green : open ? T.Border : Color.FromArgb(34, 44, 72) };
            card.Controls.Add(new Lbl($"Chapter {c.N}: {c.Title}", T.Bold) { Left = 14, Top = 10 });
            card.Controls.Add(new Lbl(c.Text, T.Small, T.Muted) { Left = 14, Top = 38, MaximumSize = new Size(420, 0) });
            card.Controls.Add(new Lbl($"Recommended Lv {c.Lv}   Prize: {c.Coins} coins" + (c.Item != null ? " + " + Items.Get(c.Item).Name : ""), T.Small, T.Accent) { Left = 14, Top = 92 });
            var b = new Btn { Text = !open ? "Locked: finish the chapter before" : done ? "Replay (half prize)" : "Begin chapter", Accent = open && !done, Enabled = open, Left = 14, Top = 114, Width = 420, Height = 36 };
            var cc = c; b.Click += async (_, _) => await Play(cc);
            card.Controls.Add(b); flow.Controls.Add(card);
        }
        var rv = RivalData.R[region]; var hdr = new Lbl($"Rival: {rv.name}. Unlocks with gym badges or the matching chapter.", T.Body, T.Muted) { Margin = new Padding(0, 6, 0, 8), MaximumSize = new Size(900, 0) };
        flow.Controls.Add(hdr); flow.SetFlowBreak(hdr, true);
        for (int n = 1; n <= 4; n++)
        {
            int nn = n; string rid = "rival" + region + n; bool done = gs.StoryDone.Contains(rid); bool open = RivalData.Open(gs, region, n); var tm = RivalData.Team(region, n);
            var card = new Card { Width = 450, Height = 110, Margin = new Padding(0, 0, 14, 12), Edge = done ? T.Green : open ? T.Border : Color.FromArgb(34, 44, 72) };
            card.Controls.Add(new Lbl($"{rv.name}, round {n}", T.Bold) { Left = 14, Top = 10 });
            card.Controls.Add(new Lbl($"{tm.Length} Pokemon, about Lv {tm[0].lv}.   Prize: {RivalData.Coins(region, n)} coins" + (n == 4 ? " + 2 Rare Candy" : ""), T.Small, T.Muted) { Left = 14, Top = 38 });
            var rb = new Btn { Text = !open ? "Locked" : done ? "Rematch (half prize)" : "Battle", Accent = open && !done, Enabled = open, Left = 14, Top = 62, Width = 420, Height = 36 };
            rb.Click += async (_, _) => await PlayRival(region, nn);
            card.Controls.Add(rb); flow.Controls.Add(card);
        }
    }
    async Task PlayRival(string region, int n)
    {
        var gs = App.GS; string id = "rival" + region + n; bool done = gs.StoryDone.Contains(id); var nm = RivalData.R[region].name; var team = RivalData.Team(region, n);
        if (!Dlg.Yes(App, $"Rival {nm}", $"{nm} wants a battle! {team.Length} Pokemon, about Lv {team[0].lv}.\n\n{nm}: \"{RivalData.Lines[region].pre[n - 1]}\"\n\nFight?")) return;
        var tcs = new TaskCompletionSource<string>();
        await App.Pages_Battle().StartTrainer(team.ToList(), $"Rival {nm}", null, RivalData.Coins(region, n) / 2, r => tcs.TrySetResult(r));
        if (!App.Pages_Battle().InBattle) return;
        var res = await tcs.Task; App.Go("Story");
        if (res != "win") { App.Toast($"{nm}: \"Ha! I win this time!\" Heal up and retry.", true); return; }
        int prize = done ? RivalData.Coins(region, n) / 2 : RivalData.Coins(region, n); gs.Coins += prize;
        if (!done) { gs.StoryDone.Add(id); if (n == 4) gs.Add("rarecandy", 2); }
        Sound.Play("badge"); App.Save(); App.UpdateHeader();
        Dlg.Info(App, "Rival beaten", $"{nm}: \"{RivalData.Lines[region].post[n - 1]}\"\n\nYou beat {nm}. +{prize} coins." + (!done && n == 4 ? " +2 Rare Candy." : ""));
        Redraw();
    }
    async Task Play(Chapter c)
    {
        var gs = App.GS; string id = c.Region + c.N; bool done = gs.StoryDone.Contains(id);
        if (!Dlg.Yes(App, $"{StoryData.Teams[c.Region]}: chapter {c.N}", c.Text + $"\n\nTheir team: {c.Team.Length} Pokemon (about Lv {c.Lv}). Fight?")) return;
        var tcs = new TaskCompletionSource<string>();
        await App.Pages_Battle().StartTrainer(c.Team.ToList(), $"{StoryData.Teams[c.Region]} ({c.Title})", null, c.Coins / 2, r => tcs.TrySetResult(r));
        if (!App.Pages_Battle().InBattle) return;
        var res = await tcs.Task; App.Go("Story");
        if (res != "win") { App.Toast("They beat you. Heal up and try again.", true); return; }
        int prize = done ? c.Coins / 2 : c.Coins; gs.Coins += prize; if (!done) { gs.StoryDone.Add(id); if (c.Item != null) gs.Add(c.Item, 1); }
        Sound.Play("badge"); App.Save(); App.UpdateHeader();
        Dlg.Info(App, "Chapter complete", done ? $"You beat them again. +{prize} coins." : $"Chapter {c.N} done! +{prize} coins" + (c.Item != null ? $" and a {Items.Get(c.Item).Name}." : ".") + (c.N == 4 ? $"\n\n{StoryData.Teams[c.Region]} is finished in {Api.Cap(c.Region)}!" : ""));
        Redraw();
    }
}
