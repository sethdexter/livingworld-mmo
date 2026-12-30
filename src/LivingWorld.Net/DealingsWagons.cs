using LivingWorld.Sim;

namespace LivingWorld.Net;

/// <summary>A wagon company: building a wagon of one's own, what it runs on, hiring somebody of the land to drive it, or driving it oneself with whoever and whatever is aboard.</summary>
sealed partial class Dealings
{
    /// <summary>The driver's place, counted on from the six benches (<see cref="Folk.BenchTold"/>).</summary>
    internal const byte OnTheBox = 6;
    Coach? _drives;
    /// <summary>The wagon they are driving at this moment, or null.</summary>
    public Coach? Drives => _busy == Busy.Drive ? _drives : null;

    /// <summary>Where a wagon they begin would stand: across from them, broadside on, its front a little to the left.</summary>
    (Point At, double Facing) Before { get { double way = Facing + Math.PI / 2; return (new(At.X + 3 * Math.Cos(Facing) + 2 * Math.Cos(way), At.Y + 3 * Math.Sin(Facing) + 2 * Math.Sin(way)), way); } }
    /// <summary>On the land page: a wagon of one's own to begin, and those they have, wherever they stand.</summary>
    void WagonRows(List<Line> rows)
    {
        var (spot, way) = Before; var no = _realm.WhyNoWagon(Me, spot, way); rows.Add(new($"A wagon with benches carries people and goods between the markets for pay. It takes {string.Join(", ", Callings.Of(Job.Coachman)!.Kit.Select(k => Realm.Counted((int)k.N, k.W)))} and three days' work, and then a horse.{(no == null ? "" : " " + Faint(no))}", new Knob("wg.begin", "Begin one here", no == null)));
        foreach (var c in _realm.CoachesOf(Me))
            rows.Add(new($"Your wagon {(c.OnTheRoad ? $"is on the road to {_realm.Places[c.To].Name}" : c.Bound is { } b ? $"stands on the way to {_realm.Places[b].Name}" : $"stands in {_realm.Places[c.At].Name}")}, {(c.Ready ? c.Driver >= 0 ? $"with {_realm.Souls[c.Driver].Name} to drive it" : "with nobody to drive it" : "half built")}. It has made {c.Runs} {(c.Runs == 1 ? "journey" : "journeys")} and taken {Coin(c.Fares)} coins; {Coin(c.Till)} lie in its till."));
    }

    /// <summary>To somebody of the land, by a wagon that wants a driver.</summary>
    void HireRows(List<Line> lines, int id)
    {
        foreach (var c in _realm.CoachesOf(Me)) if (c is { Ready: true, Driver: < 0, Held: null } && !c.OnTheRoad && _realm.DriverAsks(c, id) is { No: null } would) { lines.Add(new($"They would drive your wagon in {_realm.Places[c.At].Name}, for {Coin(would.Asks)} coins a day on the road, out of its till.", new Knob($"wg.hire:{c.Id}:{id}", "Give them the reins", true))); return; }
    }

    static bool Here(RealmFrames frames, Coach c, int id, double part, Frame now) => frames.Where(id, part, now) is { Indoors: false } w && Map.Distance(w.At, c.Stand) < 9;

