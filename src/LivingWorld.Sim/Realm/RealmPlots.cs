using System.Runtime.CompilerServices;
namespace LivingWorld.Sim;

/// <summary>Ground somebody could have for themselves: where, what it is now, what is asked for it, and what it would take and bring.</summary>
/// <param name="Days">Days of work alone to clear it and dig it over by spade.</param>
public readonly record struct Tract(Footing What, Point At, double Size, long Price, int PaidTo, double Days, int Seed, int Brings, Point[] Edge);

/// <summary>Finding land to plough, what one's own land asks for today, and letting the days go by until it asks for something.</summary>
public sealed partial class Realm
{
    // ---- whether there is room ----

    /// <summary>One more strip at one side of a field as it would lie, on a sketch of the field: the field itself is left alone. Null if there is no room for it.</summary>
    Croft? RoomBeside(Common x, bool high)
    {
        if (x.Strips.Count >= x.Most || (high ? x.ShutHigh : x.ShutLow)) return null;
        var sketch = new Common { Id = x.Id, At = x.At, Facing = x.Facing, Broad = x.Broad, Long = x.Long, Most = x.Most, Low = x.Low }; sketch.Lines.AddRange(x.Lines); return Draws(sketch, high, x);
    }
    /// <summary>The first strip of a new field as it would lie here. Null if none fits.</summary>
    Croft? RoomFor(Point at) => Lays(at, AlongTheSlope(at, 0))?.Strip;

    // ---- a field somebody sets out themselves ----

    public const int FieldMostStrips = 6; public const double FieldBroad = 5, FieldShortest = Shortest, FieldLongest = 40;
    /// <summary>The corners of a field set out so: <paramref name="strips"/> strips side by side, the furrows running along <paramref name="facing"/>.</summary>
    public static Point[] FieldCorners(Point at, double facing, double along, int strips)
    {
        var (s, c) = Math.SinCos(facing); double a = along / 2, w = strips * FieldBroad / 2; Point On(double x, double y) => new(at.X + x * c - y * s, at.Y + x * s + y * c);
        return new[] { On(-a, -w), On(a, -w), On(a, w), On(-a, w) };
    }
    /// <summary>
    /// Ploughs out a field where and as big as somebody would have it, by the rules for taking a strip: near a village and not in it, on ground that is
    /// nobody's and would bear, and no more of it than they could plough. It costs nothing. Null if it could not be, and then why.
    /// </summary>
    public string? LayField(Settler who, Point at, double facing, double along, int strips)
    {
        if (!double.IsFinite(at.X + at.Y + facing + along) || strips < 1 || strips > FieldMostStrips || along < FieldShortest || along > FieldLongest) return "No field is that shape.";
        if (Village(at) is not { } s) return "This is too far from any village. Nobody here would plough with you, or buy what you grew.";
        var (about, homes, walled) = Round(at); var (sin, cos) = Math.SinCos(facing); double wide = strips * FieldBroad, logs = 0; int n = 0;
        for (double i = 0; i <= along + 1.9; i += 2) for (double k = 0; k <= wide + 1.9; k += 2)
        {
            double x = Math.Min(i, along) - along / 2, y = Math.Min(k, wide) - wide / 2; var p = new Point(at.X + x * cos - y * sin, at.Y + x * sin + y * cos);
            if (Places.Any(o => o.Living && Map.Distance(o.Centre, p) < o.Streets.Reach + 8)) return "Part of it lies where people build.";
            if (StripAt(p) != null) return "Part of it lies on a field that is there.";
            if (!Ploughable(p, null, about, homes, walled)) return "Nothing would grow on part of it, or something is in the way.";
            logs += Land.Trees[Land.At(p)]; n++;
        }
        var field = new Common { Id = _commons, Facing = facing, Broad = FieldBroad, Long = along, Low = -(strips / 2) };
        double off = strips % 2 * FieldBroad / 2; field.At = new(at.X + off * sin, at.Y - off * cos);
        for (int i = 0; i <= strips; i++) field.Lines.Add((-along / 2, along / 2)); for (int i = 0; i < strips; i++) field.Strips.Add(new Croft { In = field, K = field.Low + i });
        field.Measure(); if (Pokes(field) != null) return "Part of it lies on a field that is there.";
        double size = along * wide / Croft.Acre, rough = logs / n * size * Croft.Acre / (Land.Cell * Land.Cell) / LogsADay * 0.5;
        if (Refuses(who, null, size, rough, s) is { } no) return no;
        if (HoldingOf(who) == null && size * Croft.SowDays / BySpade + rough > 30) return "That is more than you could plough in a spring. Make it smaller, or find clearer ground.";
        _commons++; Commons.Add(field); var h = Hold(who, s, field.At); if (h.Strips.Count == 0) h.At = Map.Between(field.Strips[0].Edge[0], field.Strips[0].Edge[1], 0.5);
        foreach (var x in field.Strips) { Break(x); x.Holder = h; h.Books.Fields.Add(x); }
        foreach (var o in CommonsNear(at, 60).ToList()) if (o != field) Meet(o);
        who.Touch(); return null;
    }

