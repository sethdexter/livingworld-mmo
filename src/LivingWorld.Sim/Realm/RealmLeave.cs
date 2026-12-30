namespace LivingWorld.Sim;

// Leave to build. Whoever leads a village asks a price for each plot of its ground that somebody would build on, and may turn a household away.
// It is asked of everybody alike, villager or player. Where nobody leads, or nothing is asked, anybody builds as they like and pays the ground rent.

/// <summary>A plot in a village that somebody has built on or may: with leave, or without it and not yet held to it.</summary>
public sealed class BuildLeave
{
    public int Place; public Point At; public bool Without, Told;
    /// <summary>What they had standing there before, what is still owed for having built without leave, and the day it is pulled down if that is not paid.</summary>
    public readonly HashSet<Point> Stood = new(); public long Fine; public int PullOn;
}
public sealed partial class Stead { internal string LeaveWord = ""; internal int LeaveOn = -1; }
public sealed partial class Settlement
{
    /// <summary>What leave to build on one plot costs. 0: nobody asks.</summary>
    public int BuildAsk { get; internal set; }
    /// <summary>Households that whoever leads will give no leave to.</summary>
    internal readonly HashSet<int> NoLeave = new();
}
public sealed partial class Settler { internal readonly List<BuildLeave> Leaves = new(); }
public sealed partial class Family { internal bool HasLeave; internal int PullOn; }
public sealed partial class Paper { /// <summary>The place, counted from one, where it gives its bearer leave to build on a plot.</summary>
    public int BuildsIn; }

public sealed partial class Realm
{
    /// <summary>How far a plot goes from where the first piece on it was set.</summary>
    public const double PlotReach = 14;
    /// <summary>Who builds without leave pays this many times the price once the village has seen it.</summary>
    public const int WithoutLeaveTimes = 2;
    /// <summary>Days somebody has to pay that before what they built is pulled down.</summary>
    public const int LeaveWaits = 10;

    bool AsksLeave(Settlement s, int family) => s.Leader >= 0 && s.BuildAsk > 0 && Souls[s.Leader].Family != family && !(Keeping(s) is >= 0 and var k && Souls[k].Family == family);
    /// <summary>Whether whoever gives leave there will give this household none.</summary>
    bool RefusesLeave(Settlement s, Family f) => s.NoLeave.Contains(f.Id) || !IsPlayed(s.Leader) && Head(f) is { } head && FeelingAbout(Souls[s.Leader], head.Id) < -Friend;
    long Spare(Family f, Settlement s) => Math.Max(0, f.Coins - (long)Math.Ceiling(Eats(f) * s.Market.Plain * 7));
    /// <summary>A household has found ground: it pays for leave to build there, builds without it, or lets it be for now.</summary>
    /// <param name="home">It is for a house to live in, which the bold build all the same.</param>
    bool GetsLeave(Family f, Settlement s, bool home = false)
    {
        if (home) { f.HasLeave = false; f.PullOn = 0; } if (!AsksLeave(s, f.Id) || Head(f) is not { } head) return true;
        long spare = Spare(f, s), price = s.BuildAsk;
        // One of the village who leads it leaves nobody in a tent for want of the money.
        if (!IsPlayed(s.Leader) && !Roofed(f)) price = Math.Min(price, spare);
        if (spare >= price && !RefusesLeave(s, f))
        {
            f.Coins -= price; s.Treasury += price; f.HasLeave |= home; if (price > 0) SeenBuying(s, head, Keeping(s) is >= 0 and var sells ? sells : s.Leader, "building", price); return true;
        }
        if (!home || head.Nature.Restless <= 0.65) return false;
        bool refused = RefusesLeave(s, f); long asks = WithoutLeaveTimes * (long)s.BuildAsk, fine = refused || spare < asks ? 0 : asks; f.Coins -= fine; s.Treasury += fine; if (fine == 0) f.PullOn = Day + (refused ? 2 : LeaveWaits); Moves(head, s.Leader, -0.1);
        Tell("rule", $"The {NameOf(f)} family build in {s.Name} without leave{(fine > 0 ? $", and are fined {fine:N0}" : "")}."); SeenCaught(s, head, "building", fine); return true;
    }

