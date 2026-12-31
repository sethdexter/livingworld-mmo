namespace LivingWorld.Sim;

// Robbers, whom they stop, and those who are held: what is seen of it.
public sealed partial class RealmFrames
{
    /// <summary>A holdup of today and the part of the day it comes to: when the first of them steps out, how long they stand there, and who falls.</summary>
    public sealed record Stage(Holdup What, double At, double Until, int Falls);
    readonly List<Stage> _stages = new(); public IReadOnlyList<Stage> Stages => _stages;
    /// <summary>How long somebody is held up on the road, in hours of the land.</summary>
    const double HeldUp = 0.3;

    /// <summary>When somebody on the road today is stopped, if they are, by where along their way it was and when they set out.</summary>
    double StoppedAt(Holdup h, double leaves, double from, double pace) => leaves + Math.Max(0, h.Along - from) / pace;
    Holdup? HoldupOf(int id) { foreach (var h in Realm.Holdups) if (h.Victim == id && h.Day == Realm.Day - 1) return h; return null; }
    /// <summary>A stretch of road with somebody stopped on the way: up to there, a while standing, and on.</summary>
    void Along(Being b, List<Point> road, double from, double until, double leaves, bool cart, string says, Holdup? h, double shift = 0)
    {
        double hit = (h?.Along ?? 0) + shift; if (h == null || hit <= from + 1 || hit >= until - 1) { b.Day.Enqueue(new Errand { Leaves = leaves, Path = road, From = from, Until = until, Cart = cart, Says = says }); if (h != null) Staged(h, leaves + Math.Clamp(hit - from, 0, until - from) / b.Pace, false); return; }
        double at = leaves + (hit - from) / b.Pace; b.Day.Enqueue(new Errand { Leaves = leaves, Path = road, From = from, Until = hit, Cart = cart, Says = says }); bool dies = h.Killed && h.End == HoldupEnd.Robbed; Staged(h, at, dies);
        if (!dies) b.Day.Enqueue(new Errand { Leaves = at + HeldUp, Path = road, From = hit, Until = until, Cart = cart, Says = h.End == HoldupEnd.Yields ? "Has given robbers what they wanted, and is let go on" : h.End == HoldupEnd.Robbed ? "Has been beaten and robbed, and gets on as best they can" : "Has beaten robbers off, and gets on" });
    }
    void Staged(Holdup h, double at, bool dies) { if (!_stages.Exists(s => s.What == h)) _stages.Add(new Stage(h, at, at + HeldUp, dies ? h.Victim : -1)); }

    /// <summary>Everybody who is with a band or held, once the households have been seen to.</summary>
    void Outlaws(int day)
    {
        var r = Realm;
        // Whoever was killed on the road today has no household's day any more, and goes as far as they came.
        foreach (var h in r.Holdups) if (h.Day == day && h.Killed && h.End == HoldupEnd.Robbed && _beings.TryGetValue(h.Victim, out var b) && !_stages.Exists(s => s.What == h))
        {
            double start = Hours(r.Souls[h.Victim], day, day % World.DaysPerYear >= 90).Wake + 0.5; b.Day.Clear(); b.Going = null; b.Hidden = false; if (Map.Distance(b.At, h.At) > 3) b.Day.Enqueue(new Errand { Leaves = start, To = h.At }); Staged(h, start + (Map.Distance(b.At, h.At) < 3 ? 0 : TownPlan.Length(r.Way(b.At, h.At)) / Math.Max(500, b.Pace)), true);
        }
        foreach (int id in r.HeldNow) HeldDay(r.Souls[id], day);
        // Whoever is put to death today is brought out before noon, bound, to the gallows or to the middle of the square.
        foreach (var d in r.Dooms) if (d.Day == day)
        {
            var s = r.Places[d.Place]; var from = CellFor(s, 0, true)?.At ?? r.Near(s.Centre, 5, 77 + s.Id); var b = BeingOf(d.Who, from); b.Going = null; b.At = from; b.Hidden = false; double c = Math.Cos(s.GallowsFacing), z = Math.Sin(s.GallowsFacing); var to = s.GallowsDay > 0 ? new Point(s.GallowsAt.X + 1.3 * c, s.GallowsAt.Y + 1.3 * z) : s.Centre;
            b.Day.Enqueue(new Errand { Leaves = 0, To = from, Pose = Pose.Bound, Says = $"Is held in {s.Name}, and knows what is to come" }); b.Day.Enqueue(new Errand { Leaves = 11, To = to, Faces = new(to.X + c, to.Y + z), Pose = Pose.Bound, Says = "Stands bound before everybody, and is to die at noon" });
        }
        foreach (var c in r.Clans) for (int i = 0; i < c.Members.Count; i++) if (r.Souls[c.Members[i]].Clan < 0) GangDay(c, i, day);
        foreach (var s in _stages.ToArray()) StepsOut(s, day);
    }
    Being BeingOf(int id, Point at) { if (!_beings.TryGetValue(id, out var b)) _beings[id] = b = new Being { At = at, Hidden = true }; else b.Day.Clear(); b.Cart = false; b.Pace = Map.WalkMetresPerHour * (0.95 + 0.3 * Realm.Souls[id].Nature.Brisk); return b; }

