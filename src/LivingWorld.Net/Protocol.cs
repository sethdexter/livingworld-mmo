using System.IO.Compression;
using System.Reflection;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>What the server tells a player's game.</summary>
enum Tells : byte { Welcome, Ground, Hour, Walkers, Near, Put, Heard, Stands, Page, Word, Things, Movers, Blow, Built, Site }
/// <summary>What a player's game tells the server. It may ask for anything; the server decides.</summary>
enum Asks : byte { At, Say, Do, Strike, Guard, Hand }

/// <summary>How somebody is moving, for others to see.</summary>
public enum Gait : byte { Stand, Walk, Run, Climb }

/// <summary>Another player as this one sees them. The number means nothing beyond this visit: it is not who they are.</summary>
public readonly record struct Other(int Id, float X, float Y, float Up, float Facing, Gait Gait, Busy Doing, Along Along, Arm Arm, Act Act, float Through);

/// <summary>What both ends agree on.</summary>
public static class Protocol
{
    public const int Port = 24610, SayAtMost = 200, DoAtMost = 120;
    /// <summary>How far off people and players are told of, and how far a voice carries, in metres.</summary>
    public const double SeesPeople = 500, SeesPlayers = 300, Hears = 25;
    /// <summary>The fastest anybody goes on foot, in metres a second, as the game has it.</summary>
    public const double Fastest = 7.5;
    /// <summary>Raise this when a message changes its meaning and not only its shape.</summary>
    const int Version = 6;

    /// <summary>
    /// The parts of an hour that everybody is sent, wherever they are. What is left out on purpose: the people (each player gets
    /// those near them), anybody's diary, and the prices, which a player has to go and find out.
    /// </summary>
    internal static readonly FieldInfo[] Parts = new[]
    {
        nameof(Frame.Places), nameof(Frame.Wear), nameof(Frame.Trees), nameof(Frame.Tents), nameof(Frame.Crossings), nameof(Frame.Works), nameof(Frame.Fields), nameof(Frame.Commons),
        nameof(Frame.Counters), nameof(Frame.Wall), nameof(Frame.Gates), nameof(Frame.Camps), nameof(Frame.Herds), nameof(Frame.Beds), nameof(Frame.Homes), nameof(Frame.HouseStages),
        nameof(Frame.HouseWork), nameof(Frame.HouseLived), nameof(Frame.Bodies),
    }.Select(n => typeof(Frame).GetField(n) ?? throw new MissingFieldException(nameof(Frame), n)).ToArray();

    /// <summary>What a game shows at the door. A server lets in only its own kind.</summary>
    public static readonly string Key = $"living-world {Version} {Wire.Shape(Parts.Select(p => p.FieldType).Append(typeof(Walker)).ToArray()):x16}";

    public static long HourOf(Frame f) => f.Day * 24L + f.Hour;

    /// <summary>One hour as the difference from another, packed.</summary>
    internal static byte[] Pack(Frame was, Frame now)
    {
        var bytes = new MemoryStream(); bytes.WriteByte((byte)Tells.Hour);
        using (var zip = new BrotliStream(bytes, CompressionLevel.Fastest, true)) using (var to = new BinaryWriter(new BufferedStream(zip, 1 << 16)))
        {
            to.Write(now.Day); to.Write((byte)now.Hour); to.Write((byte)now.Season); to.Write(now.Population); to.Write(now.Trolls);
            foreach (var part in Parts)
            {
                var a = (Array)part.GetValue(was)!; var b = (Array)part.GetValue(now)!; bool changed = !ReferenceEquals(a, b); to.Write(changed);
                if (changed) Wire.WriteChanges(to, a, b);
            }
        }
        return bytes.ToArray();
    }

    internal static Frame Unpack(Frame was, ReadOnlyMemory<byte> packed)
    {
        using var from = new BinaryReader(Open(packed)); var now = new Frame { Day = from.ReadInt32(), Hour = from.ReadByte(), Season = from.ReadByte(), Population = from.ReadInt32(), Trolls = from.ReadInt32() };
        foreach (var part in Parts) { var a = (Array)part.GetValue(was)!; part.SetValue(now, from.ReadBoolean() ? Wire.ReadChanges(from, a) : a); }
        return now;
    }