    /// <summary>The place whose leave they lack to build on this spot, if there is one. What they have standing already they may build higher.</summary>
    public Settlement? LacksLeave(Settler who, Point at)
    {
        if (Crowds(at) is not { } s || !AsksLeave(s, KinOf(who)?.Id ?? -1) || LedBy(who) == s || who.Leaves.Exists(l => l.Place == s.Id && (!l.Without || l.PullOn > 0) && Map.Distance(l.At, at) <= PlotReach)) return null;
        return SteadOf(who) is { } st && st.Squares().Contains(Stead.Square(at)) ? null : s;
    }
    /// <summary>
    /// They set the first piece on a plot. A permit they carry is used up on it. Without one they are told what it costs, and stopped that
    /// once: if they go on all the same, the village has seen it by morning.
    /// </summary>
    public string? BeginsPlot(Settler who, Point at)
    {
        if (LacksLeave(who, at) is not { } s) return null; var begun = who.Leaves.Find(x => x.Place == s.Id && Map.Distance(x.At, at) <= PlotReach); if (begun != null) { UsesPermit(who, begun); return null; }
        var l = new BuildLeave { Place = s.Id, At = at, Without = true }; if (SteadOf(who) is { } st) l.Stood.UnionWith(st.Squares().Where(c => !who.Leaves.Exists(x => x.Without && x.Place == s.Id && Map.Distance(x.At, c) <= PlotReach)));
        who.Leaves.Add(l); who.Touch(); if (UsesPermit(who, l)) return null;
        int by = Keeping(s); if (KinOf(who) is { } f && RefusesLeave(s, f)) return $"{Souls[by >= 0 ? by : s.Leader].Name} gives you no leave to build in {s.Name}. Build on all the same and they will pull it down.";
        return $"You have no leave to build in {s.Name}. {Souls[by >= 0 ? by : s.Leader].Name} gives it, for {s.BuildAsk:N0}. Build on all the same and it is {(long)WithoutLeaveTimes * s.BuildAsk:N0} once the village sees it. Unpaid, they pull it down.";
    }
    bool UsesPermit(Settler who, BuildLeave l) { if (who.Papers.FirstOrDefault(p => p.BuildsIn == l.Place + 1) is not { } permit) return false; who.DropPaper(permit); l.Without = false; who.Touch(); return true; }
    /// <summary>The plot round this spot that they build on without leave, if they do and have not been told of it aloud. It counts as told from then on.</summary>
    public Settlement? BuildsWithout(Settler who, Point at) { if (who.Leaves.Find(l => l is { Without: true, Told: false } && Map.Distance(l.At, at) <= PlotReach) is not { } l) return null; l.Told = true; return Places[l.Place]; }

