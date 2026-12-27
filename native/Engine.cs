namespace PokemonNative;

/// <summary>Battle rules: PP, status (burn, sleep, paralysis, poison, freeze), abilities, type chart.</summary>
public class Engine
{
    public List<Mon> MyTeam, FoeTeam;
    public Mon Me, Foe;
    public bool Trainer;
    public string FoeTitle = "Wild";
    public Action<string> Say = _ => { };
    public Action Changed = () => { };
    static Random Rng => Api.Rng;
    public bool Over { get; set; }
    public string Weather = "clear";
    public Action<string, bool, int> Anim = (_, _, _) => { };
    public Move FoeForced; public bool FoeSkips; public bool Rotation;
    public Move OverrideMove; public bool SpecialUsed;
    static string[] DT(Mon x) => x.Tera != null ? new[] { x.Tera } : x.Types;
    public void StartTera(Mon m)
    {
        if (m.Tera != null) return; m.TeraType ??= m.Types[Rng.Next(m.Types.Length)]; m.Tera = m.TeraType; SpecialUsed = true;
        Say($"{m.Display} Terastallized into the {Api.Cap(m.Tera)} type!"); Sound.Play("evolve"); Anim("heal", false, 0); Changed();
    }
    static readonly Dictionary<string, string> ZNames = new() { ["fire"] = "Inferno Overdrive", ["water"] = "Hydro Vortex", ["electric"] = "Gigavolt Havoc", ["grass"] = "Bloom Doom", ["ice"] = "Subzero Slammer", ["fighting"] = "All-Out Pummeling", ["poison"] = "Acid Downpour", ["ground"] = "Tectonic Rage", ["flying"] = "Supersonic Skystrike", ["psychic"] = "Shattered Psyche", ["bug"] = "Savage Spin-Out", ["rock"] = "Continental Crush", ["ghost"] = "Never-Ending Nightmare", ["dragon"] = "Devastating Drake", ["dark"] = "Black Hole Eclipse", ["steel"] = "Corkscrew Crash", ["fairy"] = "Twinkle Tackle", ["normal"] = "Breakneck Blitz" };
    static readonly Dictionary<string, string> MaxNames = new() { ["fire"] = "Max Flare", ["water"] = "Max Geyser", ["electric"] = "Max Lightning", ["grass"] = "Max Overgrowth", ["ice"] = "Max Hailstorm", ["fighting"] = "Max Knuckle", ["poison"] = "Max Ooze", ["ground"] = "Max Quake", ["flying"] = "Max Airstream", ["psychic"] = "Max Mindstorm", ["bug"] = "Max Flutterby", ["rock"] = "Max Rockfall", ["ghost"] = "Max Phantasm", ["dragon"] = "Max Wyrmwind", ["dark"] = "Max Darkness", ["steel"] = "Max Steelspike", ["fairy"] = "Max Starfall", ["normal"] = "Max Strike" };
    public static Move ZMove(Move b)
    {
        int p = b.Power; int z = p <= 55 ? 100 : p <= 65 ? 120 : p <= 75 ? 140 : p <= 85 ? 160 : p <= 95 ? 175 : p <= 100 ? 180 : p <= 110 ? 185 : p <= 125 ? 190 : p <= 130 ? 195 : 200;
        return new Move { Slug = "z-" + b.Slug, Name = ZNames.TryGetValue(b.Type, out var n) ? n : "Z-" + b.Name, Power = z, Type = b.Type, Special = b.Special, Acc = 0, Pp = 1, MaxPp = 1 };
    }
    public static Move MaxMove(Move b, bool gmax)
    {
        int p = b.Power; int z = p <= 40 ? 90 : p <= 50 ? 100 : p <= 60 ? 110 : p <= 70 ? 120 : p <= 100 ? 130 : p <= 140 ? 140 : 150;
        if (gmax) z = (int)(z * 1.1);
        return new Move { Slug = "max-" + b.Slug, Name = (gmax ? "G-" : "") + (MaxNames.TryGetValue(b.Type, out var n) ? n : "Max Move"), Power = z, Type = b.Type, Special = b.Special, Acc = 0, Pp = 1, MaxPp = 1 };
    }
    public void StartDynamax(Mon m)
    {
        if (m.Dyna > 0) return;
        int mx = m.Stat(0); m.HpOverride = mx * 2; m.CurHp = Math.Min(m.CurHp * 2, m.HpOverride); m.Dyna = 3; SpecialUsed = true;
        Say($"{m.Display} {(m.Mega ? "Gigantamaxed" : "Dynamaxed")}! It grows huge for 3 turns!"); Sound.Play("evolve"); Anim("heal", false, mx); Changed();
    }
    void RevertDyna(Mon m)
    {
        if (m.HpOverride <= 0) return;
        m.HpOverride = 0; m.Dyna = 0; m.CurHp = Math.Clamp((m.CurHp + 1) / 2, m.CurHp > 0 ? 1 : 0, m.Stat(0));
        Say($"{m.Display} returned to normal size.");
    }
    public bool Raid, NoRewards; public int Turns, MaxTurns, BossStart;
    static string HeldEff(Mon m) => string.IsNullOrEmpty(m.Held) ? "" : Items.Get(m.Held)?.Extra ?? "";
    public static string WeatherName(string w) => w switch { "rain" => "Rain", "sun" => "Harsh sun", "sand" => "Sandstorm", "hail" => "Hail", _ => "Clear" };
    public string Result = "";

