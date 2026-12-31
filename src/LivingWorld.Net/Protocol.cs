using System.IO.Compression;
using System.Reflection;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>What the server tells a player's game.</summary>
enum Tells : byte { Welcome, Ground, Hour, Folk, Put, Heard, Stands, Page, Word, Things, Blow, Built, Site, Body, Aims, Pegs, Doors, Bag, Marks, Tree, Seams }
/// <summary>What a player's game tells the server. It may ask for anything; the server decides.</summary>
enum Asks : byte { At, Say, Do, Strike, Guard, Hand, Note, Spring }

/// <summary>How somebody is moving, for others to see. Crouch is low, Sneak is quiet and upright, Creep is both at once.</summary>
public enum Gait : byte { Stand, Walk, Run, Climb, Crouch, Sneak, Creep }

/// <summary>What both ends agree on.</summary>
public static class Protocol
{
    public const int Port = 24610, SayAtMost = 200, NoteAtMost = 600, DoAtMost = 200;
    /// <summary>How far off people are told of, and workshops and heaps, and how far a voice carries, in metres.</summary>
    public const double SeesPeople = 500, SeesThings = 300;
    /// <summary>How far a whisper, plain talk and a yell carry, in metres. A wall between halves it and breaks the words; a whisper does not pass one.</summary>
    public const double Whispers = 3, Talks = 15, Yells = 80;
    public static double Carries(int loud) => loud <= 0 ? Whispers : loud == 1 ? Talks : Yells;
    /// <summary>What comes through a wall: about half the words, the same ones for the same hearer.</summary>
    public static string Broken(string text, int hearer)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries); var got = new List<string>();
        for (int i = 0; i < words.Length; i++) { bool heard = ((uint)(i * 7919 + hearer * 104729 + words[i].Length * 31 + words.Length) * 2654435761u >> 16) % 100 < 45; if (heard) got.Add(words[i]); else if (got.Count == 0 || got[^1] != "…") got.Add("…"); }
        return string.Join(" ", got);
    }
    /// <summary>How far off somebody under a roof is told of: near enough to look in at the door or a window, or to be in the room with them.</summary>
    public const double SeesIndoors = 60;
    /// <summary>The fastest anybody goes on foot, in metres a second, as the game has it.</summary>
    /// <summary>The share of their pace somebody keeps who crouches, sneaks, or both.</summary>
    public const double SlyPace = 0.5;
    public const double Fastest = 4.2;
    /// <summary>What a horse's or a cart's pace is reckoned from, in metres a second: a rider at full tilt goes this and as much again.</summary>
    public const double RidesBy = 7.5;
    /// <summary>A walk as a part of a run: whoever has a cart with them goes no faster than they walk.</summary>
    public const double WalksOfARun = 0.56;
    /// <summary>Raise this when a message changes its meaning and not only its shape.</summary>
    /// <summary>The longest password a land can have, in letters.</summary>
    public const int PasswordAtMost = 64;
    const int Version = 83;
    public const int MiningStrokes = 8; // estimated
    /// <summary>How many of the last steps a player's game tells of each time.</summary>
    internal const int Steps = 6;

    /// <summary>
    /// The parts of an hour that everybody is sent, wherever they are. What is left out on purpose: the people and the dead (each player
    /// is told of those in sight, see <see cref="Folk"/>), anybody's diary, and the prices, which a player has to go and find out.
    /// </summary>
    internal static readonly FieldInfo[] Parts = new[]
    {
        nameof(Frame.Places), nameof(Frame.Wear), nameof(Frame.Trees), nameof(Frame.Tents), nameof(Frame.Crossings), nameof(Frame.Works), nameof(Frame.Fields), nameof(Frame.Commons),
        nameof(Frame.Counters), nameof(Frame.Wall), nameof(Frame.Gates), nameof(Frame.Camps), nameof(Frame.Gallows), nameof(Frame.TaxChests), nameof(Frame.Herds), nameof(Frame.Beds), nameof(Frame.Homes), nameof(Frame.HouseStages),
        nameof(Frame.HouseWork), nameof(Frame.HouseLived), nameof(Frame.HouseLocked),
    }.Select(n => typeof(Frame).GetField(n) ?? throw new MissingFieldException(nameof(Frame), n)).ToArray();

    /// <summary>What a game shows at the door. A server lets in only its own kind.</summary>
    public static readonly string Key = $"living-world {Version} {Wire.Shape(Parts.Select(p => p.FieldType).ToArray()):x16}";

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

    /// <summary>A page, or null for none.</summary>
    internal static byte[] PackPage(Sheet? page)
    {
        var bytes = new MemoryStream(); bytes.WriteByte((byte)Tells.Page);
        using (var zip = new BrotliStream(bytes, CompressionLevel.Fastest, true)) using (var to = new BinaryWriter(zip))
        {
            to.Write(page != null); if (page == null) return Done(); to.Write(page.Title); to.Write(page.Note); to.Write(page.Lines.Length);
            foreach (var l in page.Lines) { to.Write(l.Text); to.Write((byte)l.Knobs.Length); foreach (var k in l.Knobs) { to.Write(k.Id); to.Write(k.Label); to.Write(k.Can); } }
            to.Write(page.Box != null); if (page.Box is not { } b) return Done();
            foreach (var side in new[] { b.Yours, b.Theirs }) { to.Write((byte)side.Length); foreach (var g in side) { to.Write((byte)g.What); to.Write(g.Have); to.Write(g.Put); to.Write(g.Worth); } }
            foreach (long n in new[] { b.Purse, b.Coins, b.TheirPurse, b.TheirCoins }) to.Write(n); foreach (bool y in new[] { b.Take, b.Even, b.Can, b.Shook, b.TheyShook }) to.Write(y); to.Write(b.Named); to.Write(b.InKind); to.Write(b.Says); to.Write(b.Stamp); to.Write((byte)b.Pledges.Length); foreach (var p in b.Pledges) { to.Write(p.Id); to.Write(p.Name); to.Write(p.Worth); to.Write(p.Yours); to.Write(p.Put); }
            return Done();
            byte[] Done() { to.Flush(); zip.Dispose(); return bytes.ToArray(); }
        }
    }
    internal static Sheet? UnpackPage(ReadOnlyMemory<byte> packed)
    {
        using var from = new BinaryReader(Open(packed)); if (!from.ReadBoolean()) return null; string title = from.ReadString(), note = from.ReadString(); int n = from.ReadInt32(); if (n is < 0 or > 1000) throw new InvalidDataException("Too long a page.");
        var lines = new Line[n]; for (int i = 0; i < n; i++) { string text = from.ReadString(); var knobs = new Knob[from.ReadByte()]; for (int k = 0; k < knobs.Length; k++) knobs[k] = new(from.ReadString(), from.ReadString(), from.ReadBoolean()); lines[i] = new(text, knobs); }
        if (!from.ReadBoolean()) return new(title, note, lines);
        Good[] Side() { var side = new Good[from.ReadByte()]; for (int i = 0; i < side.Length; i++) side[i] = new((Ware)from.ReadByte(), from.ReadInt32(), from.ReadInt32(), from.ReadString()); return side; }
        var yours = Side(); var theirs = Side(); long purse = from.ReadInt64(), coins = from.ReadInt64(), theirPurse = from.ReadInt64(), theirCoins = from.ReadInt64(); bool take = from.ReadBoolean(), even = from.ReadBoolean(), can = from.ReadBoolean(), shook = from.ReadBoolean(), theyShook = from.ReadBoolean(), named = from.ReadBoolean(), inKind = from.ReadBoolean();
        return new(title, note, lines, new(yours, theirs, purse, coins, theirPurse, theirCoins, take, from.ReadString(), even, can, shook, theyShook, from.ReadInt32(), Pledges(), named, inKind));
        Pledge[] Pledges() { var all = new Pledge[from.ReadByte()]; for (int i = 0; i < all.Length; i++) all[i] = new(from.ReadString(), from.ReadString(), from.ReadString(), from.ReadBoolean(), from.ReadBoolean()); return all; }
    }
    internal static MemoryStream Open(ReadOnlyMemory<byte> packed)
    {
        var all = new MemoryStream(); using (var zip = new BrotliStream(new MemoryStream(packed.ToArray()), CompressionMode.Decompress)) zip.CopyTo(all); all.Position = 0; return all;
    }

    /// <summary>Water too deep to wade, unless there is a bridge over it here, or it is a river frozen hard. A brook can be waded.</summary>
    public static bool Deep(Land land, Frame f, Point p)
    {
        var kind = land.KindAt(p); if (kind is not (Terrain.Sea or Terrain.River) || kind == Terrain.River && LivingWorld.Sim.Sky.Iced(land.Seed, f.Day)) return false;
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
