using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace PokemonNative;

public class Move
{
    public string Slug { get; set; }
    public string Name { get; set; }
    public int Power { get; set; }
    public string Type { get; set; } = "normal";
    public bool Special { get; set; }
    public int Acc { get; set; } = 100;
    public int Pp { get; set; } = 20;
    public int MaxPp { get; set; } = 20;
    public string Ailment { get; set; } = "";
    public int AilChance { get; set; }
    public Move Clone() => (Move)MemberwiseClone();
}

public class Mon
{
    public int Id { get; set; }
    public string Species { get; set; }
    public string Name { get; set; }
    public string Nick { get; set; }
    public int Level { get; set; } = 5;
    public int Xp { get; set; }
    public int CurHp { get; set; }
    public int Iv { get; set; }
    public bool Shiny { get; set; }
    public string Ability { get; set; } = "";
    public string Status { get; set; } = ""; public string Held { get; set; } = ""; public int Dex { get; set; } public string SpeciesName { get; set; } public string Uid { get; set; } public bool Pokerus { get; set; } public int Friendship { get; set; } = 70; [JsonIgnore] public bool FriendSaved { get; set; } public int[] Ev { get; set; } = new int[6]; [JsonIgnore] public int[] Yield { get; set; } = new int[6]; public string TeraType { get; set; } [JsonIgnore] public string Tera { get; set; } public string Nature { get; set; } public string Gender { get; set; } public int GenderRate { get; set; } = -2; public string BoxName { get; set; }
    public int[] Base { get; set; } = new int[6];
    public string[] Types { get; set; } = Array.Empty<string>();
    public List<Move> Moves { get; set; } = new();

    // battle-only state (never saved)
    [JsonIgnore] public double AtkMod { get; set; } = 1;
    [JsonIgnore] public int SleepTurns { get; set; }
    [JsonIgnore] public bool Used { get; set; } [JsonIgnore] public bool Used2 { get; set; } [JsonIgnore] public int Dyna { get; set; }
    [JsonIgnore] public bool HeldUsed { get; set; } [JsonIgnore] public bool Mega { get; set; } [JsonIgnore] public Mon MegaBackup { get; set; }
    public Mon Clone() => JsonSerializer.Deserialize<Mon>(JsonSerializer.Serialize(this));

    public static readonly Dictionary<string, (int up, int down)> Natures = new()
    {
        ["hardy"] = (0, 0), ["lonely"] = (1, 2), ["brave"] = (1, 5), ["adamant"] = (1, 3), ["naughty"] = (1, 4), ["bold"] = (2, 1), ["docile"] = (0, 0), ["relaxed"] = (2, 5), ["impish"] = (2, 3), ["lax"] = (2, 4),
        ["timid"] = (5, 1), ["hasty"] = (5, 2), ["serious"] = (0, 0), ["jolly"] = (5, 3), ["naive"] = (5, 4), ["modest"] = (3, 1), ["mild"] = (3, 2), ["quiet"] = (3, 5), ["bashful"] = (0, 0), ["rash"] = (3, 4),
        ["calm"] = (4, 1), ["gentle"] = (4, 2), ["sassy"] = (4, 5), ["careful"] = (4, 3), ["quirky"] = (0, 0)
    };
    public static readonly string[] StatNames = { "HP", "Attack", "Defense", "Sp. Atk", "Sp. Def", "Speed" };
    public static string NatureText(string n) { if (string.IsNullOrEmpty(n) || !Natures.TryGetValue(n, out var v) || v.up == 0) return string.IsNullOrEmpty(n) ? "Hardy" : char.ToUpper(n[0]) + n[1..]; return char.ToUpper(n[0]) + n[1..] + $" (+{StatNames[v.up]}, -{StatNames[v.down]})"; }
    public int Stat(int i)
    {
        int ev = (Ev != null && Ev.Length == 6 ? Ev[i] : 0) / 4;
        if (i == 0) return (2 * Base[0] + Iv + ev) * Level / 100 + Level + 10;
        int v = (2 * Base[i] + Iv + ev) * Level / 100 + 5;
        if (!string.IsNullOrEmpty(Nature) && Natures.TryGetValue(Nature, out var n)) { if (n.up == i) v = v * 110 / 100; else if (n.down == i) v = v * 90 / 100; }
        return v;
    }
    public void RollGender(Random r) { Gender = GenderRate < 0 ? "none" : r.Next(8) < GenderRate ? "female" : "male"; }
    [JsonIgnore] public int HpOverride { get; set; }
    [JsonIgnore] public int MaxHp => HpOverride > 0 ? HpOverride : Stat(0);
    [JsonIgnore] public int NeedXp => Level * Level * 8;
    [JsonIgnore] public string Display => string.IsNullOrEmpty(Nick) ? Name : Nick;
    public override string ToString() => $"{Display} Lv{Level}";
}

public class OnlineInfo { public int Pid { get; set; } public string Sec { get; set; } public string Name { get; set; } public string FriendCode { get; set; } }