    Sheet OwnWagon(Coach c, Realm.Run? run)
    {
        var rows = new List<Line>(); bool drives = Drives == c, out_ = _realm.DriverOut(c); long fare = (long)Math.Round(c.Fare * 10);
        if (!c.Ready) return new("Your wagon", $"{c.Built * 100:0}% built.", new Line[] { new("The wood, the iron and the leather lie here. It wants your hands.", new Knob("wg.build", "Work on it with what is left of today", Me.DayLeft(_realm.Day) >= 0.01)) });
        if (drives) rows.Add(new(c.Bound is { } b ? $"You are bound for {_realm.Places[b].Name}, {Map.Distance(At, _realm.Places[b].Centre) / 1000:0.#} km off as the crow flies. It all comes to an end by the market square there." : "You have the reins. It goes where you go.", new Knob("alight", "Get down", true)));
        else if (run is { } r) rows.Add(new(Hour >= r.In ? "It has come in today." : r.From <= 0 && Hour < r.Hour ? $"It leaves for {_realm.Places[r.Toward].Name} at about {r.Hour}." : $"It is on its way to {_realm.Places[r.Toward].Name}."));
        else if (c.Driver < 0) { var no = _realm.WhyNoReins(Me, c); rows.Add(new(no == null ? "It stands ready." : Faint(no), new Knob("wg.reins", "Take the reins", no == null && _busy == Busy.None))); }
        if (c.Driver >= 0) rows.Add(new($"{_realm.Souls[c.Driver].Name} drives it for {Coin(c.Wage)} coins a day on the road, out of the till. They go on a morning when what is to be carried pays for the going, or when you send them{(c.Till < c.Wage ? ". There is not a day's pay in the till, so they stay at home" : "")}.", new Knob("wg.letgo", "Let them go", !out_)));
        else if (!drives && c.Bound == null) rows.Add(new("To have it driven for you, ask somebody of the village, face to face."));
        if (c.Driver >= 0 && !out_) foreach (var g in _realm.CoachGoes(c)) { var o = _realm.Offers(c).FirstOrDefault(x => x.To == g.To); rows.Add(new($"To {_realm.Places[g.To].Name}, {g.Metres / 1000:0.#} km: today {(o.Riders?.Count ?? 0)} would ride at {g.Seat:N0} coins and goods would pay {Coin(o.Pays)}. There and back costs about {Coin(g.Whole)}.", new Knob($"wg.send:{g.To}", c.Sent == g.To ? "They go in the morning: call it off" : "Send it in the morning", c.Till >= c.Wage))); }
        if (c.Driver < 0 && c.Bound == null && _realm.MarketBy(c.Stand) != null)
            foreach (var o in _realm.Offers(c))
            {
                int come = o.Riders.Count(i => Here(_frames, c, i, Part, Now)); string to = _realm.Places[o.To].Name;
                rows.Add(new($"To {to}, {o.Metres / 1000:0.#} km: {(o.Riders.Count == 0 ? "nobody would ride" : $"{o.Riders.Count} would ride at {o.Seat:N0} coins, {come} of them here")}, {(o.Loads == 0 ? "nothing to carry" : $"{o.Kg:0} kg to carry for {Coin(o.Pays)} coins")}.", new Knob($"wg.call:{o.To}", "Call the riders", o.Riders.Count > come), new Knob($"wg.go:{o.To}", drives ? "Load up and go there" : "Take the reins and go there", drives || _realm.WhyNoReins(Me, c) == null && _busy == Busy.None)));
            }
        rows.Add(new($"It asks {Coin(fare)} coins for ten kilometres, and by weight for goods.", new Knob("wg.fare:-1", "Ask less", true), new Knob("wg.fare:1", "Ask more", true)));
        rows.Add(new($"In the till: {Coin(c.Till)} coins.", new Knob("wg.till:50", "Put in 50", Me.Coins >= 50), new Knob("wg.till:500", "Put in 500", Me.Coins >= 500), new Knob("wg.till:-1", "Take it all", c.Till > 0)));
        rows.Add(new($"{(c.TeamOf == 0 ? "No horse" : c.TeamOf == 1 ? "One horse, and three seats" : "Two horses, and six seats")}{(c.TeamOf > 0 ? c.TeamFed > 0.75 ? ", well fed" : c.TeamFed > 0.4 ? ", thin" : ", starving" : "")}. {c.CornIn} grain in the sack; a horse eats 3 on a day it works. By a market it is bought out of the till.", new Knob("wg.horsein", "Put your horse to it", Me is { HasHorse: true, Hitched: false, Riding: false } && c.TeamOf < 2 && !out_), new Knob("wg.horseout", "Take a horse out", c.TeamOf > 0 && !Me.HasHorse && !drives && !out_), new Knob("wg.corn:20", "Put in 20 grain", Me.Has(Ware.Grain) > 0), new Knob("wg.corn:-1", "Take the grain", c.CornIn > 0)));
        rows.Add(new(Faint($"{c.Runs} {(c.Runs == 1 ? "journey" : "journeys")}, {c.Carried} carried. It has taken {c.Fares:N0} coins and cost {c.Wages:N0} in pay and {c.Mending:N0} in mending. It is {c.Worn * 100:0}% worn.")));
        return new("Your wagon", c.OnTheRoad ? "On the road." : $"Kept in {_realm.Places[c.Home].Name}.", rows.ToArray());
    }

    string? WagonDo(string what, Func<int, int> N)
    {
        if (!what.StartsWith("wg.")) return null;
        if (what == "wg.begin") { var (spot, way) = Before; if (_realm.WhyNoWagon(Me, spot, way) is { } no) return no; _realm.BeginWagon(Me, spot, way); Open("coach"); return "You lay out the timbers. It will take about three days."; }
        if (what == "wg.hire") { Hold(Palm.Coins); return _realm.CoachesOf(Me).FirstOrDefault(c => c.Id == N(1)) is { } to && _frames.Reach(N(2), Part, Now) is { } there && Map.Distance(there, At) < TalkReach ? _realm.HiresDriver(Me, to, N(2)) : "They are not here."; }
        if ((Drives ?? WagonBy()?.C) is not { } c || c.Owner != Me) return "Your wagon is not here.";
        switch (what)
        {
            case "wg.build": Bend(Does.Hammer, 4000); return _realm.BuildsWagon(Me, c);
            case "wg.horsein": return _realm.HorseIn(Me, c); case "wg.horseout": return _realm.HorseOut(Me, c, At);
            case "wg.corn": _realm.MoveCorn(Me, c, N(1) < 0 ? -c.CornIn : N(1)); return ""; case "wg.till": _realm.MoveTill(Me, c, N(1) < 0 ? -c.Till : N(1)); Hold(Palm.Coins); return "";
            case "wg.fare": _realm.AskFare(Me, c, Math.Round(c.Fare * 10 * (N(1) < 0 ? 0.9 : 1.1) + Math.Sign(N(1))) / 10); return "";
            case "wg.send": return _realm.Sends(Me, c, N(1));
            case "wg.letgo": return _realm.LetsDriverGo(Me, c);
            case "wg.call":
                if (_realm.Offers(c).FirstOrDefault(o => o.To == N(1)) is not { Riders: { Count: > 0 } all }) return "Nobody would."; int k = 0; foreach (int i in all) if (!Here(_frames, c, i, Part, Now)) { double a = c.Facing + (k % 2 == 0 ? 1 : -1) * Math.PI / 2; var back = c.Stand; double along = 3 + k++ * 0.9; _frames.Calls(i, new(back.X - along * Math.Cos(c.Facing) + 2.2 * Math.Cos(a), back.Y - along * Math.Sin(c.Facing) + 2.2 * Math.Sin(a)), new(back.X - along * Math.Cos(c.Facing), back.Y - along * Math.Sin(c.Facing)), _realm.Places[N(1)].Name); }
                return "Word goes round. They come within the hour or the next, and wait by the wagon for a few hours.";
            case "wg.reins" or "wg.go":
                if (Drives != c) { if (_busy != Busy.None || Bound) return "Not as you are."; if (_realm.WhyNoReins(Me, c) is { } no) return no; string up = _realm.TakesReins(Me, c); _drives = c; _busy = Busy.Drive; _busyUntil = double.MaxValue; _busyAt = At; Mounts = c.Stand; MountsFacing = c.Facing; if (what == "wg.reins") { Open(""); return up; } }
                string said = _realm.SetsOffFor(Me, c, N(1), i => Here(_frames, c, i, Part, Now)); Open(""); return said;
        }
        return null;
    }

    /// <summary>Where they are to be put as they take the reins: at the horse's place, facing its way. The host does it and forgets it.</summary>
    public Point? Mounts; public double MountsFacing;

    /// <summary>With the reins in hand the wagon goes where they go. It stands where they let go of them, whatever made them.</summary>
    void DrivesOn()
    {
        var c = _drives!; if (c.Held != Me) { if (_busy == Busy.Drive) _busy = Busy.None; _drives = null; return; }
        if (_busy != Busy.Drive) { _drives = null; _realm.LetsReins(c); Off = BenchAt(c.Stand, c.Facing, 1, 1.5).At; _word = (_word + " You let go of the reins, and the wagon stands.").Trim(); return; }
        if (Mounts != null) return; _busyAt = At; if (_realm.WearOf(c) >= 1) { _word = "It will roll no further. It wants mending."; _busy = Busy.None; DrivesOn(); return; }
        if (_realm.Rolled(c, At, Facing) is { } came) { _word = came; Stale = true; if (c.TakenUp.Count > 0) { foreach (int i in c.TakenUp) _frames.SetDown(i, ByIt(c)); c.DownFrom = _frames.Reckoned; } }
    }
    static Point ByIt(Coach c) => BenchAt(c.Stand, c.Facing, 1, 1.5).At;
}