    /// <summary>
    /// What was built without leave has been seen by morning, and is owed for. They build no more there until it is paid. Unpaid for <see cref="LeaveWaits"/> days, or built by
    /// somebody the leader will have none of, it is pulled down: two of the village are at it for a day, and by the next morning it is gone.
    /// </summary>
    void SeesPlots()
    {
        foreach (var who in _settlers) for (int i = who.Leaves.Count - 1; i >= 0; i--)
        {
            var l = who.Leaves[i]; if (!l.Without) continue; var s = Places[l.Place]; var st = SteadOf(who); void Says(string word) { st!.LeaveWord = word; st.LeaveOn = Day; TellAsleep(who, word); who.Touch(); }
            // What stood there before the plot was begun is none of it.
            var built = st?.Cells.Where(c => Map.Distance(c, l.At) <= PlotReach && Crowds(c) == s && !l.Stood.Contains(Stead.Square(c)) && !who.Leaves.Exists(o => !o.Without && o.Place == l.Place && Map.Distance(o.At, c) <= PlotReach)).ToList();
            // An outline alone is nothing to see. The leave is still wanting when the first piece goes up.
            if (built is not { Count: > 0 }) { if (l.PullOn > 0) who.Leaves.RemoveAt(i); continue; }
            if (!s.Living || !AsksLeave(s, KinOf(who)?.Id ?? -1)) { l.Without = false; continue; }
            bool refused = KinOf(who) is { } f && RefusesLeave(s, f);
            if (!refused && l.Fine == 0) l.PullOn = 0;       // no longer refused: it is a matter of money again
            if (l.PullOn == 0)
            {
                if (UsesPermit(who, l)) continue;
                l.PullOn = Day + (refused ? 1 : LeaveWaits); if (refused) { Says($"{s.Name} has seen that you built there, where you were refused leave. They will pull it down."); continue; }
                l.Fine = (long)WithoutLeaveTimes * s.BuildAsk; Says($"{s.Name} has seen that you built there without leave. You owe it {l.Fine:N0} for that. If it is not paid in {LeaveWaits} days they pull it down.");
                Tell("rule", $"Somebody built in {s.Name} without leave, and owes it {l.Fine:N0}.");
            }
            if (l.Fine > 0) { long pays = Math.Min(who.Coins, l.Fine); if (pays > 0) { who.Pay(-pays); s.Treasury += pays; l.Fine -= pays; who.Touch(); } if (l.Fine == 0) { l.Without = false; continue; } }
            if (Day < l.PullOn) continue; if (Day == l.PullOn) { SeenPulling(s, built); Says($"{s.Name} is pulling down what you built there without leave."); continue; }
            foreach (var c in built) { st!.Cells.Remove(c); st.Down.Add(c); } who.Leaves.RemoveAt(i); HandChanged(built);
            Says($"{s.Name} has pulled down what you built there without leave."); Tell("building", $"What somebody built in {s.Name} without leave has been pulled down.");
        }
    }
    /// <summary>The same for a household of the village that builds itself a house without leave: it pays what it still owes, or the house comes down unfinished.</summary>
    void SeesSites(Settlement s)
    {
        foreach (int i in s.Families)
        {
            var f = Families[i]; if (f.PullOn == 0 || Day < f.PullOn) continue;
            if (f.Gone || f.Home is not { } h || !AsksLeave(s, f.Id)) { f.PullOn = 0; continue; }
            long owes = WithoutLeaveTimes * (long)s.BuildAsk;
            // shortcut: a house already finished and lived in is let stand for what they can pay; pull it down too when a household can be turned out of its home
            if (h.Complete) { long pays = Math.Min(owes, Spare(f, s)); f.Coins -= pays; s.Treasury += pays; f.PullOn = 0; continue; }
            if (!RefusesLeave(s, f) && Spare(f, s) >= owes) { f.Coins -= owes; s.Treasury += owes; f.PullOn = 0; f.HasLeave = true; continue; }
            if (Day == f.PullOn) { SeenPulling(s, new[] { h.Pitch.Middle }); continue; }
            f.PullOn = 0; f.Stock[(int)Ware.Plank] += h.Planks; h.Planks = 0; h.Household = -1; f.Home = null; Cleared(h, s); f.HouseThink = Day + 20;
            Tell("building", $"What the {NameOf(f)} family built in {s.Name} without leave has been pulled down.");
        }
    }
    /// <summary>Two of the village are at it that day, in the open beside what they pull down.</summary>
    void SeenPulling(Settlement s, IReadOnlyList<Point> built)
    {
        var from = built[0]; Point? beside = null; for (int k = 0; k < 160 && beside == null; k++) { double far = 1 + k / 8, a = k * Math.PI / 4; var p = new Point(from.X + far * Math.Cos(a), from.Y + far * Math.Sin(a)); if (!BuiltNear(p, 0.6) && s.Streets.Open(p)) beside = p; }
        if (beside is not { } at) return;
        var hands = Able(s).Where(o => o.Id != s.Leader && !o.Played && !IsPlayed(o.Id) && o.Years(Day) >= World.OfAge && o.Doing != Doing.Travel && Families[o.Family].Trip?.Who != o.Id && TrodToday(o.Id) == null && !NightWatch(o, Day) && !Collects(s, o.Id) && !s.RightCalls(Day).Any(c => c.Who == o.Id || c.By == o.Id)).OrderByDescending(o => FeelingAbout(o, s.Leader)).ThenBy(o => o.Id).Take(2).ToList();
        if (hands.Count == 2) s.Shows(Day, new() { Who = hands[0].Id, By = hands[1].Id, Pulls = true, What = "building", At = at, Faces = built.MinBy(c => Map.Distance(c, at)) });
    }