public class GameState
{
    public string Trainer { get; set; } = "Trainer";
    public int Coins { get; set; } = 200;
    public Dictionary<string, int> Items { get; set; } = new() { ["pokeball"] = 5, ["potion"] = 3 };
    public List<Mon> Party { get; set; } = new();
    public List<Mon> Box { get; set; } = new(); public List<string> BoxNames { get; set; } = new() { "Box 1", "Box 2", "Box 3", "Box 4" };
    public List<int> Seen { get; set; } = new();
    public List<int> Caught { get; set; } = new();
    public List<string> Badges { get; set; } = new();
    public int Wins { get; set; }
    public int TrainerWins { get; set; }
    public OnlineInfo Online { get; set; }
    public bool SoundOn { get; set; } = true;
    public int BP { get; set; } public List<string> Ribbons { get; set; } = new(); public string Outfit { get; set; } = "rookie"; public string Title { get; set; } = ""; public int Hatched { get; set; } public bool NoPuzzles { get; set; } public string RoomSex { get; set; } = "male"; public string RoomRegion { get; set; } = ""; public int RoomPet { get; set; } public List<int> RoomMuted { get; set; } = new(); public List<int> RoomBlocked { get; set; } = new(); public int HabStreak { get; set; } public int HabSpecies { get; set; } public SeasonState Season { get; set; } = new(); public List<string> SeasonOutfits { get; set; } = new(); public int ProfileBg { get; set; } public List<string> ProfileFavs { get; set; } = new(); public bool ProfilePublic { get; set; } public string WeekCountId { get; set; } = ""; public Dictionary<string, int> WeekCounts { get; set; } = new(); public int NuzlockeWins { get; set; } public List<string> Wishlist { get; set; } = new(); public List<Preset> Presets { get; set; } = new(); public long DungeonLast { get; set; } public bool Nuzlocke { get; set; } public bool Hardcore { get; set; } public List<string> NuzlockeAreas { get; set; } = new(); public List<string> Graveyard { get; set; } = new(); public List<string> StoryDone { get; set; } = new(); public string WormholeDay { get; set; } = ""; public int WormholeUsed { get; set; } public string CampDay { get; set; } = ""; public int CampPets { get; set; } public int CampFeeds { get; set; } public int CampPlays { get; set; } public int Difficulty { get; set; } public List<string> Champions { get; set; } = new(); public List<GardenPlot> Garden { get; set; } = new(); public List<string> Symbols { get; set; } = new(); public int LoginStreak { get; set; } public string LastLoginClaim { get; set; } = ""; public string ChallengeWeek { get; set; } = ""; public List<ChallengeState> ChallengeList { get; set; } = new(); public bool ChallengeBonusClaimed { get; set; } public int ChainDex { get; set; } public string ChainName { get; set; } public int ChainCount { get; set; } public DaycareState Daycare { get; set; } = new(); public List<EggInfo> Eggs { get; set; } = new();
    public Dictionary<string, int> FrontierBest { get; set; } = new();
    public string LastUpdateCheck { get; set; } = "";
    public string Region { get; set; } = "kanto";
    public int Item(string k) => Items.TryGetValue(k, out var v) ? v : 0;
    public void Add(string k, int n) { Items[k] = Math.Max(0, Item(k) + n); if (Items[k] == 0) Items.Remove(k); }
}

public class Preset { public string Name { get; set; } public List<string> Uids { get; set; } = new(); }
public class GardenPlot { public string Berry { get; set; } public long Planted { get; set; } public int Water { get; set; } }
public class EggInfo { public List<string> Moves { get; set; } = new(); public string Species { get; set; } public int Progress { get; set; } public int Need { get; set; } = 8; public int Iv { get; set; } public bool Shiny { get; set; } public string From { get; set; } }
public class DaycareState { public List<string> EggMoves { get; set; } = new(); public Mon A { get; set; } public Mon B { get; set; } public int Wins { get; set; } public bool EggReady { get; set; } public string EggSpecies { get; set; } public int EggIv { get; set; } public bool EggShiny { get; set; } }
public record ItemDef(string Key, string Name, int Price, string Kind, int Val, string Desc, string Extra = "");

