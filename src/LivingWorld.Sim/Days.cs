namespace LivingWorld.Sim;

/// <summary>The numbers behind how people spend their days.</summary>
public static class Habits
{
    /// <summary>The hour each trade tends to start work, in the order of <see cref="Job"/>. Where someone falls round it is their own habit.</summary>
    public static readonly int[] StartsAt = { 9, 6, 5, 7, 7, 8, 7, 7, 0, 8, 11, 0, 0 };
    /// <summary>How far a habit lies from the custom of the trade, and how far a day strays from the habit, in hours either way.</summary>
    public const double HabitSpread = 1.8, DaySpread = 1.1;
    /// <summary>Hours of work somebody means to do, by habit. The poor do more.</summary>
    public const double ShortDay = 8.8, LongDay = 11, PoorDoMore = 0.8;
    public const long Poor = 1500, Comfortable = 6000;
    /// <summary>How often somebody with coin put by takes a day off, for the merely comfortable and for the rich.</summary>
    public const double DayOff = 0.02, DayOffRich = 0.10;
    /// <summary>Those who work near home go back at midday this often.</summary>
    public const double HomeAtNoon = 0.45;
    /// <summary>A guard's watch in hours, and how long after it they sleep.</summary>
    public const int Watch = 9, SleepsAfter = 4, Sleeps = 8;
    /// <summary>Goods are laid out for the day at this hour, and nobody's day begins before it.</summary>
    public const int StallsLaidOut = 3;
    /// <summary>When a settler's shop opens.</summary>
    public const int ShopOpens = 8;
    /// <summary>A carter stops for the night about these hours, sooner or later by nature, and sleeps wherever that finds them.</summary>
    public const double RoadCloses = 21, RoadOpens = 6;
    /// <summary>The shortest and longest they stay at the far end to trade, in hours on the move.</summary>
    public const double ShortRest = 0.5, LongRest = 8;
}

public sealed partial class Person
{
    internal int PlanDay = -1;
    internal bool Up, Finished, OffToday, InnToday, Sociable;
    /// <summary>Their day, in hours: when they mean to get up, begin work, break off at noon and go to bed, and how long they mean to work.</summary>
    public int Wakes { get; internal set; } = 6;
    public int Starts { get; internal set; } = 7;
    public int Noon { get; internal set; } = -1;
    public int Bed { get; internal set; } = 22;
    public int MeansToWork { get; internal set; } = 10;
    /// <summary>Until when, in hours of the world, they stay where they are, and with whom.</summary>
    internal int StaysUntil = -1;
    internal int With = -1;
    internal Point OutAt, WasAt, Faces;
    // carters: the hour of the world they set off, how long they rest at the far end, and the share of the time they have that they spend moving
    internal int SetsOff;
    internal double RestsFor, Unhurried = 1;
}

/// <summary>
/// People live by their own clocks. Each has habits, each day strays from them a little, and hour by hour they do what
/// matters most to them then: a bare larder sends one to market early, an empty purse keeps another at work late, and
/// somebody with neither worry goes to see a friend. Nobody is told to be anywhere at a given hour.
/// </summary>
public sealed partial class World
{
    /// <summary>A number from 0 to 1 that is always the same for the same things. For habits and places, which should not use up the world's own chance.</summary>
    internal static double Own(int a, int b, int c = 0)
    {
        ulong z = (ulong)(uint)a * 0x9E3779B97F4A7C15UL ^ (ulong)(uint)b * 0xC2B2AE3D27D4EB4FUL ^ (ulong)(uint)c * 0x165667B19E3779F9UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; z ^= z >> 31;
        return (z >> 11) * (1.0 / (1UL << 53));
    }

    double Stray(double most) => (_rng.Unit() + _rng.Unit() - 1) * most;