    /// <summary>How large a heap a band's takings make: none, small, middling or large.</summary>
    static byte Hoard(Clan c) { if (!c.Folk) return 0; double all = c.Loot.Sum(); return (byte)(all < 1 ? 0 : all < 12 ? 1 : all < 45 ? 2 : 3); }

    /// <summary>A day in the woods: out before the first cart to where the road can be watched, back at dusk to the fire, and to a tent.</summary>
    void GangDay(Clan c, int number, int day)
    {
        var r = Realm; var p = r.Souls[c.Members[number]]; double R(int n) => World.Own(p.Seed, day, 60 + n); var tent = c.Huts.Count == 0 ? r.Near(c.Camp, 5, p.Seed) : c.Huts[number / 2 % c.Huts.Count].At; var b = BeingOf(p.Id, tent); double at = 5.5 + 0.8 * R(1);
        void Go(double leaves, Point to, bool inside, string says, Pose pose = Pose.None, Point? faces = null, bool works = false) => b.Day.Enqueue(new Errand { Leaves = at = Math.Max(at, leaves), To = to, Inside = inside, Says = says, Pose = pose, Faces = faces, Works = works });
        double round = 2 * Math.PI * (number + 0.3 * R(2)) / Math.Max(3, c.Members.Count); var seat = new Point(c.Camp.X + 2.6 * Math.Cos(round), c.Camp.Y + 2.6 * Math.Sin(round));
        if (c.Runner == p.Id && c.RunsTo >= 0) { Go(8 + R(3), p.At, false, $"Goes into {r.Places[c.RunsTo].Name} with their hood up", Pose.Talks); Go(at + 4, seat, false, "Is back from the village", Pose.Sits, c.Camp); }
        else if (p.Doing == Doing.Travel) { var road = c.Lurk?.At ?? p.At; Go(at, p.At, false, "Lies in wait beside the road", Pose.Sits, road); Go(17.8 + 1.2 * R(4), seat, false, "Comes back to the camp for the night", Pose.Eats, c.Camp); }
        else { Go(at, seat, false, "Sits by the fire in the camp", Pose.Sits, c.Camp); Go(at + 2 + 2 * R(3), p.At, false, "Looks for what the woods have to eat"); Go(at + 2 + 2 * R(4), seat, false, "Minds the camp", R(5) < 0.4 ? Pose.Cooks : Pose.Sits, c.Camp); }
        Go(20.6 + 1.5 * R(6), r.Near(tent, 1.6, p.Seed), false, "Sleeps in the camp", Pose.Sleeps, c.Camp); b.Hidden = false;      // a shelter of branches is open to the front: whoever comes upon it sees who lies there
    }

