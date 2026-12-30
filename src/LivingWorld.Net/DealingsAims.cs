using System.IO.Compression;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>A job somebody has taken on: what to send back to be shown the way to it, what it is, how it stands, and whether that is the way being shown.</summary>
public readonly record struct InHand(string Id, string What, string Why, bool On);
/// <summary>What a player could do: their jobs, what is worth doing near by, what they could work towards for a season or a year, and which of those they have set their heart on.</summary>
/// <param name="Here">How far off each is, is left to the game, which knows better where they are.</param>
public sealed record Aims(InHand[] Jobs, Prospect[] Here, Ambition[] Long, string Heart)
{
    public static readonly Aims None = new(Array.Empty<InHand>(), Array.Empty<Prospect>(), Array.Empty<Ambition>(), "");
    /// <summary>What to keep in sight of the long run: what they set their heart on, or else what they are furthest along with.</summary>
    public Ambition? Foremost => Long.FirstOrDefault(a => a.Id == Heart && !a.Whole) ?? Long.Where(a => !a.Whole).MaxBy(a => a.Steps + a.Part);

    internal byte[] Pack()
    {
        var bytes = new MemoryStream(); bytes.WriteByte((byte)Tells.Aims);
        using (var zip = new BrotliStream(bytes, CompressionLevel.Fastest, true)) using (var to = new BinaryWriter(zip))
        {
            to.Write(Heart); to.Write((byte)Jobs.Length); foreach (var j in Jobs) { to.Write(j.Id); to.Write(j.What); to.Write(j.Why); to.Write(j.On); }
            to.Write((byte)Here.Length); foreach (var p in Here) { to.Write(p.Id); to.Write((byte)p.Kind); to.Write(p.What); to.Write(p.Why); to.Write((float)p.At.X); to.Write((float)p.At.Y); to.Write(p.Pay); to.Write((byte)p.Danger); }
            to.Write((byte)Long.Length); foreach (var a in Long) { to.Write(a.Id); to.Write(a.What); to.Write(a.Why); to.Write((byte)a.Rungs.Count); foreach (var r in a.Rungs) { to.Write(r.What); to.Write(r.How); to.Write(r.Done); to.Write((float)Math.Round(r.Part, 2)); } }
        }
        return bytes.ToArray();
    }
    internal static Aims Unpack(ReadOnlyMemory<byte> packed)
    {
        using var from = new BinaryReader(Protocol.Open(packed)); string heart = from.ReadString(); var jobs = new InHand[from.ReadByte()]; for (int i = 0; i < jobs.Length; i++) jobs[i] = new(from.ReadString(), from.ReadString(), from.ReadString(), from.ReadBoolean());
        var here = new Prospect[from.ReadByte()]; for (int i = 0; i < here.Length; i++) here[i] = new(from.ReadString(), (ProspectKind)from.ReadByte(), from.ReadString(), from.ReadString(), new(from.ReadSingle(), from.ReadSingle()), from.ReadInt64(), from.ReadByte(), 0);
        var far = new Ambition[from.ReadByte()];
        for (int i = 0; i < far.Length; i++) { string id = from.ReadString(), what = from.ReadString(), why = from.ReadString(); var rungs = new Rung[from.ReadByte()]; for (int k = 0; k < rungs.Length; k++) rungs[k] = new(from.ReadString(), from.ReadString(), from.ReadBoolean(), from.ReadSingle()); far[i] = new(id, what, why, rungs); }
        return new(jobs, here, far, heart);
    }
}

sealed partial class Dealings
{
    /// <summary>What they could do, seen from where they are. It is some work to find out, so it is not asked for at every step.</summary>
    public Aims Aims()
    {
        var jobs = Mine().Take(20).Select(t => { int left = t.Due - _realm.Day; return new InHand("way:" + Name(t.Job), InKind(t.Job.Text.TrimEnd('.')), InKind($"{t.Job.Pay:N0} coins") + $", {(left <= 0 ? "due today" : left == 1 ? "1 day left" : $"{left} days left")}. {(Ready(t) ? "Go and " + What(t.Job) : $"You need {t.Job.Count - t.Did} {Realm.Named(t.Job.What)}")}.", _heading == t); }).ToArray();
        // The days belong to everybody here, so nobody can let them go by.
        var far = _realm.Ambitions(Me, At).Select(a => a.Id != "land" ? a : a with { Rungs = a.Rungs.Select(r => r with { How = r.How.Replace(" When it wants nothing, F there lets the days go by.", "") }).ToArray() }).ToArray();
        _couldHave = Seeks ? _realm.LandFor(Me, At)?.Edge : null; Longs = far.Select(a => a.Id).ToHashSet(); return new(jobs, _realm.Prospects(Me, At, Now.Hour).Select(p => p with { What = InKind(p.What), Why = InKind(p.Why) }).ToArray(), far.Select(a => a with { Why = InKind(a.Why), Rungs = a.Rungs.Select(r => r with { What = InKind(r.What), How = InKind(r.How) }).ToArray() }).ToArray(), Me.HeartOn);
    }
    /// <summary>What they were last told they could work towards.</summary>
    HashSet<string> Longs = new();
    /// <summary>Something picked from those lists. True if it was that.</summary>
    bool AimDo(string what)
    {
        if (what.StartsWith("way:")) { if (Mine().FirstOrDefault(t => "way:" + Name(t.Job) == what) is { } picked) { _heading = picked; _toDoor = -1; _toLand = null; } return true; }
        if (!what.StartsWith("heart:")) return false; string id = what[6..]; if (Longs.Contains(id)) _realm.SetHeart(Me, id); return true;
    }
}
