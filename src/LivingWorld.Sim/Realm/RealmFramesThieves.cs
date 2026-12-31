namespace LivingWorld.Sim;

public sealed partial class RealmFrames
{
    /// <summary>When and where a hand reaches out, when it draws back and when the business is over.</summary>
    public sealed record Thieving(Theft What, double At, double Away, double Until, Point Where, int Guard);
    List<Thieving> _thievings = new();
    public IReadOnlyList<Thieving> Thievings => _thievings;

    /// <summary>Leave off what they were at and take it up again when the thief has gone.</summary>
    static void BreakOff(Being b, double start, double over, params Errand[] doing)
    {
        var rest = b.Day.ToArray(); b.Day.Clear(); Errand? last = null;
        foreach (var e in rest) if (e.Leaves < start) { b.Day.Enqueue(e); last = e; } else if (e.Leaves <= over) last = e;
        foreach (var e in doing) { e.Fixed = true; b.Day.Enqueue(e); }
        if (over >= 24) return;
        if (last != null && last.By == Team.None && !last.Fetches) b.Day.Enqueue(new Errand { Leaves = over, To = last.To, Faces = last.Faces, Inside = last.Inside, Pose = last.Pose, Works = last.Works, Says = last.Says, Pace = b.Pace });
        foreach (var e in rest) if (e.Leaves > over) b.Day.Enqueue(e);
    }

