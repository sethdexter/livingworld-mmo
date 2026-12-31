namespace LivingWorld.Sim;

public sealed partial class Family
{
    /// <summary>Grown horses, and the days their foals were born.</summary>
    public int Horses; public readonly List<int> Foals = new();
    /// <summary>How well fed they are, from 0 to 1, how long the last has been worth no more to them than its meat, and what they want or would give for one now.</summary>
    internal double Fed = 1; internal int Idle; internal double Worth;
    /// <summary>True if they have something to put before a cart.</summary>
    public bool Draws => Oxen + Horses > 0;
}

public sealed partial class Market
{
    /// <summary>What the last horse went for here, from one family to another. Nought if none has.</summary>
    public long HorseWent { get; internal set; }
}

public sealed partial class Settler
{
    /// <summary>A horse of their own, whether they are in the saddle, how well fed it is from 0 to 1, and what there is to tell about it.</summary>
    Family? _led; internal Family Led => _led ??= new() { Id = -1 }; internal Family? LedOrNull => _led;
    public bool HasHorse { get; internal set; } public bool Riding { get; internal set; } public double HorseFed { get; internal set; } public string HorseWord { get; internal set; } = "";
    internal int RodeOn = -1;
    /// <summary>Whole days it has gone without water, whether it has drunk today, and where it was last seen to be.</summary>
    public int HorseDry { get; internal set; } internal bool HorseDrank; internal Point? HorseAt;
    /// <summary>Where it was told to wait, and which way it stands there; null while it goes with them.</summary>
    public Point? HorseStays { get; internal set; } public double HorseTurn { get; internal set; }
    public bool HorseWith => HasHorse && HorseStays == null;
    public bool HorseBags => !Off.HasFlag(Slings.Saddlebags);
    /// <summary>How near it they stand to take it along again.</summary>
    public const double TakesHorseWithin = 5;
    public const int InTheBags = 60;
    /// <summary>How much faster than on foot they go in the saddle, as a part of it: nought on foot.</summary>
    public double Swifter => Riding ? (0.35 + 0.65 * HorseFed) * Math.Max(0.3, 1 - 0.35 * HorseDry) : !Hitched ? 0 : ByHand ? -(ShaftsSlow + ShaftsLaden * Math.Clamp((Weight - OnFoot) / (double)ByHandOnTheCart, 0, 1)) : ByHorse ? -HorseCartSlow : -OxCartSlow;
    /// <summary>
    /// How much slower than free on foot they go with a cart, as a part of it: by the shafts so much with the cart empty and the second more
    /// with it full; behind an ox at an ox's pace; behind a horse a little under a walk. Nobody runs with a cart.
    /// </summary>
    public const double ShaftsSlow = 0.62, ShaftsLaden = 0.13, OxCartSlow = 0.4, HorseCartSlow = 0.15;
}

/// <summary>
/// Horses. They are quicker than oxen on the road and before the plough, but they want corn when they work, die younger for want of it, and nobody here had
/// any before somebody came with one. All there are were ridden or led over the hills, or foaled here. A family keeps one for the days it saves them, or for
/// the rounds it lets a trader make, and sells it to whoever has more use for it.
/// </summary>
public sealed partial class Realm
{
    /// <summary>What a cart does in a day behind a horse, what a horse draws at the plough beside an ox, and how many more beasts a herder minds from the saddle.</summary>
    const double HorseDay = 16_000, FromTheSaddle = 1.25;
    /// <summary>What a well fed horse pulls at the plough, in oxen.</summary>
    public const double HorsePulls = 1.4;
    /// <summary>Corn a horse wants on a day it works and on a day in the stable in winter, the beasts' worth of grass it eats, the years it lives, the foals a mare has in a year, and the days until a foal works.</summary>
    const double CornAtWork = 3, CornInWinter = 1, GrazesFor = 2, HorseYears = 14, FoalsAYear = 0.5; const int FoalDays = 2 * World.DaysPerYear;
    /// <summary>Horses that came with newcomers, were foaled here, died, and left with those who gave up.</summary>
    public int HorsesCame { get; private set; } public int HorsesFoaled { get; private set; } public int HorsesDied { get; private set; } public int HorsesLeft { get; private set; }
    public int Horses => Families.Where(f => !f.Gone).Sum(f => f.Horses + f.Foals.Count) + _settlers.Count(w => w.HasHorse) + CoachHorses;

