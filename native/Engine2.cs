namespace PokemonNative;

public record DAction(Mon Actor, Move Move, Mon Target);

/// <summary>2 vs 2 (or 3 vs 3) battles. Reuses the single-battle rules (status, weather, held items, abilities) through Engine.Act.</summary>
public class DoubleEngine : Engine
{
    public Mon Me2, Foe2, Me3, Foe3;
    public readonly bool Triple;
    int N => Triple ? 3 : 2;
    static Random Rng => Api.Rng;

    public DoubleEngine(List<Mon> mine, List<Mon> foes, bool trainer, string title, bool triple = false) : base(mine, foes, trainer, title)
    {
        Triple = triple;
        foreach (var x in mine.Concat(foes)) x.Used2 = false;
        Me2 = mine.FirstOrDefault(p => p.CurHp > 0 && p != Me); Foe2 = foes.FirstOrDefault(p => p.CurHp > 0 && p != Foe);
        if (triple) { Me3 = mine.FirstOrDefault(p => p.CurHp > 0 && p != Me && p != Me2); Foe3 = foes.FirstOrDefault(p => p.CurHp > 0 && p != Foe && p != Foe2); }
        foreach (var x in new[] { Me2, Me3 }) if (x != null) { x.Used = true; x.AtkMod = 1; }
        foreach (var x in new[] { Foe2, Foe3 }) if (x != null) x.AtkMod = 1;
    }
    protected override bool IsFoeSide(Mon m) => m == Foe || m == Foe2 || m == Foe3;

    public Mon GetMy(int s) => s == 0 ? Me : s == 1 ? Me2 : Me3;
    public Mon GetFoe(int s) => s == 0 ? Foe : s == 1 ? Foe2 : Foe3;
    void SetMy(int s, Mon m) { if (s == 0) Me = m; else if (s == 1) Me2 = m; else Me3 = m; }
    void SetFoe(int s, Mon m) { if (s == 0) Foe = m; else if (s == 1) Foe2 = m; else Foe3 = m; }

    public IEnumerable<Mon> MyActive => Enumerable.Range(0, N).Select(GetMy).Where(x => x != null && x.CurHp > 0);
    public IEnumerable<Mon> FoeActive => Enumerable.Range(0, N).Select(GetFoe).Where(x => x != null && x.CurHp > 0);
    IEnumerable<Mon> OnField => Enumerable.Range(0, N).SelectMany(s => new[] { GetMy(s), GetFoe(s) }).Where(x => x != null);

    public override void Start()
    {
        if (Weather != "clear") Say(Weather switch { "rain" => "It is raining.", "sun" => "The sunlight is harsh.", "sand" => "A sandstorm is blowing.", _ => "It is hailing." });
        var names = string.Join(", ", FoeActive.Select(f => f.Display));
        Say(Trainer ? $"{FoeTitle} wants a {(Triple ? "triple" : "double")} battle! They send out {names}!" : $"Wild Pokemon appeared: {names}!");
        foreach (var m in MyActive.Concat(FoeActive).ToList())
            if (m.Ability == "intimidate")
                foreach (var o in (IsFoeSide(m) ? MyActive : FoeActive)) { o.AtkMod = Math.Max(0.5, o.AtkMod * 0.67); Say($"{m.Display}'s Intimidate lowered {o.Display}'s Attack!"); }
        Changed();
    }

    Move ChooseFor(Mon a, Mon target)
    {
        var usable = a.Moves.Where(m => m.Pp > 0).ToList();
        if (usable.Count == 0) return Struggle;
        var smart = FieldAi(a, target, usable); if (smart != null) return smart;
        if (Rng.Next(100) < 30) return usable[Rng.Next(usable.Count)];
        return usable.OrderByDescending(m => m.Power * Api.Eff(m.Type, target.Tera != null ? new[] { target.Tera } : target.Types) * (a.Types.Contains(m.Type) ? 1.5 : 1)).First();
    }

    /// <summary>Resolves one turn. mine = the player's chosen actions (one per active Pokemon).</summary>
    public void Turn(List<DAction> mine)
    {
        if (Over) return;
        var all = new List<DAction>(mine);
        foreach (var f in FoeActive)
        {
            var tgt = MyActive.OrderBy(_ => Rng.Next()).FirstOrDefault(); if (tgt == null) break;
            all.Add(new DAction(f, ChooseFor(f, tgt), tgt));
        }
        foreach (var act in (TrickRoom > 0 ? all.OrderBy(x => Speed(x.Actor) * 1000 + Rng.Next(1000)) : all.OrderByDescending(x => Speed(x.Actor) * 1000 + Rng.Next(1000))).ToList())
        {
            if (Over || act.Actor.CurHp <= 0) continue;
            var tgt = act.Target;
            if (tgt == null || tgt.CurHp <= 0)
                tgt = (IsFoeSide(act.Actor) ? MyActive : FoeActive).OrderBy(_ => Rng.Next()).FirstOrDefault();
            if (tgt == null) continue;
            Act(act.Actor, tgt, act.Move);
            Faints();
        }
        foreach (var m in OnField.ToList()) EndOfTurn(m);
        Turns++; TickField();
        Changed();
        Faints();
    }

    /// <summary>Foes that faint are replaced at once.</summary>
    void Faints()
    {
        if (Over) return;
        for (int s = 0; s < N; s++)
        {
            var f = GetFoe(s);
            if (f != null && f.CurHp <= 0 && !f.Used2)
            {
                f.Used2 = true; Say($"{Who(f)} fainted!"); Sound.Play("faint"); GainXp?.Invoke(f);
                var next = FoeTeam.FirstOrDefault(p => p.CurHp > 0 && !OnField.Contains(p));
                if (next != null) { Say($"{FoeTitle} sends out {next.Display}!"); SetFoe(s, next); next.AtkMod = 1; Hazard(next); }
            }
            var m = GetMy(s);
            if (m != null && m.CurHp <= 0 && !m.Used2) { m.Used2 = true; Say($"{m.Display} fainted!"); Sound.Play("faint"); }
        }
        if (!FoeTeam.Any(p => p.CurHp > 0)) { Over = true; Result = "win"; }
        else if (!MyTeam.Any(p => p.CurHp > 0)) { Over = true; Result = "lose"; Say("You have no Pokemon left to fight!"); }
    }

    /// <summary>The first player slot that needs a new Pokemon (and one is available), or empty.</summary>
    public List<int> OpenSlots()
    {
        var res = new List<int>();
        if (Over) return res;
        if (!MyTeam.Any(p => p.CurHp > 0 && !MyOnField(p))) return res;
        for (int s = 0; s < N; s++) { var m = GetMy(s); if (m == null || m.CurHp <= 0) { res.Add(s); break; } }
        return res;
    }
    bool MyOnField(Mon p) => Enumerable.Range(0, N).Any(s => GetMy(s) == p);

    public void SendOut(int slot, Mon m)
    {
        SetMy(slot, m); m.Used = true; m.AtkMod = 1; m.Used2 = false;
        Say($"Go, {m.Display}!");
        if (m.Ability == "intimidate") foreach (var o in FoeActive) { o.AtkMod = Math.Max(0.5, o.AtkMod * 0.67); Say($"{m.Display}'s Intimidate lowered {o.Display}'s Attack!"); }
        Changed();
    }
}