    /// <summary>The place whose leave this person can give them, if they lack it there: they live there or not, it is asked of all.</summary>
    public Settlement? GivesLeave(Settler who, int soul)
    {
        if (soul < 0 || soul >= Souls.Count || soul == who.Soul || Souls[soul] is not { Alive: true, Family: >= 0 } p) return null; var s = Places[Families[p.Family].Place];
        return (Keeping(s) is >= 0 and var k ? k : s.Leader) == soul && AsksLeave(s, KinOf(who)?.Id ?? -1) && !who.Papers.Any(x => x.BuildsIn == s.Id + 1) ? s : null;
    }
    public bool RefusesLeave(Settler who, int soul) => GivesLeave(who, soul) is { } s && KinOf(who) is { } f && RefusesLeave(s, f);
    public Spell BuyLeave(Settler who, int soul)
    {
        if (GivesLeave(who, soul) is not { } s) return new(false, "They have no such leave to give you."); if (RefusesLeave(who, soul)) return new(false, "They will not have you build here.");
        if (who.Papers.Count >= PapersAtMost) return new(false, "You carry as many papers as you can keep in order.");
        int price = s.BuildAsk; if (who.Coins < price) return new(false, "You have not enough."); who.Pay(-price); s.Treasury += price; who.Touch();
        int hand = PlayerOf(soul) is { } by ? _settlers.IndexOf(by) : -2 - soul;
        who.TakePaper(new Paper { Id = ++_paperIds, Day = Day, Text = $"The bearer has leave to build on one plot in {s.Name}. {Souls[soul].Name}", Writer = hand, Hand = hand, BuildsIn = s.Id + 1, Skill = 1 });
        return new(true, $"You pay {price:N0} for leave to build on one plot in {s.Name}. The next piece you set down there marks it.");
    }
    /// <summary>Whoever leads tells one of the village what to ask for a plot.</summary>
    public string OrderLeave(Settler who, int soul, int by)
    {
        if (!CanOrder(who, soul)) return "They do not take that from you."; var s = LedBy(who)!; s.BuildAsk = (int)Math.Clamp((long)s.BuildAsk + by, 0, RightAtMost);
        return $"You tell {Souls[soul].Name} what to ask of whoever builds. {LeavePrice(s)}";
    }
    public static string LeavePrice(Settlement s) => s.BuildAsk == 0 ? "Anybody may build here." : $"Leave to build costs {s.BuildAsk:N0} a plot.";
    /// <summary>Whether they lead the place this person's household lives in, and could refuse it leave: null if not, else whether they do.</summary>
    public bool? RefusedBy(Settler who, int soul) => soul >= 0 && soul < Souls.Count && soul != who.Soul && LedBy(who) is { } s && Souls[soul] is { Alive: true, Family: >= 0 } p && p.Family != KinOf(who)?.Id ? s.NoLeave.Contains(p.Family) : null;
    public string Refuses(Settler who, int soul)
    {
        if (RefusedBy(who, soul) is not { } barred) return "That is not yours to say."; var s = LedBy(who)!; int f = Souls[soul].Family;
        if (barred) { s.NoLeave.Remove(f); return $"The {NameOf(Families[f])} family may ask for leave to build in {s.Name} again."; }
        s.NoLeave.Add(f); if (Head(Families[f]) is { } head) Moves(head, who.Soul, -0.1); return $"The {NameOf(Families[f])} family get no leave to build in {s.Name}.";
    }

    /// <summary>Where a sign stands to say that somebody builds with leave: on a player's plot until it is built over, and before a household's house until it is done.</summary>
    public IEnumerable<Point> LeaveSigns()
    {
        foreach (var who in _settlers) foreach (var l in who.Leaves) if (!l.Without && Places[l.Place].Living && new Point(l.At.X + 2.6, l.At.Y + 2.6) is var at && !BuiltNear(at, 0.3)) yield return at;
        foreach (var f in Families) if (f is { Gone: false, HasLeave: true, Home: { Complete: false } h }) { var (x, front, _) = Architect.WayIn(h.Design); yield return h.Pitch.On(x + 1.6, front + 1); }
    }
}