    /// <summary>What a family's beasts and horses eat of the grass, as so many heads.</summary>
    static double Mouths(Family f) => f.Herd + f.Oxen + GrazesFor * f.Horses + f.Foals.Count;
    /// <summary>How far they get in a day with what they have before the cart, or beside them if they have no cart.</summary>
    static double RoadDay(Family f) => f.Horses > 0 ? CartDay + (HorseDay - CartDay) * f.Fed : CartDay;
    double HorsePull(Family f) => f.Trip != null || Harnessed(f) ? 0 : f.Horses * HorsePulls * f.Fed;

    /// <summary>Somebody well off comes with a horse. It is a part of what they own, like their coin.</summary>
    void ComesOnHorse(Family f) { if (Own(f.Id, 4, 94) < (f.Coins - 5000) / 8000.0) { f.Horses = 1; HorsesCame++; } }
    static void HandHorses(Family from, Family to) { if (to.Horses == 0) to.Fed = from.Fed; to.Horses += from.Horses; to.Foals.AddRange(from.Foals); from.Horses = 0; from.Foals.Clear(); }
    /// <summary>Those who give up take their horses with them. Those of a house that has died out go to whoever has most use for them.</summary>
    void LosesHorses(Family f, bool gone)
    {
        if (f.Horses + f.Foals.Count == 0) return;
        if (!gone && Places[f.Place].Families.Select(i => Families[i]).Where(o => o != f && !o.Gone && o.Members.Count > 0).OrderByDescending(o => WorthOfAHorse(o, o.Horses + 1, null)).FirstOrDefault() is { } to) HandHorses(f, to);
        else { HorsesLeft += f.Horses + f.Foals.Count; f.Horses = 0; f.Foals.Clear(); }
    }

    /// <summary>What having so many horses rather than one fewer is worth to a family, in coins today: the days and the rounds it saves over the years they look ahead, less its corn and its grass.</summary>
    double WorthOfAHorse(Family f, int nth, double? rounds)
    {
        var s = Places[f.Place]; var m = s.Market; double year = World.DaysPerYear, saves = 0, works = 0, fat = Math.Clamp(s.Fat * 1.25, 0.4, 1), oxen = f.Oxen * fat;
        foreach (var x in f.Fields)
        {
            double n = Math.Max(1, x.In.Ploughs), others = Pulls(x.In, f) - Strong(f), before = oxen + (nth - 1) * HorsePulls, after = before + HorsePulls;
            double slow = Croft.SowDays * x.Size / PloughPace(Math.Max(before, (others + before) / n)), quick = Croft.SowDays * x.Size / PloughPace(Math.Max(after, (others + after) / n)); saves += (slow - quick) * m.DaysPay; works += quick;
        }
        if (nth == 1)
        {
            if (f.Members.Exists(i => Souls[i].Calling == Job.Merchant) && m.Seat == s.Id)
            {
                saves += Math.Max(0, rounds ?? Hurries(m)) * year * 0.6; works += year * 0.5; if (f.Oxen == 0 && f.HasCart) saves += 20 * m.DaysPay;
            }
            if (f.Members.Exists(i => Souls[i].Calling == Job.Herder)) { saves += (FromTheSaddle - 1) * m.DaysPay * year * 0.6; works += year * 0.3; }
        }
        if (PullsCoach(f, nth) is > 0 and var fares) { saves += fares; works += year * 0.4; }
        double corn = (Math.Min(works, year * 0.75) * CornAtWork + 30 * CornInWinter) * m.Price[(int)Ware.Grain], grass = GrazesFor * CheeseAHead * year * m.Price[(int)Ware.Cheese] * Math.Clamp(1.2 - s.Fat, 0, 1);
        return (saves - corn - grass) * (2 + 3 * (1 - (Head(f)?.Nature.Careful ?? 0.5)));
    }
    /// <summary>What a trader here would make more in a day for being quicker on the road.</summary>
    double Hurries(Market m) => Places[m.Seat] is { Living: true } s ? Rounds(s, HorseDay) - Rounds(s, CartDay) : 0;
    static double Carcass(Market m) => 1.5 * MeatAHead * m.Price[(int)Ware.Meat] + m.Price[(int)Ware.Hide];

