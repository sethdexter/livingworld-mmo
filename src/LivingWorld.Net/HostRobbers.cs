using LivingWorld.Sim;
namespace LivingWorld.Net;

// Robbers and players: who steps out in front of whom, and what comes of it.
public sealed partial class Host
{
    /// <summary>Whether this is the hour for it, when a land is let go on for pictures.</summary>
    bool Shows() => _o.Robbers switch { "camp" => _now.Hour == 19, "stop" => _now.Hour is 11 or 12 && Realm.Clans.Any(Waits), "held" => InStocks() != null, "guard" => _now.Hour == 10, "cart" => Carting() != null, "thief" => Watched() != null, "cell" => _now.Hour == 12 && InACell() != null, "hanged" => _now.Hour == 11 && Realm.Dooms.Any(d => d.Day == _now.Day && Realm.Places[d.Place].GallowsDay > 0), _ => _frames.Stages.Any(s => (int)s.At == _now.Hour && s.At % 1 is > 0.35 and < 0.7) };
    /// <summary>Where somebody stands in the stocks at this hour, if anybody does.</summary>
    Point? InStocks() { for (int i = 0; i < _now.Count; i++) { ref readonly var w = ref _now.Walkers[i]; if (w.Id >= 0 && w.PoseAt(0.5) == Pose.Stocks && w.At(0.5, out var at, out _, out _)) return at; } return null; }
    /// <summary>For a picture of a hired guard: somebody near by who would go is taken on, and the player stands by their door.</summary>
    Point? TakesOn(Settler who)
    {
        for (int i = 0; i < _now.Count; i++) { int id = _now.Walkers[i].Id; if (id < 0 || !_now.Walkers[i].At(0.5, out var at, out _, out _) || Realm.GuardAsks(who, id).No != null) continue; string said = Realm.HiresGuard(who, id); _log($"robbers: {said}"); if (Realm.OnHire(id)) return new(at.X + 1.5, at.Y - 1.5); }
        return null;
    }
    /// <summary>For pictures: where somebody goes with a loaded cart at this hour, and where somebody sits in a cell.</summary>
    Point? Carting()
    {
        if (_now.Hour is < 8 or > 17) return null; double most = 0.15; Point? best = null;
        for (int i = 0; i < _now.Count; i++) { ref readonly var w = ref _now.Walkers[i]; if (w.Hauls is not { } all) continue; foreach (var h in all) if (h.Kg > 80 && h.Until - h.From > most && h.From < 0.3 && h.Until > 0.5 && w.At(0.35, out var at, out _, out _) && Realm.PlaceAt(at) != null) { most = h.Until - h.From; best = at; _log($"robbers: {_frames.Busy(w.Id)}, {h.By} {h.Kg} kg, {h.From:0.00} to {h.Until:0.00}"); } }
        return best;
    }
    /// <summary>By the chest of a household where the most people would see somebody at it, if there are four.</summary>
    Point? Watched() { if (_now.Hour is < 9 or > 17) return null; Point? best = null; int most = 3; foreach (var f in Realm.Families) if (!f.Gone && Array.Exists(Callings.Goods, w => f.Stock[w] >= 1) && _frames.StoreOf(f.Id) is { } at && _frames.Onlookers(at, 0.1, _now).Count(i => Realm.Souls[i].Years(Realm.Day) >= 16) is var n && n > most) { most = n; best = at; } if (best != null) _log($"robbers: {most} would see it"); return best; }
    Point? InACell() { foreach (int i in Realm.HeldNow) if (Realm.JailOf(Realm.Places[Realm.Souls[i].Jail]) is { } j) return j.Place.At; return null; }
    static bool Waits(Clan c) => c is { Folk: true, Living: true, Lurk.Members.Count: > 1 };
    /// <summary>Where there is something of robbers to be seen now or soon: a holdup, a camp, or people who are held.</summary>
    Point? Robbery()
    {
        double hour = _now.Hour + _part; foreach (var s in _frames.Stages) _log($"robbers: a holdup at {s.At:0.0} by {s.What.Robbers.Count}, {s.What.End}{(s.What.Killed ? ", somebody dies" : "")}, at {s.What.At.X:0}, {s.What.At.Y:0}");
        foreach (var c in Realm.Clans) if (c is { Folk: true, Living: true }) _log($"robbers: {c.Name}, {c.Members.Count} of them with {c.Loot.Sum():0} in goods, at {c.Camp.X:0}, {c.Camp.Y:0}"); foreach (int i in Realm.HeldNow) _log($"robbers: {_frames.Busy(i)}");
        Point? at = _o.Robbers switch
        {
            "stop" => Realm.Clans.Where(Waits).OrderByDescending(c => c.Lurk!.Members.Count).Select(c => (Point?)c.Lurk!.At).FirstOrDefault(),
            "cart" => Carting(), "cell" => InACell(), "thief" => Watched(),
            "guard" => Realm.Places.First(p => p.Living).Centre,
            "hanged" => Realm.Dooms.Where(d => d.Day == _now.Day && Realm.Places[d.Place].GallowsDay > 0).Select(d => Realm.Places[d.Place]).Select(p => (Point?)new Point(p.GallowsAt.X + 5 * Math.Cos(p.GallowsFacing), p.GallowsAt.Y + 5 * Math.Sin(p.GallowsFacing))).FirstOrDefault(),
            "camp" => Realm.Clans.Where(c => c is { Folk: true, Living: true }).OrderByDescending(c => c.Loot.Sum() + c.Members.Count).FirstOrDefault()?.Camp,
            "held" => InStocks() is { } st ? new Point(st.X + 1.5, st.Y + 1.5) : Realm.HeldNow.OrderByDescending(i => Realm.JailOf(Realm.Places[Realm.Souls[i].Jail]) != null).Select(i => (Point?)(Realm.JailOf(Realm.Places[Realm.Souls[i].Jail]) is { } j ? new Point(j.Place.At.X + 6.5 * Math.Cos(j.Place.Facing), j.Place.At.Y + 6.5 * Math.Sin(j.Place.Facing)) : Realm.Places[Realm.Souls[i].Jail].Centre)).FirstOrDefault(),
            _ => _frames.Stages.Where(s => s.At > hour + 0.15).OrderBy(s => s.At).Select(s => (Point?)s.What.At).FirstOrDefault(),
        };
        return at is { } p ? _o.Robbers is "held" or "hanged" or "cell" or "thief" ? p : new Point(p.X + 4, p.Y - 4) : null;
    }