    /// <summary>They come out of the trees on both sides, stand round whoever it is until it is over, and are gone again.</summary>
    void StepsOut(Stage s, int day)
    {
        var r = Realm; var h = s.What; int k = 0;
        foreach (int id in h.Robbers)
        {
            if (!_beings.TryGetValue(id, out var b)) continue; var p = r.Souls[id]; double a = 2 * Math.PI * k / Math.Max(2, h.Robbers.Count) + 0.5 * World.Own(id, day, 91), far = 1.7 + 0.35 * (k++ % 3); var to = new Point(h.At.X + far * Math.Cos(a), h.At.Y + far * Math.Sin(a)); var from = r.Near(h.At, 20, p.Seed);
            var rest = b.Day.Where(e => e.Leaves < s.At - 0.6).Take(1).ToList(); var evening = b.Day.Where(e => e.Leaves > 17.5 && e.Leaves > s.Until + 0.5).ToList(); b.Day.Clear(); foreach (var e in rest) b.Day.Enqueue(new Errand { Leaves = e.Leaves, To = from, Pose = Pose.Sits, Faces = h.At, Says = e.Says });
            b.Day.Enqueue(new Errand { Leaves = Math.Max(0.1, s.At - 20 / b.Pace), To = to, Faces = h.At, Says = "Steps out into the road, axe in hand" }); if (h.Killed && h.End == HoldupEnd.BeatsThemOff && !p.Alive) { _stages[_stages.IndexOf(s)] = s with { Falls = id }; continue; }
            var back = r.GangOf(p)?.Camp ?? from; b.Day.Enqueue(new Errand { Leaves = s.Until + 0.02 * k, To = r.Near(back, 4, p.Seed), Faces = back, Pose = Pose.Sits, Says = "Is off into the trees with what they have" }); foreach (var e in evening) b.Day.Enqueue(e);
        }
    }

    /// <summary>
    /// Whoever is held stands bound on the square of a place that has no jail. Where there is one they are under its roof by night and
    /// in the stocks before it from the forenoon to the evening, for all to see.
    /// </summary>
    void HeldDay(Soul p, int day)
    {
        var r = Realm; var s = r.Places[p.Jail]; var jail = r.JailOf(s); int n = r.HeldNow.TakeWhile(id => id != p.Id).Count(id => r.Souls[id].Jail == p.Jail);
        if (p.JailedOn == day && (_thievings.Exists(x => x.What.Thief == p.Id) || LedIn(p, s, n, day))) return;
        if (jail == null) { var post = r.Near(s.Centre, 5, 77 + s.Id + n * 13); var b = BeingOf(p.Id, post); b.Hidden = false; b.Day.Enqueue(new Errand { Leaves = 0, To = post, Faces = s.Centre, Pose = Pose.Bound, Says = $"Is held bound on the square of {s.Name}" }); return; }
        var (stocks, _, out_) = CellFor(s, n, false)!.Value; double c = Math.Cos(out_), z = Math.Sin(out_); var cell = CellFor(s, n, true)!.Value.At; var in_ = BeingOf(p.Id, cell);
        in_.Day.Enqueue(new Errand { Leaves = 0, To = cell, Inside = true, Pose = Pose.Sits, Says = $"Is held in the jail of {s.Name}" }); if (n == day % Math.Max(1, r.HeldNow.Count(id => r.Souls[id].Jail == p.Jail)) && !r.Pours(stocks, day, 12)) { in_.Day.Enqueue(new Errand { Leaves = 9.5, To = stocks, Faces = new(stocks.X + c, stocks.Y + z), Pose = Pose.Stocks, Says = "Stands in the stocks before the jail" }); in_.Day.Enqueue(new Errand { Leaves = 17, To = cell, Inside = true, Pose = Pose.Sits, Says = "Is put back in the jail for the night" }); }
    }

