using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>What goes on sounding: each is a loop that is only made louder or fainter.</summary>
public enum Drone { Wind, Water, Fire, Crickets }
public enum Mood { None, Day, Night, Inn, Fight }

// The land's own sounds and the music. Nearly all of it is made here and comes from no file: the tunes too are made up as they are wanted, from a few airs for each
// mood taken in turn, and are never the same twice. Only the din of many people talking is real people, recorded: see voices/SOURCES.txt.
public partial class Sounds
{
    readonly AudioStreamPlayer[] _drones = new AudioStreamPlayer[Enum.GetValues<Drone>().Length]; readonly float[] _loud = new float[Enum.GetValues<Drone>().Length], _want = new float[Enum.GetValues<Drone>().Length];
    Task<float[][]>? _droning; Task<float[]>? _tuning; AudioStreamPlayer _music = null!; Mood _playing; double _rests = 5; readonly int[] _aired = new int[Enum.GetValues<Mood>().Length]; float _swell; int _bus;
    /// <summary>What the music should be. A fight and an inn cut in; day and night wait for the tune to end.</summary>
    public Mood Mood; public Mood Playing => _music.Playing ? _playing : Mood.None;
    public bool Music { get => !AudioServer.IsBusMute(_bus); set => AudioServer.SetBusMute(_bus, !value); }
    public void Hum(Drone what, float loud) => _want[(int)what] = loud;
    public string Humming => string.Join(" ", Enum.GetValues<Drone>().Select(d => $"{d} {_loud[(int)d]:0.00}")) + $" Din {_din:0.00} ({string.Join(" ", _talkers.Where(t => t.Loud > 0.01f).Select(t => $"{t.Name} {t.Loud:0.0}"))})";

    /// <summary>One recording of people talking. Each comes and goes at its own pace, so that what is heard together is never the same for long.</summary>
    sealed class Talkers { public string Name = ""; public AudioStreamPlayer Player = null!; public float Loud, Goal, Pace; public double Next; }
    readonly List<Talkers> _talkers = new(); float _din;
    /// <summary>How loud the talk of many people is, from 0 to 1. The louder, the more of the recordings are heard at once.</summary>
    public float Din;
    void Talk(float delta)
    {
        _din = Mathf.MoveToward(_din, Din, delta * 0.25f); int wanted = 2 + (int)(Din * 4);
        foreach (var t in _talkers)
        {
            if (_din <= 0) { if (t.Player.Playing) t.Player.Stop(); t.Loud = t.Goal = 0; t.Next = 0; continue; }
            if ((t.Next -= delta) <= 0)
            {
                int others = _talkers.Count(o => o != t && o.Goal > 0); bool heard = others < 2 || others < wanted && GD.Randf() < 0.6f; bool sooner = t.Loud <= 0 && t.Goal <= 0;
                t.Goal = heard ? (float)GD.RandRange(0.35, 1.0) : 0; t.Pace = 1 / (float)GD.RandRange(2.5, 7.0); t.Next = GD.RandRange(5.0, 16.0);
                if (heard && sooner) { t.Player.PitchScale = (float)GD.RandRange(0.95, 1.03); t.Player.Play((float)(GD.Randf() * t.Player.Stream.GetLength())); }
            }
            t.Loud = Mathf.MoveToward(t.Loud, t.Goal, delta * t.Pace); if (t.Loud <= 0 && t.Goal <= 0 && t.Player.Playing) t.Player.Stop(); t.Player.VolumeDb = Mathf.LinearToDb(Math.Max(0.0001f, t.Loud * _din)) - 7;
        }
    }