public static class Items
{
    static readonly ItemDef[] Base =
    {
        new("pokeball", "Poke Ball", 20, "ball", 40, "Catches wild Pokemon."),
        new("greatball", "Great Ball", 60, "ball", 60, "Better catch rate."),
        new("ultraball", "Ultra Ball", 150, "ball", 80, "Great catch rate."),
        new("masterball", "Master Ball", 2000, "ball", 100, "Never fails."),
        new("potion", "Potion", 30, "heal", 30, "Heals 30 HP."),
        new("superpotion", "Super Potion", 70, "heal", 60, "Heals 60 HP."),
        new("hyperpotion", "Hyper Potion", 150, "heal", 120, "Heals 120 HP."),
        new("maxpotion", "Max Potion", 300, "heal", 9999, "Heals all HP."),
        new("revive", "Revive", 200, "revive", 50, "Revives a fainted Pokemon to half HP."),
        new("fullheal", "Full Heal", 60, "cure", 0, "Cures any status.", "all"),
        new("oranberry", "Oran Berry", 15, "heal", 10, "Berry. Heals 10 HP."),
        new("sitrusberry", "Sitrus Berry", 40, "healpct", 40, "Berry. Heals 40% HP."),
        new("cheriberry", "Cheri Berry", 20, "cure", 0, "Berry. Cures paralysis.", "par"),
        new("chestoberry", "Chesto Berry", 20, "cure", 0, "Berry. Wakes from sleep.", "slp"),
        new("pechaberry", "Pecha Berry", 20, "cure", 0, "Berry. Cures poison.", "psn"),
        new("rawstberry", "Rawst Berry", 20, "cure", 0, "Berry. Cures burn.", "brn"),
        new("aspearberry", "Aspear Berry", 20, "cure", 0, "Berry. Thaws ice.", "frz"),
        new("lumberry", "Lum Berry", 60, "cure", 0, "Berry. Cures all status.", "all"),
        new("rarecandy", "Rare Candy", 500, "candy", 1, "Raises a Pokemon one level."),
        new("firestone", "Fire Stone", 250, "stone", 0, "Evolves certain Pokemon.", "fire-stone"),
        new("waterstone", "Water Stone", 250, "stone", 0, "Evolves certain Pokemon.", "water-stone"),
        new("thunderstone", "Thunder Stone", 250, "stone", 0, "Evolves certain Pokemon.", "thunder-stone"),
        new("leafstone", "Leaf Stone", 250, "stone", 0, "Evolves certain Pokemon.", "leaf-stone"),
        new("moonstone", "Moon Stone", 250, "stone", 0, "Evolves certain Pokemon.", "moon-stone"),
    };
    static ItemDef[] _all;
    public static ItemDef[] All => _all ??= BuildAll();
    public static ItemDef Get(string k) => All.FirstOrDefault(i => i.Key == k);
    static readonly (string slug, int price)[] TmList = {
        ("flamethrower",600),("thunderbolt",600),("ice-beam",600),("surf",600),("earthquake",600),("psychic",600),("shadow-ball",500),("sludge-bomb",500),
        ("solar-beam",500),("hyper-beam",800),("dragon-claw",500),("brick-break",400),("rock-slide",450),("aerial-ace",350),("crunch",450),("flash-cannon",450),
        ("energy-ball",450),("bulldoze",300),("x-scissor",400),("giga-impact",800),("body-slam",350),("thunder",700),("blizzard",700),("fire-blast",700) };
    static readonly (string key, string name, string type, int price)[] Boost = {
        ("charcoal","Charcoal","fire",300),("mysticwater","Mystic Water","water",300),("magnet","Magnet","electric",300),("miracleseed","Miracle Seed","grass",300),
        ("nevermeltice","NeverMeltIce","ice",300),("blackbelt","Black Belt","fighting",300),("poisonbarb","Poison Barb","poison",300),("softsand","Soft Sand","ground",300),
        ("sharpbeak","Sharp Beak","flying",300),("twistedspoon","Twisted Spoon","psychic",300),("silverpowder","Silver Powder","bug",300),("hardstone","Hard Stone","rock",300),
        ("spelltag","Spell Tag","ghost",300),("dragonfang","Dragon Fang","dragon",300),("blackglasses","Black Glasses","dark",300),("metalcoat","Metal Coat","steel",300),("silkscarf","Silk Scarf","normal",300) };
    static ItemDef[] BuildAll()
    {
        var l = new List<ItemDef>(Base);
        l.Add(new ItemDef("megastone", "Mega Stone", 3000, "held", 0, "Held. Lets the holder Mega Evolve once per battle (if it has a Mega form).", "megastone"));
        string[] vit = { "HP Up", "Protein", "Iron", "Calcium", "Zinc", "Carbos" };
        for (int vi = 0; vi < 6; vi++) l.Add(new ItemDef(new[] { "hpup", "protein", "iron", "calcium", "zinc", "carbos" }[vi], vit[vi], 400, "ev", vi, $"Adds 10 effort points to {Mon.StatNames[vi == 0 ? 0 : vi == 1 ? 1 : vi == 2 ? 2 : vi == 3 ? 3 : vi == 4 ? 4 : 5]}."));
        l.Add(new ItemDef("mint", "Nature Mint", 800, "mint", 0, "Changes a Pokemon's nature."));
        l.Add(new ItemDef("abilitycapsule", "Ability Capsule", 2000, "ability", 0, "Swaps to the other normal ability.", "capsule"));
        l.Add(new ItemDef("abilitypatch", "Ability Patch", 5000, "ability", 0, "Gives the hidden ability.", "patch"));
        l.Add(new ItemDef("teraorb", "Tera Orb", 6000, "key", 0, "Lets your lead Terastallize once per battle: its type becomes its Tera type."));
        l.Add(new ItemDef("zcrystal", "Z-Crystal", 3000, "held", 0, "Held. Turns one damaging move into a strong Z-Move, once per battle.", "zcrystal"));
        l.Add(new ItemDef("dynaband", "Dynamax Band", 5000, "key", 0, "Lets your lead Dynamax (or Gigantamax) for 3 turns, once per battle."));
        l.Add(new ItemDef("shinycharm", "Shiny Charm", 8000, "key", 0, "Doubles your shiny chance in wild battles and egg hatching."));
        l.Add(new ItemDef("leftovers", "Leftovers", 500, "held", 0, "Held. Restores 1/16 HP each turn.", "leftovers"));
        l.Add(new ItemDef("lifeorb", "Life Orb", 700, "held", 0, "Held. Moves hit 30% harder, but cost 10% HP.", "lifeorb"));
        l.Add(new ItemDef("focussash", "Focus Sash", 500, "held", 0, "Held. Survives one KO hit from full HP.", "focussash"));
        l.Add(new ItemDef("sitrusheld", "Sitrus Charm", 400, "held", 0, "Held. Heals 25% HP once when low.", "sitrus"));
        foreach (var b in Boost) l.Add(new ItemDef(b.key, b.name, b.price, "held", 0, $"Held. {Api.Cap(b.type)} moves +20%.", "type:" + b.type));
        foreach (var t in TmList) l.Add(new ItemDef("tm_" + t.slug, "TM " + Api.Cap(t.slug), t.price, "tm", 0, "Teaches a move. Used once.", t.slug));
        return l.ToArray();
    }
}

public record Gym(string Region, string Leader, string City, string Badge, string Type, (int id, int lv)[] Team);

