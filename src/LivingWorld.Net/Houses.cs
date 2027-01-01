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
    Home[] _homes = Array.Empty<Home>(); readonly Dictionary<(int, int), List<int>> _near = new(); readonly Dictionary<int, (Home Is, List<BuiltWall> Walls, List<BuiltWall> Doors)> _known = new();
    static uint Hash(uint x) { x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; x ^= x >> 16; return x; }
    static int In(double x) => (int)Math.Floor(x / Square);

    public void Take(Home[] homes)
    {
        if (ReferenceEquals(homes, _homes)) return; _homes = homes; _near.Clear();
        for (int i = 0; i < homes.Length; i++) { if (!homes[i].Design.Drawn) continue; var key = (In(homes[i].Place.At.X), In(homes[i].Place.At.Y)); if (!_near.TryGetValue(key, out var some)) _near[key] = some = new(); some.Add(i); }
    }
    /// <summary>The buildings whose door stands open: a home by its place among the homes, whatever was put up together by -1 less its number. The rest are shut.
    /// shortcut: one door to a building, and all are shut when the server starts; keep them with the land once that is noticed.</summary>
    public readonly HashSet<int> Open = new();
    /// <summary>Where a building with a number of that kind stands, or null if there is none.</summary>
    public Point? PlaceOf(int key, Frame now)
    {
        if (key >= 0) return key < now.Homes.Length && now.Homes[key].Design.Drawn ? now.Homes[key].Place.At : null; foreach (var w in now.Works) if (w.Id == -1 - key) return w.Place.At; return null;
    }
    /// <summary>The door nearest to a spot, within so many metres, of a finished home or of anything put up together that has one.</summary>
    public (int Key, Point At)? DoorBy(Point p, Frame now, double within)
    {
        Take(now.Homes); (int, Point)? best = null; void See(int key, Point at) { double far = Map.Distance(at, p); if (far < within) { within = far; best = (key, at); } }
        for (int x = In(p.X - Reach); x <= In(p.X + Reach); x++) for (int y = In(p.Y - Reach); y <= In(p.Y + Reach); y++) if (_near.TryGetValue((x, y), out var some)) foreach (int i in some) if (Map.Distance(_homes[i].Place.At, p) < Reach + within) foreach (var d in At(i).Doors) See(i, Map.Between(d.A, d.B, 0.5));
        foreach (var w in now.Works) if (w.Standing >= w.Pieces && Map.Distance(w.Place.At, p) < 24 && Rooms.OfPlan(w.Plan)?.Door is { } door) See(-1 - w.Id, Rooms.On(w.Place, door).At); return best;
    }
    internal List<BuiltWall> Of(int i) => At(i).Walls;
    (List<BuiltWall> Walls, List<BuiltWall> Doors) At(int i)
    {
        var h = _homes[i]; if (_known.TryGetValue(i, out var k) && k.Is == h) return (k.Walls, k.Doors);
        // The kit's front door is toward +z, and theirs is toward the street.
        double turn = h.Place.Facing + Math.PI / 2, c = Math.Cos(turn), s = Math.Sin(turn); var at = h.Place.At; var wonk = new Wonk((int)(Hash((uint)i) % Wonk.Seeds), HalfWidth, h.Design.Storeys * Lots.Storey);
        Point On(Vector3 v) { var b = wonk.Bend(v); return new(at.X + b.X * c + b.Z * s, at.Y + b.X * s - b.Z * c); }
        var pieces = h.Standing ?? Architect.Draw(h.Design, out _); var walls = Yards.Standing(null, pieces, On); var doors = new List<BuiltWall>();
        // A house being built or mended has its door as soon as that piece stands. The wall beside a door gives way a little at its end, so the door reaches over it.
        foreach (var p in pieces) if (Yards.IsDoor(p)) { var (a, b) = Yards.Line(p); var more = Vector2.Normalize(b - a) * 0.25f; doors.Add(new(null, On(new(a.X - more.X, 1, a.Y - more.Y)), On(new(b.X + more.X, 1, b.Y + more.Y)), 0, Lots.Storey)); }
        _known[i] = (h, walls, doors); return (walls, doors);
    }
    /// <summary>Whether a spot is within a home's walls, and not merely on its ground: there is wall or door on all four sides of it.</summary>
    public bool Inside(int i, Point p, Frame now)
    {
        Take(now.Homes); if (i < 0 || i >= _homes.Length || !_homes[i].Design.Drawn) return false; var (walls, doors) = At(i); double facing = _homes[i].Place.Facing;
        for (int side = 0; side < 4; side++)
        {
            var far = new Point(p.X + Math.Cos(facing + side * Math.PI / 2) * 2 * Reach, p.Y + Math.Sin(facing + side * Math.PI / 2) * 2 * Reach);
            if (!walls.Any(w => w.Stops(p, far, 0, false)) && !doors.Any(w => w.Stops(p, far, 0, false))) return false;
        }
        return true;
    }
    /// <summary>Whether a spot is on the plot of a house.</summary>
    public bool Near(Point p)
    {
        for (int x = In(p.X - Reach); x <= In(p.X + Reach); x++) for (int y = In(p.Y - Reach); y <= In(p.Y + Reach); y++) if (_near.TryGetValue((x, y), out var some)) foreach (int i in some) if (Map.Distance(_homes[i].Place.At, p) < Reach) return true; return false;
    }
    /// <summary>Highest height a nearby house can bear at a spot: upper floors only inside multi-storey homes.</summary>
    public float TopAt(Point p, Frame now)
    {
        Take(now.Homes); float top = 0;
        for (int x = In(p.X - Reach); x <= In(p.X + Reach); x++) for (int y = In(p.Y - Reach); y <= In(p.Y + Reach); y++)
            if (_near.TryGetValue((x, y), out var some)) foreach (int i in some) if (Map.Distance(_homes[i].Place.At, p) < Reach)
                top = Math.Max(top, _homes[i].Design.Storeys > 1 && Inside(i, p, now) ? (_homes[i].Design.Storeys - 1) * Lots.Storey + 1.0f : 1.0f);
        return top;
    }
    /// <summary>Whether a wall of a house stands between two spots, or a door that is shut.</summary>
    public bool Between(Point a, Point b, double up, bool doors = true)
    {
        for (int x = In(Math.Min(a.X, b.X) - Reach); x <= In(Math.Max(a.X, b.X) + Reach); x++) for (int y = In(Math.Min(a.Y, b.Y) - Reach); y <= In(Math.Max(a.Y, b.Y) + Reach); y++)
            if (_near.TryGetValue((x, y), out var some)) foreach (int i in some) { foreach (var w in Of(i)) if (w.Stops(a, b, up, false)) return true; if (doors && !Open.Contains(i)) foreach (var w in At(i).Doors) if (w.Stops(a, b, up, false)) return true; }
        return false;
    }
}