    /// <summary>At the door after bedtime, or in the press of the market.</summary>
    void Stealing(int day)
    {
        var r = Realm; _thievings = new();       // a new one each day: the server may still be showing the last of yesterday's
        foreach (var x in r.Lifts) if (x.Day == day)
        {
            bool night = x.What == Lift.Larder; double at = night ? 23.32 + 0.2 * World.Own(r.Souls[x.Thief].Seed, day, 744) : 10.9 + 2.5 * World.Own(r.Souls[x.Thief].Seed, day, 744);
            // A turn with the cart earlier or later in the day is no hindrance: only one that is under way at the time.
            bool Carting(Being b) { var carts = b.Day.Where(e => e.Fetches || e.By != Team.None).Select(e => e.Leaves).ToList(); return carts.Count > 0 && carts.Min() <= (night ? 24 : at + 0.72) && carts.Max() >= (night ? 21 : at - 2.3); }
            bool Free(int i) => _beings.TryGetValue(i, out var b) && b.Going == null && !b.Day.Any(e => e.Path != null || e.Coach > 0 || e.Fixed) && !Carting(b) && r.Souls[i] is { Alive: true, Played: false, Family: >= 0, Gang: < 0 } q && (q.Jail < 0 || i == x.Thief && q.JailedOn == day) && q.Doing != Doing.Travel && !r.OnHire(i) && r.TrodToday(i) == null && r.Abroad(i) == null;
            if (!Free(x.Thief) || x.Mark >= 0 && !Free(x.Mark) || x.SeenBy >= 0 && !Free(x.SeenBy)) continue;
            var p = r.Souls[x.Thief]; var b = _beings[p.Id]; var s = r.Places[x.Place]; var home = r.HomeOf(r.Families[p.Family]); var robbed = r.Families[x.From];
            // Whoever has come in under a roof goes out again when the hour is out and not before: an hour's end lies between setting out and the deed.
            bool seen = x.SeenBy >= 0; double away = at + 0.045, until = at + 0.22, run = Math.Max(2 * Map.WalkMetresPerHour, 5 * HourSeconds);
            Point spot, faces;
            if (night)
            {
                if (robbed.Gone || Doorway(r.HomeOf(robbed)) is not { } door) continue;
                spot = OutsideOf(door); faces = door.Sill;
                if (Walks(home, true, spot, out bool shut) is not { } walk || shut || TownPlan.Length(walk) > 0.29 * b.Pace) continue;
            }
            else if (x.What == Lift.Stall)
            {
                var c = _counters.FirstOrDefault(c => c.Who == x.Mark && c.At.Family == x.From).At;
                if (_beings[x.Mark].Day.LastOrDefault(e => e.Leaves <= at) is not { Works: true } mind || Map.Distance(mind.To, c.At) > 2) continue;
                faces = c.At; spot = new(faces.X + 1.1 * Math.Cos(c.Facing), faces.Y + 1.1 * Math.Sin(c.Facing));
            }
            else
            {
                // Out of doors, both of them.
                spot = faces = default; bool open = false;
                for (int k = 0; k < 8 && !open; k++) { faces = Out(s, s.Centre, 12 - k, x.Mark + 31 * k); double a = Math.Atan2(s.Centre.Y - faces.Y, s.Centre.X - faces.X); spot = new(faces.X - 0.7 * Math.Cos(a), faces.Y - 0.7 * Math.Sin(a)); open = Doorway(faces) == null && Doorway(spot) == null; }
                if (!open) continue;
                BreakOff(_beings[x.Mark], at - 1.3, until, new Errand { Leaves = at - 1.3, To = faces, Faces = s.Centre, Says = "Looks about the market" });
            }
            int guard = !seen ? -1 : s.Families.SelectMany(i => r.Families[i].Members).FirstOrDefault(i => r.Souls[i] is { Acting: Job.Guard, Doing: Doing.Work } g && r.NightWatch(g, day) == night && Free(i), -1);
            var stop = Out(s, spot, 14, p.Seed); double starts = night ? 22 : at - 1.3; var waits = night ? home : Out(s, s.Centre, 20, p.Seed);
            // When to set out so as to be there on the stroke, and not stand about at it.
            double Due(Point from, bool within, Point to, double when, double early) => Math.Max(when - early, when - 0.015 - (Walks(from, within, to, out _) is { } way ? TownPlan.Length(way) : 0) / Math.Max(500, b.Pace));
            var errands = new List<Errand> { new() { Leaves = starts, To = waits, Inside = night, Says = night ? "Waits at home for the house to fall quiet" : "Goes to market" },
                new() { Leaves = Due(waits, night, spot, at, 0.35), To = spot, Faces = faces, Pose = Pose.Reaches, Says = night ? "Creeps up to the door" : "Puts out a hand" } };
            if (seen) errands.Add(new Errand { Leaves = away, To = stop, Pace = run, Pose = x.Taken ? Pose.Bound : Pose.None, Says = x.Taken ? "Runs but is caught and bound" : "Runs for it" });
            if (p.Jail < 0) errands.Add(new Errand { Leaves = x.Taken ? until : seen ? away + 0.02 : away, To = home, Inside = true, Pace = seen && !x.Taken ? run : b.Pace, Pose = night ? Pose.Sleeps : Pose.None, Says = x.Taken ? "Goes home in shame" : "Carries it home" });
            BreakOff(b, starts, night || p.Jail >= 0 ? 24 : until + 0.5, errands.ToArray());
            void After(int i)
            {
                var who = _beings[i]; var near = i == x.Mark ? faces : Out(s, spot, 5, i);
                var goes = new List<Errand>();
                if (i != x.Mark) goes.Add(new Errand { Leaves = at - 0.35, To = near, Faces = spot });
                goes.Add(new Errand { Leaves = at, To = near, Faces = stop, Pose = Pose.Talks, Says = "Cries out at the thief" });
                goes.Add(new Errand { Leaves = away, To = Map.Between(near, stop, i == guard ? 0.95 : 0.65), Faces = stop, Pace = run, Says = "Goes after the thief" });
                BreakOff(who, i == x.Mark ? at : at - 0.35, until, goes.ToArray());
            }
            if (seen) After(x.SeenBy); if (guard >= 0 && guard != x.SeenBy) After(guard);
            _thievings.Add(new(x, at, away, until, spot, guard));
            if (p.Jail >= 0) LedIn(p, r.Places[p.Jail], r.HeldNow.TakeWhile(i => i != p.Id).Count(i => r.Souls[i].Jail == p.Jail), day, until, stop);
        }
    }
}