    internal static byte[] PackWalkers(long hour, IReadOnlyList<Walker> some)
    {
        var bytes = new MemoryStream(); bytes.WriteByte((byte)Tells.Walkers);
        using (var zip = new BrotliStream(bytes, CompressionLevel.Fastest, true)) using (var to = new BinaryWriter(new BufferedStream(zip, 1 << 16)))
        { to.Write(hour); to.Write(some.Count); foreach (var w in some) Wire.Write(to, typeof(Walker), w); }
        return bytes.ToArray();
    }
    internal static (long Hour, Walker[] Some) UnpackWalkers(ReadOnlyMemory<byte> packed)
    {
        using var from = new BinaryReader(Open(packed)); long hour = from.ReadInt64(); int n = from.ReadInt32(); if (n is < 0 or > 1_000_000) throw new InvalidDataException("Too many people.");
        var some = new Walker[n]; for (int i = 0; i < n; i++) some[i] = (Walker)Wire.Read(from, typeof(Walker))!; return (hour, some);
    }
    /// <summary>A page, or null for none.</summary>
    internal static byte[] PackPage(Sheet? page)
    {
        var bytes = new MemoryStream(); bytes.WriteByte((byte)Tells.Page);
        using (var zip = new BrotliStream(bytes, CompressionLevel.Fastest, true)) using (var to = new BinaryWriter(zip))
        {
            to.Write(page != null); if (page == null) return Done(); to.Write(page.Title); to.Write(page.Note); to.Write(page.Lines.Length);
            foreach (var l in page.Lines) { to.Write(l.Text); to.Write((byte)l.Knobs.Length); foreach (var k in l.Knobs) { to.Write(k.Id); to.Write(k.Label); to.Write(k.Can); } }
            return Done();
            byte[] Done() { to.Flush(); zip.Dispose(); return bytes.ToArray(); }
        }
    }
    internal static Sheet? UnpackPage(ReadOnlyMemory<byte> packed)
    {
        using var from = new BinaryReader(Open(packed)); if (!from.ReadBoolean()) return null; string title = from.ReadString(), note = from.ReadString(); int n = from.ReadInt32(); if (n is < 0 or > 1000) throw new InvalidDataException("Too long a page.");
        var lines = new Line[n]; for (int i = 0; i < n; i++) { string text = from.ReadString(); var knobs = new Knob[from.ReadByte()]; for (int k = 0; k < knobs.Length; k++) knobs[k] = new(from.ReadString(), from.ReadString(), from.ReadBoolean()); lines[i] = new(text, knobs); }
        return new(title, note, lines);
    }
    internal static MemoryStream Open(ReadOnlyMemory<byte> packed)
    {
        var all = new MemoryStream(); using (var zip = new BrotliStream(new MemoryStream(packed.ToArray()), CompressionMode.Decompress)) zip.CopyTo(all); all.Position = 0; return all;
    }

    /// <summary>Water too deep to wade, unless there is a bridge over it here. A brook can be waded.</summary>
    public static bool Deep(Land land, Frame f, Point p)
    {
        if (land.KindAt(p) is not (Terrain.Sea or Terrain.River)) return false;
        foreach (var c in f.Crossings)
        {
            double x = c.B.X - c.A.X, y = c.B.Y - c.A.Y, t = Math.Clamp(((p.X - c.A.X) * x + (p.Y - c.A.Y) * y) / Math.Max(1e-6, x * x + y * y), -0.05, 1.05);
            if (Map.Distance(p, new Point(c.A.X + x * t, c.A.Y + y * t)) < 2.4) return false;
        }
        return true;
    }

    /// <summary>
    /// What the ground of every cell is. Both ends grow the same land from the seed, but two kinds of machine may round differently, and
    /// a river must run in the same cell for everybody. Woods have come and gone since the first day, too. So the server's word is sent.
    /// </summary>
    internal static byte[] PackGround(Land land)
    {
        var bytes = new MemoryStream(); bytes.WriteByte((byte)Tells.Ground);
        using (var zip = new BrotliStream(bytes, CompressionLevel.Fastest, true)) zip.Write(Array.ConvertAll(land.Kind, k => (byte)k)); return bytes.ToArray();
    }
    internal static void UnpackGround(Land land, ReadOnlyMemory<byte> packed)
    {
        var all = Open(packed).ToArray(); if (all.Length != land.Kind.Length) throw new InvalidDataException("That is not a land of this size.");
        for (int i = 0; i < all.Length; i++) land.Kind[i] = (Terrain)all[i];
    }
}
