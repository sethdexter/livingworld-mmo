using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
namespace LivingWorld.View;

public enum Noise { Step, Chop, CleanChop, Creak, Crash, Swish, Hit, HeavyHit, Guard, Hurt, Spring, Growl, Coin, Better, Down, Winded, Howl, Snarl, Yelp, Grunt, Bell, Thunder, Anvil, Pick, Saw, Knead, Hay, Mug, Splash, Hoof, Axle, Baa, Moo, Neigh, Bird, Owl }

/// <summary>
/// Everything that is heard on foot. No sound comes from a file: each is worked out from noise and plucked strings when the game starts, so there
/// is nothing to license and nothing to download. What is heard only follows what has happened; it decides nothing.
/// </summary>
public partial class Sounds : Node
{
    const int Rate = 22050, Voices = 32;
    readonly Dictionary<Noise, AudioStreamWav[]> _made = new();
    /// <summary>How often each has been played, for checks.</summary>
    public readonly Dictionary<Noise, int> Told = new();
    readonly AudioStreamPlayer[] _voices = new AudioStreamPlayer[Voices];
    AudioStreamPlayer _rain = null!; int _next; Task<Dictionary<Noise, float[][]>>? _making; Task<float[]>? _rainMade;
    /// <summary>Whether anything is heard at all.</summary>
    public bool On { get => !AudioServer.IsBusMute(0); set => AudioServer.SetBusMute(0, !value); }
    const float RainDb = -25; float _rainDb = RainDb;
    /// <summary>How hard it is heard to rain: 0 not at all, 1 a steady rain, 2 a storm.</summary>
    public float Raining { set { _rainDb = value < 0.02f ? -80 : RainDb + 14 * (Mathf.Min(value, 2) - 1); _rain.VolumeDb = _rainDb; } }

    public override void _Ready()
    {
        for (int i = 0; i < Voices; i++) AddChild(_voices[i] = new AudioStreamPlayer());
        AddChild(_rain = new AudioStreamPlayer { VolumeDb = _rainDb });
        _making = Task.Run(All); _rainMade = Task.Run(Rain); BeginWorld();
    }
    public override void _Process(double delta)
    {
        if (_making is { IsCompletedSuccessfully: true }) { foreach (var (k, list) in _making.Result) _made[k] = Array.ConvertAll(list, s => Stream(s, false)); _making = null; }
        if (_rainMade is { IsCompletedSuccessfully: true }) { _rain.Stream = Stream(_rainMade.Result, true); _rainMade = null; _rain.Play(); }
        World((float)delta);
    }

    /// <summary>Plays one, never twice quite alike. Loudness is a part of full, and what is far off is fainter.</summary>
    public void Play(Noise what, float loud = 1, float metres = 0, float pitch = 1)
    {
        if (!_made.TryGetValue(what, out var kinds)) return;
        loud *= 1 / (1 + metres * metres / 150f); if (loud < 0.02f) return; Told[what] = Told.GetValueOrDefault(what) + 1;
        var v = _voices[_next]; _next = (_next + 1) % Voices; v.Stream = kinds[(int)(GD.Randi() % (uint)kinds.Length)]; v.PitchScale = pitch * (float)GD.RandRange(0.93, 1.07); v.VolumeDb = Mathf.LinearToDb(loud) - 3; v.Play();
    }