    void BeginWorld()
    {
        _bus = AudioServer.GetBusIndex("Music"); if (_bus < 0) { AudioServer.AddBus(); _bus = AudioServer.BusCount - 1; AudioServer.SetBusName(_bus, "Music"); AudioServer.AddBusEffect(_bus, new AudioEffectReverb { RoomSize = 0.85f, Damping = 0.5f, Wet = 0.3f }); }
        AddChild(_music = new AudioStreamPlayer { Bus = "Music" }); for (int i = 0; i < _drones.Length; i++) AddChild(_drones[i] = new AudioStreamPlayer { VolumeDb = -80 });
        foreach (string name in new[] { "pub", "shouting", "beer", "hall", "plates" }) { var said = GD.Load<AudioStreamOggVorbis>($"res://voices/{name}.ogg"); said.Loop = true; var player = new AudioStreamPlayer { Stream = said, VolumeDb = -80 }; AddChild(player); _talkers.Add(new() { Name = name, Player = player }); }
        _droning = Task.Run(() => Enum.GetValues<Drone>().Select(Droned).ToArray());
    }
    void World(float delta)
    {
        Talk(delta);
        if (_droning is { IsCompletedSuccessfully: true }) { for (int i = 0; i < _drones.Length; i++) { _drones[i].Stream = Stream(_droning.Result[i], true); _drones[i].Play(); } _droning = null; }
        for (int i = 0; i < _drones.Length; i++) { _loud[i] = Mathf.MoveToward(_loud[i], _want[i], delta * 0.5f); _drones[i].VolumeDb = _loud[i] < 0.005f ? -80 : Mathf.LinearToDb(_loud[i]) - 6; }

        if (_tuning is { IsCompletedSuccessfully: true }) { _music.Stream = Stream(_tuning.Result, false); _tuning = null; _swell = 1; _music.Play(); }
        bool cuts = Mood != _playing && (Mood is Mood.Fight or Mood.Inn || _playing is Mood.Fight or Mood.Inn);
        if (cuts) { _swell -= delta / (Mood == Mood.Fight ? 0.7f : 3); if (_swell <= 0 || !_music.Playing) { _music.Stop(); _tuning = null; _playing = Mood; _rests = Mood is Mood.Fight or Mood.Inn ? 0 : 12; } }
        else { _swell = Math.Min(1, _swell + delta / 2); if (!_music.Playing && _tuning == null && Mood != Mood.None && (_rests -= delta) <= 0) { _playing = Mood; var mood = Mood; int seed = (int)(GD.Randi() >> 1); int which = _aired[(int)mood]++; _tuning = Task.Run(() => Tune(mood, which, seed)); _rests = mood switch { Mood.Fight => 0, Mood.Inn => 6, _ => GD.RandRange(40.0, 100.0) }; } }
        _music.VolumeDb = Mathf.LinearToDb(Math.Max(_swell, 0.0001f)) - (_playing == Mood.Fight ? 8 : 12);
    }

    // ---- the land ----