    /// <summary>One family sells a horse to another when it is worth more there. They look about them for that every few days.</summary>
    void HorseFair(Market m)
    {
        if ((Day + m.Id) % 6 != 0) return; var all = new List<Family>(); bool any = false; double? rounds = null; var seat = Places[m.Seat];
        foreach (var s in Places) if (s.Living && s.Market == m) foreach (int i in s.Families) if (Families[i] is { Gone: false } f && f.Members.Count > 0) { any |= f.Horses > 0; all.Add(f); }
        rounds = Hurries(m); double meat = Carcass(m);
        foreach (var f in all) f.Worth = f.Coins < 3 * m.DaysPay ? 0 : WorthOfAHorse(f, f.Horses + 1, rounds);
        if (!any) return;
        // A horse walks to wherever it is wanted, if that is worth the days it takes to lead it there.
        var further = seat.Living ? Known(seat).Select(x => (x.M, Way: 2 * Math.Ceiling(x.Metres / HorseDay) * m.DaysPay)).ToList() : new(); var others = new List<(Family F, double Way)>();
        foreach (var (o, way) in further) foreach (var s in Places) if (s.Living && s.Market == o) foreach (int i in s.Families) if (Families[i] is { Gone: false } f && f.Worth > way + meat && f.Members.Count > 0) others.Add((f, way));
        foreach (var f in all.Where(f => f.Horses > 0 && f.Trip == null && !Harnessed(f)).ToList())
        {
            // What they would let it go for. Whoever is out of coin or of bread cannot wait for the right price.
            double keeps = WorthOfAHorse(f, f.Horses, rounds), wants = Math.Max(meat, keeps * (f.Coins < 2 * m.DaysPay || f.Hunger > 0.1 ? 0.5 : 1)); Family? to = null; double most = 0, led = 0;
            foreach (var o in all) { if (o == f || o.Trip != null) continue; double gives = Math.Min(o.Worth, o.Coins * 0.6); if (gives > most) { most = gives; to = o; } }
            foreach (var (o, way) in others) { if (o.Trip != null) continue; double gives = Math.Min(o.Worth, o.Coins * 0.6) - way; if (gives > most) { most = gives; to = o; led = way; } }
            if (to != null && most > wants * 1.1)
            {
                long price = (long)((most + wants) / 2 + (Places[to.Place].Market == m ? 0 : led)); to.Coins -= price; f.Coins += price; f.Horses--; to.Fed = (to.Fed * to.Horses + f.Fed) / (to.Horses + 1); to.Horses++; to.Idle = f.Idle = 0; to.Worth = WorthOfAHorse(to, to.Horses + 1, Places[to.Place].Market == m ? rounds : null); m.HorseWent = price;
                Tell("horse", $"The {NameOf(to)} family buy a horse from the {NameOf(f)} family{(to.Place == f.Place ? "" : $" of {Places[f.Place].Name}")} for {price}."); continue;
            }
            // One that costs more than it does, and that nobody will have, ends as a hide. They put that off for as long as they can feed it.
            if (keeps >= meat) f.Idle = 0; else if ((f.Idle += 6) > (f.Hunger > 0.1 || f.Coins < 2 * m.DaysPay ? 30 : World.DaysPerYear) && (keeps < 0 || f.Hunger > 0.15)) { Knacker(f, m); f.Idle = 0; }
        }
    }
    void Knacker(Family f, Market m) { f.Horses--; HorsesDied++; f.Stock[(int)Ware.Meat] += (float)(1.5 * MeatAHead); f.Stock[(int)Ware.Hide] += 1; m.MadeToday[(int)Ware.Meat] += 1.5 * MeatAHead; }

    /// <summary>How far a horse left to itself goes for a drink, how close one that is led has to come, and how far people carry water to a stable.</summary>
    const double StraysToDrink = 200, DrinksWithin = 14, WaterIsCarried = 900;
    /// <summary>Whether a horse or a person can drink within so many metres of here: from a river, a brook that runs, or a well that is dug. The sea is no use.</summary>
    bool FreshWater(Point at, double reach)
    {
        foreach (var s in Places) if (s.Living && Map.Distance(s.Centre, at) < reach + 40) foreach (var w in s.Works) if (w is { Plan: "well", Done: true } && Map.Distance(w.Place.At, at) <= reach) return true;
        bool dry = BrooksDry(at); bool Runs(Terrain k) => k == Terrain.River || k == Terrain.Brook && !dry;
        if (reach > 60) return Land.Round(at, reach).Any(k => Runs(Land.Kind[k]));
        for (int i = 0; i < 8; i++) if (Runs(Land.KindAt(new(at.X + reach * Math.Cos(i * Math.PI / 4), at.Y + reach * Math.Sin(i * Math.PI / 4))))) return true;
        return Runs(Land.KindAt(at));
    }