    /// <summary>How far before the middle of a jail its stocks stand: the "z" of the stocks in the plan in kit.json.</summary>
    const double StocksOut = 3.75;
    /// <summary>Where the so many-th of those who are held in a place with a jail is: in one of its two cells, or in the stocks before it. Null where there is none.</summary>
    public (Point At, bool Inside, double Facing)? CellFor(Settlement s, int n, bool night)
    {
        if (Realm.JailOf(s) is not { } jail) return null; double c = Math.Cos(jail.Place.Facing), z = Math.Sin(jail.Place.Facing); var o = jail.Place.At;
        // As the kit builds it: the cells behind on the left and in the middle, and one set of stocks before the front, to the left of the door: they are held in it by turns, a day each.
        double across = night ? -2 + 2 * (n % 2) + 0.35 * (n / 2 % 2) : -1.8, out_ = night ? -1.1 + 0.4 * (n / 4 % 2) : StocksOut - 1.05; return (new(o.X + out_ * c - across * z, o.Y + out_ * z + across * c), night, jail.Place.Facing);
    }
    /// <summary>
    /// The way on foot into the so many-th place in a jail: by the lanes to its door, over the floor before the bars and in at the door of the cell, as the kit builds it.
    /// Null where there is no jail.
    /// </summary>
    public List<Point>? WayIn(Point from, Settlement s, int n)
    {
        if (Realm.JailOf(s) is not { } jail || CellFor(s, n, true) is not { } cell) return null; double c = Math.Cos(jail.Place.Facing), z = Math.Sin(jail.Place.Facing), at = n % 2 == 0 ? -2 : 0; var o = jail.Place.At; Point On(double x, double out_) => new(o.X + out_ * c - x * z, o.Y + out_ * z + x * c);
        var way = new List<Point>(Realm.Way(from, On(2, 3.4))); if (Map.Distance(way[^1], On(2, 3.4)) > 0.1) way.Add(On(2, 3.4)); way.Add(On(2, 0.9)); way.Add(On(at, 0.9)); way.Add(cell.At); return way;
    }
    /// <summary>Those who walk somebody to the jail today.</summary>
    readonly HashSet<int> _takesIn = new(); int _takesInOn = -1;
    /// <summary>
    /// The day somebody is taken they stand bound where it was, and a guard of the place comes for them and walks them in, a step behind with the rope in hand:
    /// through the lanes, in at the door of the jail and into the cell, or to the square where there is no jail. False if there is nobody to do it.
    /// </summary>
    /// <param name="now">From what hour, for somebody taken while the day goes on; otherwise in the morning.</param>
    bool LedIn(Soul p, Settlement s, int n, int day, double? now = null, Point? caught = null)
    {
        var r = Realm; if (_takesInOn != day) { _takesInOn = day; _takesIn.Clear(); }
        int by = s.Families.SelectMany(i => r.Families[i].Members).Where(i => r.Souls[i] is { Alive: true, Played: false, Sick: false } o && o.Grown(day) && !r.Away(o) && !r.OnHire(i) && r.TrodToday(i) == null && o.Doing != Doing.Travel && !_takesIn.Contains(i) && _beings.TryGetValue(i, out var own_) && !own_.Day.Any(e => e.Fixed && e.Leaves >= (caught != null ? now : 0)))
            .OrderBy(i => r.Souls[i].Calling == Job.Guard ? 0 : 1).ThenBy(i => r.NightWatch(r.Souls[i], day)).ThenByDescending(i => r.Souls[i].Nature.Restless).FirstOrDefault(-1); if (by < 0) return false; _takesIn.Add(by);
        var jail = r.JailOf(s); var end = jail != null ? CellFor(s, n, true)!.Value.At : r.Near(s.Centre, 5, 77 + s.Id + n * 13);
        // From where they are, if that is not too far for a morning. Those who were brought from farther off come in by the way into the place.
        var from = caught ?? (_beings.TryGetValue(p.Id, out var was) && (now != null || Map.Distance(was.At, end) is > 25 and < 2500 && !Realm.Land.Wet(was.At)) ? was.At : r.Near(s.Centre, 90, p.Seed + day)); var way = r.Skirt(WayIn(from, s, n) ?? r.Way(from, end)); double all = TownPlan.Length(way); if (way.Count < 2 || all < 5) return false;
        double pace = Math.Min(DayPace, Map.WalkMetresPerHour), at = now ?? 8.5 + 0.7 * (n % 6); string whose = r.Souls[by].Name;
        // Not before the guard can be there: they come at a brisk walk, and by the lanes it may be farther than it looks. A thief taken on the spot has theirs beside them.
        double reach = TownPlan.Length(r.Way(_beings[by].At, from)) / pace; if (caught == null) at = Math.Max(at, (now != null ? _hour : 0) + 0.25 + reach);
        var b = caught != null ? _beings[p.Id] : BeingOf(p.Id, from); if (caught == null) { b.At = from; b.Hidden = false; b.Going = null; b.Pose = Pose.Bound; b.Works = false; b.Pace = pace; }
        b.Day.Enqueue(new Errand { Leaves = now ?? 0, To = from, Pose = Pose.Bound, Says = "Has been taken, and stands bound" });
        b.Day.Enqueue(new Errand { Leaves = at, File = true, Path = new(way), From = Math.Min(Rope, all / 2), Until = all, To = end, Pose = Pose.Bound, Pace = pace, Says = $"Is walked to {(jail != null ? "the jail" : "the square")} of {s.Name} by {whose}, their hands tied" });
        b.Day.Enqueue(jail != null ? new Errand { Leaves = at, To = end, Inside = true, Pose = Pose.Sits, Says = $"Is held in the jail of {s.Name}" } : new Errand { Leaves = at, To = end, Faces = s.Centre, Pose = Pose.Bound, Says = $"Is held bound on the square of {s.Name}" });
        // The guard's own day goes on when it is done.
        var g = _beings[by]; double over = at + all / pace + 0.2; double own = caught != null ? Math.Max(500, g.Pace) : g.Pace, fetch = caught != null ? at - 0.04 : Math.Max(0.5, at - 0.2 - reach), keep = caught != null ? fetch : at - 1; var day_ = g.Day.ToArray(); g.Day.Clear(); foreach (var e in day_) if (e.Leaves < keep) g.Day.Enqueue(e);
        g.Day.Enqueue(new Errand { Leaves = fetch, To = from, Faces = TownPlan.Along(way, 3), Pace = caught != null ? 0 : pace, Says = $"Goes to fetch {p.Name}, who has been taken" });
        g.Day.Enqueue(new Errand { Leaves = at, File = true, Path = new(way), From = 0, Until = Math.Max(0.1, all - Rope), To = TownPlan.Along(way, Math.Max(0, all - Rope)), Pace = pace, Says = $"Walks {p.Name} to {(jail != null ? "the jail" : "the square")}" });
        if (jail != null) g.Day.Enqueue(new Errand { Leaves = at, To = way[^3], Inside = true, Says = $"Locks {p.Name} in" });
        bool resumed = false; Errand? late = null; foreach (var e in day_) { if (e.Leaves < keep) continue; if (e.Leaves < over) { late = e; continue; } if (!resumed) { resumed = true; if (late != null) { late.Leaves = over; late.Pace = own; g.Day.Enqueue(late); } else e.Pace = e.Pace > 0 ? e.Pace : own; } g.Day.Enqueue(e); }
        if (!resumed) { var home = late ?? new Errand { To = r.HomeOf(r.Families[r.Souls[by].Family]), Inside = true, Says = "Comes home" }; home.Leaves = over; home.Pace = own; g.Day.Enqueue(home); }
        return true;
    }
    /// <summary>How far ahead of the guard whoever is led walks.</summary>
    const double Rope = 1.2;