    /// <summary>In the small hours: what somebody means to do with the day to come.</summary>
    void LayOutDay(Person p)
    {
        p.PlanDay = Day; p.Up = p.Finished = p.OffToday = p.InnToday = p.Sociable = false;
        p.HoursWorked = 0;
        var home = Households[p.Household];
        if (home.PlanDay != Day)
        {
            home.PlanDay = Day;
            home.Supper = Math.Clamp((int)Math.Round(18.2 + (Own(home.Id, 1) - 0.5) * 3 + Stray(1)), 16, 20);
            home.ShopHour = Math.Clamp((int)Math.Round(11 + (Own(home.Id, 2) - 0.5) * 8 + Stray(2.5)), 7, 17);
        }
        int job = (int)p.Job;
        double strays = Habits.DaySpread * (1.6 - 1.2 * p.Nature.Steady);
        double starts = Habits.StartsAt[job] + (0.5 - p.Nature.Early) * 4 * Habits.HabitSpread + Stray(strays);
        p.Starts = Math.Clamp((int)Math.Round(starts), Habits.StallsLaidOut + 1, 13);
        p.Wakes = Math.Clamp(p.Starts - 1 - (int)(Own(p.Seed, 4) * 2), Habits.StallsLaidOut, 11);
        double means = Habits.ShortDay + (Habits.LongDay - Habits.ShortDay) * p.Nature.Diligent + Stray(strays) + (home.Coins < Habits.Poor ? Habits.PoorDoMore : 0);
        p.MeansToWork = Math.Clamp((int)Math.Round(means), 6, 12);
        if (home.Coins > Habits.Comfortable && p.Job != Job.Guard)
        {
            double rich = Math.Min(1, home.Coins / 45000.0);
            p.OffToday = _rng.Chance(Habits.DayOff + (Habits.DayOffRich - Habits.DayOff) * rich * 2 * (1 - p.Nature.Diligent));
        }
        bool near = p.Job is Job.Baker or Job.Smith or Job.Builder or Job.Healer;
        p.Noon = near && _rng.Chance(Habits.HomeAtNoon) ? 11 + _rng.Next(4) : -1;
        p.Bed = Math.Clamp((int)Math.Round(p.Wakes + 16 + (Own(p.Seed, 6) - 0.5) * 2 + Stray(strays)), home.Supper + 1, 24);
        if (!p.IsAdult(Day)) { p.Wakes = 9 - (int)Math.Round(3 * p.Nature.Early); p.Bed = 20 + (int)(2 * Own(p.Seed, 6)); }
    }

    /// <summary>When a guard's watch begins. It is their own, and moves on by some hours every couple of weeks.</summary>
    int WatchBegins(Person p) => (int)(Own(p.Seed, 7) * 24 + (Day + p.Id % 14) / 14 * 5) % 24;
    int SinceWatch(Person p) => (Hour - WatchBegins(p) + 24) % 24;

    /// <summary>Whether somebody is in bed at this hour.</summary>
    public bool Asleep(Person p) => p.Side == Side.Town && p.Place == Place.Home
        && (p.Job == Job.Guard && p.IsAdult(Day) ? SinceWatch(p) is >= Habits.Watch + Habits.SleepsAfter and < Habits.Watch + Habits.SleepsAfter + Habits.Sleeps : Hour <= p.Wakes || Hour > p.Bed);

    /// <summary>One hour of one townsperson's life.</summary>
    void Live(Person p)
    {
        if (p.PlanDay != Day) LayOutDay(p);
        if (p.JailDays > 0) { p.Place = Place.Jail; return; }
        if (p.TripDays > 0) { p.Place = OnRoad(p, 0.5) ? Place.Road : Place.Home; return; }
        bool adult = p.IsAdult(Day), shops = adult && IsShopper(p);
        var home = Households[p.Household];
        if (shops && home.AteDay != Day && Hour >= home.Supper) { home.AteDay = Day; Eat(home, p); }

        if (adult && p.Job == Job.Guard)
        {
            int since = SinceWatch(p);
            if (since < Habits.Watch && !p.Sick) { p.Place = Place.Work; p.HoursWorked++; return; }
            if (since is >= Habits.Watch + Habits.SleepsAfter and < Habits.Watch + Habits.SleepsAfter + Habits.Sleeps && !(shops && GoesShopping(home))) { p.Place = Place.Home; return; }
            if (shops && GoesShopping(home)) { GoShopping(p, home); return; }
            Leisure(p, home);
            return;
        }

        // Whoever minds a shop keeps the shop's hours, whatever their own are.
        if (p.ShopDay == Day && p.Shop >= 0 && Hour is >= Habits.ShopOpens and < Habits.ShopOpens + Habits.Watch) { p.Up = true; p.Place = Place.Work; return; }
        if (Hour < p.Wakes || Hour >= p.Bed) { WrapUp(p); p.Place = Place.Home; return; }
        if (!p.Up)
        {
            p.Up = true; p.Place = Place.Home;
            if (adult) PlanWork(p);
            return;
        }
        if (!adult) { if (p.Sick || p.AgeYears(Day) < 4) p.Place = Place.Home; else Leisure(p, home); return; }

        if (shops && GoesShopping(home)) { GoShopping(p, home); return; }
        if (p.Sick) { WrapUp(p); p.Place = Place.Home; return; }
        bool works = !p.OffToday && !p.Finished && Hour >= p.Starts;
        if (works && _canWork(p))
        {
            if (Hour == p.Noon && p.HoursWorked > 0) { p.Place = Place.Home; return; }
            p.Place = Place.Work;
            if (++p.HoursWorked >= p.MeansToWork || Hour >= p.Bed - 1) { p.Finished = true; FinishWork(p); }
            return;
        }
        if (p.HoursWorked == 0 && !p.OffToday) { LookForErrand(p); if (p.Errand >= 0 && p.ErrandDay == Day && p.Place == Place.Work && p.StaysUntil < Now) { p.StaysUntil = Now + _rng.Next(2); return; } }
        if (Hour == home.Supper) { p.Place = Place.Home; return; }
        Leisure(p, home);
    }