    static void Living(Action<Noise, Func<Random, float[]>, float> three)
    {
        three(Noise.Anvil, r => Mixed(0.9, (Ring(r, 0.9, 1750, 6), 1, 0), (Knock(r, 0.1, 700, 45), 0.8f, 0), (Ring(r, 0.4, 1750, 12), 0.3f, 0.17)), 0.6f);
        three(Noise.Pick, r => Mixed(0.5, (Ring(r, 0.3, 2300, 22), 0.5f, 0), (Hiss(r, 0.15, 2600, 40), 0.8f, 0), (Thud(r, 0.2, 170, 26), 0.8f, 0), (Snaps(r, 0.35), 0.4f, 0.06)), 0.65f);
        three(Noise.Saw, r => Mixed(0.9, (Rasp(r, 0.38, 1500), 1, 0), (Rasp(r, 0.38, 1100), 0.8f, 0.44)), 0.4f);
        three(Noise.Knead, r => Mixed(0.4, (Thud(r, 0.2, 95, 24), 1, 0), (Hiss(r, 0.2, 500, 18), 0.4f, 0.04)), 0.4f);
        three(Noise.Hay, r => Whoosh(r, 0.5, 2600, 1500), 0.3f);
        three(Noise.Mug, r => Mixed(0.4, (Knock(r, 0.3, 560, 26), 1, 0), (Knock(r, 0.2, 910, 34), 0.5f, 0.02)), 0.45f);
        three(Noise.Splash, r => Mixed(0.8, (Whoosh(r, 0.6, 1600, 500), 1, 0), (Thud(r, 0.2, 190, 20), 0.5f, 0), (Drops(r, 0.8, 12), 0.6f, 0)), 0.5f);
        three(Noise.Hoof, r => Mixed(0.3, (Knock(r, 0.12, 330, 50), 0.6f, 0), (Thud(r, 0.12, 85, 32), 0.8f, 0), (Knock(r, 0.12, 300, 50), 0.4f, 0.13)), 0.45f);
        three(Noise.Axle, r => Creaking(r, 0.6), 0.3f);
        three(Noise.Baa, r => { double h = 300 + 90 * r.NextDouble(); return Shaken(Voice(r, 0.6 + 0.4 * r.NextDouble(), h, h * 0.88, 0.25), 8.5, 0.6); }, 0.5f);
        three(Noise.Moo, r => { double h = 105 + 20 * r.NextDouble(); return Mixed(1.7, (Voice(r, 0.5, h * 0.8, h * 1.15, 0.1), 0.5f, 0), (Voice(r, 1.4, h * 1.15, h * 0.85, 0.12), 1, 0.25)); }, 0.55f);
        three(Noise.Neigh, r => Shaken(Howling(r, 1.2, 1250, 420), 13, 0.7), 0.4f);
        three(Noise.Bird, Song, 0.3f);
        three(Noise.Owl, r => { double h = 380 + 40 * r.NextDouble(); return Mixed(2.2, (Howling(r, 0.5, h, h * 0.93), 0.8f, 0), (Howling(r, 1.1, h * 1.03, h * 0.86), 1, 0.85)); }, 0.35f);
    }
    static float[] Rasp(Random r, double seconds, double hertz) => Shaken(Whoosh(r, seconds, hertz, hertz * 1.4), 55, 0.7);
    static float[] Shaken(float[] s, double times, double deep) { for (int i = 0; i < s.Length; i++) s[i] *= (float)(1 - deep * (0.5 + 0.5 * Math.Sin(i * Math.Tau * times / Rate))); return s; }
    static float[] Drops(Random r, double seconds, int many)
    {
        var s = new float[(int)(seconds * Rate)]; for (int d = 0; d < many; d++) { int from = r.Next(s.Length), n = Rate / 25; double h = 500 + 1100 * r.NextDouble(), at = 0; float loud = (float)r.NextDouble(); for (int i = 0; i < n; i++) { at += h * (1 + 0.6 * i / n) / Rate; s[(from + i) % s.Length] += loud * (float)(Math.Sin(at * Math.Tau) * Math.Sin(Math.PI * i / n)); } }
        return s;
    }
    /// <summary>A small bird: a few whistles that slide, one of them often said over and over.</summary>
    static float[] Song(Random r)
    {
        var s = new float[(int)(1.5 * Rate)]; int at = 0; double top = 2700 + 1700 * r.NextDouble(); var says = Enumerable.Range(0, 1 + r.Next(3)).Select(_ => (From: top * (0.8 + 0.4 * r.NextDouble()), To: top * (0.7 + 0.6 * r.NextDouble()), Long: 0.05 + 0.1 * r.NextDouble())).ToArray();
        for (int k = 0; ; k++) { var (from, to, len) = says[k % says.Length]; int n = (int)(len * Rate); if (at + n > s.Length * (0.5 + 0.1 * says.Length)) return s; double w = 0; for (int i = 0; i < n; i++) { double p = i / (double)n; w += (from + (to - from) * p) / Rate; s[at + i] = (float)(Math.Sin(w * Math.Tau) * Math.Sin(Math.PI * p)); } at += n + (int)(Rate * 0.06); }
    }