    static AudioStreamWav Stream(float[] s, bool loops)
    {
        var bytes = new byte[s.Length * 2]; for (int i = 0; i < s.Length; i++) { short v = (short)(Math.Clamp(s[i], -1, 1) * 32000); bytes[i * 2] = (byte)v; bytes[i * 2 + 1] = (byte)(v >> 8); }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Data = bytes, LoopMode = loops ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled, LoopEnd = loops ? s.Length : 0 };
    }

    // ---- how each is made ----

    /// <summary>All of them, three of most so that the same one is seldom heard twice running.</summary>
    public static Dictionary<Noise, float[][]> All()
    {
        var all = new Dictionary<Noise, float[][]>(); int seed = 1;
        void Three(Noise n, Func<Random, float[]> make, float peak) { var list = new float[3][]; for (int i = 0; i < 3; i++) list[i] = Level(make(new Random(seed++)), peak); all[n] = list; }
        Three(Noise.Step, r => Mixed(0.16, (Thud(r, 0.12, 75, 30), 0.5f, 0), (Hiss(r, 0.12, 900, 26), 0.5f, 0.008)), 0.35f);       // a boot in wet ground
        Three(Noise.Chop, r => Mixed(0.4, (Thud(r, 0.3, 150, 20), 0.8f, 0), (Knock(r, 0.3, 430, 24), 0.7f, 0), (Hiss(r, 0.1, 3200, 60), 0.5f, 0)), 0.75f);
        Three(Noise.CleanChop, r => Mixed(0.6, (Thud(r, 0.4, 120, 13), 1, 0), (Knock(r, 0.5, 620, 14), 0.8f, 0), (Hiss(r, 0.2, 4200, 34), 0.6f, 0), (Hiss(r, 0.25, 2000, 16), 0.2f, 0.06)), 0.95f);
        Three(Noise.Thunder, r => Mixed(4, (Thud(r, 4, 38, 0.9), 1, 0.1), (Hiss(r, 4, 160, 1.1), 1, 0), (Hiss(r, 1.2, 700, 3.5), 0.4f, 0)), 0.95f);
        Three(Noise.Creak, r => Creaking(r, 1.5), 0.6f);
        Three(Noise.Crash, r => Mixed(1.6, (Thud(r, 1.0, 52, 5), 1, 0.05), (Hiss(r, 1.5, 1500, 4), 0.7f, 0), (Snaps(r, 0.9), 0.5f, 0)), 0.95f);
        Three(Noise.Swish, r => Whoosh(r, 0.24, 700, 2300), 0.4f);
        Three(Noise.Spring, r => Mixed(0.4, (Whoosh(r, 0.3, 350, 1000), 0.8f, 0), (Thud(r, 0.12, 70, 30), 0.7f, 0.27)), 0.45f);
        Three(Noise.Hit, r => Mixed(0.35, (Thud(r, 0.3, 105, 17), 1, 0), (Hiss(r, 0.12, 1300, 40), 0.7f, 0), (Hiss(r, 0.16, 500, 22), 0.5f, 0.02)), 0.85f);
        Three(Noise.HeavyHit, r => Mixed(0.6, (Thud(r, 0.5, 66, 9), 1, 0), (Hiss(r, 0.16, 1700, 30), 0.7f, 0), (Snaps(r, 0.14), 0.6f, 0.01)), 1f);
        Three(Noise.Guard, r => Mixed(0.6, (Thud(r, 0.3, 140, 18), 0.8f, 0), (Ring(r, 0.55, 830, 9), 0.35f, 0), (Knock(r, 0.3, 310, 18), 0.7f, 0)), 0.85f);
        Three(Noise.Hurt, r => Mixed(0.5, (Thud(r, 0.4, 80, 13), 1, 0), (Voice(r, 0.36, 165, 110, 0.35), 0.7f, 0.03)), 0.9f);
        Three(Noise.Growl, r => Voice(r, 0.62, 78, 58, 0.75), 0.75f);
        Three(Noise.Down, r => Mixed(1.4, (Voice(r, 0.9, 88, 40, 0.8), 0.9f, 0), (Thud(r, 0.6, 48, 8), 1, 0.62)), 0.9f);
        Three(Noise.Winded, r => Mixed(0.6, (Whoosh(r, 0.26, 500, 900), 0.7f, 0), (Whoosh(r, 0.3, 900, 450), 0.6f, 0.28)), 0.3f);
        Three(Noise.Howl, r => Howling(r, 3.4), 0.6f);
        Three(Noise.Snarl, r => Voice(r, 0.5, 118, 92, 0.95), 0.6f);
        Three(Noise.Yelp, r => Howling(r, 0.34, 900, 480), 0.55f);
        Three(Noise.Grunt, r => Mixed(0.7, (Voice(r, 0.2, 70, 52, 0.7), 1, 0), (Voice(r, 0.34, 84, 48, 0.8), 0.9f, 0.26)), 0.75f);
        Three(Noise.Bell, r => { double h = 392 * (0.98 + 0.04 * r.NextDouble()); float[] Struck() => Mixed(3.2, (Ring(r, 3.2, h, 1.3), 1, 0), (Ring(r, 3.2, h / 2, 0.9), 0.6f, 0), (Ring(r, 1.6, h * 1.19, 2.4), 0.5f, 0), (Ring(r, 0.8, h * 2.6, 6), 0.35f, 0), (Knock(r, 0.1, 900, 50), 0.3f, 0)); return Mixed(6.4, (Struck(), 1, 0), (Struck(), 0.9f, 1.15), (Struck(), 1, 2.3), (Struck(), 0.85f, 3.2)); }, 0.7f);      // a cracked village bell, struck four times
        Three(Noise.Coin, r => Mixed(0.5, (Ring(r, 0.3, 2900 + r.Next(300), 16), 0.7f, 0), (Ring(r, 0.35, 3700 + r.Next(300), 14), 0.6f, 0.07), (Ring(r, 0.3, 3300, 16), 0.4f, 0.13)), 0.35f);
        Three(Noise.Better, r => Mixed(2.2, (Pluck(r, 1.9, 196), 0.8f, 0), (Pluck(r, 1.8, 293.7), 0.7f, 0.13), (Pluck(r, 1.8, 392), 0.7f, 0.27)), 0.5f);      // three strings of a lute: g, d, g
        Living(Three); return all;
    }

    /// <summary>All of them one after the other in a file, to be listened to.</summary>
    public static void Write(string file)
    {
        var all = new System.Collections.Generic.List<float>(); foreach (var (_, list) in All()) { all.AddRange(list[0]); all.AddRange(new float[Rate / 3]); } all.AddRange(Rain()[..(Rate * 4)]);
        using var w = new System.IO.BinaryWriter(System.IO.File.Create(file)); w.Write("RIFF"u8); w.Write(36 + all.Count * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(all.Count * 2); foreach (float v in all) w.Write((short)(Math.Clamp(v, -1, 1) * 32000));
    }

    static float[] Level(float[] s, float peak)
    {
        float most = 1e-6f; foreach (float v in s) most = Math.Max(most, Math.Abs(v)); int fade = Math.Min(s.Length / 4, Rate / 100);
        for (int i = 0; i < s.Length; i++) s[i] *= peak / most * Math.Min(1, (s.Length - 1 - i) / (float)fade); return s;
    }
    static float[] Mixed(double seconds, params (float[] What, float Loud, double At)[] parts)
    {
        var all = new float[(int)(seconds * Rate)]; foreach (var (what, loud, at) in parts) { float most = 1e-6f; foreach (float v in what) most = Math.Max(most, Math.Abs(v)); int from = (int)(at * Rate); for (int i = 0; i < what.Length && from + i < all.Length; i++) all[from + i] += what[i] * loud / most; }
        return all;
    }
    static float White(Random r) => (float)r.NextDouble() * 2 - 1;
    /// <summary>Something heavy: a low note that sinks as it dies.</summary>
    static float[] Thud(Random r, double seconds, double hertz, double dies) { var s = new float[(int)(seconds * Rate)]; double at = 0; hertz *= 0.9 + 0.2 * r.NextDouble(); for (int i = 0; i < s.Length; i++) { double t = i / (double)Rate; at += hertz * (1 + 1.4 * Math.Exp(-t * 45)) / Rate; s[i] = (float)(Math.Sin(at * Math.Tau) * Math.Exp(-t * dies)); } return s; }
    /// <summary>Noise with only what lies about one pitch left in it.</summary>
    static float[] Hiss(Random r, double seconds, double hertz, double dies) { var s = new float[(int)(seconds * Rate)]; var f = new Band(hertz, 0.9); for (int i = 0; i < s.Length; i++) s[i] = f.Next(White(r)) * (float)Math.Exp(-i / (double)Rate * dies); return s; }
    /// <summary>Wood that is struck: a few notes that do not belong together.</summary>
    static float[] Knock(Random r, double seconds, double hertz, double dies) { var s = new float[(int)(seconds * Rate)]; double a = hertz * (0.92 + 0.16 * r.NextDouble()); for (int i = 0; i < s.Length; i++) { double t = i / (double)Rate; s[i] = (float)((Math.Sin(a * t * Math.Tau) + 0.6 * Math.Sin(a * 1.71 * t * Math.Tau) * Math.Exp(-t * 20) + 0.4 * Math.Sin(a * 2.63 * t * Math.Tau) * Math.Exp(-t * 40)) * Math.Exp(-t * dies)); } return s; }
    static float[] Ring(Random r, double seconds, double hertz, double dies) { var s = new float[(int)(seconds * Rate)]; double a = hertz * (0.97 + 0.06 * r.NextDouble()); for (int i = 0; i < s.Length; i++) { double t = i / (double)Rate; s[i] = (float)((Math.Sin(a * t * Math.Tau) + 0.5 * Math.Sin(a * 1.507 * t * Math.Tau) + 0.35 * Math.Sin(a * 2.31 * t * Math.Tau)) * Math.Exp(-t * dies)); } return s; }
    static float[] Whoosh(Random r, double seconds, double from, double to) { var s = new float[(int)(seconds * Rate)]; var f = new Band(from, 1.4); for (int i = 0; i < s.Length; i++) { double p = i / (double)s.Length; f.Tune(from + (to - from) * p); double swell = Math.Sin(p * Math.PI); s[i] = f.Next(White(r)) * (float)(swell * swell); } return s; }
    /// <summary>Splinters: short cracks, thick at first and then fewer.</summary>
    static float[] Snaps(Random r, double seconds) { var s = new float[(int)(seconds * Rate)]; double at = 0; while (at < seconds) { double loud = Math.Pow(r.NextDouble(), 2) * (1 - at / seconds); int from = (int)(at * Rate); double h = 900 + 2600 * r.NextDouble(); var f = new Band(h, 1.5); for (int i = 0; i < Rate / 60 && from + i < s.Length; i++) s[from + i] += f.Next(White(r)) * (float)(loud * Math.Exp(-i / (double)Rate * 220)); at += 0.004 + 0.07 * r.NextDouble() * (0.3 + at / seconds); } return s; }
    /// <summary>A trunk going: it groans in jerks that come faster, with splinters in it.</summary>
    static float[] Creaking(Random r, double seconds)
    {
        var s = new float[(int)(seconds * Rate)]; double at = 0; var body = new Band(520, 5); var low = new Band(230, 4);
        for (int i = 0; i < s.Length; i++) { double p = i / (double)s.Length; at += (24 + 80 * p * p + 12 * Math.Sin(p * 19)) / Rate; float jerk = 0; if (at >= 1) { at -= 1; jerk = 1; } s[i] = (body.Next(jerk * (0.7f + 0.6f * (float)r.NextDouble())) + low.Next(jerk)) * (float)Math.Min(1, 0.25 + p * 1.4); }
        var snaps = Snaps(r, seconds); float a = 1e-6f, b = 1e-6f; for (int i = 0; i < s.Length; i++) { a = Math.Max(a, Math.Abs(s[i])); b = Math.Max(b, Math.Abs(snaps[s.Length - 1 - i])); } for (int i = 0; i < s.Length; i++) s[i] = s[i] / a * 0.8f + snaps[s.Length - 1 - i] / b * 0.45f; return s;
    }
    /// <summary>A throat: a buzz with the mouth's own notes let through, sinking as the breath goes. Rough is how much of it is only breath and gravel.</summary>
    static float[] Voice(Random r, double seconds, double from, double to, double rough)
    {
        var s = new float[(int)(seconds * Rate)]; var a = new Band(from * 5.2, 3); var b = new Band(from * 10.5, 4); double at = 0, shake = 0;
        for (int i = 0; i < s.Length; i++) { double p = i / (double)s.Length; if (i % 160 == 0) shake = (r.NextDouble() - 0.5) * rough * 0.5; at += (from + (to - from) * p) * (1 + shake) / Rate; at %= 1; float buzz = (float)(1 - 2 * at) + White(r) * (float)rough * 0.55f; double swell = Math.Min(1, p * 9) * Math.Pow(1 - p, 0.8); s[i] = (a.Next(buzz) + 0.6f * b.Next(buzz) + 0.25f * buzz) * (float)swell; } return s;
    }
    /// <summary>A howl: it climbs, is held, wavers and sinks. Short and high it is a yelp.</summary>
    static float[] Howling(Random r, double seconds, double top = 0, double end = 0)
    {
        var s = new float[(int)(seconds * Rate)]; double hertz = top > 0 ? top : 430 + 90 * r.NextDouble(), low = top > 0 ? end : hertz * 0.6, at = 0; var breath = new Band(1500, 1.2);
        for (int i = 0; i < s.Length; i++)
        {
            double p = i / (double)s.Length, rise = top > 0 ? 1 : 0.55 + 0.45 * Math.Min(1, p / 0.18), sinks = Math.Max(0, (p - (top > 0 ? 0 : 0.6)) / (top > 0 ? 1 : 0.4));
            at += (hertz * rise + (low - hertz) * sinks * sinks + hertz * 0.012 * Math.Sin(p * seconds * 2 * Math.PI * 4.5)) / Rate; double w = 2 * Math.PI * at;
            s[i] = (float)((Math.Sin(w) + 0.32 * Math.Sin(2 * w) + 0.12 * Math.Sin(3 * w) + 0.05 * breath.Next(White(r))) * Math.Min(1, p / 0.08) * Math.Min(1, (1 - p) / 0.25));
        }
        return s;
    }
    /// <summary>A gut string, plucked.</summary>
    static float[] Pluck(Random r, double seconds, double hertz) { var s = new float[(int)(seconds * Rate)]; int n = (int)(Rate / hertz); var line = new float[n]; float was = 0; for (int i = 0; i < n; i++) line[i] = was = 0.5f * was + 0.5f * White(r); for (int i = 0; i < s.Length; i++) { int k = i % n; s[i] = line[k]; line[k] = 0.4985f * (line[k] + line[(k + 1) % n]); } return s; }
    /// <summary>Rain on leaves and mud, eleven seconds that end where they began.</summary>
    public static float[] Rain()
    {
        var r = new Random(77); int n = Rate * 11, over = Rate; var s = new float[n + over]; var wide = new Band(2600, 0.75); var low = new Band(420, 0.6); for (int i = 0; i < s.Length; i++) s[i] = wide.Next(White(r)) * 0.5f + low.Next(White(r)) * 0.35f;
        for (int d = 0; d < 1500; d++) { int from = r.Next(s.Length - 400); var f = new Band(1200 + 3500 * r.NextDouble(), 6); float loud = (float)Math.Pow(r.NextDouble(), 3) * 2.2f; for (int i = 0; i < 300; i++) s[from + i] += f.Next(i < 8 ? White(r) : 0) * loud; }
        var all = new float[n]; for (int i = 0; i < n; i++) all[i] = i < over ? s[i] * i / over + s[n + i] * (1 - i / (float)over) : s[i]; float most = 1e-6f; foreach (float v in all) most = Math.Max(most, Math.Abs(v)); for (int i = 0; i < n; i++) all[i] *= 0.9f / most; return all;
    }

    /// <summary>Lets through what lies about one pitch.</summary>
    struct Band
    {
        double _f, _q, _low, _band; public Band(double hertz, double narrow) { _low = _band = 0; _q = 1 / narrow; _f = 0; Tune(hertz); }
        public void Tune(double hertz) => _f = 2 * Math.Sin(Math.PI * Math.Min(hertz, Rate / 6.5) / Rate);
        public float Next(double v) { _low += _f * _band; double high = v - _low - _q * _band; _band += _f * high; return (float)_band; }
    }
}