public static class Gyms
{
    public static readonly string[] Regions = { "kanto", "johto", "hoenn", "alola", "galar" };
    public static readonly Gym[] All =
    {
        new("kanto","Brock","Pewter City","Boulder","rock",new[]{(74,12),(95,14)}),
        new("kanto","Misty","Cerulean City","Cascade","water",new[]{(120,18),(121,21)}),
        new("kanto","Lt. Surge","Vermilion City","Thunder","electric",new[]{(100,21),(25,18),(26,24)}),
        new("kanto","Erika","Celadon City","Rainbow","grass",new[]{(71,29),(114,24),(45,29)}),
        new("kanto","Koga","Fuchsia City","Soul","poison",new[]{(109,37),(89,39),(109,37),(110,43)}),
        new("kanto","Sabrina","Saffron City","Marsh","psychic",new[]{(64,38),(122,37),(49,38),(65,43)}),
        new("kanto","Blaine","Cinnabar Island","Volcano","fire",new[]{(58,42),(77,40),(78,42),(59,47)}),
        new("kanto","Giovanni","Viridian City","Earth","ground",new[]{(111,45),(51,42),(31,44),(34,45),(112,50)}),
        new("johto","Falkner","Violet City","Zephyr","flying",new[]{(16,7),(17,9)}),
        new("johto","Bugsy","Azalea Town","Hive","bug",new[]{(11,14),(14,14),(123,16)}),
        new("johto","Whitney","Goldenrod City","Plain","normal",new[]{(35,18),(241,20)}),
        new("johto","Morty","Ecruteak City","Fog","ghost",new[]{(92,21),(93,21),(94,25),(93,23)}),
        new("johto","Chuck","Cianwood City","Storm","fighting",new[]{(57,27),(62,30)}),
        new("johto","Jasmine","Olivine City","Mineral","steel",new[]{(81,30),(81,30),(208,35)}),
        new("johto","Pryce","Mahogany Town","Glacier","ice",new[]{(86,27),(87,29),(221,31)}),
        new("johto","Clair","Blackthorn City","Rising","dragon",new[]{(148,37),(148,37),(148,37),(230,40)}),
        new("hoenn","Roxanne","Rustboro City","Stone","rock",new[]{(74,12),(74,12),(299,15)}),
        new("hoenn","Brawly","Dewford Town","Knuckle","fighting",new[]{(66,16),(296,16),(297,19)}),
        new("hoenn","Wattson","Mauville City","Dynamo","electric",new[]{(100,20),(309,20),(82,22),(310,24)}),
        new("hoenn","Flannery","Lavaridge Town","Heat","fire",new[]{(322,24),(218,24),(323,26),(324,29)}),
        new("hoenn","Norman","Petalburg City","Balance","normal",new[]{(327,27),(288,27),(264,29),(289,31)}),
        new("hoenn","Winona","Fortree City","Feather","flying",new[]{(277,31),(279,30),(227,31),(334,33)}),
        new("hoenn","Tate & Liza","Mossdeep City","Mind","psychic",new[]{(344,41),(178,41),(344,42),(178,42)}),
        new("hoenn","Wallace","Sootopolis City","Rain","water",new[]{(370,40),(340,42),(364,40),(119,42),(350,43)}),
        new("alola","Ilima","Hau'oli City","Normalium Z","normal",new[]{(235,12),(734,12),(735,14)}),
        new("alola","Lana","Brooklet Hill","Waterium Z","water",new[]{(746,20),(746,20),(752,22)}),
        new("alola","Kiawe","Wela Volcano Park","Firium Z","fire",new[]{(757,22),(105,24),(776,25)}),
        new("alola","Mallow","Lush Jungle","Grassium Z","grass",new[]{(754,24),(763,26),(754,26)}),
        new("alola","Sophocles","Hokulani Observatory","Electrium Z","electric",new[]{(777,26),(738,27),(26,28)}),
        new("alola","Acerola","Thrifty Megamart","Ghostium Z","ghost",new[]{(770,30),(778,30),(781,31)}),
        new("alola","Mina","Seafolk Village","Fairium Z","fairy",new[]{(210,33),(743,33),(184,34)}),
        new("alola","Kahuna Hala","Iki Town","Fightinium Z","fighting",new[]{(297,40),(57,40),(760,42),(740,44)}),
        new("galar","Milo","Turffield","Grass Badge","grass",new[]{(829,19),(830,20)}),
        new("galar","Nessa","Hulbury","Water Badge","water",new[]{(118,22),(846,23),(834,24)}),
        new("galar","Kabu","Motostoke","Fire Badge","fire",new[]{(38,25),(59,25),(851,27)}),
        new("galar","Bea","Stow-on-Side","Fighting Badge","fighting",new[]{(237,34),(675,34),(865,35),(68,36)}),
        new("galar","Opal","Ballonlea","Fairy Badge","fairy",new[]{(869,36),(468,37),(282,38),(40,38)}),
        new("galar","Gordie","Circhester","Rock Badge","rock",new[]{(689,40),(213,40),(874,41),(839,42)}),
        new("galar","Melony","Circhester","Ice Badge","ice",new[]{(873,42),(555,42),(875,43),(131,44)}),
        new("galar","Raihan","Hammerlocke","Dragon Badge","dragon",new[]{(526,46),(330,47),(844,46),(884,48)}),    };
    public const int MaxId = 1025;
    public static readonly (string name, int lo, int hi)[] Zones = { ("kanto", 1, 151), ("johto", 152, 251), ("hoenn", 252, 386), ("sinnoh", 387, 493), ("unova", 494, 649), ("kalos", 650, 721), ("alola", 722, 809), ("galar", 810, 905), ("paldea", 906, 1025), ("all", 1, 1025) };
    public static readonly string[] TrainerClasses = { "Youngster", "Lass", "Bug Catcher", "Hiker", "Sailor", "Picnicker", "Ace Trainer", "Black Belt", "Psychic", "Gentleman", "Camper", "Fisherman" };
    public static readonly string[] TrainerNames = { "Joey", "Mia", "Sam", "Ruby", "Noah", "Ivy", "Leo", "Zoe", "Max", "Ella", "Finn", "Cleo" };
}

