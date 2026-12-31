namespace LivingWorld.Sim;

/// <summary>
/// The land's own carts as they are seen. A household's cart stands by its house. Whoever takes it for the day (<see cref="Realm.HasTheCart"/>) walks to
/// it, goes off with it, leaves it by the work or the stall, and brings it home. It is always in one place: with somebody, or standing where they left it.
/// </summary>
public sealed partial class RealmFrames
{
    sealed class CartIs { public Point At, Home; public float Facing, HomeFacing; public int Kg; public Team By; public bool Out; public float Since; }
    readonly Dictionary<int, CartIs> _carts = new(); readonly List<CartStands> _stood = new();

    /// <summary>How far before its axle whoever leads it walks: hands are on the shafts, and a beast goes between.</summary>
    static double Leads(Team by) => by is Team.Ox or Team.Horse ? 5.65 : 2.85;
    static double Drags(Errand? e) => e == null ? 1 : Realm.CartPace(e.By, e.Kg);
    static Point Ahead(Point at, double facing, double by) => new(at.X + by * Math.Cos(facing), at.Y + by * Math.Sin(facing));

    /// <summary>Every morning: which households have a cart at home, and where it stands there.</summary>
    void Carts(int day, Dictionary<int, Counter> minding)
    {
        var r = Realm; foreach (var (who, c) in minding) if (c.Family >= 0 && r.Souls[who].Family == c.Family) r.ToTheStall(r.Families[c.Family], who, Map.Distance(r.HomeOf(r.Families[c.Family]), c.At));
        foreach (var f in r.Families)
        {
            // On the road with a trader it is not at home, and where it is worn out or sold there is none. One that went to pieces today is still out on its last day.
            if (f.Gone || !(f.HasCart || Realm.HasTheCart(f, day) >= 0) || f.Went != null || f.Trip is { Packed: true }) { _carts.Remove(f.Id); continue; }
            if (_carts.TryGetValue(f.Id, out var c) && c.Out && f.Members.Exists(i => _beings.TryGetValue(i, out var b) && b.Going is { By: not Team.None })) continue;       // still on the way with it
            var home = r.HomeOf(f);
            if (c == null || Map.Distance(c.Home, home) > 16 || !Fits(r.Places[f.Place], f.Id, c.Home, c.HomeFacing)) { if (ByTheHouse(f, home) is not { } spot) { _carts.Remove(f.Id); continue; } _carts[f.Id] = c = new() { Home = spot.At, HomeFacing = (float)spot.Facing }; }
            c.At = c.Home; c.Facing = c.HomeFacing; c.Kg = 0; c.By = Team.None; c.Out = false;
        }
    }

    /// <summary>
    /// Open ground for an idle cart: round the back of the house, out of the lane, and only if there is no room there, to the side or the front.
    /// Never on the doorstep, and clear of what stands there. Null where houses crowd so close that there is none.
    /// </summary>
    (Point At, double Facing)? ByTheHouse(Family f, Point home)
    {
        var s = Realm.Places[f.Place]; bool house = Realm.Roofed(f); var (door, turn) = house ? (f.Home!.Pitch.Door, f.Home.Pitch.Place.Facing) : (home, (double)f.Tent.Facing);
        var middle = house ? f.Home!.Pitch.Place.At : home; double back = Map.Distance(door, middle) > 0.5 ? Math.Atan2(middle.Y - door.Y, middle.X - door.X) : turn + Math.PI;
        // The angles from straight behind, out to either side in turn: the first pass keeps to the back half.
        foreach (var (first, last) in new[] { (0, 7), (7, 14) })
            for (double far = 3.5; far <= 14; far += 1.5) for (int k = first; k < last; k++)
            {
                double a = back + (k + 1) / 2 * (k % 2 == 0 ? -1 : 1) * 2 * Math.PI / 14; var q = Ahead(middle, a, far); if (Map.Distance(q, home) > 15 || Map.Distance(q, door) < 3.5) continue;
                for (int side = 0; side < 2; side++) if (Fits(s, f.Id, q, turn + side * Math.PI / 2)) return (q, turn + side * Math.PI / 2);
            }
        return null;
    }
    bool Fits(Settlement s, int family, Point at, double facing)
    {
        for (double x = -1.6; x <= 3.2; x += 0.8) for (int y = -1; y <= 1; y++) { var q = Ahead(Ahead(at, facing, x), facing + Math.PI / 2, y * 1.1); if (Realm.Land.Wet(q) || !s.Streets.Open(q)) return false; }
        foreach (var (id, c) in _carts) if (id != family && (Map.Distance(c.Home, at) < 4 || c.At != c.Home && Map.Distance(c.At, at) < 4)) return false;
        foreach (var (_, c) in _counters) if (Map.Distance(c.At, at) < 3.2) return false;
        foreach (var w in Realm.Works) if (w.Plan is "well" or "notice_board" && Map.Distance(w.Place.At, at) < 4) return false;
        return true;
    }

