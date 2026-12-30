using LivingWorld.Sim;

namespace LivingWorld.Net;

/// <summary>
/// Whoever is sent to jail goes there on foot: their hands are tied behind them, and a guard walks them through the village, in at the door of the jail
/// and into the cell, for everybody to see. What they have to sit out begins when the bars shut. Somebody may still cut them loose on the way.
/// </summary>
public sealed partial class Host
{
    sealed class Led { public required Settlement To; public required int By; public required List<Point> Way; public required double Metres, Sits; public double Gone, Told = -9; }
    /// <summary>How far behind whoever is led the guard walks, with a hand on the rope.</summary>
    const double AtTheRope = 1.1;

    /// <summary>They are tied, and set out for the jail with whoever has them. Where there is nobody to take them they are put there at once.</summary>
    /// <param name="by">Who has hold of them, or -1 for the nearest guard of the place.</param>
    void LedOff(Guest g, Settlement place, int by, double sits)
    {
        var b = g.Brawl; if (by < 0 || Realm.Souls[by] is not { Alive: true } || Leads(by)) by = Keeper(place, g.At);
        var (end, inside, _) = BarsOf(g, place); var way = _frames.WayIn(g.At, place, 8 + g.Id % 2) ?? new List<Point>(Realm.Way(g.At, end)); if (way.Count == 0 || Map.Distance(way[0], g.At) > 0.3) way.Insert(0, g.At); if (Map.Distance(way[^1], end) > 0.1) way.Add(end); double all = TownPlan.Length(way);
        if (by < 0 || all < 2) { b.HeldUntil = _time + sits; Gaoled(g, place); return; }
        foreach (var o in _guests.Values) { o.Brawl.Chasers.Remove(by); o.Brawl.Rivals.Remove(by); }
        b.Led = new() { To = place, By = by, Way = way, Metres = all, Sits = sits }; b.HeldUntil = _time + all / Map.WalksASecond + sits; b.Roped = true; b.Cell = null; Move(g, g.At); Tell(g, Blow.Held); Tell(g, Blow.Roped);
        g.Deals.Say(inside ? $"Your hands are tied, and {Realm.Souls[by].Name} walks you to the jail." : $"Your hands are tied, and {Realm.Souls[by].Name} walks you to the stocks.");
    }
    bool Leads(int id) => _guests.Values.Any(o => o.Brawl.Led?.By == id);
    /// <summary>The nearest guard of the place who is about, or whoever else of its grown people is nearest. -1 if there is nobody.</summary>
    int Keeper(Settlement place, Point near)
    {
        int best = -1; double least = double.MaxValue;
        for (int i = 0; i < _now.Count; i++)
        {
            ref readonly var w = ref _now.Walkers[i]; if (_part >= w.FallsAt || Realm.Souls[w.Id] is not { Alive: true, Played: false, Clan: < 0, Gang: < 0, Jail: < 0 } p || !p.Grown(Realm.Day) || p.Family < 0 || Realm.Families[p.Family].Place != place.Id || Loose(w.Id)) continue;
            double far = (w.At(_part, out var at, out _, out _) ? Map.Distance(at, near) : 300) + (p.Calling == Job.Guard ? 0 : 5000); if (far < least) { least = far; best = w.Id; }
        }
        return best;
    }
    /// <summary>A step further on the way to the cell.</summary>
    void WalksThem(Guest g, double delta)
    {
        var b = g.Brawl; if (b.Led is not { } led) return;
        if (b.HeldUntil <= _time || b.DownAt >= 0 || !Realm.Souls[led.By].Alive) { b.Led = null; LetsGo(led); if (b.DownAt < 0) b.HeldUntil = Math.Min(b.HeldUntil, _time); return; }
        led.Gone = Math.Min(led.Metres, led.Gone + Map.WalksASecond * delta); var at = TownPlan.Along(led.Way, led.Gone); var next = TownPlan.Along(led.Way, Math.Min(led.Metres, led.Gone + 0.6)); if (Map.Distance(at, next) > 0.05) g.Facing = (float)Math.Atan2(next.Y - at.Y, next.X - at.X);
        if (led.Gone >= led.Metres) { b.Led = null; b.HeldUntil = _time + led.Sits; LetsGo(led); Gaoled(g, led.To); g.Deals.Say(b.Cell != null ? $"The bars shut behind you. You are held for {led.Sits:0} seconds." : $"You stand in the stocks for {led.Sits:0} seconds."); return; }
        if (_time >= led.Told + 0.1) { led.Told = _time; Move(g, at); } else g.At = at;
    }
    /// <summary>The guard's part is done: they stay where it ended until the hour is out, and then go back to their day.</summary>
    void LetsGo(Led led) { var (at, facing) = Behind(led); Stays(led.By, at, facing); }
    static (Point At, double Facing) Behind(Led led)
    {
        var at = TownPlan.Along(led.Way, Math.Max(0, led.Gone - AtTheRope)); var to = TownPlan.Along(led.Way, led.Gone); double facing = Map.Distance(at, to) > 0.05 ? Math.Atan2(to.Y - at.Y, to.X - at.X) : 0;
        if (led.Gone < AtTheRope) at = new(at.X - (AtTheRope - led.Gone) * Math.Cos(facing), at.Y - (AtTheRope - led.Gone) * Math.Sin(facing)); return (at, facing);
    }
    /// <summary>Where a player is held: the cells take whoever comes. Where a place has no jail they stand in the stocks on its square.</summary>
    (Point At, bool Inside, double Facing) BarsOf(Guest g, Settlement place) => _frames.CellFor(place, 8 + g.Id % 2, true) ?? (Clear(place.Centre), false, g.Facing);
}