    /// <summary>Robbers have stepped out in front of a player: which band, where and when, and whether it has come to blows.</summary>
    sealed class Stopped { public int Clan; public Point At; public double Since; public bool Blows, Reached; }
    /// <summary>How near they let somebody come before they step out, how far apart they stand from whom they have stopped, how far one may shuffle before it is running, and how long they wait for an answer.</summary>
    const double StepsOutAt = 15, StandsOff = 2.4, Shuffles = 6, WaitsForIt = 25; const int AtOnce = 5;
    double _waylaidAt, _guardsAt;

    /// <summary>The robbers of a band who are about near a spot and not yet taken up with anybody.</summary>
    List<(int Id, Point At, double Facing, Look Look, Job Job)> RobbersBy(Point near, double within, int clan = -1)
    {
        var all = new List<(int, Point, double, Look, Job)>();
        for (int i = 0; i < _now.Count; i++) { ref readonly var w = ref _now.Walkers[i]; if (w.Id < 0 || Realm.Souls[w.Id] is not { Alive: true, Gang: >= 0, Clan: < 0 } p || clan >= 0 && p.Gang != clan || _part >= w.FallsAt || !w.At(_part, out var at, out double f, out _) || Map.Distance(at, near) > within || Loose(w.Id)) continue; all.Add((w.Id, at, f, w.Look, w.Job)); }
        return all;
    }
    /// <summary>Twice a second robbers look who comes, as trolls do. The gate is held.</summary>
    void Waylays()
    {
        if (_o.Robbers is not ("" or "stop")) return;      // pictures of what they do to others
        if (_time < _waylaidAt + 0.5) return; _waylaidAt = _time;
        foreach (var g in _guests.Values)
        {
            var b = g.Brawl; if (b.Stopped is { } on) { if (b.Rivals.Count == 0) { b.Stopped = null; g.Deals.LetGo(); } else if (!on.Blows && (_time > on.Since + WaitsForIt || on.Reached && Map.Distance(g.At, on.At) > Shuffles)) ToBlows(g, on, "They will not wait any longer."); continue; }
            if (b.Rooted(_time) || g.Up >= OutOfReach || b.Rivals.Count > 0 || Solid(g.At) || Realm.PlaceAt(g.At) != null) continue;      // nobody is robbed in the middle of a village
            foreach (var first in RobbersBy(g.At, StepsOutAt).OrderBy(r => Map.Distance(r.At, g.At)))
            {
                var band = Realm.Clans[Realm.Souls[first.Id].Gang]; if (!Open(first.At, g.At)) continue; var here = RobbersBy(g.At, 40, band.Id).OrderBy(r => Map.Distance(r.At, g.At)).Take(AtOnce).ToList();
                if (!Realm.StepsOut(band, here.ConvertAll(r => r.Id), g.Deals.Me, b.Arm, Beside(g) + b.Escort.Count)) continue;
                foreach (var r in here) b.Rivals[r.Id] = new() { Goes = { At = r.At, Facing = r.Facing }, Look = r.Look, Job = r.Job, Since = _time, Robs = true, Arm = Bears(r.Id) };
                b.Stopped = new() { Clan = band.Id, At = g.At, Since = _time }; g.Deals.Stop(); Says(first.Id, first.At, "Stand where you are! Your purse, and you can walk on.", 1); g.Deals.StoppedBy(band.Id); g.Deals.Say("Robbers step out in front of you."); break;
            }
        }
    }
    /// <summary>What a robber has in hand: what the hour's frame shows them with.</summary>
    Arm Bears(int id) => Folk.Holds(Folk.Of(Look.Commoner, Job.Warrior, SeedOf(id), true)) is var arm && arm != Arm.None ? arm : Arm.Axe;
    void ToBlows(Guest g, Stopped on, string say) { on.Blows = true; g.Deals.LetGo(); foreach (var r in g.Brawl.Rivals.Values) { r.Doing = AllyDoing.Coming; r.Since = _time; r.Clock = 0; } g.Deals.Say(say); }
    /// <summary>While there is only talk they stand round whoever they have stopped. False once it has come to blows.</summary>
    bool Stands(Guest g, int id, Rival r, double delta)
    {
        if (g.Brawl.Stopped is not { Blows: false } on || !r.Robs) return false; int k = g.Brawl.Rivals.Keys.OrderBy(i => i).ToList().IndexOf(id), n = g.Brawl.Rivals.Count; double a = 2 * Math.PI * k / n + 0.7; var spot = new Point(g.At.X + StandsOff * Math.Cos(a), g.At.Y + StandsOff * Math.Sin(a)); var c = r.Goes;
        if (Map.Distance(c.At, spot) > 0.7 && Map.Distance(c.At, g.At) > StandsOff - 0.4) { r.Doing = AllyDoing.Coming; Follows(c, spot, Runs, delta); } else { r.Doing = AllyDoing.Resting; r.Clock = 0; c.Facing = Math.Atan2(g.At.Y - c.At.Y, g.At.X - c.At.X); if (!on.Reached) { on.Reached = true; on.At = g.At; } } Stays(id, c.At, c.Facing); return true;
    }
    string AnswersThem(Guest g, string how)
    {
        var b = g.Brawl; if (b.Stopped is not { Blows: false } on) return "They are past talking."; var band = Realm.Clans[on.Clan]; var here = b.Rivals.Where(r => r.Value.Robs && Realm.Souls[r.Key].Gang == on.Clan).Select(r => r.Key).ToList(); string say; if (here.Count == 0) return "They are gone.";
        switch (how)
        {
            case "pay": say = Realm.Yields(band, here, g.Deals.Me); break;
            case "talk": if (!Realm.TalkedRound(band, here, g.Deals.Me, b.Arm, Beside(g) + b.Escort.Count)) { g.Deals.PastTalking = true; Says(here[0], b.Rivals[here[0]].Goes.At, "Enough talk. Hand it over.", 1); return "They are not to be talked round."; } say = "They look at each other, and stand aside. You are let go with what you have."; break;
            default: say = Realm.JoinsBand(band, g.Deals.Me, b.Arm); if (!band.With.Contains(g.Deals.Me)) return say; break;
        }
        foreach (var (id, r) in b.Rivals.ToArray()) { b.Rivals.Remove(id); Stays(id, r.Goes.At, r.Goes.Facing); Bolts(id, r.Goes.At, band.Camp); } b.Stopped = null; g.Deals.LetGo(); return say;
    }
    /// <summary>A player's blow has met a robber. The rest of the band answer it.</summary>
    void MeetsRobber(Guest g, int id, Point at, double facing, Weapon with, double harm)
    {
        var b = g.Brawl; string name = Realm.Souls[id].Name; int clan = Realm.Souls[id].Gang; if (!b.Rivals.ContainsKey(id)) b.Rivals[id] = new() { Goes = { At = at, Facing = facing }, Look = Look.Commoner, Job = Job.Warrior, Since = _time, Robs = true, Arm = Bears(id) }; b.StruckAt = _time; b.Struck.Add(id);
        foreach (var r in RobbersBy(at, SeesFight, clan)) if (b.Rivals.Count < AtOnce) b.Rivals[r.Id] = new() { Goes = { At = r.At, Facing = r.Facing }, Look = r.Look, Job = r.Job, Since = _time, Robs = true, Arm = Bears(r.Id) };
        b.Stopped ??= new() { Clan = clan, At = g.At, Since = _time }; if (!b.Stopped.Blows) ToBlows(g, b.Stopped, "It comes to blows."); var it = b.Rivals[id]; if (it.Doing != AllyDoing.Swinging || with.Fells || with.Breaks) { it.Doing = AllyDoing.Reeling; it.Clock = 0; } Bleeds(g, id, at, facing, harm);
    }
    void Bleeds(Guest g, int id, Point at, double facing, double harm)
    {
        string name = Realm.Souls[id].Name; var (died, taken) = Realm.Fells(g.Deals.Me, id, Math.Max(1, (int)Math.Round(harm))); if (!died && taken == null) return; g.Brawl.Rivals.Remove(id); g.Brawl.Struck.Remove(id);
        if (died) { _frames.Forget(id); Dies(id, at, facing, true); g.Deals.Say($"{name} the robber is dead. Whoever goes in fear of the road will be glad of it, and may pay for it."); return; }
        _frames.Binds(id, at); Stays(id, at, facing, Pose.Bound); g.Deals.Say($"{name} throws down what they have in hand, and is bound. {taken!.Name} will hold them, and may pay for it.");
    }