    /// <summary>One of the loops, some ten seconds that end where they began.</summary>
    public static float[] Droned(Drone what)
    {
        var r = new Random(300 + (int)what); double seconds = 11; int n = (int)(seconds * Rate), over = Rate; var s = new float[n + over]; var a = new Band(400, 1); var b = new Band(1000, 0.8); double Wave(int i, double every, double from) => 0.5 + 0.5 * Math.Sin(i * Math.Tau / (every * Rate) + from);
        void Add(float[] what, int at, float loud) { for (int i = 0; i < what.Length && at + i < s.Length; i++) s[at + i] += what[i] * loud; }
        switch (what)
        {
            case Drone.Wind: for (int i = 0; i < s.Length; i++) { double gust = 0.6 * Wave(i, 5.3, 0) + 0.4 * Wave(i, 2.9, 2); if (i % 64 == 0) a.Tune(260 + 420 * gust); s[i] = a.Next(White(r)) * (float)(0.35 + 0.65 * gust); } break;
            case Drone.Water: for (int i = 0; i < s.Length; i++) s[i] = a.Next(White(r)) * 0.5f + b.Next(White(r)) * 0.35f * (float)(0.6 + 0.4 * Wave(i, 1.7, 1)); Add(Drops(r, seconds + 1, 260), 0, 0.7f); break;
            case Drone.Fire: a.Tune(130); for (int i = 0; i < s.Length; i++) s[i] = a.Next(White(r)) * (float)(1.2 + 1.2 * Wave(i, 0.9, 0) * Wave(i, 2.3, 1)); for (int k = 0; k < 26; k++) Add(Snaps(r, 0.12), r.Next(s.Length), 0.5f + (float)r.NextDouble()); break;
            default: for (int who = 0; who < 5; who++) { double h = 3500 + 600 * r.NextDouble(), every = 0.55 + 0.4 * r.NextDouble(), from = r.NextDouble(), loud = 0.3 + 0.7 * r.NextDouble(); for (int i = 0; i < s.Length; i++) { double t = (i / (double)Rate + from) % every; if (t < 0.15) s[i] += (float)(loud * Math.Sin(h * i / Rate * Math.Tau) * Math.Pow(Math.Sin(t / 0.05 * Math.PI), 2)); } } break;
        }
        var all = new float[n]; for (int i = 0; i < n; i++) all[i] = i < over ? s[i] * i / over + s[n + i] * (1 - i / (float)over) : s[i]; float peak = all.Max(Math.Abs) + 1e-6f; for (int i = 0; i < n; i++) all[i] *= 0.8f / peak; return all;
    }

    // ---- the music ----

