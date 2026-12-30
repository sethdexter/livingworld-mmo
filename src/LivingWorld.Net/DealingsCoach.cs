using LivingWorld.Sim;

namespace LivingWorld.Net;

/// <summary>
/// Passenger wagons, for whoever plays: asking at one that stands, paying for a seat or for the whole wagon, sitting in it and riding where it goes.
/// The wagon is a household's of the land, with their own horse and one of them driving; it goes when what has been paid covers the going.
/// </summary>
sealed partial class Dealings
{
    /// <summary>Where the passengers sit in the open wagon, from the front: across and along from its middle (godot/kit/vehicles.json, coach_open).</summary>
    static readonly (double X, double Z)[] Benches = { (-0.42, 0.6), (0.42, 0.6), (-0.42, -0.5), (0.42, -0.5), (-0.42, -1.6), (0.42, -1.6), (0.35, 1.74) };      // the last is the driver's
    /// <summary>How far behind the horse the middle of the wagon rolls (the pull and the king pin of coach_open), and how far a sitter's feet are below the seat.</summary>
    const double BehindHorse = 4.1;
    /// <summary>Where somebody on a bench is, and how high, for a wagon whose horse is at a place facing a way. Benches fill from the front. The last centimetres of the height say which bench it is (Folk.BenchTold).</summary>
    internal static (Point At, double Up) BenchAt(Point horse, double facing, int bench, double aside = 0)
    {
        bench = Math.Clamp(bench, 0, Benches.Length - 1); var (x, z) = Benches[bench]; x += Math.Sign(x) * aside; double back = BehindHorse - z, c = Math.Cos(facing), s = Math.Sin(facing);
        return (new(horse.X - back * c + x * s, horse.Y - back * s - x * c), Folk.RidesHigh + bench * 0.01 + 0.001);
    }

    /// <summary>Where somebody gets down: beside their bench, or at the nearest other bench or side from which it is not into a house or water.</summary>
    static Point DownBy(Realm realm, Point horse, double facing, int bench)
    {
        for (double aside = 1.5; aside < 4; aside++) for (int k = 0; k < 6; k++) if (BenchAt(horse, facing, (bench + k) % 6, aside).At is var p && realm.Clear(p)) return p;
        return BenchAt(horse, facing, bench, 1.5).At;
    }

    int _rides = -1;
    /// <summary>The wagon within reach: one that stands idle, or today's before it leaves and after it has come in. With where it is seen.</summary>
    (Coach C, Realm.Run? Run, Point At)? WagonBy(double reach = 6)
    {
        (Coach, Realm.Run?, Point)? by = null; foreach (var w in Wagons(_realm, _frames, Now, Part)) if (Map.Distance(w.At, At) is var far && far <= reach) { reach = far; by = (w.C, w.Run, w.At); }
        return by;
    }
    /// <summary>
    /// Every passenger wagon and where its horse's place is now. One with nothing to do today stands where it drew up. One that goes today stands there too
    /// until its driver is on the bench (Hitched), and from then on it is wherever they are: by the square, on the road, or where it came in.
    /// </summary>
    internal static IEnumerable<(Coach C, Realm.Run? Run, Point At, double Facing, bool Hitched)> Wagons(Realm r, RealmFrames frames, Frame now, double part)
    {
        foreach (var c in r.CoachList)
        {
            if (c.Held != null || c.Driver < 0) { yield return (c, null, c.Stand, c.Facing, c.Held != null); continue; }      // somebody played has the reins, or nobody has
            if (r.RodeToday(c.Driver) is not { } run) { if (!c.OnTheRoad) yield return (c, null, c.Stand, c.Facing, false); continue; }
            // Tomorrow's going is reckoned late in the evening. Until the morning it stands where it stood, with nothing to do.
            if (run.Day > now.Day) { if (run.From <= 0 && c.Path is { Count: > 1 } stays) yield return (c, null, stays[0], Math.Atan2(stays[1].Y - stays[0].Y, stays[1].X - stays[0].X), false); continue; }
            if (now.Walkers.Any(w => w.Id == c.Driver && w.Coach == 1)) { if (now.Walkers.First(w => w.Id == c.Driver && w.Coach == 1).At(part, out var seen, out double way_, out _)) yield return (c, run, seen, way_, true); }
            else if (now.Hour % 24 + part >= run.In) yield return (c, run, c.Stand, c.Facing, false);       // they have got down from it
            else if (run.From <= 0 && c.Path is { Count: > 1 } way) yield return (c, run, way[0], Math.Atan2(way[1].Y - way[0].Y, way[1].X - way[0].X), false);
        }
    }