    // ---- those who walk with a player for pay ----

    /// <summary>They keep a few steps behind whoever pays them, and strike at whoever comes at them.</summary>
    void Escorts(double delta)
    {
        bool look = _time >= _guardsAt + 0.5; if (look) _guardsAt = _time;
        foreach (var g in _guests.Values)
        {
            var b = g.Brawl; if (look) { foreach (int id in b.Escort.Keys.Where(i => !g.Deals.Me.Guards.Contains(i)).ToList()) { var was = b.Escort[id]; b.Escort.Remove(id); Stays(id, was.At, was.Facing); if (Map.Distance(was.At, Realm.HomeOf(Realm.Families[Realm.Souls[id].Family])) < ByHome) Bolts(id, was.At); } foreach (int id in g.Deals.Me.Guards) if (!b.Escort.ContainsKey(id)) b.Escort[id] = new() { At = _frames.Where(id, _part, _now) is { } w && Map.Distance(w.At, g.At) < 60 ? w.At : new Point(g.At.X - 2 * Math.Cos(g.Facing), g.At.Y - 2 * Math.Sin(g.Facing)) }; }
            int k = 0;
            foreach (var (id, c) in b.Escort)
            {
                var foe = b.Stopped is { Blows: true } ? b.Rivals.Where(r => r.Value.Robs && Map.Distance(r.Value.Goes.At, c.At) < 12).OrderBy(r => Map.Distance(r.Value.Goes.At, c.At)).Select(r => (int?)r.Key).FirstOrDefault() : null;
                if (foe is { } at && b.Rivals.TryGetValue(at, out var it))
                {
                    if (Map.Distance(it.Goes.At, c.At) > 1.6) { Follows(c, it.Goes.At, Runs, delta); c.Until = Math.Max(c.Until, _time + 0.6); c.Swings = -9; }
                    else { c.Facing = Math.Atan2(it.Goes.At.Y - c.At.Y, it.Goes.At.X - c.At.X); if (_time >= c.Until) { c.Swings = _time; c.Until = _time + 1.8; if (it.Doing != AllyDoing.Swinging) { it.Doing = AllyDoing.Reeling; it.Clock = 0; } Bleeds(g, at, it.Goes.At, it.Goes.Facing, 16); } }
                }
                else { double a = g.Facing + Math.PI + (k % 2 == 0 ? 0.5 : -0.5), off = 1.8 + 1.2 * (k / 2); var spot = new Point(g.At.X + off * Math.Cos(a), g.At.Y + off * Math.Sin(a)); double far = Map.Distance(c.At, spot); if (Map.Distance(c.At, g.At) > 80) c.At = spot; else if (far > 1.6) { Follows(c, spot, Math.Min(Protocol.Fastest, far > 6 ? 7 : 3), delta); c.Asked = true; } else c.Asked = false; }
                k++;
            }
        }
    }
}