public static class Api
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    static readonly Dictionary<string, JsonNode> Cache = new();
    static readonly Dictionary<string, Image> Imgs = new();
    static readonly SemaphoreSlim Gate = new(6);
    public static readonly Random Rng = new();
    public static string DataDir = Environment.GetEnvironmentVariable("PKM_DATA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PokemonBattleNative");
    public static string ServerBase = "https://dstokesncstudio.com/poke/api/";
    public static bool UsedBackup;
    static string baseCache;
    /// <summary>The Node.js server (GoDaddy Airo). Used by default; the PHP server is the backup when it does not answer.</summary>
    public static string NodeDefault = "https://a819b3tm44.c44.airoapp.ai/";
    static DateTime nodeDownUntil = DateTime.MinValue;
    public static string ServerFile => Path.Combine(DataDir, "server.txt");
    /// <summary>The server the game talks to: the Node server by default, the address saved in server.txt, or PHP only when server.txt says "php".</summary>
    public static string BaseUrl
    {
        get
        {
            if (baseCache != null) return baseCache;
            try
            {
                if (File.Exists(ServerFile))
                {
                    var s = File.ReadAllText(ServerFile).Trim();
                    if (s.Equals("php", StringComparison.OrdinalIgnoreCase)) return baseCache = ServerBase;
                    if (s.StartsWith("https://")) return baseCache = s.EndsWith("/") ? s : s + "/";
                }
            }
            catch { }
            return baseCache = NodeDefault;
        }
    }
    /// <summary>Asks a server if it is alive. Returns (ok, milliseconds, "Node" or "PHP").</summary>
    public static async Task<(bool ok, int ms, string who)> Ping(string baseUrl)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            using var cts = new CancellationTokenSource(6000);
            using var r = await Http.GetAsync(baseUrl + "?a=hello", cts.Token);
            var j = JsonNode.Parse(await r.Content.ReadAsStringAsync(cts.Token));
            return (j?["ok"]?.GetValue<bool>() == true, (int)sw.ElapsedMilliseconds, j?["node"]?.GetValue<bool>() == true ? "Node" : "PHP");
        }
        catch { return (false, (int)sw.ElapsedMilliseconds, "?"); }
    }
    public static void SetServer(string url)
    {
        url = (url ?? "").Trim();
        if (url == "") { try { File.Delete(ServerFile); } catch { } baseCache = null; nodeDownUntil = DateTime.MinValue; return; }
        if (url.Equals("php", StringComparison.OrdinalIgnoreCase)) { Directory.CreateDirectory(DataDir); File.WriteAllText(ServerFile, "php"); baseCache = null; return; }
        if (!url.StartsWith("https://")) throw new Exception("The address must start with https://");
        Directory.CreateDirectory(DataDir); File.WriteAllText(ServerFile, url); baseCache = null;
    }
    public const string Version = "2.19.1";

    // ---------- PokeAPI ----------
    public static async Task<JsonNode> Get(string url)
    {
        lock (Cache) if (Cache.TryGetValue(url, out var c)) return c;
        var file = Path.Combine(DataDir, "cache", Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(url))) + ".json");
        JsonNode n = null;
        if (File.Exists(file)) { try { n = JsonNode.Parse(await File.ReadAllTextAsync(file)); } catch { try { File.Delete(file); } catch { } } }
        if (n == null)
        {
            string txt;
            await Gate.WaitAsync();
            try { txt = await Http.GetStringAsync(url); } finally { Gate.Release(); }
            n = JsonNode.Parse(txt);
            try { Directory.CreateDirectory(Path.GetDirectoryName(file)); var tmp = file + "." + Environment.CurrentManagedThreadId + ".tmp"; await File.WriteAllTextAsync(tmp, txt); File.Move(tmp, file, true); } catch { }
        }
        lock (Cache) Cache[url] = n;
        return n;
    }
    public static async Task<Image> Sprite(int id, bool back = false, bool shiny = false)
    {
        var key = id + (back ? "b" : "f") + (shiny ? "s" : "");
        lock (Imgs) if (Imgs.TryGetValue(key, out var i)) return i;
        var file = Path.Combine(DataDir, "img", key + ".png");
        try
        {
            byte[] bytes;
            if (File.Exists(file)) bytes = await File.ReadAllBytesAsync(file);
            else
            {
                var url = $"https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/{(back ? "back/" : "")}{(shiny ? "shiny/" : "")}{id}.png";
                await Gate.WaitAsync();
                try { bytes = await Http.GetByteArrayAsync(url); } finally { Gate.Release(); }
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                await File.WriteAllBytesAsync(file, bytes);
            }
            using var ms = new MemoryStream(bytes);
            var bmp = new Bitmap(ms);
            lock (Imgs) Imgs[key] = bmp;
            return bmp;
        }
        catch { return new Bitmap(96, 96); }
    }
    public static Task<Image> Sprite(Mon m, bool back = false) => Sprite(m.Id, back, m.Shiny);

    public static string Cap(string s) => string.IsNullOrEmpty(s) ? s : string.Join(' ', s.Replace('-', ' ').Split(' ').Select(w => w.Length == 0 ? w : char.ToUpper(w[0]) + w[1..]));

    public static async Task<Move> GetMove(string slug)
    {
        var mv = await Get($"https://pokeapi.co/api/v2/move/{slug}");
        var pp = mv["pp"]?.GetValue<int>() ?? 20;
        return new Move
        {
            Slug = slug, Name = Cap(slug), Power = mv["power"]?.GetValue<int>() ?? 0,
            Type = mv["type"]["name"].GetValue<string>(), Special = mv["damage_class"]["name"].GetValue<string>() == "special",
            Acc = mv["accuracy"]?.GetValue<int>() ?? 100, Pp = pp, MaxPp = pp,
            Ailment = mv["meta"]?["ailment"]?["name"]?.GetValue<string>() ?? "", AilChance = mv["meta"]?["ailment_chance"]?.GetValue<int>() ?? 0,
        };
    }

    static readonly HashSet<string> SkipAbility = new() { };

    /// <summary>Builds a Pokemon by id or slug, with real level-up moves and an ability.</summary>
    /// <summary>Some species (Frillish, Jellicent...) only exist under a form name. Finds the default form.</summary>
    public static async Task<string> DefaultForm(string species)
    {
        var sp = await Get($"https://pokeapi.co/api/v2/pokemon-species/{species}");
        return sp["varieties"].AsArray().First(v => v["is_default"].GetValue<bool>())["pokemon"]["name"].GetValue<string>();
    }
    public static async Task EnsureMoves(Mon m) { if (m.Moves == null || m.Moves.Count == 0) { try { await PickMoves(m); } catch { } } }
    public static async Task EnsureParty(GameState gs) { foreach (var m in gs.Party) await EnsureMoves(m); }

    static readonly Dictionary<string, Image> Anims = new();
    static readonly HashSet<Image> AnimStarted = new();
    public static void StartAnim(Image img) { lock (AnimStarted) { if (AnimStarted.Add(img) && System.Drawing.ImageAnimator.CanAnimate(img)) System.Drawing.ImageAnimator.Animate(img, (_, _) => { }); } }
    /// <summary>Animated battle sprite (Gen 1-5 have animated GIFs). Falls back to the still picture.</summary>
    public static async Task<Image> BattleSprite(Mon m, bool back)
    {
        if (!T.Anim || m.Id > 649) return await Sprite(m, back);
        var key = m.Id + (back ? "b" : "f") + (m.Shiny ? "s" : "");
        lock (Anims) if (Anims.TryGetValue(key, out var a)) return a;
        var file = Path.Combine(DataDir, "img", "anim-" + key + ".gif");
        try
        {
            byte[] bytes;
            if (File.Exists(file)) bytes = await File.ReadAllBytesAsync(file);
            else
            {
                var url = $"https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/versions/generation-v/black-white/animated/{(back ? "back/" : "")}{(m.Shiny ? "shiny/" : "")}{m.Id}.gif";
                await Gate.WaitAsync(); 
                try { bytes = await Http.GetByteArrayAsync(url); } finally { Gate.Release(); }
                Directory.CreateDirectory(Path.GetDirectoryName(file)); await File.WriteAllBytesAsync(file, bytes);
            }
            var img = Image.FromStream(new MemoryStream(bytes)); 
            lock (Anims) Anims[key] = img;
            return img;
        }
        catch { return await Sprite(m, back); }
    }

    public static async Task<Mon> Build(object idOrName, int level, IEnumerable<string> moveSlugs = null, string ability = null, bool noMoves = false)
    {
        var d = await Get($"https://pokeapi.co/api/v2/pokemon/{idOrName}");
        if (d["id"] == null) { var spx = await Get($"https://pokeapi.co/api/v2/pokemon-species/{idOrName}"); d = await Get($"https://pokeapi.co/api/v2/pokemon/{spx["id"]}"); }
        var m = new Mon { Id = d["id"].GetValue<int>(), Level = level, Species = d["name"].GetValue<string>() };
        m.Name = Cap(m.Species);
        SetSpecies(m, d);
        FillBase(m, d);
        m.Iv = Rng.Next(0, 32);
        m.Shiny = Rng.Next(0, 256) == 0;
        m.Nature = Mon.Natures.Keys.ElementAt(Rng.Next(Mon.Natures.Count));
        try { var spd = await Get(d["species"]["url"].GetValue<string>()); m.GenderRate = spd["gender_rate"]?.GetValue<int>() ?? -1; } catch { m.GenderRate = -1; }
        m.RollGender(Rng);
        var abs = d["abilities"].AsArray();
        var pick = abs.Where(a => !a["is_hidden"].GetValue<bool>()).Select(a => a["ability"]["name"].GetValue<string>()).ToList();
        m.Ability = !string.IsNullOrEmpty(ability) ? ability : pick.Count > 0 ? pick[Rng.Next(pick.Count)] : "";
        if (moveSlugs != null)
            foreach (var s in moveSlugs.Take(4)) { try { m.Moves.Add(await GetMove(s)); } catch { } }
        if (m.Moves.Count == 0 && !noMoves) await PickMoves(m, d);
        m.CurHp = m.MaxHp;
        return m;
    }

    static void SetSpecies(Mon m, JsonNode d)
    {
        try { var u = d["species"]["url"].GetValue<string>().TrimEnd('/'); m.Dex = int.Parse(u[(u.LastIndexOf('/') + 1)..]); m.SpeciesName = d["species"]["name"].GetValue<string>(); } catch { }
    }
    static void FillBase(Mon m, JsonNode d)
    {
        m.Types = d["types"].AsArray().Select(t => t["type"]["name"].GetValue<string>()).ToArray();
        var stats = d["stats"].AsArray();
        for (int i = 0; i < 6; i++) { m.Base[i] = stats[i]["base_stat"].GetValue<int>(); m.Yield[i] = stats[i]["effort"]?.GetValue<int>() ?? 0; }
    }

    public static async Task PickMoves(Mon m, JsonNode d = null)
    {
        d ??= await Get($"https://pokeapi.co/api/v2/pokemon/{m.Id}");
        var cand = new List<(string slug, int lvl)>();
        foreach (var mv in d["moves"].AsArray())
        {
            foreach (var vg in mv["version_group_details"].AsArray())
            {
                if (vg["move_learn_method"]["name"].GetValue<string>() != "level-up") continue;
                int l = vg["level_learned_at"].GetValue<int>();
                if (l <= m.Level) cand.Add((mv["move"]["name"].GetValue<string>(), l));
            }
        }
        var top = cand.GroupBy(c => c.slug).Select(g => (slug: g.Key, lvl: g.Max(x => x.lvl))).OrderByDescending(c => c.lvl).ThenBy(_ => Rng.Next()).Take(10).ToList();
        if (top.Count == 0) top = d["moves"].AsArray().Select(x => (x["move"]["name"].GetValue<string>(), 0)).OrderBy(_ => Rng.Next()).Take(10).ToList();
        var got = await Task.WhenAll(top.Select(async t => { try { return (mv: await GetMove(t.slug), t.lvl); } catch { return (mv: (Move)null, lvl: 0); } }));
        var dmg = got.Where(g => g.mv != null && g.mv.Power > 0).OrderByDescending(g => g.lvl).Take(4).Select(g => g.mv).ToList();
        if (m.Level >= 25 && dmg.Count >= 3 && Rng.Next(100) < 20) { var fm = d["moves"].AsArray().Select(x => x["move"]["name"].GetValue<string>()).Where(s => s is "trick-room" or "tailwind" or "reflect" or "light-screen" or "stealth-rock" or "spikes" or "toxic-spikes" or "sunny-day" or "rain-dance").OrderBy(_ => Rng.Next()).FirstOrDefault(); if (fm != null) { try { dmg[dmg.Count - 1] = await GetMove(fm); } catch { } } }
        if (dmg.Count == 0) dmg.Add(new Move { Slug = "tackle", Name = "Tackle", Power = 40, Type = "normal", Pp = 35, MaxPp = 35 });
        m.Moves = dmg;
    }

    // ---------- evolution ----------
    public record Evo(string Species, int MinLevel, string Item, bool Happy = false);

    public static async Task<List<Evo>> NextEvolutions(Mon m)
    {
        var res = new List<Evo>();
        var sp = await Get($"https://pokeapi.co/api/v2/pokemon-species/{(m.Dex > 0 ? m.Dex : m.Id)}");
        var chain = await Get(sp["evolution_chain"]["url"].GetValue<string>());
        JsonNode Find(JsonNode n) { if (n["species"]["name"].GetValue<string>() == (m.SpeciesName ?? m.Species)) return n; foreach (var c in n["evolves_to"].AsArray()) { var r = Find(c); if (r != null) return r; } return null; }
        var node = Find(chain["chain"]);
        if (node == null) return res;
        foreach (var next in node["evolves_to"].AsArray())
        {
            var name = next["species"]["name"].GetValue<string>();
            foreach (var det in next["evolution_details"].AsArray())
            {
                var trig = det["trigger"]["name"].GetValue<string>();
                if (trig == "level-up")
                {
                    int lv = det["min_level"]?.GetValue<int>() ?? 0;
                    if (lv == 0 && det["min_happiness"] != null) { res.Add(new Evo(name, 0, null, true)); continue; }
                    if (lv > 0) res.Add(new Evo(name, lv, null));
                }
                else if (trig == "use-item" && det["item"] != null) res.Add(new Evo(name, 0, det["item"]["name"].GetValue<string>()));
            }
        }
        return res;
    }

    public static async Task Evolve(Mon m, string newSpecies)
    {
        var d = await Get($"https://pokeapi.co/api/v2/pokemon/{newSpecies}");
        int oldMax = m.MaxHp;
        bool nameWasDefault = string.IsNullOrEmpty(m.Nick);
        m.Id = d["id"].GetValue<int>(); m.Species = newSpecies; m.Name = Cap(newSpecies); SetSpecies(m, d);
        FillBase(m, d);
        var abs = d["abilities"].AsArray().Where(a => !a["is_hidden"].GetValue<bool>()).Select(a => a["ability"]["name"].GetValue<string>()).ToList();
        if (abs.Count > 0 && !abs.Contains(m.Ability)) m.Ability = abs[0];
        m.CurHp = Math.Min(m.MaxHp, m.CurHp + Math.Max(0, m.MaxHp - oldMax));
        await PickMoves(m, d);
    }

    // ---------- forms: mega and regional ----------
    public static async Task<List<string>> Varieties(Mon m)
    {
        var sp = await Get($"https://pokeapi.co/api/v2/pokemon-species/{(m.Dex > 0 ? m.Dex : m.Id)}");
        return sp["varieties"].AsArray().Where(v => !v["is_default"].GetValue<bool>()).Select(v => v["pokemon"]["name"].GetValue<string>()).ToList();
    }
    public static async Task<List<string>> VarietiesOf(int dex)
    {
        var sp = await Get($"https://pokeapi.co/api/v2/pokemon-species/{dex}");
        return sp["varieties"].AsArray().Where(v => !v["is_default"].GetValue<bool>()).Select(v => v["pokemon"]["name"].GetValue<string>()).ToList();
    }
    public static async Task<List<string>> MegaForms(Mon m) => (await Varieties(m)).Where(v => v.Contains("-mega")).ToList();
    public static bool IsRegional(string name) => name.EndsWith("-alola") || name.EndsWith("-galar") || name.EndsWith("-hisui") || name.EndsWith("-paldea");
    public static async Task ApplyForm(Mon m, string form)
    {
        var d = await Get($"https://pokeapi.co/api/v2/pokemon/{form}");
        m.Id = d["id"].GetValue<int>(); FillBase(m, d);
        var ab = d["abilities"].AsArray().Where(a => !a["is_hidden"].GetValue<bool>()).Select(a => a["ability"]["name"].GetValue<string>()).FirstOrDefault();
        if (ab != null) m.Ability = ab;
    }

    // ---------- daycare ----------
    public static async Task<(List<string> groups, int hatch, string root)> BreedInfo(Mon m)
    {
        int dex = m.Dex > 0 ? m.Dex : m.Id;
        var sp = await Get($"https://pokeapi.co/api/v2/pokemon-species/{dex}");
        var groups = sp["egg_groups"].AsArray().Select(g => g["name"].GetValue<string>()).ToList();
        int hatch = sp["hatch_counter"]?.GetValue<int>() ?? 20;
        var chain = await Get(sp["evolution_chain"]["url"].GetValue<string>());
        return (groups, hatch, chain["chain"]["species"]["name"].GetValue<string>());
    }
    public static async Task<List<string>> EggMoveSlugs(string species)
    {
        var d = await Get($"https://pokeapi.co/api/v2/pokemon/{species}");
        return d["moves"].AsArray().Where(mv => mv["version_group_details"].AsArray().Any(v => v["move_learn_method"]["name"].GetValue<string>() == "egg")).Select(mv => mv["move"]["name"].GetValue<string>()).ToList();
    }
    public static async Task<bool> Compatible(Mon a, Mon b)
    {
        var ia = await BreedInfo(a); var ib = await BreedInfo(b);
        if (ia.groups.Contains("no-eggs") || ib.groups.Contains("no-eggs")) return false;
        bool dA = ia.groups.Contains("ditto"), dB = ib.groups.Contains("ditto");
        if (!dA && !dB && !string.IsNullOrEmpty(a.Gender) && !string.IsNullOrEmpty(b.Gender) && (a.Gender == "none" || b.Gender == "none" || a.Gender == b.Gender)) return false;
        if (ia.groups.Contains("ditto") || ib.groups.Contains("ditto")) return !(ia.groups.Contains("ditto") && ib.groups.Contains("ditto"));
        return ia.groups.Intersect(ib.groups).Any();
    }

    // ---------- tutor ----------
    public static async Task<List<Move>> TutorMoves(Mon m)
    {
        var d = await Get($"https://pokeapi.co/api/v2/pokemon/{m.Id}");
        var slugs = new List<string>();
        foreach (var mv in d["moves"].AsArray())
            if (mv["version_group_details"].AsArray().Any(v => { var k = v["move_learn_method"]["name"].GetValue<string>(); return k == "tutor" || k == "machine" || k == "egg"; }))
                slugs.Add(mv["move"]["name"].GetValue<string>());
        slugs = slugs.Where(s => !m.Moves.Any(x => x.Slug == s)).Distinct().OrderBy(s => s is "trick-room" or "tailwind" or "reflect" or "light-screen" or "stealth-rock" or "spikes" or "toxic-spikes" or "sunny-day" or "rain-dance" ? 0 : 1).ThenBy(_ => Rng.Next()).Take(48).ToList();
        var got = await Task.WhenAll(slugs.Select(async s => { try { return await GetMove(s); } catch { return null; } }));
        return got.Where(x => x != null).OrderByDescending(x => x.Power).ThenBy(x => x.Name).ToList();
    }

    // ---------- learning moves ----------
    public static async Task<List<string>> LearnedAt(Mon m, int level)
    {
        var d = await Get($"https://pokeapi.co/api/v2/pokemon/{m.Id}");
        var res = new HashSet<string>();
        foreach (var mv in d["moves"].AsArray())
            foreach (var vg in mv["version_group_details"].AsArray())
                if (vg["move_learn_method"]["name"].GetValue<string>() == "level-up" && vg["level_learned_at"].GetValue<int>() == level) res.Add(mv["move"]["name"].GetValue<string>());
        return res.Where(s => !m.Moves.Any(x => x.Slug == s)).Take(2).ToList();
    }
    public static async Task<bool> CanLearn(Mon m, string slug)
    {
        var d = await Get($"https://pokeapi.co/api/v2/pokemon/{m.Id}");
        return d["moves"].AsArray().Any(x => x["move"]["name"].GetValue<string>() == slug);
    }

    // ---------- type chart ----------
    static readonly Dictionary<string, Dictionary<string, double>> Chart = new();
    public static async Task LoadTypes()
    {
        string[] ts = { "normal", "fire", "water", "electric", "grass", "ice", "fighting", "poison", "ground", "flying", "psychic", "bug", "rock", "ghost", "dragon", "dark", "steel", "fairy" };
        await Task.WhenAll(ts.Select(async t =>
        {
            var j = await Get($"https://pokeapi.co/api/v2/type/{t}");
            var rel = j["damage_relations"]; var d = new Dictionary<string, double>();
            foreach (var x in rel["double_damage_to"].AsArray()) d[x["name"].GetValue<string>()] = 2;
            foreach (var x in rel["half_damage_to"].AsArray()) d[x["name"].GetValue<string>()] = 0.5;
            foreach (var x in rel["no_damage_to"].AsArray()) d[x["name"].GetValue<string>()] = 0;
            lock (Chart) Chart[t] = d;
        }));
    }
    public static double Eff(string atk, string[] def)
    {
        double e = 1;
        lock (Chart) { if (!Chart.TryGetValue(atk, out var d)) return 1; foreach (var t in def) if (d.TryGetValue(t, out var v)) e *= v; }
        return e;
    }

    // ---------- save ----------
    public static async Task<string> DexText(int id)
    {
        var j = await Get($"https://pokeapi.co/api/v2/pokemon-species/{id}");
        var en = j["flavor_text_entries"].AsArray().Where(e => e["language"]["name"].GetValue<string>() == "en").Select(e => e["flavor_text"].GetValue<string>()).ToList();
        if (en.Count == 0) return "No entry text.";
        var t = string.Join(" ", en[^1].Split(new[] { (char)10, (char)12, (char)13 }, StringSplitOptions.RemoveEmptyEntries)).Replace("  ", " ");
        return t;
    }
    public static string SaveFile => Path.Combine(DataDir, "save2.json");
    public static GameState Load()
    {
        try { if (File.Exists(SaveFile)) return JsonSerializer.Deserialize<GameState>(File.ReadAllText(SaveFile)); } catch { }
        return null;
    }
    public static void Save(GameState s)
    {
        Directory.CreateDirectory(DataDir);
        var dynas = s.Party.Where(x => x.HpOverride > 0).Select(x => (x, cur: x.CurHp)).ToList(); foreach (var dd in dynas) dd.x.CurHp = Math.Clamp((dd.x.CurHp + 1) / 2, 1, dd.x.Stat(0));
        var megas = s.Party.Concat(s.Box).Where(x => x.Mega && x.MegaBackup != null).ToList();
        var swap = megas.Select(x => (x, id: x.Id, bs: x.Base, ty: x.Types, ab: x.Ability)).ToList();
        foreach (var x in megas) { x.Id = x.MegaBackup.Id; x.Base = x.MegaBackup.Base; x.Types = x.MegaBackup.Types; x.Ability = x.MegaBackup.Ability; }
        string json; try { json = JsonSerializer.Serialize(s); } finally { foreach (var w in swap) { w.x.Id = w.id; w.x.Base = w.bs; w.x.Types = w.ty; w.x.Ability = w.ab; } }
        foreach (var dd in dynas) dd.x.CurHp = dd.cur;
        File.WriteAllText(SaveFile + ".tmp", json);
        File.Move(SaveFile + ".tmp", SaveFile, true);
    }

    // ---------- online server (same index.php the Tampermonkey game uses) ----------
    public static async Task<JsonNode> Server(string action, object body = null, GameState gs = null)
    {
        var o = body == null ? new JsonObject() : JsonSerializer.SerializeToNode(body) as JsonObject ?? new JsonObject();
        if (gs?.Online != null) { o["pid"] = gs.Online.Pid; o["sec"] = gs.Online.Sec; }
        var content = new StringContent(o.ToJsonString(), System.Text.Encoding.UTF8, "application/json");
        string txt = null; int code = 0;
        bool node = BaseUrl != ServerBase;
        if (node && DateTime.UtcNow < nodeDownUntil) node = false;   // Node failed a moment ago: use PHP without waiting
        if (node)
        {
            try
            {
                using var cts = new CancellationTokenSource(12000);
                using var r = await Http.PostAsync(BaseUrl + "?a=" + action, content, cts.Token);
                txt = await r.Content.ReadAsStringAsync(cts.Token); code = (int)r.StatusCode;
                // Down, broken, or a host page instead of the game API (502 / 404 / sign-in page): use PHP
                if (code >= 500 || !LooksLikeApi(txt)) throw new HttpRequestException("Node server error " + code);
                UsedBackup = false;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is OperationCanceledException)
            {
                nodeDownUntil = DateTime.UtcNow.AddMinutes(2);
                txt = null;
            }
        }
        if (txt == null)
        {
            var again = new StringContent(o.ToJsonString(), System.Text.Encoding.UTF8, "application/json");
            using var r2 = await Http.PostAsync(ServerBase + "?a=" + action, again);
            txt = await r2.Content.ReadAsStringAsync(); code = (int)r2.StatusCode; UsedBackup = BaseUrl != ServerBase;
        }
        JsonNode j;
        try { j = JsonNode.Parse(txt); } catch { throw new Exception("The server sent something unexpected (HTTP " + code + ")."); }
        if (!(j["ok"]?.GetValue<bool>() ?? false)) throw new Exception(j["error"]?.GetValue<string>() ?? "Server error.");
        return j;
    }

    /// <summary>True when the body is the game API's JSON ({"ok":...}), not an HTML error or host sign-in page.</summary>
    static bool LooksLikeApi(string t)
    {
        try { return JsonNode.Parse(t ?? "") is JsonObject j && j.ContainsKey("ok"); } catch { return false; }
    }

    public static JsonObject ToServerMon(Mon m) => new()
    {
        ["s"] = m.Species, ["l"] = m.Level, ["i"] = m.Iv,
        ["n"] = "", ["a"] = m.Ability ?? "", ["m"] = new JsonArray(m.Moves.Where(x => !string.IsNullOrEmpty(x.Slug)).Select(x => (JsonNode)x.Slug).ToArray()),
        ["x"] = m.Shiny ? 1 : 0, ["g"] = string.IsNullOrEmpty(m.Gender) ? "none" : m.Gender,
    };
    public static async Task<Mon> FromServerMon(JsonNode j)
    {
        var moves = j["m"]?.AsArray().Select(x => x.GetValue<string>()).ToList();
        var m = await Build(j["s"].GetValue<string>(), Math.Clamp(j["l"]?.GetValue<int>() ?? 5, 1, 100), moves, j["a"]?.GetValue<string>());
        m.Iv = Math.Clamp(j["i"]?.GetValue<int>() ?? m.Iv, 0, 31);
        m.Shiny = (j["x"]?.GetValue<int>() ?? 0) == 1; var gg = j["g"]?.ToString(); if (gg is "male" or "female" or "none") m.Gender = gg;
        m.CurHp = m.MaxHp;
        return m;
    }
}











































