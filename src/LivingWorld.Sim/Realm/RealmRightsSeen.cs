namespace LivingWorld.Sim;

// What was paid today for the use of a wood or a water, and who was caught without the right to it, so that it can be seen and heard. The rules are in RealmRights.cs.

/// <summary>Somebody buys a right at the door of whoever sells it, or is stopped at work by somebody who saw that they have none.</summary>
public sealed class RightCall
{
    public int Who, By = -1; public bool Caught, Pulls; public string What = ""; public long Paid; public Point At, Faces;
}
public sealed partial class Settlement
{
    List<RightCall>? _rightCalls; internal int RightsOn;
    /// <summary>What there was of it on the day given.</summary>
    public IReadOnlyList<RightCall> RightCalls(int day) => RightsOn == day && _rightCalls != null ? _rightCalls : Array.Empty<RightCall>();
    internal void Shows(int day, RightCall call) { if (RightsOn != day) (_rightCalls ??= new()).Clear(); RightsOn = day; (_rightCalls ??= new()).Add(call); }
}
public sealed partial class Realm
{
    /// <summary>They go to the door of whoever sells it, with the coins.</summary>
    void SeenBuying(Settlement s, Soul p, int seller, string what, long paid) { var (at, faces) = TaxDoor(Families[Souls[seller].Family]); s.Shows(Day, new() { Who = p.Id, By = seller, What = what, Paid = paid, At = at, Faces = faces }); }
    internal bool Collects(Settlement s, int id) => s.TaxedOn == Day && (s.Collector == id || s.Escort == id);
    /// <summary>Where one of the two stands for it, and the other. The buyer stands before the door and the seller in it; whoever is caught is where they work that day.</summary>
    public (Point At, Point Other) StandsFor(RightCall c, int id)
    {
        Point one, two;
        // Two who pull something down stand side by side before it.
        if (c.Pulls) { double off = Math.Max(0.1, Map.Distance(c.At, c.Faces)); return id == c.Who ? (c.At, c.Faces) : (new(c.At.X - (c.Faces.Y - c.At.Y) / off * 1.4, c.At.Y + (c.Faces.X - c.At.X) / off * 1.4), c.Faces); }
        if (c.Caught) { one = Souls[c.Who].At; two = new(one.X + 1.5, one.Y); }
        else { double far = Math.Max(0.1, Map.Distance(c.At, c.Faces)); two = c.At; one = new(two.X + 1.5 * (two.X - c.Faces.X) / far, two.Y + 1.5 * (two.Y - c.Faces.Y) / far); }
        return id == c.Who ? (one, two) : (two, one);
    }
    /// <summary>A guard goes out to where they are at it, if the place has one free, and else one of those who live there does.</summary>
    void SeenCaught(Settlement s, Soul p, string what, long paid)
    {
        bool Busy(int i) => s.RightCalls(Day).Any(c => c.Caught && c.By == i);
        var by = Able(s).Where(o => o.Id != p.Id && o.Family != p.Family && !o.Played && o.Years(Day) >= World.OfAge && o.Doing != Doing.Travel && Families[o.Family].Trip?.Who != o.Id && TrodToday(o.Id) == null && !NightWatch(o, Day) && !Busy(o.Id) && !Collects(s, o.Id)).OrderBy(o => o.Calling == Job.Guard ? 0 : 1).ThenBy(o => Own(o.Id, Day, 431)).FirstOrDefault();
        if (by != null) s.Shows(Day, new() { Who = p.Id, By = by.Id, Caught = true, What = what, Paid = paid });
    }
}