    public static readonly Dictionary<string, string> AbilityInfo = new()
    {
        ["intimidate"] = "Lowers the foe's Attack when it enters.", ["levitate"] = "Immune to Ground moves.",
        ["blaze"] = "Fire moves +50% when HP is low.", ["torrent"] = "Water moves +50% when HP is low.",
        ["overgrow"] = "Grass moves +50% when HP is low.", ["swarm"] = "Bug moves +50% when HP is low.",
        ["static"] = "May paralyze attackers.", ["flame-body"] = "May burn attackers.", ["poison-point"] = "May poison attackers.",
        ["flash-fire"] = "Immune to Fire moves.", ["water-absorb"] = "Water moves heal it.", ["volt-absorb"] = "Electric moves heal it.",
        ["sturdy"] = "Survives one hit from full HP.", ["huge-power"] = "Doubles Attack.", ["guts"] = "Attack +50% with a status.",
        ["speed-boost"] = "Speed grows each turn.", ["thick-fat"] = "Takes half from Fire and Ice.", ["natural-cure"] = "Cures status after battle.",
    };

    public Engine(List<Mon> mine, List<Mon> foes, bool trainer, string title)
    {
        MyTeam = mine; FoeTeam = foes; Trainer = trainer; FoeTitle = title;
        foreach (var m in mine.Concat(foes)) { m.AtkMod = 1; m.Used = false; m.SleepTurns = m.Status == "slp" ? Rng.Next(1, 4) : 0; }
        foreach (var m in mine.Concat(foes)) m.HeldUsed = false;
        int w = Rng.Next(100); Weather = w < 55 ? "clear" : w < 70 ? "rain" : w < 85 ? "sun" : w < 93 ? "sand" : "hail";
        Me = mine.First(p => p.CurHp > 0); Foe = foes.First(p => p.CurHp > 0);
        Me.Used = true;
    }

    protected virtual bool IsFoeSide(Mon m) => m == Foe;
    protected string Who(Mon m) => IsFoeSide(m) && !Trainer ? "Wild " + m.Display : m.Display;

    public void SwitchIn(Mon incoming, bool mine)
    {
        if (mine) { Me = incoming; Me.Used = true; } else Foe = incoming;
        incoming.AtkMod = 1;
        var other = mine ? Foe : Me;
        Hazard(incoming);
        if (incoming.Ability == "intimidate") { other.AtkMod = Math.Max(0.5, other.AtkMod * 0.67); Say($"{incoming.Display}'s Intimidate lowered {other.Display}'s Attack!"); }
        Changed();
    }