    /// <summary>What corn their horses want on a day like today.</summary>
    double Corn(Family f) => f.Horses * (f.Trip != null || f.Drawn > 0 || Harnessed(f) || f.Horses > 0 && f.Members.Exists(i => Souls[i].Acting == Job.Herder) ? CornAtWork : Season == 3 ? CornInWinter : 0);
    /// <summary>They are fed after the people are, foals grow up, mares foal in spring where there is a stallion about, and the old ones die.</summary>
    void HorsesDay()
    {
        foreach (var s in Places)
        {
            if (!s.Living) continue; int about = 0; foreach (int i in s.Families) about += Families[i].Horses; if (about == 0 && s.Families.TrueForAll(i => Families[i].Foals.Count == 0)) continue; var m = s.Market;
            // Where there is no well and the brook is far, somebody has to carry water to them, and it is never enough.
            double water = FreshWater(s.Centre, WaterIsCarried) ? 1 : 0.5;
            foreach (int i in s.Families)
            {
                var f = Families[i]; if (f.Gone || f.Horses + f.Foals.Count == 0) continue;
                double wants = Corn(f), has = Math.Clamp(f.Stock[(int)Ware.Grain] - 2 * Eats(f), 0, wants); f.Stock[(int)Ware.Grain] -= (float)has; if (f.Horses > 0) f.Fed += 0.08 * ((wants > 0 ? has / wants : 1) * Math.Min(1, s.Fat * 1.3) * water - f.Fed);
                if (f.Horses > 0 && Season == 0 && about > 1 && f.Trip == null && _rng.Chance(f.Horses * FoalsAYear / 30 * Math.Clamp(f.Fed * 1.5 - 0.5, 0, 1))) { f.Foals.Add(Day); HorsesFoaled++; }
                if (f.Foals.Count > 0 && Day - f.Foals[0] >= FoalDays) { f.Foals.RemoveAt(0); if (f.Horses++ == 0) f.Fed = Math.Max(f.Fed, 0.7); }
                if (f.Foals.Count > 0 && _rng.Chance(f.Foals.Count * (0.1 / World.DaysPerYear + (s.Fat < 0.4 ? 0.01 : 0)))) { f.Foals.RemoveAt(f.Foals.Count - 1); HorsesDied++; }
                for (int n = f.Horses; n > 0 && f.Trip == null; n--) if (_rng.Chance(1 / (HorseYears * World.DaysPerYear) + (f.Fed < 0.3 ? 0.04 * (0.3 - f.Fed) : 0))) Knacker(f, m);
            }
        }
    }

    // ---- the player's ----