    /// <summary>Work broken off by the night, by sickness or by a bridge shut in their faces still counts for what it was.</summary>
    void WrapUp(Person p)
    {
        if (p.HoursWorked == 0 || p.Finished || p.Job is Job.None or Job.Guard) return;
        p.Finished = true;
        FinishWork(p);
    }

    /// <summary>
    /// A household shops when it is running short, each at its own idea of short, or when somebody means to look for
    /// cloth. Those with nothing in the house go as soon as they are up.
    /// </summary>
    bool GoesShopping(Household h)
    {
        if (h.ShoppedDay == Day || Hour is < 6 or > 18) return false;
        int daily = BreadPerDay(h);
        if (h.Bread < daily) return true;
        if (Hour < h.ShopHour) return false;
        double patience = 1.2 + 1.3 * People[h.Members[0]].Nature.Careful;
        return h.Bread < daily * patience || h.Wood < 3 || h.Coins > 7000 && Own(h.Id, 9, Day) < 0.3 || NeedsCloth(h);
    }

    void GoShopping(Person p, Household h)
    {
        h.ShoppedDay = Day;
        p.Place = Place.Market;
        Shop(p);
    }

    /// <summary>An hour of somebody's own. They stay where they are if they are not done there, and otherwise do as they feel.</summary>
    void Leisure(Person p, Household home)
    {
        if (p.StaysUntil >= Now && p.Place is not (Place.Home or Place.Market)) return;
        bool adult = p.IsAdult(Day), evening = Hour >= 17;
        if (adult && evening && !p.InnToday && home.Coins > 2000 && Hour < p.Bed - 1)
        {
            double richness = Math.Min(1, home.Coins / 45000.0);
            // Spread over the evening, it comes to the same as one visit in twenty for the poor and two in three for the rich.
            if (_rng.Chance((0.05 + 0.6 * richness) / 3.2 * 2 * p.Nature.Sociable) && VisitInn(p, home)) { p.InnToday = true; p.StaysUntil = Now + _rng.Next(3); return; }
        }
        if (adult && p.Spouse < 0 && !p.Sociable && Hour >= 16) { p.Sociable = true; Meet(p, _rng.Next(People.Count)); }
        double dark = Hour is < 6 or >= 21 ? 0.15 : Hour >= 19 ? 0.5 : 1, cold = Season == 3 ? 0.55 : 1;
        // Whoever has been on their feet all day would sooner sit down.
        double stay = 1.6 + (p.Finished ? 1.3 : 0), visit = (adult ? 1.0 : 0.6) * p.Nature.Sociable * dark, stroll = (adult ? 1.1 : 5.2) * p.Nature.Restless * dark * cold;
        double pick = _rng.Unit() * (stay + visit + stroll);
        if (pick < visit && Friend(p) is { } friend)
        {
            p.Place = Place.Visit; p.With = friend.Id; p.StaysUntil = Now + _rng.Next(3);
            if (adult && friend.Place == Place.Home) { Remember(p, friend.Id, 2, MemoryKind.Friend); Remember(friend, p.Id, 2, MemoryKind.Friend); }
            return;
        }
        if (pick >= visit && pick < visit + stroll)
        {
            p.Place = Place.Out; (p.OutAt, p.Faces) = Haunt(p, home); p.StaysUntil = Now + _rng.Next(2);
            return;
        }
        p.Place = Place.Home;
    }

    /// <summary>Somebody they like well enough to call on, who has a door to knock at.</summary>
    Person? Friend(Person p)
    {
        int from = _rng.Next(p.Memories.Length);
        for (int i = 0; i < p.Memories.Length; i++)
        {
            var m = p.Memories[(from + i) % p.Memories.Length];
            if (m.Kind == MemoryKind.Friend && m.Feeling > 0 && People[m.Who] is { Alive: true, Side: Side.Town, Household: >= 0 } f && f.Household != p.Household) return f;
        }
        return null;
    }

