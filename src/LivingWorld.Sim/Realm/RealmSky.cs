namespace LivingWorld.Sim;

/// <summary>What the sky does over one spot at one moment, each from 0 to 1. Cloud comes before the rain and stays a while after it.</summary>
public readonly record struct Skies(double Rain, double Cloud, double Storm, double Frost, double Drought);

/// <summary>
/// Rain, drought, frost and storms, moving over the land. It is worked out from the land's seed, the place and the hour and from nothing
/// else, so a server and everybody's game have the same weather with not a word sent about it, and what is coming can be asked as well
/// as what is. A valley has good years and bad ones of its own, and in a bad summer the rain goes round it.
/// </summary>
public static class Sky
{
    /// <summary>How kind a year is to crops over the whole land, and at one spot, where 1 is fair. Below <see cref="Dry"/> its summer is a drought.</summary>
    public static double Year(int seed, int year) => 0.72 + 0.28 * (World.Own(seed, year, 301) + World.Own(seed, year, 302));
    public static double Kind(int seed, Point p, int year) => Math.Clamp(Year(seed, year) + 0.55 * (Noise(seed, p.X / Valley, p.Y / Valley, year, 303) - 0.5), 0.4, 1.4);
    public const double Dry = 0.85;
    /// <summary>How far across a valley is, and a front; and how fast a front goes, in metres an hour. Somebody on foot goes about as fast.</summary>
    const double Valley = 3000, Front = 3600, Goes = 1100;

    public static Skies At(int seed, Point p, double hour)
    {
        int day = (int)Math.Floor(hour / 24), of = day % World.DaysPerYear, season = of / 30, year = day / World.DaysPerYear; double kind = Kind(seed, p, year), frost = Frost(seed, p, hour);
        double drought = season == 1 ? Math.Clamp((Dry - kind) / 0.1, 0, 1) : 0;
        // The wind blows from the west, a little to one side or the other as the year has it.
        double veer = (World.Own(seed, year, 304) - 0.5) * 1.6, x = p.X - Goes * hour * Math.Cos(veer), y = p.Y - Goes * hour * Math.Sin(veer), t = hour / 30; int k = (int)Math.Floor(t); double part = t - k;
        double heavy = Mix(Sheet(k), Sheet(k + 1), part * part * (3 - 2 * part)), at = (season switch { 0 => 0.6, 1 => 0.66, 2 => 0.58, _ => 0.62 }) + 0.12 * (1 - kind) + 0.4 * drought;
        double Sheet(int n) => 0.7 * Noise(seed, x / Front, y / Front, n, 305) + 0.3 * Noise(seed, x / 1300, y / 1300, n, 306);
        double rain = Math.Clamp((heavy - at) / 0.1, 0, 1) * (1 - frost), storm = season == 3 ? 0 : Math.Clamp((heavy - at - 0.24) / 0.03, 0, 1);
        return new(rain, Math.Clamp((heavy - at + 0.16) / 0.16, 0, 1) * (1 - 0.8 * frost), storm, frost, drought);
    }
    /// <summary>A clear night freezes: most nights of winter, and now and then one in the first half of spring or at the end of autumn, in one valley and not the next.</summary>
    static double Frost(int seed, Point p, double hour)
    {
        double of = ((hour + 12) % 24 + 24) % 24; int night = (int)Math.Floor((hour + 12) / 24), day = (night % World.DaysPerYear + World.DaysPerYear) % World.DaysPerYear;       // counted from noon to noon, and called by the day it ends on
        double bites = day >= 90 ? 0.4 : day >= 80 ? 0.66 : day < 10 ? 0.74 : day < 24 ? 0.8 : 2; if (bites > 1 || of < 9 || of > 22) return 0;
        return Math.Clamp((Noise(seed, p.X / Valley, p.Y / Valley, night, 307) - bites) / 0.08, 0, 1) * Math.Clamp((of - 9) / 4, 0, 1) * Math.Clamp((22 - of) / 3, 0, 1);
    }
    /// <summary>How deep the snow lies, from 0 to 1. The first nights of winter whiten the land; what falls from the clouds in winter falls as snow and lies, settling a little every day, and spring melts it within days. It is only seen: nothing in the rules asks for it.</summary>
    public static double Snow(int seed, Point p, double hour)
    {
        double year = World.DaysPerYear * 24.0, of = (hour % year + year) % year, began = hour - of + 90 * 24, now = hour; if (of < 12 * 24) began -= year; else if (of < 90 * 24) return 0;
        double end = Math.Min(now, began + 30 * 24), lies = 0; for (double h = began; h < end; h += 3) { lies = Math.Min(1, lies + 0.10 * Math.Min(1, At(seed, p, h).Rain * 1.5)); if (lies > 0.55) lies -= 0.0025; }
        // However dry the winter, the ground is white from its third day.
        double least = 0.45 * Math.Clamp((end - began) / 72, 0, 1); lies = Math.Max(lies, least); return of < 12 * 24 ? Math.Max(0, lies - of / (9 * 24)) : lies;
    }
    /// <summary>Whether what falls just now falls as snow.</summary>
    public static bool Snows(double hour) => (int)Math.Floor(hour / 24) % World.DaysPerYear >= 90;

    /// <summary>Whether the rivers are frozen hard enough to walk on: only in a hard winter, about one in three, from a few days into it until spring. The sea never is.</summary>
    public static bool Iced(int seed, int day) => day % World.DaysPerYear >= 95 && World.Own(seed, day / World.DaysPerYear, 308) < 0.35;

    /// <summary>In how many hours the next storm breaks here, or -1 if none does within so many.</summary>
    public static double StormIn(int seed, Point p, double hour, double within = 8) { for (double h = 0; h <= within; h += 0.5) if (At(seed, p, hour + h).Storm > 0.5) return h; return -1; }