    /// <summary>Who would sell a horse where somebody stands, and what they want for it.</summary>
    public IReadOnlyList<(int Family, long Price)> HorsesFor(Settler who, Point at)
    {
        var all = new List<(int, long)>(); if (who.HasHorse || Village(at) is not { } s) return all; double meat = Carcass(s.Market), rounds = Hurries(s.Market);
        foreach (int i in s.Families) if (Families[i] is { Gone: false, Horses: > 0, Trip: null } f && !Shuns(f, who)) all.Add((i, (long)Math.Ceiling(Math.Max(meat * 1.2, WorthOfAHorse(f, f.Horses, rounds) * 1.15))));
        return all.OrderBy(x => x.Item2).ToList();
    }
    public bool BuyHorse(Settler who, Point at, int family)
    {
        if (HorsesFor(who, at).Where(x => x.Family == family).ToList() is not { Count: 1 } one || who.Coins < one[0].Price) return false; var f = Families[family]; who.Pay(-one[0].Price); f.Coins += one[0].Price; f.Horses--; Know(who, family);
        who.HasHorse = true; who.Wear(Slings.Saddlebags, true); who.Riding = false; who.HorseFed = f.Fed; who.HorseWord = ""; who.HorseDry = 0; who.HorseDrank = true; who.HorseAt = at; Places[f.Place].Market.HorseWent = one[0].Price; who.Touch(); return true;
    }
    /// <summary>Who would give most for the horse here, or null if nobody has a use for it.</summary>
    public (int Family, long Price)? HorseFetches(Settler who, Point at)
    {
        if (!who.HorseWith || Village(at) is not { } s) return null; (int, long)? best = null; double rounds = Hurries(s.Market);
        foreach (int i in s.Families) if (Families[i] is { Gone: false, Trip: null } f && f.Members.Count > 0 && !Shuns(f, who) && (long)Math.Min(f.Coins * 0.6, Math.Max(Carcass(s.Market) * 0.8, WorthOfAHorse(f, f.Horses + 1, rounds) * 0.9)) is > 0 and var gives && gives > (best?.Item2 ?? 0)) best = (i, gives);
        return best;
    }
    public bool SellHorse(Settler who, Point at)
    {
        if (who.ByHorse || HorseFetches(who, at) is not { } to || who.Weight > who.Limit - who.BySaddle) return false; var f = Families[to.Family]; f.Coins -= to.Price; who.Pay(to.Price); f.Fed = (f.Fed * f.Horses + who.HorseFed) / (f.Horses + 1); f.Horses++; Know(who, to.Family);
        who.HasHorse = who.Riding = false; who.Touch(); return true;
    }
    /// <summary>Tells the horse to wait where they stand, saddlebags and all. Null, or why not.</summary>
    public string? LeaveHorse(Settler who, Point at, double turn)
    {
        if (!who.HorseWith || who.ByHorse) return "You have no horse free to leave.";
        if (who.Weight > who.Limit - who.BySaddle) return "You carry too much without its saddlebags.";
        who.Riding = false; who.HorseStays = who.HorseAt = at; who.HorseTurn = turn; who.Touch(); return null;
    }
    /// <summary>Takes a waiting horse along again. Null, or why not.</summary>
    public string? TakeHorse(Settler who, Point at)
    {
        if (!who.HasHorse || who.HorseStays is not { } stands) return null;
        if (Map.Distance(stands, at) > Settler.TakesHorseWithin) return $"Your horse waits {Map.Distance(stands, at):N0} m from here.";
        who.HorseStays = null; who.Touch(); return null;
    }
    /// <summary>Gets into the saddle, or out of it. Nobody rides with an ox and cart behind them.</summary>
    public bool Mount(Settler who, bool up) { if (up && (!who.HorseWith || who.Hitched || who.HorseFed < 0.15 || who.HorseDry > 2)) return false; who.Riding = up; if (up) who.RodeOn = Day; who.Touch(); return true; }
    /// <summary>Their horse is here now, led or ridden, and drinks if there is water within reach. True if it was thirsty and has drunk.</summary>
    public bool Water(Settler who, Point at)
    {
        if (!who.HorseWith) return false; who.HorseAt = at; if (who.HorseDrank && who.HorseDry == 0 || !FreshWater(at, DrinksWithin)) return false;
        bool dry = who.HorseDry > 0; who.HorseDrank = true; who.HorseDry = 0; if (dry) { who.HorseWord = ""; who.Touch(); } return dry;
    }
    /// <summary>A day of the horse's. At night it goes to whatever water is near. It eats from its rider's pack, and finds its own grass but for the winter.</summary>
    void Stables(Settler who)
    {
        if (!who.HasHorse) return; if (who.Riding || who.ByHorse) who.RodeOn = Day; int wants = (int)(who.RodeOn == Day ? CornAtWork : Season == 3 ? CornInWinter : 0), has = Math.Min(wants, who.Has(Ware.Grain)); if (has > 0) who.Spend(Ware.Grain, has);
        double was = who.HorseFed; who.HorseFed += 0.12 * ((wants > 0 ? has / (double)wants : 1) - who.HorseFed); who.HorseWord = has < wants ? who.HorseFed < 0.4 ? "Your horse is starving. It wants grain." : "There was not grain enough in your pack for your horse." : "";
        bool drank = who.HorseDrank || who.HorseAt is not { } stood || FreshWater(stood, StraysToDrink); who.HorseDrank = false; who.HorseDry = drank ? 0 : who.HorseDry + 1;
        if (who.HorseDry > 0) who.HorseWord = who.HorseDry == 1 ? "Your horse is thirsty. Lead it to a brook, a river or a well." : "Your horse is dying of thirst. It needs a brook, a river or a well today.";
        if (_rng.Chance(1 / (HorseYears * World.DaysPerYear) + (who.HorseFed < 0.3 ? 0.15 * (0.3 - who.HorseFed) : 0) + (who.HorseDry > 2 ? 0.5 : 0))) { if (who.ByHorse) { if (who.Stood is { } fell) StandCart(who, fell, 0); else who.Hitched = who.ByHorse = false; } if (who.Stood is { } there) TakeOff(who, there, Slings.Saddlebags); who.HasHorse = who.Riding = false; who.HorseStays = null; HorsesDied++; who.HorseWord = who.HorseDry > 2 ? "Your horse has died of thirst." : was < 0.35 ? "Your horse has died of want." : "Your horse has died. It was old."; }
        who.Touch();
    }
}