    // ---- where to have some ----

    sealed class Sought { public Settler? Who; public int Day = -1, Place, Lines; public long Coins; public Tract? Found; }
    // Beside the land and not in it, since nothing of this is worth keeping.
    static readonly ConditionalWeakTable<Realm, Sought> _sought = new();

    /// <summary>The ground that would be least trouble to come by for somebody who asks about it here: near, cheap and clear. Null if there is none.</summary>
    public Tract? LandFor(Settler who, Point at)
    {
        var s = HoldingOf(who) is { Strips.Count: > 0 } h ? Places[h.Place] : Places.Where(p => p.Living).OrderBy(p => Map.Distance(p.Centre, at)).FirstOrDefault(); if (s == null) return null;
        var was = _sought.GetOrCreateValue(this); int lines = Commons.Sum(c => c.Lines.Count);
        if (was.Who == who && was.Day == Day && was.Place == s.Id && was.Lines == lines && was.Coins == who.Coins) return was.Found;
        (was.Who, was.Day, was.Place, was.Lines, was.Coins) = (who, Day, s.Id, lines, who.Coins); return was.Found = Finds(who, s);
    }
    Tract? Finds(Settler who, Settlement s)
    {
        Tract? best = null; double least = double.MaxValue;
        foreach (var c in CommonsNear(s.Centre, 900).ToList())
        {
            foreach (var x in c.Strips) if (x.Free) Think(x.At);
            foreach (bool high in new[] { false, true }) { var (a, b) = high ? c.Lines[^1] : c.Lines[0]; Think(c.On((a + b) / 2, (high ? c.Low + c.Lines.Count - 0.5 : c.Low - 0.5) * c.Broad)); }
        }
        // Nobody has any to spare: then it is new ground, as near as it can be had.
        if (best == null) for (int i = 0; i < 160 && best == null; i++) { double r = s.Streets.Reach + 16 + i * 2.5; Think(new(s.Centre.X + r * Math.Cos(i * 2.4), s.Centre.Y + r * Math.Sin(i * 2.4))); }
        return best;

        void Think(Point p)
        {
            var g = GroundAt(who, p); if (g.No != null || g.What is not (Footing.Free or Footing.Beside or Footing.New) || Village(p) != s) return;
            double size = g.Strip?.Size ?? Spread(g.Edge!); int c = Land.At(p);
            double rough = g.Strip?.Rough ?? Land.Trees[c] * Croft.Acre / (Land.Cell * Land.Cell) / LogsADay * 0.5 * size, days = rough + size * Croft.SowDays / BySpade;
            double trouble = Map.Distance(p, s.Centre) / Afoot / 60 + days * 1.5 + g.Price / Math.Max(1.0, s.Market.DaysPay) * 10 + (g.Price > who.Coins ? 1000 : 0); if (trouble >= least) return;
            least = trouble; best = new(g.What, p, size, g.Price, g.PaidTo, days, (int)Math.Ceiling(size * SeedCorn - 0.01), (int)(Croft.Yields * size * (g.Strip?.Soil ?? 0.3 + Land.Soil[c] / 255.0)), g.Edge!);
        }
        static double Spread(Point[] e) { double sum = 0; for (int i = 0; i < e.Length; i++) { var (a, b) = (e[i], e[(i + 1) % e.Length]); sum += a.X * b.Y - b.X * a.Y; } return Math.Abs(sum) / 2 / Croft.Acre; }
    }
    /// <summary>What anybody would tell them about it.</summary>
    string Told(Tract x, Settler who) => (x.What switch { Footing.Free => "A strip lies there that nobody ploughs.", Footing.Beside => "There is room for one more strip beside a field there.", _ => "No field here has a strip to spare, but this ground could be broken." })
        + (x.Price > 0 ? $" The {NameOf(Families[x.PaidTo])} family want {x.Price:N0} coins to let it go{(who.Coins < x.Price ? $", and you have {who.Coins:N0}" : "")}." : " It costs nothing.") + $" It takes {x.Seed} grain for seed and about {Math.Max(1, x.Days):0} days by spade, fewer with borrowed oxen, and brings about {x.Brings} grain.";

