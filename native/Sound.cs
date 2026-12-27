using System.Media;

namespace PokemonNative;

/// <summary>Little synthesized chip sounds. No audio files needed.</summary>
public static class Sound
{
    public static bool On = true;
    static readonly Dictionary<string, byte[]> Cache = new();
    static SoundPlayer player;

    // (frequency Hz, milliseconds); freq 0 = silence. Square wave with a fade-out per note.
    static byte[] Make((int f, int ms)[] notes, double vol = 0.25, bool square = true)
    {
        const int sr = 22050;
        var pcm = new List<short>();
        foreach (var (f, ms) in notes)
        {
            int n = sr * ms / 1000;
            for (int i = 0; i < n; i++)
            {
                double env = Math.Min(1, (n - i) / (sr * 0.02)) * Math.Min(1, i / (sr * 0.004 + 1));
                double ph = 2 * Math.PI * f * i / sr;
                double s = f == 0 ? 0 : square ? (Math.Sin(ph) >= 0 ? 1 : -1) * 0.6 + Math.Sin(ph) * 0.4 : Math.Sin(ph);
                pcm.Add((short)(s * env * vol * short.MaxValue));
            }
        }
        using var ms2 = new MemoryStream();
        using var w = new BinaryWriter(ms2);
        int len = pcm.Count * 2;
        w.Write("RIFF".ToCharArray()); w.Write(36 + len); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(sr); w.Write(sr * 2); w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(len);
        foreach (var s in pcm) w.Write(s);
        return ms2.ToArray();
    }

    static readonly Dictionary<string, (int, int)[]> Defs = new()
    {
        ["click"] = new[] { (880, 35) },
        ["hit"] = new[] { (220, 40), (160, 60), (110, 70) },
        ["crit"] = new[] { (440, 30), (220, 40), (150, 40), (90, 90) },
        ["miss"] = new[] { (300, 60), (240, 80) },
        ["faint"] = new[] { (440, 90), (392, 90), (330, 90), (262, 90), (196, 200) },
        ["catch"] = new[] { (523, 80), (0, 60), (523, 80), (0, 60), (659, 80), (784, 200) },
        ["shake"] = new[] { (330, 70), (0, 40), (294, 70) },
        ["win"] = new[] { (523, 110), (523, 110), (523, 110), (659, 200), (587, 110), (659, 110), (784, 320) },
        ["level"] = new[] { (523, 90), (659, 90), (784, 90), (1047, 220) },
        ["evolve"] = new[] { (392, 100), (440, 100), (494, 100), (523, 100), (587, 100), (659, 100), (698, 100), (784, 100), (880, 100), (1047, 400) },
        ["badge"] = new[] { (659, 120), (784, 120), (1047, 120), (1319, 400) },
        ["buy"] = new[] { (988, 60), (1319, 140) },
        ["error"] = new[] { (200, 120), (150, 180) },
        ["heal"] = new[] { (523, 70), (659, 70), (784, 120) },
        ["start"] = new[] { (392, 120), (523, 120), (659, 120), (784, 120), (1047, 380) },
    };

    public static void Play(string name)
    {
        if (!On || !Defs.TryGetValue(name, out var def)) return;
        try
        {
            if (!Cache.TryGetValue(name, out var wav)) Cache[name] = wav = Make(def);
            var p = new SoundPlayer(new MemoryStream(wav));
            player?.Dispose(); player = p;
            p.Play();
        }
        catch { }
    }
    public static void Click() => Play("click");
}