    Sheet? CoachPage()
    {
        if (WagonBy() is not { } by) return null; var (c, run, _) = by; if (c.Owner == Me) return OwnWagon(c, run); var keeper = _realm.KeeperOf(c); var seat = _realm.SeatOf(Me); bool mine = seat != null && seat.Coach == c.Id;
        string title = c.Driver >= 0 ? $"{_realm.Souls[c.Driver].Name}'s wagon" : "A wagon", home = _realm.Places[c.Home].Name; var rows = new List<Line>();
        if (_busy == Busy.Ride) rows.Add(new("You sit in it. A step gets you down."));
        if (c.Bound is { } bound) rows.Add(mine ? new($"It goes to {_realm.Places[bound].Name}. Your seat is paid.") : new($"It goes to {_realm.Places[bound].Name}, with its owner at the reins.", new Knob("along", $"Pay for a seat: {_realm.FareTo(c, bound):N0} coins", c.Held != null)));
        else if (run is { } r)
        {
            string to = _realm.Places[r.Toward].Name; bool waits = r.From <= 0 && c.Left == Now.Day && Hour < r.Hour;
            if (waits) rows.Add(mine && seat!.Leaves == Now.Day ? new($"It leaves for {to} at about {r.Hour}. Your seat is paid.") : new($"It leaves for {to} at about {r.Hour}.", new Knob("seatnow", $"Pay for a seat: {_realm.SeatToday(r):N0} coins", true)));
            else rows.Add(new(Hour >= r.In ? $"It has come in today. It goes again when enough ride to pay for the going." : $"It is on its way to {to}."));
        }
        else
        {
            if (mine) rows.Add(new($"You have paid {Coin(seat!.Paid)} coins to go to {_realm.Places[seat.To].Name}. It goes on a morning when what has been paid covers the going; after three days you have your coins back."));
            else foreach (var g in _realm.CoachGoes(c))
                rows.Add(new($"To {_realm.Places[g.To].Name}, {g.Metres / 1000:0.#} km.", new Knob($"seat:{g.To}", $"A seat: {g.Seat:N0} coins", Me.Coins >= g.Seat), new Knob($"wagon:{g.To}", $"The whole wagon, so that it goes tomorrow: {Math.Max(g.Whole, g.Seat):N0} coins", Me.Coins >= Math.Max(g.Whole, g.Seat))));
            if (rows.Count == 0) rows.Add(new("It goes nowhere from here now."));
        }
        if (mine && _busy != Busy.Ride && (seat!.Leaves < 0 || seat.Leaves >= Now.Day) && !(run is { } done && Hour >= done.In)) rows.Add(new("", new Knob("board", "Take your seat", true)));
        return new(title, $"A wagon with benches, {(c.Owner == null ? $"of the {_realm.NameOf(keeper)} family of {home}" : $"of somebody who keeps it in {home}")}. It carries people and loads between the markets.", rows.ToArray());
    }

    string? CoachDo(string what, Func<int, int> N)
    {
        if (what is not ("seat" or "wagon" or "seatnow" or "along" or "board")) return null;
        if (WagonBy() is not { } by) return "The wagon is not here."; var (c, run, _) = by;
        switch (what)
        {
            case "seat" or "wagon":
                if (run != null) return "Not today."; if (_realm.TakeSeat(Me, c, N(1), what == "wagon") is { } no) return no; Open("coach");
                return what == "wagon" ? "Paid. It goes in the morning. Take your seat before it does." : "Paid. It goes on a morning when enough has been paid for the going. Take your seat and wait, or come back.";
            case "along": if (_realm.RidesAlong(Me, c) is { } full) return full; Open("coach"); return "Paid. Take your seat.";
            case "seatnow":
                if (run is not { } r || Hour >= r.Hour) return "It has gone."; if (_realm.TakeSeatToday(Me, r) is { } not) return not; Open("coach"); return "Paid. Take your seat.";
            default:
                if (_realm.SeatOf(Me) is not { } seat || seat.Coach != c.Id || seat.Leaves >= 0 && seat.Leaves < Now.Day) return "You have no seat paid in it."; if (run is { } done && Hour >= done.In) return "It has come in.";
                if (_busy != Busy.None || Me.Riding || Me.Hitched || Bound) return "Not as you are."; seat.Aboard = true; _page = ""; _busy = Busy.Ride; _busyUntil = double.MaxValue; _busyAt = At; _rides = c.Id; return "You climb up and sit down.";
        }
    }

    /// <summary>Where the wagon they sit in has them at this moment: the server carries whoever rides, and does not wait for their own screen to keep up.</summary>
    public Point? Bench(Frame now, double part)
    {
        if (_busy != Busy.Ride) return null;
        foreach (var w in Wagons(_realm, _frames, now, part)) if (w.C.Id == _rides) { Off = DownBy(_realm, w.At, w.Facing, OnBench); return BenchAt(w.At, w.Facing, OnBench).At; }
        return null;
    }
    /// <summary>The bench they sit on, and where they stand when they get down: beside the wheels, not in the wagon.</summary>
    public int OnBench => _realm.SeatOf(Me) is { } seat ? _realm.BenchOf(seat) : 5; public Point Off { get; private set; }
    /// <summary>While they sit in a wagon: it carries them. They are down when it is where the day takes it, or when it is no longer under them.</summary>
    void RidesOn()
    {
        var on = Wagons(_realm, _frames, Now, Part).Where(w => w.C.Id == _rides).Cast<(Coach C, Realm.Run? Run, Point At, double Facing, bool Hitched)?>().FirstOrDefault(); var c = on?.C; var run = on?.Run;
        if (on == null) { _busy = Busy.None; _rides = -1; _word = "You are off the wagon."; return; }
        _busyAt = At; if (_realm.SeatOf(Me) == null) { _busy = Busy.None; _rides = -1; _word = $"The wagon is in {_realm.Places[c!.At].Name}. You get down."; return; }
        if (run is { } goes && _realm.SeatOf(Me)?.Leaves != c!.Left) { _busy = Busy.None; _rides = -1; _word = $"The wagon goes to {_realm.Places[goes.Toward].Name} today, and your seat is not in that. You get down."; return; }
        if (run is { } r && Hour >= r.In && Map.Distance(on.Value.At, TownPlan.Along(c!.Path!, r.To)) < 3) { _busy = Busy.None; _rides = -1; _word = r.To >= c!.Metres - 1 ? $"The wagon is in {_realm.Places[r.Toward].Name}. You get down." : "The wagon stops for the night. You get down."; }
    }
}