    /// <summary>Somewhere to stand about: with a knot of people on the square, by a gate, in front of the chapel, or in their own street.</summary>
    (Point At, Point Faces) Haunt(Person p, Household home)
    {
        double where = _rng.Unit();
        bool child = !p.IsAdult(Day);
        if (home.House >= 0 && where < (child ? 0.75 : 0.35))
        {
            var street = TownPlan.Route(HomeOf(p), Map.Market);
            if (street.Count > 2) { var along = TownPlan.Along(street, Map.Distance(street[0], street[1]) + _rng.Unit() * 30); return (Map.About(along, 3, _rng.Next(1 << 20)), Map.About(along, 8, _rng.Next(1 << 20))); }
        }
        if (where < (child ? 0.8 : 0.55))
        {
            // Before some building the town shares: the chapel, the hall, a watchtower.
            var mark = TownPlan.Landmarks[_rng.Next(TownPlan.Landmarks.Length)];
            if (TownPlan.InTown(mark.At)) return (Map.About(new(mark.At.X + (mark.Reach + 4) * Math.Cos(mark.Facing), mark.At.Y + (mark.Reach + 4) * Math.Sin(mark.Facing)), 5, _rng.Next(1 << 20)), mark.At);
        }
        if (where < 0.85) { var knot = KnotAt(_rng.Next(Knots.Length)); return (Map.About(knot, 2.6, _rng.Next(1 << 20)), knot); }
        var gate = TownPlan.Gates[_rng.Next(TownPlan.Gates.Length)];
        return (Map.About(TownPlan.InsideWall(Map.Bearing(gate), 45), 9, _rng.Next(1 << 20)), gate);
    }

    /// <summary>Where knots of people stand about the square: anywhere on it that is clear of its edge and of the stalls.</summary>
    static readonly Point[] Knots = Enumerable.Range(0, 200).Select(n => Map.Scatter(n, Map.Market, 5.4))
        .Where(p => TownPlan.OnSquare(p, -4) && TownPlan.Stalls.All(s => Map.Distance(s.At, p) > 4.5)).ToArray();
    static Point KnotAt(int n) => Knots[n % Knots.Length];

    /// <summary>The stall someone at the market is looking over this hour, or null while they stand and talk. Some like to talk more than others.</summary>
    Stall? StallOf(Person p) => Own(p.Seed, Now, 30) < 0.75 - 0.5 * p.Nature.Sociable ? TownPlan.Stalls[(int)(Own(p.Seed, Now, 32) * TownPlan.Stalls.Length)] : null;

    /// <summary>The way someone faces when they stand still, as an angle on the map: toward those they stand with, or outward from the wall.</summary>
    public double FacingOf(Person p)
    {
        var at = PositionOf(p);
        Point? to = p.Side != Side.Town ? Map.Camp : p.Place switch
        {
            Place.Out => p.Faces,
            Place.Market => StallOf(p)?.At ?? KnotAt(KnotToday(p)),
            _ => null
        };
        return to is { } t && Map.Distance(at, t) > 0.1 ? Math.Atan2(t.Y - at.Y, t.X - at.X) : 2 * Math.PI * Own(p.Seed, Now, 29);
    }
    int KnotToday(Person p) => (int)(Own(p.Seed, Now, 27) * Knots.Length);

    // ---- wagons ----

    /// <summary>A carter loads up and sets off when ready. How long that takes, how hard they drive and how long they rest is their own affair, and must have them home by the second midnight.</summary>
    void SetOff(Person p)
    {
        p.TripDays = 2; p.TripStart = Day;
        p.SetsOff = Now + 1 + _rng.Next(7);
        p.RestsFor = Habits.ShortRest + (Habits.LongRest - Habits.ShortRest) * _rng.Unit();
        p.Unhurried = 0.98 - 0.4 * p.Nature.Brisk * (0.6 + 0.4 * _rng.Unit());
    }

    /// <summary>Hours on the move between two hours of the world, leaving out the nights.</summary>
    static double Travelled(Person p, double from, double to)
    {
        double opens = Habits.RoadOpens + (0.5 - p.Nature.Early) * 5 + Own(p.Seed, 16) - 0.5, closes = Habits.RoadCloses + (0.5 - p.Nature.Early) * 4 + Own(p.Seed, 17) - 0.5, open = closes - opens;
        double Upto(double t) { double day = Math.Floor(t / 24); return day * open + Math.Clamp(t - day * 24 - opens, 0, open); }
        return Math.Max(0, Upto(to) - Upto(from));
    }

    /// <summary>How far along the road out a wagon is, from 0 to 1, on its way there or back.</summary>
    double RoadPart(Person p, double hourPart, out bool started, out bool home)
    {
        double now = Now - 1 + hourPart, whole = Travelled(p, p.SetsOff, (p.TripStart + 2) * 24 - 1), rest = Math.Min(p.RestsFor, whole / 3);
        double each = (whole - rest) * p.Unhurried / 2, gone = Travelled(p, p.SetsOff, now);
        started = now > p.SetsOff; home = gone >= each * 2 + rest;
        return gone < each ? gone / each : gone < each + rest ? 1 : Math.Max(0, 1 - (gone - each - rest) / each);
    }

    /// <summary>Whether a carter is out with the wagon in the hour being lived, and not still loading or home again.</summary>
    bool OnRoad(Person p, double part) { RoadPart(p, 1 + part, out bool started, out bool home); return started && !home; }
}
