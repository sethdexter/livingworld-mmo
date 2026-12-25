using System.Numerics;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>
/// Where the walls of the land's own houses are, piece for piece as they stand and bend in the game, so that nobody walks through one.
/// A house is worked out when somebody first comes near it, and again when it has changed.
/// </summary>
sealed class HouseWalls
{
    // As the view stands and bends a house (Houses.Stand and Bend, Kit.PlanFor, Pal.Hash). No house reaches farther from the middle of its plot than this.
    const float HalfWidth = 4; const double Reach = 9; const int Square = 16;
    Home[] _homes = Array.Empty<Home>(); readonly Dictionary<(int, int), List<int>> _near = new(); readonly Dictionary<int, (Home Is, List<BuiltWall> Walls)> _known = new();
    static uint Hash(uint x) { x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; x ^= x >> 16; return x; }
    static int In(double x) => (int)Math.Floor(x / Square);

    public void Take(Home[] homes)
    {
        if (ReferenceEquals(homes, _homes)) return; _homes = homes; _near.Clear();
        for (int i = 0; i < homes.Length; i++) { if (!homes[i].Design.Drawn) continue; var key = (In(homes[i].Place.At.X), In(homes[i].Place.At.Y)); if (!_near.TryGetValue(key, out var some)) _near[key] = some = new(); some.Add(i); }
    }
    internal List<BuiltWall> Of(int i)
    {
        var h = _homes[i]; if (_known.TryGetValue(i, out var k) && k.Is == h) return k.Walls;
        // The kit's front door is toward +z, and theirs is toward the street.
        double turn = h.Place.Facing + Math.PI / 2, c = Math.Cos(turn), s = Math.Sin(turn); var at = h.Place.At; var wonk = new Wonk((int)(Hash((uint)i) % Wonk.Seeds), HalfWidth, h.Design.Storeys * Lots.Storey);
        var walls = Yards.Standing(null, h.Standing ?? Architect.Draw(h.Design, out _), v => { var b = wonk.Bend(v); return new(at.X + b.X * c + b.Z * s, at.Y + b.X * s - b.Z * c); }); _known[i] = (h, walls); return walls;
    }
    /// <summary>Whether a spot is on the plot of a house.</summary>
    public bool Near(Point p)
    {
        for (int x = In(p.X - Reach); x <= In(p.X + Reach); x++) for (int y = In(p.Y - Reach); y <= In(p.Y + Reach); y++) if (_near.TryGetValue((x, y), out var some)) foreach (int i in some) if (Map.Distance(_homes[i].Place.At, p) < Reach) return true; return false;
    }
    /// <summary>Whether a wall of a house stands between two spots.</summary>
    public bool Between(Point a, Point b, double up)
    {
        for (int x = In(Math.Min(a.X, b.X) - Reach); x <= In(Math.Max(a.X, b.X) + Reach); x++) for (int y = In(Math.Min(a.Y, b.Y) - Reach); y <= In(Math.Max(a.Y, b.Y) + Reach); y++)
            if (_near.TryGetValue((x, y), out var some)) foreach (int i in some) foreach (var w in Of(i)) if (w.Stops(a, b, up, false)) return true;
        return false;
    }
}