    /// <summary>They walk to the cart and go off with it, to a spot near where they are bound. False if it is not theirs today, and then they just go.</summary>
    bool OutWithTheCart(Being b, Family f, int id, double leaves, Point to, int day)
    {
        if (Realm.HasTheCart(f, day) != id || !_carts.TryGetValue(f.Id, out var c) || c.Out) return false;
        var s = Realm.Places[f.Place]; double from = Math.Atan2(c.Home.Y - to.Y, c.Home.X - to.X), ahead = Leads(f.HaulsBy); Point? stop = null;
        for (double far = 3; far <= 12 && stop == null; far += 1.5) for (int k = 0; k < 9 && stop == null; k++) { double a = from + (k + 1) / 2 * (k % 2 == 0 ? 0.35 : -0.35); var q = Ahead(to, a, far); if (Fits(s, f.Id, q, a + Math.PI)) stop = Ahead(q, a + Math.PI, Math.Min(ahead, far)); }
        if (stop is not { } there) return false;
        b.Day.Enqueue(new Errand { Leaves = leaves, To = Ahead(c.Home, c.HomeFacing, ahead), Fetches = true, By = Team.None, Says = "" });
        b.Day.Enqueue(new Errand { Leaves = leaves, To = there, By = f.HaulsBy, Kg = f.HaulsOut ? (int)f.HaulsKg : 0, Says = f.HaulsOut ? "Takes the cart, loaded" : "Takes the cart" }); return true;
    }
    void HomeWithTheCart(Being b, Family f, double leaves, string says)
    {
        if (!_carts.TryGetValue(f.Id, out var c)) return;
        b.Day.Enqueue(new Errand { Leaves = leaves, To = c.At, Fetches = true, Says = "" });
        b.Day.Enqueue(new Errand { Leaves = leaves, To = Ahead(c.Home, c.HomeFacing, Leads(f.HaulsBy)), By = f.HaulsBy, Home = true, Kg = f.HaulsOut ? (int)(f.HaulsKg * 0.2) : (int)f.HaulsKg, Says = says });
    }
    /// <summary>Where the cart stands is known only when somebody goes for it. False if there is nothing to go for.</summary>
    bool Readies(int id, Errand e)
    {
        if (!e.Fetches && e.By == Team.None) return true; int family = id >= 0 && id < Realm.Souls.Count ? Realm.Souls[id].Family : -1; if (!_carts.TryGetValue(family, out var c)) { e.By = Team.None; return !e.Fetches; }
        if (e.Fetches) e.To = Ahead(c.At, c.Facing, Leads(Realm.Families[family].HaulsBy)); return true;
    }

    void CartsStand() { _stood.Clear(); foreach (var c in _carts.Values) c.Since = 0; }
    /// <summary>The cart leaves its place as they reach that part of their way, and stands again where they stop.</summary>
    void Hauled(ref Walker w, List<(double From, double Until, Errand With, bool Sets, bool Stops)> all)
    {
        int family = Realm.Souls[w.Id].Family; if (!_carts.TryGetValue(family, out var c)) return; var at = w; w.Hauls = new();
        foreach (var (from, until, e, sets, stops) in all)
        {
            float a = When(from, true), z = When(until, false); if (sets && !c.Out) { if (a > c.Since) _stood.Add(new(family, c.At, c.Facing, c.Kg, c.By, c.Since, a)); }
            c.Out = true; w.Hauls.Add(new(a, stops ? z : 2, e.By, e.Kg)); if (!stops) continue;
            var end = TownPlan.Along(w.Path!, w.Metres0 + until); var before = TownPlan.Along(w.Path!, Math.Max(0, w.Metres0 + until - 3)); double facing = Map.Distance(end, before) > 0.2 ? Math.Atan2(end.Y - before.Y, end.X - before.X) : c.Facing;
            (c.At, c.Facing) = e.Home ? (c.Home, c.HomeFacing) : (Ahead(end, facing, -Leads(e.By)), (float)facing); c.Out = false; c.Since = z; c.By = e.Home ? Team.None : e.By; c.Kg = e.Home || e.Kg > 0 ? 0 : (int)Realm.Families[family].HaulsKg / 2; if (!e.Home && e.Kg > 0) c.Kg = e.Kg / 2;
        }
        // The part of the hour at which they have come so far: the way is walked evenly but for the stops on it.
        float When(double metres, bool last)
        {
            double lo = 0, hi = 1; for (int i = 0; i < 22; i++) { double mid = (lo + hi) / 2, gone = at.Gone(mid, out _) - at.Metres0; if (last ? gone <= metres + 1e-6 : gone < metres - 1e-6) lo = mid; else hi = mid; }
            return (float)hi;
        }
    }
    CartStands[] Standing() { foreach (var (family, c) in _carts) if (!c.Out && c.Since < 1) _stood.Add(new(family, c.At, c.Facing, c.Kg, c.By, c.Since, 2)); return _stood.ToArray(); }
}