    /// <summary>Somebody has been taken today: they stay bound where it was until a guard has come for them and walks them in. And somebody is dead, and has no more hours.</summary>
    public void Binds(int id, Point at)
    {
        if (!_beings.TryGetValue(id, out var b)) return; b.Day.Clear(); b.Going = null; b.At = at; b.Hidden = false; b.Pose = Pose.Bound; var p = Realm.Souls[id];
        if (_hour < 21 && p.Jail >= 0 && Realm.Places[p.Jail] is var s && Map.Distance(at, s.Centre) < 4000 && LedIn(p, s, Realm.HeldNow.TakeWhile(i => i != id).Count(i => Realm.Souls[i].Jail == p.Jail), Realm.Day - 1, _hour + 0.6)) { p.JailedOn = -1; return; }
        b.Day.Enqueue(new Errand { Leaves = _hour, To = at, Pose = Pose.Bound, Says = "Has been taken, and is bound" });
    }
    public void Forget(int id) => _beings.Remove(id);
    /// <summary>Blows on the road, and those who fall there or are put to death on a square today.</summary>
    void Blood(Walker[] walkers, int n, int day)
    {
        foreach (var s in _stages)
        {
            if (s.At >= _hour + 1 || s.Until < _hour) continue; bool blows = s.What.End != HoldupEnd.Yields;
            for (int i = 0; i < n; i++) { ref var w = ref walkers[i]; if (blows && (w.Id == s.What.Victim || s.What.Robbers.Contains(w.Id)) && Map.Distance(w.To, s.What.At) < 6) w.Fights = true; if (w.Id == s.Falls && (int)(s.At + 0.15) == _hour) Falls_(ref w, (float)Math.Clamp(s.At + 0.15 - _hour, 0.05, 0.95), day); }
        }
        if (_hour == 12) foreach (var d in Realm.Dooms) if (d.Day == day) for (int i = 0; i < n; i++) if (walkers[i].Id == d.Who) Falls_(ref walkers[i], 0.3f, day);
    }
    void Falls_(ref Walker w, float at, int day) { w.FallsAt = at; w.HiddenAfter = false; _beings.Remove(w.Id); _bodies.Add(new Body(w.To, w.Look, w.Facing, day * 24 + _hour + 14, w.Id, w.Job)); }
}