    // ---- what it asks for ----

    /// <summary>What a strip of theirs could be given today, in a word or two. Null if it wants nothing.</summary>
    string? Asks(Croft x) => x.Rough > 0 ? "clear" : Season switch
    {
        0 when x.Sown < 1 && !(x.Tired && x.Sown <= 0) => "plough and sow", 1 when x.Sown > 0 && x.Tended < Math.Min(3, DayOfYear * 0.1 - 2.9) => "weed", 2 when x.Sown > 0 && x.Reaped < 1 => "reap", _ => null,
    };
    /// <summary>The first of their strips that wants something, and what.</summary>
    public (Croft Strip, string What)? LandAsks(Settler who) { if (HoldingOf(who) is { } h) foreach (var x in h.Strips) if (Asks(x) is { } what) return (x, what); return null; }
    /// <summary>What there is to do on the strip somebody stands on, if it is theirs.</summary>
    public string? AsksHere(Settler who, Point at) => StripAt(at) is { Holder: { } h } x && h.Keeper == who ? Asks(x) : null;

    /// <summary>How many days what they carry would feed them.</summary>
    static double Fare(Settler who) { double food = 0; for (int w = 0; w < Callings.Wares; w++) if (Callings.Food((Ware)w)) food += who.Has((Ware)w) * Callings.Feeds[w]; return food; }
    /// <summary>
    /// Why somebody who lets the days go by would look up this morning. Null while nothing wants them. The days themselves go by as they always do:
    /// they eat what they carry, and whatever comes to the village comes.
    /// </summary>
    public string? LooksUp(Settler who)
    {
        if (who.Health < 60) return "You are not well. Something has to be done about it.";
        if (who.DaysDry > 0) return "You have run out of water.";
        if (who.DaysHungry > 0 || Fare(who) < 3) return HoldingOf(who) is { } h && h.Has(Ware.Grain) > 0 ? $"You have hardly anything left to eat. {h.Has(Ware.Grain)} grain lie on your heap." : "You have hardly anything left to eat.";
        if (LandAsks(who) is { } a) return $"It is time to {a.What} your strip.";
        if (_tasks.Exists(t => t.Who == who && t.State == JobState.Open && t.Due - Day <= 1)) return "You gave your word on a job, and it is nearly due.";
        if (DayOfYear % 30 == 0) return Season switch { 0 => "It is spring.", 1 => "It is summer.", 2 => "It is autumn.", _ => "The first frost has come." };
        return null;
    }
}