    public virtual void Start()
    {
        if (Weather != "clear") Say(Weather switch { "rain" => "It is raining.", "sun" => "The sunlight is harsh.", "sand" => "A sandstorm is blowing.", _ => "It is hailing." });
        Say(Trainer ? $"{FoeTitle} wants to battle! They send out {Foe.Display} (Lv{Foe.Level})!" : $"A wild {Foe.Display} (Lv{Foe.Level}) appeared!");
        if (Me.Ability == "intimidate") { Foe.AtkMod = 0.67; Say($"{Me.Display}'s Intimidate lowered {Foe.Display}'s Attack!"); }
        if (Foe.Ability == "intimidate") { Me.AtkMod = 0.67; Say($"{Foe.Display}'s Intimidate lowered {Me.Display}'s Attack!"); }
        Changed();
    }

    protected static readonly Move Struggle = new() { Slug = "struggle", Name = "Struggle", Power = 50, Type = "normal", Pp = 1, MaxPp = 1 };

    public int TrickRoom, TailwindMe, TailwindFoe, ReflectMe, ReflectFoe, LightMe, LightFoe; public bool RocksMe, RocksFoe; public int SpikesMe, SpikesFoe, ToxMe, ToxFoe, WeatherTurns;
    public string FieldText
    {
        get
        {
            var p = new List<string>();
            if (TrickRoom > 0) p.Add($"Trick Room {TrickRoom}");
            if (TailwindMe > 0) p.Add($"Tailwind (you) {TailwindMe}"); if (TailwindFoe > 0) p.Add($"Tailwind (foe) {TailwindFoe}");
            if (ReflectMe > 0) p.Add($"Reflect (you) {ReflectMe}"); if (ReflectFoe > 0) p.Add($"Reflect (foe) {ReflectFoe}");
            if (LightMe > 0) p.Add($"Light Screen (you) {LightMe}"); if (LightFoe > 0) p.Add($"Light Screen (foe) {LightFoe}");
            if (WeatherTurns > 0) p.Add($"{WeatherName(Weather)} {WeatherTurns}");
            if (SpikesMe > 0) p.Add($"Spikes (you) x{SpikesMe}"); if (SpikesFoe > 0) p.Add($"Spikes (foe) x{SpikesFoe}"); if (ToxMe > 0) p.Add($"Toxic Spikes (you) x{ToxMe}"); if (ToxFoe > 0) p.Add($"Toxic Spikes (foe) x{ToxFoe}");
            if (RocksMe) p.Add("Rocks (you)"); if (RocksFoe) p.Add("Rocks (foe)");
            return string.Join("   ", p);
        }
    }
    protected void Hazard(Mon m)
    {
        if (m == null || m.CurHp <= 0) return; bool foe = IsFoeSide(m); var ty = DT(m);
        bool grounded = !ty.Contains("flying") && m.Ability != "levitate";
        if (foe ? RocksFoe : RocksMe)
        {
            int d = Math.Max(1, (int)(m.MaxHp / 8 * Api.Eff("rock", ty))); m.CurHp = Math.Max(0, m.CurHp - d);
            Say($"Pointed stones dug into {Who(m)}! (-{d})"); Anim("hit", foe, d);
        }
        int sp = foe ? SpikesFoe : SpikesMe;
        if (sp > 0 && grounded && m.CurHp > 0)
        {
            int d = Math.Max(1, m.MaxHp / (sp == 1 ? 8 : sp == 2 ? 6 : 4)); m.CurHp = Math.Max(0, m.CurHp - d);
            Say($"{Who(m)} was hurt by the spikes! (-{d})"); Anim("hit", foe, d);
        }
        int tx = foe ? ToxFoe : ToxMe;
        if (tx > 0 && grounded && m.CurHp > 0)
        {
            if (ty.Contains("poison")) { if (foe) ToxFoe = 0; else ToxMe = 0; Say($"{Who(m)} absorbed the toxic spikes!"); }
            else if (m.Status == "" && !ty.Contains("steel")) { m.Status = "psn"; Say($"{Who(m)} was poisoned by the toxic spikes!"); }
        }
    }
    protected int Speed(Mon m) => (int)(m.Stat(5) * (m.Status == "par" ? 0.5 : 1) * ((IsFoeSide(m) ? TailwindFoe : TailwindMe) > 0 ? 2 : 1));
    /// <summary>True when a is slower-or-equal and moves first because Trick Room is on, or faster when it is off.</summary>
    protected bool Outspeeds(Mon a, Mon b) => TrickRoom > 0 ? Speed(a) <= Speed(b) : Speed(a) >= Speed(b);
    protected void TickField()
    {
        if (TrickRoom > 0 && --TrickRoom == 0) Say("The twisted dimensions returned to normal.");
        if (WeatherTurns > 0 && --WeatherTurns == 0) { Weather = "clear"; Say("The weather cleared up."); }
        if (TailwindMe > 0 && --TailwindMe == 0) Say("Your team's tailwind petered out.");
        if (TailwindFoe > 0 && --TailwindFoe == 0) Say("The foe's tailwind petered out.");
        if (ReflectMe > 0 && --ReflectMe == 0) Say("Your Reflect wore off."); if (ReflectFoe > 0 && --ReflectFoe == 0) Say("The foe's Reflect wore off.");
        if (LightMe > 0 && --LightMe == 0) Say("Your Light Screen wore off."); if (LightFoe > 0 && --LightFoe == 0) Say("The foe's Light Screen wore off.");
    }
    bool FieldMove(Mon a, Move mv)
    {
        if (mv.Slug == "trick-room")
        {
            if (TrickRoom > 0) { TrickRoom = 0; Say("The twisted dimensions returned to normal!"); }
            else { TrickRoom = 5; Say($"{Who(a)} twisted the dimensions! The slowest moves first for 5 turns."); }
            Anim("heal", IsFoeSide(a), 0); return true;
        }
        if (mv.Slug == "tailwind")
        {
            if (IsFoeSide(a)) TailwindFoe = 4; else TailwindMe = 4;
            Say($"A tailwind blew behind {(IsFoeSide(a) ? "the foe's team" : "your team")}! Speed is doubled for 4 turns."); Anim("heal", IsFoeSide(a), 0); return true;
        }
        if (mv.Slug == "reflect" || mv.Slug == "light-screen")
        {
            bool refl = mv.Slug == "reflect"; bool foe = IsFoeSide(a); string side = foe ? "the foe's team" : "your team";
            if (refl) { if (foe) ReflectFoe = 5; else ReflectMe = 5; } else { if (foe) LightFoe = 5; else LightMe = 5; }
            Say($"{(refl ? "Reflect" : "Light Screen")} raised {side}'s {(refl ? "defense" : "special defense")} for 5 turns."); Anim("heal", foe, 0); return true;
        }
        if (mv.Slug == "spikes" || mv.Slug == "toxic-spikes")
        {
            bool sp = mv.Slug == "spikes", foe = IsFoeSide(a);
            if (sp) { if (foe) SpikesMe = Math.Min(3, SpikesMe + 1); else SpikesFoe = Math.Min(3, SpikesFoe + 1); } else { if (foe) ToxMe = Math.Min(2, ToxMe + 1); else ToxFoe = Math.Min(2, ToxFoe + 1); }
            Say($"{(sp ? "Spikes" : "Poison spikes")} were scattered around {(foe ? "your team!" : "the foe's team!")}"); Anim("heal", foe, 0); return true;
        }
        string nw = mv.Slug switch { "sunny-day" => "sun", "rain-dance" => "rain", "sandstorm" => "sand", "hail" or "snowscape" => "hail", _ => null };
        if (nw != null)
        {
            Weather = nw; WeatherTurns = 5; Say(nw switch { "sun" => "The sunlight turned harsh!", "rain" => "It started to rain!", "sand" => "A sandstorm kicked up!", _ => "It started to hail!" }); Anim("heal", IsFoeSide(a), 0); return true;
        }
        if (mv.Slug == "stealth-rock")
        {
            if (IsFoeSide(a)) RocksMe = true; else RocksFoe = true;
            Say("Pointed stones float in the air around " + (IsFoeSide(a) ? "your team!" : "the foe's team!")); Anim("heal", IsFoeSide(a), 0); return true;
        }
        return false;
    }

    /// <summary>The foe's field-move brain: uses a setup move only when it helps. Returns null to attack instead.</summary>
    protected Move FieldAi(Mon user, Mon target, List<Move> usable)
    {
        bool foe = IsFoeSide(user); if (Rng.Next(100) >= 55) return null;
        foreach (var mv in usable.Where(m => m.Power == 0).OrderBy(_ => Rng.Next()))
        {
            bool ok = mv.Slug switch
            {
                "tailwind" => (foe ? TailwindFoe : TailwindMe) == 0 && Speed(user) < Speed(target) * 2,
                "trick-room" => TrickRoom > 0 ? Speed(user) > Speed(target) : Speed(user) < Speed(target),
                "reflect" => (foe ? ReflectFoe : ReflectMe) == 0 && target.Stat(1) >= target.Stat(3),
                "light-screen" => (foe ? LightFoe : LightMe) == 0 && target.Stat(3) > target.Stat(1),
                "stealth-rock" => !(foe ? RocksMe : RocksFoe),
                "spikes" => (foe ? SpikesMe : SpikesFoe) < 3,
                "toxic-spikes" => (foe ? ToxMe : ToxFoe) < 2,
                "sunny-day" => Weather != "sun" && user.Types.Contains("fire"),
                "rain-dance" => Weather != "rain" && user.Types.Contains("water"),
                "sandstorm" => Weather != "sand" && user.Types.Any(t => t is "rock" or "ground" or "steel"),
                "hail" or "snowscape" => Weather != "hail" && user.Types.Contains("ice"),
                _ => false
            };
            if (ok) return mv;
        }
        return null;
    }
    Move FoeChoose()
    {
        var usable = Foe.Moves.Where(m => m.Pp > 0).ToList();
        if (usable.Count == 0) return Struggle;
        var smart = FieldAi(Foe, Me, usable); if (smart != null) return smart;
        if (Rng.Next(100) < 30) return usable[Rng.Next(usable.Count)];
        return usable.OrderByDescending(m => m.Power * Api.Eff(m.Type, DT(Me)) * (Foe.Types.Contains(m.Type) ? 1.5 : 1)).First();
    }

    /// <summary>Player attacks with move index (-1 = Struggle). The foe answers.</summary>
    public void PlayerAttack(int idx)
    {
        var bm = idx < 0 || idx >= Me.Moves.Count ? Struggle : Me.Moves[idx]; var use = bm;
        if (OverrideMove != null) { use = OverrideMove; OverrideMove = null; }
        else if (Me.Dyna > 0 && bm.Power > 0 && bm != Struggle)
        {
            use = MaxMove(bm, Me.Mega);
            string w = bm.Type switch { "fire" => "sun", "water" => "rain", "rock" => "sand", "ice" => "hail", _ => null };
            if (w != null && Weather != w) { Weather = w; Say("The weather changed!"); }
        }
        Round(use, true);
    }
    /// <summary>The player used an item or switched: the foe gets a free move.</summary>
    public void FoeFreeTurn() => Round(null, false);

    void Round(Move mine, bool playerActs)
    {
        if (Over) return;
        if (Rotation && FoeTeam.Count(p => p.CurHp > 0) > 1 && Rng.Next(100) < 40) { var other = FoeTeam.Where(p => p.CurHp > 0 && p != Foe).OrderBy(_ => Rng.Next()).First(); Say($"{FoeTitle} rotates in {other.Display}!"); SwitchIn(other, false); }
        var theirs = FoeSkips ? null : (FoeForced ?? FoeChoose());
        bool meFirst = playerActs && Outspeeds(Me, Foe);
        if (!playerActs) meFirst = false;
        if (meFirst) { Act(Me, Foe, mine); if (Foe.CurHp > 0 && Me.CurHp > 0 && theirs != null) Act(Foe, Me, theirs); }
        else { if (theirs != null) Act(Foe, Me, theirs); if (playerActs && Me.CurHp > 0 && Foe.CurHp > 0) Act(Me, Foe, mine); }
        FoeForced = null; FoeSkips = false;
        EndOfTurn(Me); EndOfTurn(Foe);
        Turns++; TickField();
        if (Me.Dyna > 0 && --Me.Dyna == 0) RevertDyna(Me);
        if (Me.Ability == "speed-boost") { }
        Changed();
        CheckFaint();
    }

    protected void EndOfTurn(Mon m)
    {
        if (m.CurHp <= 0) return;
        if (m.Status == "brn") { int d = Math.Max(1, m.MaxHp / 8); m.CurHp = Math.Max(0, m.CurHp - d); Say($"{Who(m)} is hurt by its burn! (-{d})"); }
        else if (m.Status == "psn") { int d = Math.Max(1, m.MaxHp / 8); m.CurHp = Math.Max(0, m.CurHp - d); Say($"{Who(m)} is hurt by poison! (-{d})"); }
        if (m.CurHp > 0 && ((Weather == "sand" && !m.Types.Any(t => t is "rock" or "ground" or "steel")) || (Weather == "hail" && !m.Types.Contains("ice"))))
        { int d = Math.Max(1, m.MaxHp / 16); m.CurHp = Math.Max(0, m.CurHp - d); Say($"{Who(m)} is buffeted by the {(Weather == "sand" ? "sandstorm" : "hail")}. (-{d})"); Anim("hit", IsFoeSide(m), d); }
        var he = HeldEff(m);
        if (m.CurHp > 0 && he == "leftovers" && m.CurHp < m.MaxHp) { int h = Math.Max(1, m.MaxHp / 16); m.CurHp = Math.Min(m.MaxHp, m.CurHp + h); Say($"{Who(m)} restored a little HP with Leftovers."); Anim("heal", IsFoeSide(m), h); }
        if (m.CurHp > 0 && he == "sitrus" && !m.HeldUsed && m.CurHp * 2 <= m.MaxHp) { int h = m.MaxHp / 4; m.CurHp += h; m.HeldUsed = true; Say($"{Who(m)} ate its Sitrus Charm and healed {h} HP!"); Anim("heal", IsFoeSide(m), h); }
    }

    protected void Act(Mon a, Mon d, Move mv)
    {
        if (a.CurHp <= 0) return;
        if (a.Status == "slp") { if (a.SleepTurns > 0) { a.SleepTurns--; Say($"{Who(a)} is fast asleep."); return; } a.Status = ""; Say($"{Who(a)} woke up!"); }
        if (a.Status == "frz") { if (Rng.Next(100) < 20) { a.Status = ""; Say($"{Who(a)} thawed out!"); } else { Say($"{Who(a)} is frozen solid!"); return; } }
        if (a.Status == "par" && Rng.Next(100) < 25) { Say($"{Who(a)} is paralyzed and can't move!"); return; }
        if (mv != Struggle && mv.Pp > 0) mv.Pp--;
        Say($"{Who(a)} used {mv.Name}!"); Anim("lunge", IsFoeSide(a), 0);
        if (FieldMove(a, mv)) return;
        if (mv.Acc > 0 && mv.Acc < 100 && Rng.Next(100) >= mv.Acc) { Say("It missed!"); Sound.Play("miss"); Anim("miss", IsFoeSide(d), 0); return; }
        double eff = Api.Eff(mv.Type, DT(d));
        // defender ability checks
        if (d.Ability == "levitate" && mv.Type == "ground") { Say($"{Who(d)}'s Levitate makes it immune!"); return; }
        if (d.Ability == "flash-fire" && mv.Type == "fire") { Say($"{Who(d)}'s Flash Fire absorbed the move!"); return; }
        if ((d.Ability == "water-absorb" && mv.Type == "water") || (d.Ability == "volt-absorb" && mv.Type == "electric"))
        { int h = d.MaxHp / 4; d.CurHp = Math.Min(d.MaxHp, d.CurHp + h); Say($"{Who(d)} absorbed the move and healed {h} HP!"); Sound.Play("heal"); Anim("heal", IsFoeSide(d), h); return; }
        if (eff == 0) { Say("It had no effect."); return; }

        double atkMult = a.AtkMod;
        if (a.Ability == "huge-power" && !mv.Special) atkMult *= 2;
        if (a.Ability == "guts" && a.Status != "" && !mv.Special) atkMult *= 1.5;
        else if (a.Status == "brn" && !mv.Special) atkMult *= 0.5;
        double pow = mv.Power;
        if (a.CurHp * 3 <= a.MaxHp && ((a.Ability == "blaze" && mv.Type == "fire") || (a.Ability == "torrent" && mv.Type == "water") || (a.Ability == "overgrow" && mv.Type == "grass") || (a.Ability == "swarm" && mv.Type == "bug"))) pow *= 1.5;
        if (d.Ability == "thick-fat" && (mv.Type == "fire" || mv.Type == "ice")) pow *= 0.5;
        if (Weather == "rain") { if (mv.Type == "water") pow *= 1.5; else if (mv.Type == "fire") pow *= 0.5; }
        if (Weather == "sun") { if (mv.Type == "fire") pow *= 1.5; else if (mv.Type == "water") pow *= 0.5; }
        var ae = HeldEff(a); if (ae == "type:" + mv.Type) pow *= 1.2;
        bool tmatch = a.Tera == mv.Type, omatch = a.Types.Contains(mv.Type); double stab = (tmatch && omatch) ? 2 : (tmatch || omatch) ? 1.5 : 1;
        bool crit = Rng.Next(a.Friendship >= 150 ? 10 : 16) == 0;
        int atk = (int)(a.Stat(mv.Special ? 3 : 1) * (mv.Special ? 1 : atkMult));
        int def = Math.Max(1, d.Stat(mv.Special ? 4 : 2));
        double dmg = ((2.0 * a.Level / 5 + 2) * pow * atk / def / 50 + 2) * stab * eff * (crit ? 1.5 : 1) * (0.85 + Rng.NextDouble() * 0.15);
        if (ae == "lifeorb") dmg *= 1.3;
        if ((IsFoeSide(d) ? (mv.Special ? LightFoe : ReflectFoe) : (mv.Special ? LightMe : ReflectMe)) > 0) dmg *= 0.5;
        int hp = Math.Max(1, (int)dmg);
        if (HeldEff(d) == "focussash" && !d.HeldUsed && d.CurHp == d.MaxHp && hp >= d.CurHp) { hp = d.CurHp - 1; d.HeldUsed = true; Say($"{Who(d)} hung on with its Focus Sash!"); }
        if (d.Ability == "sturdy" && d.CurHp == d.MaxHp && hp >= d.CurHp) { hp = d.CurHp - 1; Say($"{Who(d)} endured the hit with Sturdy!"); }
        if (d.Friendship >= 220 && !d.FriendSaved && hp >= d.CurHp && d.CurHp > 1) { hp = d.CurHp - 1; d.FriendSaved = true; Say($"{Who(d)} held on because of its bond with you!"); }
        d.CurHp = Math.Max(0, d.CurHp - hp);
        Say($"   {hp} damage." + (crit ? " A critical hit!" : "") + (eff > 1 ? " It's super effective!" : eff < 1 ? " It's not very effective..." : ""));
        Sound.Play(crit ? "crit" : "hit"); Anim(crit ? "crit" : "hit", IsFoeSide(d), hp);
        if (ae == "lifeorb" && a.CurHp > 0) { int rec = Math.Max(1, a.MaxHp / 10); a.CurHp = Math.Max(0, a.CurHp - rec); Say($"{Who(a)} lost some HP to its Life Orb. (-{rec})"); }
        if (mv == Struggle) { int rec = Math.Max(1, hp / 4); a.CurHp = Math.Max(0, a.CurHp - rec); Say($"{Who(a)} is hurt by recoil! (-{rec})"); }
        if (d.CurHp <= 0) return;
        // status from the move
        if (mv.AilChance > 0 && mv.Ailment != "" && Rng.Next(100) < mv.AilChance) Inflict(d, mv.Ailment);
        // contact abilities
        if (!mv.Special)
        {
            if (d.Ability == "static" && Rng.Next(100) < 30) Inflict(a, "paralysis");
            else if (d.Ability == "flame-body" && Rng.Next(100) < 30) Inflict(a, "burn");
            else if (d.Ability == "poison-point" && Rng.Next(100) < 30) Inflict(a, "poison");
        }
    }

    public static string Short(string ailment) => ailment switch { "paralysis" => "par", "burn" => "brn", "poison" => "psn", "sleep" => "slp", "freeze" => "frz", _ => "" };

    void Inflict(Mon t, string ailment)
    {
        var s = Short(ailment);
        if (s == "" || t.Status != "" || t.CurHp <= 0) return;
        if (s == "brn" && t.Types.Contains("fire")) return;
        if (s == "par" && t.Types.Contains("electric")) return;
        if (s == "psn" && (t.Types.Contains("poison") || t.Types.Contains("steel"))) return;
        if (s == "frz" && t.Types.Contains("ice")) return;
        t.Status = s;
        if (s == "slp") t.SleepTurns = Rng.Next(1, 4);
        Say($"{Who(t)} {(s switch { "par" => "is paralyzed!", "brn" => "was burned!", "psn" => "was poisoned!", "slp" => "fell asleep!", _ => "was frozen solid!" })}");
    }

    public bool NeedsSwitch => Me.CurHp <= 0 && MyTeam.Any(p => p.CurHp > 0);

    void CheckFaint()
    {
        if (Foe.CurHp <= 0)
        {
            Say($"{Who(Foe)} fainted!"); Sound.Play("faint");
            GainXp?.Invoke(Foe);
            var next = FoeTeam.FirstOrDefault(p => p.CurHp > 0);
            if (next == null) { Over = true; Result = "win"; return; }
            Say($"{FoeTitle} sends out {next.Display}!");
            SwitchIn(next, false);
        }
        if (Me.CurHp <= 0)
        {
            Say($"{Me.Display} fainted!"); Sound.Play("faint");
            if (!MyTeam.Any(p => p.CurHp > 0)) { Over = true; Result = "lose"; Say("You have no Pokemon left to fight!"); }
        }
    }
    public Action<Mon> GainXp;

    // Catch attempt. Returns true when caught.
    public bool TryCatch(ItemDef ball)
    {
        if (Trainer) { Say("You can't catch another trainer's Pokemon!"); return false; }
        Say($"You threw a {ball.Name}...");
        double hpf = (double)Foe.CurHp / Foe.MaxHp;
        double chance = ball.Key == "masterball" ? 1 : Math.Clamp((1 - hpf * 0.66) * ball.Val / 100.0 * 1.2, 0.05, 0.95);
        if (Foe.Status == "slp" || Foe.Status == "frz") chance = Math.Min(1, chance * 1.5);
        else if (Foe.Status != "") chance = Math.Min(1, chance * 1.25);
        if (Rng.NextDouble() < chance) { Say($"Gotcha! {Foe.Display} was caught!"); Sound.Play("catch"); Over = true; Result = "caught"; return true; }
        Say($"{Foe.Display} broke free!"); Sound.Play("shake");
        return false;
    }

    public void Finish()
    {
        foreach (var m in MyTeam.Concat(FoeTeam)) { m.Tera = null; m.FriendSaved = false; if (m.HpOverride > 0 && m.Dyna > 0) { m.HpOverride = 0; m.Dyna = 0; m.CurHp = Math.Clamp((m.CurHp + 1) / 2, m.CurHp > 0 ? 1 : 0, m.Stat(0)); } if (m.Mega && m.MegaBackup != null) { m.Id = m.MegaBackup.Id; m.Base = m.MegaBackup.Base; m.Types = m.MegaBackup.Types; m.Ability = m.MegaBackup.Ability; m.Mega = false; m.MegaBackup = null; } if (m.HeldUsed && HeldEff(m) is "focussash" or "sitrus") m.Held = ""; m.AtkMod = 1; if (m.Status == "slp") m.Status = ""; if (m.Ability == "natural-cure") m.Status = ""; }
    }
}