    static double Mix(double a, double b, double t) => a + (b - a) * t;
    static double Noise(int seed, double x, double y, int n, int salt)
    {
        int i = (int)Math.Floor(x), j = (int)Math.Floor(y); double u = x - i, v = y - j; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); int s = unchecked(seed * 7919 + n * 104729 + salt);
        return Mix(Mix(World.Own(i, j, s), World.Own(i + 1, j, s), u), Mix(World.Own(i, j + 1, s), World.Own(i + 1, j + 1, s), u), v);
    }
}

// What the weather does to the land and to whoever lives there, played or not alike: a frost kills part of what is coming up and it has to be
// sown again, a storm beats down standing corn and tears at roofs, a drought stops the brooks, and no fire burns under open sky in heavy rain.
public sealed partial class Realm
{
    public Skies SkyAt(Point p, double hour) => Sky.At(Options.Seed, p, hour);
    /// <summary>Whether it rains too hard for anybody to sit out in it.</summary>
    public bool Pours(Point p, int day, double hour) => SkyAt(p, day * 24.0 + hour).Rain > 0.4;
    /// <summary>What part of a sown strip one hard frost kills, of standing corn one storm lays flat, and of a building's timber it spoils.</summary>
    public const double FrostKills = 0.08, StormFlattens = 0.05, StormTears = 0.003;
    /// <summary>The first and last hour of a day's storm at a spot, or null on a day without one.</summary>
    public (double From, double Until)? StormOn(Point p, int day)
    {
        double from = -1, until = 0; for (double h = 0; h < 24; h += 0.5) if (SkyAt(p, day * 24.0 + h).Storm > 0.5) { if (from < 0) from = h; until = h + 0.5; } return from < 0 ? null : (from, until);
    }
    /// <summary>What part of the working day a storm takes from whoever works out of doors.</summary>
    double Stormed(Point p) => StormOn(p, Day) is { } s ? Math.Clamp((Math.Min(s.Until, 18) - Math.Max(s.From, 7)) / 11, 0, 0.9) : 0;

    void SkyDay()
    {
        if (Sky.Iced(Options.Seed, Day) != this.Over.Iced)
        {
            this.Over.Iced = !this.Over.Iced; this.Over.Weigh();       // ways over the ice, or round by the bridges again
            Tell("frost", this.Over.Iced ? "It is bitter cold. The rivers have frozen hard enough to walk on." : "The ice on the rivers has broken up.", 7);
        }
        var seen = new Dictionary<(int, int), (double Frost, bool Storm)>();
        (double Frost, bool Storm) Over(Point p)
        {
            var cell = ((int)Math.Floor(p.X / 500), (int)Math.Floor(p.Y / 500)); if (seen.TryGetValue(cell, out var s)) return s; var mid = new Point(cell.Item1 * 500 + 250, cell.Item2 * 500 + 250);
            return seen[cell] = (SkyAt(mid, Day * 24.0 + 4).Frost, StormOn(mid, Day) != null);
        }
        foreach (var x in Fields) if (x.Sown > 0 && x.Reaped < 1 && Season < 3) { var (frost, storm) = Over(x.At); x.Sown *= (1 - (Season == 0 ? FrostKills * frost : 0)) * (storm ? 1 - StormFlattens : 1); }
        foreach (var f in Families) if (!f.Gone && f.Home is { Complete: true } h && Over(h.Pitch.Place.At).Storm) f.Worn = Math.Min(h.Timber * SpoilsAtMost, f.Worn + h.Timber * StormTears);
        foreach (var st in _steads) if (st.Timber > 0 && st.Cells.Count > 0 && Over(st.Cells[0]).Storm) st.Worn += st.Timber * StormTears;
        foreach (var s in Places)
        {
            if (!s.Living) continue; var (frost, storm) = Over(s.Centre);
            if (storm) Tell("storm", $"A storm broke over {s.Name}{(Season == 2 ? " and laid the corn flat" : "")}.", (int)StormOn(s.Centre, Day).GetValueOrDefault().From);
            if (Season == 0 && frost > 0.5) Tell("frost", $"A hard frost at {s.Name} killed part of what was coming up.", 7);
        }
    }

    /// <summary>Whether they are among the three oldest in their village who work the land or mind beasts: those who read the sky for the rest.</summary>
    public bool ReadsSkies(Soul p) => OnTheLand(p) && Places[Families[p.Family].Place].Families.SelectMany(i => Families[i].Members).Select(i => Souls[i]).Where(OnTheLand).OrderBy(q => q.BornDay).Take(3).Contains(p);
    static bool OnTheLand(Soul p) => p is { Alive: true, Sick: false, Calling: Job.Farmer or Job.Herder };

    /// <summary>What an old farmer makes of the sky: a storm on its way, a frost tonight, or a summer without rain. Null when there is nothing to warn of.</summary>
    public string? ReadsTheSky(Point p, double hour)
    {
        if (SkyAt(p, hour) is { Storm: > 0.5 }) return null; double storm = Sky.StormIn(Options.Seed, p, hour);
        if (storm > 0) return storm < 3 ? "Feel that wind? A storm will be on us within the hour or two. Get under a roof." : "My knees ache and the beasts are huddling. There is a storm coming today.";
        double four = Math.Floor((hour + 20) / 24) * 24 + 4; int day = (int)(four / 24) % World.DaysPerYear; if (day is < 30 or >= 80 and < 90 && SkyAt(p, four).Frost > 0.4) return "Clear sky and no wind. It will freeze tonight.";
        return SkyAt(p, hour).Drought > 0 ? "No rain, and none coming. The corn will be thin this year." : null;
    }
}