    static readonly int[] Dorian = { 0, 2, 3, 5, 7, 9, 10 }, Mixolydian = { 0, 2, 4, 5, 7, 9, 10 }, Aeolian = { 0, 2, 3, 5, 7, 8, 10 }, Phrygian = { 0, 1, 3, 5, 7, 8, 10 }, Harmonic = { 0, 2, 3, 5, 7, 8, 11 };
    enum Under { Picked, Hummed, Tolled, Dance, War }
    enum Over { Turns, Lute, Pipe, HighPipe, Bell }
    /// <summary>One kind of tune: its mode, the note it all hangs on, the eighths in a bar, how long one lasts, what goes under and who has the tune.</summary>
    sealed record Air(int[] Mode, int Root, int Beats, double Eighth, Under Under, Over Over);
    static Air[] Airs(Mood mood) => mood switch
    {
        Mood.Day => new Air[] { new(Dorian, 50, 6, 0.34, Under.Picked, Over.Turns), new(Aeolian, 52, 6, 0.38, Under.Hummed, Over.Pipe), new(Dorian, 55, 6, 0.33, Under.Picked, Over.Bell), new(Harmonic, 50, 6, 0.4, Under.Tolled, Over.Lute) },
        Mood.Night => new Air[] { new(Aeolian, 57, 6, 0.46, Under.Picked, Over.HighPipe), new(Phrygian, 52, 6, 0.52, Under.Hummed, Over.Bell), new(Harmonic, 50, 6, 0.5, Under.Tolled, Over.Pipe), new(Dorian, 50, 6, 0.46, Under.Hummed, Over.Lute) },
        Mood.Inn => new Air[] { new(Mixolydian, 55, 6, 0.17, Under.Dance, Over.Pipe), new(Dorian, 50, 6, 0.18, Under.Dance, Over.Turns), new(Dorian, 52, 6, 0.2, Under.Dance, Over.Lute) },
        _ => new Air[] { new(Aeolian, 50, 8, 0.19, Under.War, Over.Lute), new(Phrygian, 52, 8, 0.18, Under.War, Over.Lute) },
    };
    /// <summary>
    /// A tune in four-bar lines: chords in one of the old modes, a tune over them that lands on a note of the chord at each bar and steps between,
    /// and the last bar of a line held. The slow ones open on a hum and a far bell, and in the middle the tune falls away to bells alone. Which of
    /// the airs of its mood it is, <paramref name="which"/> says; the notes are the seed's.
    /// </summary>
    public static float[] Tune(Mood mood, int which, int seed)
    {
        var r = new Random(seed); var airs = Airs(mood); var (mode, root, beats, eighth, under, over) = airs[which % airs.Length];
        double Hertz(int degree, int octave) { int o = (int)Math.Floor(degree / 7.0); return 440 * Math.Pow(2, (root + mode[degree - o * 7] + 12 * (o + octave) - 69) / 12.0); }
        int[][] ways = mode == Phrygian ? new[] { new[] { 0, 1, 0, 0 }, new[] { 0, 6, 1, 0 }, new[] { 0, 3, 1, 0 } } : mode == Harmonic ? new[] { new[] { 0, 3, 4, 0 }, new[] { 0, 5, 4, 0 }, new[] { 0, 3, 0, 0 } }
            : under == Under.War ? new[] { new[] { 0, 0, 5, 6 }, new[] { 0, 5, 6, 0 } } : new[] { new[] { 0, 6, 3, 0 }, new[] { 0, 3, 6, 0 }, new[] { 0, 2, 6, 0 }, new[] { 0, 4, 6, 0 } };
        int[][] halves = beats == 8 ? new[] { new[] { 2, 2, 2, 2 }, new[] { 3, 3, 2 }, new[] { 4, 2, 2 } } : under == Under.Dance ? new[] { new[] { 1, 1, 1, 1, 1, 1 }, new[] { 2, 1, 2, 1 }, new[] { 2, 1, 1, 1, 1 } } : new[] { new[] { 2, 2, 2 }, new[] { 4, 2 }, new[] { 3, 1, 2 } };
        (int[] Chords, List<(int At, int Long, int Degree)> Notes) Line(int start)
        {
            var chords = ways[r.Next(ways.Length)]; var notes = new List<(int, int, int)>(); int now = start; var likes = halves[r.Next(halves.Length)];
            for (int bar = 0; bar < 4; bar++)
            {
                int at = bar * beats, chord = chords[bar]; if (bar == 3) { notes.Add((at, beats, chord)); break; }
                foreach (int len in r.Next(3) > 0 ? likes : halves[r.Next(halves.Length)])
                {
                    if (at % (beats / 2) == 0) { int near = now; now = Enumerable.Range(-3, 18).Where(d => ((d - chord) % 7 + 7) % 7 is 0 or 2 or 4).OrderBy(d => Math.Abs(d - near) + (d == near ? 1.5 : 0) + r.NextDouble()).First(); } else now += r.Next(5) switch { 0 => 2, 1 or 2 => 1, _ => -1 };
                    now = Math.Clamp(now, -2, 10); notes.Add((at, len, now)); at += len;
                }
            }
            return (chords, notes);
        }
        var a = Line(4); var b = Line(7); var c = Line(2); bool slow = under is Under.Picked or Under.Hummed or Under.Tolled;
        var lines = under switch { Under.War => new[] { a, a, b, a, c, c, b, b, a, a, b, a }, Under.Dance => new[] { a, a, b, a, c, c, b, a, a, a, b, a, c, b, b, a }, _ => new[] { a, a, b, a, c, c, b, a } };
        double barLong = beats * eighth; int opens = slow ? 4 : under == Under.Dance ? 2 : 0, ends = slow ? 3 : 1;
        var all = new float[(int)(((opens + lines.Length * 4 + ends) * barLong + 3) * Rate)];
        void Lay(float[] s, double at, double loud) { int from = Math.Max(0, (int)((at + 0.012 * r.NextDouble()) * Rate)); for (int i = 0; i < s.Length && from + i < all.Length; i++) all[from + i] += s[i] * (float)loud; }
        void Deep(int chord, double at, double loud) { Lay(Hum(barLong * 1.4, Hertz(chord, -1)), at, loud); Lay(Hum(barLong * 1.4, Hertz(chord + 4, -1)), at, loud * 0.5); }
        // Before the tune: the hum alone, and something far off struck twice.
        for (int bar = 0; bar < opens; bar++) { Deep(0, bar * barLong, 0.2); if (bar % 2 == 1) Lay(Chime(4, Hertz(bar == 1 ? 0 : 4, 1)), bar * barLong + barLong / 2, 0.22); }
        double starts = opens * barLong;
        for (int l = 0; l < lines.Length; l++)
        {
            var (chords, notes) = lines[l]; double from = starts + l * 4 * barLong; bool bare = lines[l] == c; bool sings = !slow || l != 0;
            for (int bar = 0; bar < 4; bar++)
            {
                int ch = chords[bar]; double at = from + bar * barLong;
                if (under == Under.War)
                {
                    Lay(Pipe(r, barLong, Hertz(ch, -1), 0.9), at, bare ? 0.08 : 0.16); for (int k = 0; k < beats; k++) { bool big = k is 0 or 3 or 6; if (big || !bare) Lay(Thud(r, 0.3, big ? 62 : 110, big ? 9 : 20), at + k * eighth, big ? 0.8 : 0.22 + 0.1 * r.NextDouble()); if (k % 2 == 0) Lay(Gut(eighth * 2, Hertz(ch, -1)), at + k * eighth, 0.4); }
                }
                else if (under == Under.Dance)
                {
                    foreach (int k in new[] { 0, 3 }) { Lay(Gut(0.8, Hertz(k == 0 ? ch : ch + 4, -1)), at + k * eighth, 0.5); foreach (int n in new[] { 0, 2, 4 }) Lay(Gut(0.4, Hertz(ch + n, 0)), at + (k + 2) * eighth + n * 0.006, 0.2); Lay(Thud(r, 0.2, 90, 18), at + k * eighth, bare ? 0.2 : 0.4); if (!bare) Lay(Hiss(r, 0.06, 3000, 60), at + (k + 2) * eighth, 0.25); }
                }
                else
                {
                    Deep(ch, at, bare || under == Under.Hummed ? 0.2 : 0.08);
                    int[] picks = { 0, 4, 7, 9, 7, 4 }; if (under == Under.Picked && !bare) for (int k = 0; k < beats; k += 1 + r.Next(2)) Lay(Gut(2.4, Hertz(ch + picks[k], -1)), at + k * eighth, k == 0 ? 0.45 : 0.22);
                    if (under == Under.Tolled) { Lay(Chime(3.5, Hertz(ch, 0)), at, 0.2); if (!bare) Lay(Gut(2.4, Hertz(ch + 4, -1)), at + 3 * eighth, 0.3); }
                }
            }
            if (bare) { foreach (var (at, len, degree) in notes) if (at % (beats / 2) == 0) Lay(Chime(3, Hertz(degree, 1)), from + at * eighth, under == Under.War ? 0.15 : 0.25); }
            else if (sings) foreach (var (at, len, degree) in notes)
            {
                var who = over != Over.Turns ? over : l % 2 == 1 ? Over.Pipe : Over.Lute; double h = Hertz(degree, under == Under.Dance ? 1 : 0), on = from + at * eighth, held = len * eighth;
                switch (who)
                {
                    case Over.Bell: Lay(Chime(Math.Max(2, held * 2), h * 2), on, 0.28); break;
                    case Over.Lute: Lay(Gut(Math.Max(0.6, held * 1.5), h), on, 0.5); break;
                    default: Lay(Pipe(r, held * 0.97, who == Over.HighPipe ? h * 2 : h, 0), on, under == Under.Dance ? 0.2 : 0.17); break;
                }
            }
        }
        // And after it the hum again, dying away.
        for (int bar = 0; bar < ends; bar++) Deep(0, starts + (lines.Length * 4 + bar) * barLong, 0.2 * (ends - bar) / ends);
        Lay(Chime(3, Hertz(0, 1)), starts + lines.Length * 4 * barLong, 0.25);
        return Level(all, 0.8f);
    }
    /// <summary>A small bell far off: its higher notes do not quite belong, and it shimmers as it dies.</summary>
    static float[] Chime(double seconds, double hertz)
    {
        var s = new float[(int)(seconds * Rate)]; foreach (var (times, loud) in new[] { (1.0, 1.0), (1.003, 0.7), (2.76, 0.25), (5.4, 0.08) }) { double w = Math.Tau * hertz * times / Rate, turn = 2 * Math.Cos(w), was = 0, now = Math.Sin(w), dies = Math.Exp(-(1.2 + 0.4 * times) / Rate), at = loud * 0.5; if (hertz * times > Rate * 0.45) continue; for (int i = 0; i < s.Length; i++) { s[i] += (float)(now * at); (was, now) = (now, turn * now - was); at *= dies; } }
        for (int i = 0; i < 80 && i < s.Length; i++) s[i] *= i / 80f; for (int i = 1; i < Rate / 50 && i < s.Length; i++) s[^i] *= i / (Rate / 50f); return s;
    }
    /// <summary>A low hum, as of voices a long way down: two notes a hair apart, swelling and sinking.</summary>
    static float[] Hum(double seconds, double hertz)
    {
        var s = new float[(int)(seconds * Rate)]; for (int i = 0; i < s.Length; i++) { double t = i / (double)Rate, w = Math.Tau * hertz * t, swell = Math.Sin(Math.PI * i / s.Length); s[i] = (float)((Math.Sin(w) + Math.Sin(w * 1.004) + 0.3 * Math.Sin(2 * w) + 0.15 * Math.Sin(3.01 * w)) * 0.4 * swell * swell); } return s;
    }
    /// <summary>A gut string in tune: the higher parts of it die first.</summary>
    static float[] Gut(double seconds, double hertz)
    {
        var s = new float[(int)(seconds * Rate)]; for (int k = 1; k <= 7 && hertz * k < Rate * 0.45; k++) { double w = Math.Tau * hertz * k / Rate, turn = 2 * Math.Cos(w), was = 0, now = Math.Sin(w) * Math.Sin(k * 0.7) / k, dies = Math.Exp(-(1.6 + 0.9 * k) / Rate), loud = 1; for (int i = 0; i < s.Length; i++) { s[i] += (float)(now * loud); (was, now) = (now, turn * now - was); loud *= dies; } }
        for (int i = 0; i < 40 && i < s.Length; i++) s[i] *= i / 40f; for (int i = 1; i < Rate / 50 && i < s.Length; i++) s[^i] *= i / (Rate / 50f); return s;
    }
    /// <summary>A wooden pipe, with breath in it and a slow shake once it is held. Reedy is how much it buzzes, as a bagpipe's drone does.</summary>
    static float[] Pipe(Random r, double seconds, double hertz, double reedy)
    {
        var s = new float[(int)(seconds * Rate)]; var breath = new Band(hertz * 2, 2); double at = 0; for (int i = 0; i < s.Length; i++) { double t = i / (double)Rate; at += hertz * (1 + 0.004 * Math.Min(1, t * 2) * Math.Sin(t * Math.Tau * 5)) / Rate; double w = at * Math.Tau; s[i] = (float)((Math.Sin(w) + (0.18 + reedy * 0.6) * Math.Sin(2 * w) + (0.1 + reedy * 0.5) * Math.Sin(3 * w) + reedy * 0.35 * Math.Sin(5 * w) + 0.04 * breath.Next(White(r))) * Math.Min(1, t / 0.05) * Math.Min(1, (seconds - t) / 0.06)); } return s;
    }
}
