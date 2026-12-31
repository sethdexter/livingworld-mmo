namespace LivingWorld.Sim;

public sealed partial class Settler
{
    /// <summary>What part of the next one of each food in the pack has gone bad.</summary>
    [PerWare] internal readonly float[] Going = new float[Callings.Wares];
    /// <summary>The family whose bed they have, or -1, what it costs a night, and how they last slept.</summary>
    public int Bed { get; internal set; } = -1; public int BedCosts { get; internal set; }
    public Night Slept { get; internal set; }
}
/// <summary>How a settler spent the night: not at all yet, in a bed they pay for, by a fire, under the sky, out in the winter cold, in a bed of their own, or in one the cold got into.</summary>
public enum Night { None, Bed, Fire, Sky, Frozen, Home, Cold, Tent }

public sealed partial class Booth
{
    /// <summary>What the stall buys: up to how many it should have of each, and the most it gives for one.</summary>
    [PerWare] internal readonly int[] Fill = new int[Callings.Wares], Gives = new int[Callings.Wares];
    public int Wanted(Ware w) => Fill[(int)w]; public int Bid(Ware w) => Gives[(int)w];
}

/// <summary>A bed somebody would let a settler have, and what they ask for a night.</summary>
public readonly record struct Lodging(int Family, bool Inn, int Price);
/// <summary>What came of a while spent fishing, hunting or gathering, and what to say about it.</summary>
public readonly record struct Find(Ware What, int Count, string Say)
{
    /// <summary>Whether there was anything to try for: only then is something learnt by it.</summary>
    internal bool Tried { get; init; }
}

/// <summary>How a player keeps body and soul together: off the same water and woods as everybody, and under somebody's roof.</summary>
public sealed partial class Realm
{
    /// <summary>What one try brings where nothing has been taken. A deer is a day's luck, not a sure thing.</summary>
    const double Catch = 2, Pick = 3, Stalks = 0.35, HerbsAPick = 0.3; const int MeatOfOne = 3;
    /// <summary>Logs a fire takes through a winter night, and what cold and a good bed do to a body.</summary>
    public const int FireLogs = 3; const int ColdBites = 8, ColdLeaves = 25, BedMends = 25;

    /// <summary>Whether there is water within a cast of here.</summary>
    public bool ByWater(Point at) { for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4; if (Land.Wet(new Point(at.X + 12 * Math.Cos(a), at.Y + 12 * Math.Sin(a)))) return true; } return Land.Wet(at); }

    /// <summary>A while spent looking for food in the wild, out of what is left there for everybody.</summary>
    /// <summary>How much more somebody finds who has done it often: nothing for a beginner, half as much again and a little for the best.</summary>
    static double Knack(Settler who, Job craft) => 1 + 0.75 * (who.CraftSkill(craft) - Mastery.Least);
    public Find Seek(Settler who, Wild what, Point at)
    {
        var found = Look(who, what, at); var craft = what switch { Wild.Fish => Job.Fisher, Wild.Game => Job.Hunter, _ => Job.Forager };
        // Whoever stood where there was nothing to look for has learnt nothing by it.
        return found.Tried && who.Practise(craft, found.Count > 0 ? Mastery.PerFind : Mastery.PerMiss) is > 0 and var level ? found with { Say = $"{found.Say} You are getting better at this: {Mastery.InWords(who.CraftSkill(craft))} (level {level})." } : found;
    }
    /// <summary>Brings a tree down that somebody has cut through, for so many logs out of the wood here. Returns the logs in the pack and the level it brought them to, or 0.</summary>
    /// <summary>How much slower a stroke at a tree is than one at a log, how many ordinary strokes a tree so large takes, and the logs that are in it. A tree is large from 1 to 2, and undergrowth from 0.35 to 0.7.</summary>
    public const float FellingEase = 1.15f;
    public static float StrokesFor(float size) => 20 * size;
    public static int LogsOf(float size) => (int)(1.1f * size + 1);
    public (int Logs, int Level) BringDown(Settler who, Point at, int logs) { int got = CutTree(who, at, logs); return (got, got > 0 ? who.Practise(Job.Woodcutter, Mastery.PerTree) : 0); }

    Find Look(Settler who, Wild what, Point at)
    {
        int stretch = WildStock.Of(at); if (stretch < 0 || !_settlers.Contains(who) || what is Wild.Grass or Wild.Clay) return new(Ware.Fish, 0, "There is nothing here for you.");
        double finds = WildStock.Finds(what, stretch); if (WildStock.Left(what, stretch) < 5) finds = 0;
        if (what == Wild.Fish)
        {
            if (!ByWater(at)) return new(Ware.Fish, 0, "You are too far from the water."); return Got(Ware.Fish, Chanced(Catch * finds * Knack(who, Job.Fisher) * With(Ware.Rod)), finds, "Nothing bites.", "This water is nearly fished out.");
        }
        if (what == Wild.Game)
        {
            if (Land.Trees[Land.At(at)] < 40) return new(Ware.Meat, 0, "Game keeps to the woods."); if (!Combat.Weapons.Any(x => x.Arm != Arm.None && who.Owns(x.Arm))) return new(Ware.Meat, 0, "You have nothing to hunt with.");
            var hunt = Got(Ware.Meat, _rng.Chance(Stalks * finds * (who.Owns(Arm.Spear) ? 1.4 : 1) * Knack(who, Job.Hunter)) ? MeatOfOne : 0, finds, "Something breaks away through the brush. You lose it.", "The tracks here are old. This wood is nearly hunted out."); if (hunt.Count > 0) Give(who, at, Ware.Hide, 1); return hunt;
        }
        var got = Got(Ware.Greens, Chanced(Pick * finds * (Season == 3 ? 0.4 : 1) * Knack(who, Job.Forager) * With(Ware.Sickle)), finds, "You find nothing fit to eat.", "Others have been over this ground before you."); if (got.Count > 0 && _rng.Chance(HerbsAPick * finds) && who.Take(Ware.Herb, 1) > 0) return got with { Say = got.Say + " And a bundle of herbs." }; return got;

        // Bare hands find less. What does the work wears by it.
        double With(Ware tool) { if (!who.HasTool(tool)) return BareHands; Blunts(who, 0.02, tool); return 1; }
        int Chanced(double n) { int whole = (int)n; return whole + (_rng.Chance(n - whole) ? 1 : 0); }
        Find Got(Ware w, int n, double left, string none, string bare)
        {
            n = Math.Min(n, who.RoomFor(w)); if (n <= 0) return new(w, 0, who.RoomFor(w) == 0 ? "You cannot carry any more." : left < 0.35 ? bare : none) { Tried = who.RoomFor(w) > 0 };
            n = who.Take(w, (int)Math.Round(WildStock.Take(what, stretch, n))); return new(w, n, $"{n} {Named(w)}.") { Tried = true };
        }
    }

    /// <summary>Food spoils and goods break in the pack as they do at home.</summary>
    void GoesOff(Settler who)
    {
        for (int w = 0; w <= (int)Ware.Cheese; w++)
        {
            int n = who.Has((Ware)w); if (n == 0) { who.Going[w] = 0; continue; }
            who.Going[w] += (float)(n * (1 - Callings.Lasts[w])); int gone = Math.Min(n, (int)who.Going[w]); if (gone > 0 && who.Spend((Ware)w, gone)) who.Going[w] -= gone;
        }
        foreach (var w in Breakables)
        {
            int gone = Broken(w, who.Has(w), ref who.Going[(int)w]);
            if (gone > 0) who.Spend(w, gone);
        }
    }

    // ---- a bed ----

    /// <summary>What part of a day's pay the trouble of a guest is worth, where hardly anybody ever asks for a bed.</summary>
    const double Trouble = 0.06;

    /// <summary>Who in a place has a bed to spare, the cheapest first. An inn asks what it asks of anybody. A family with room asks less the more it could do with the coin.</summary>
    public List<Lodging> Beds(Settler who, int place)
    {
        var all = new List<Lodging>(); if (place < 0 || place >= Places.Count || Places[place] is not { Living: true } s) return all; var m = s.Market;
        foreach (int i in s.Families)
        {
            var f = Families[i]; if (f.Gone || Shuns(f, who) || !Roofed(f) && !(InnOf(f) != null && f.Members.Exists(k => Souls[k].Calling == Job.Innkeeper))) continue; double usual = Math.Max(m.Price[(int)Ware.Lodging], Trouble * m.DaysPay);
            if (f.Members.Exists(k => Souls[k].Calling == Job.Innkeeper)) { if (Taken(i) < BedsToLet(f)) all.Add(new(i, true, Math.Max(1, (int)Math.Max(f.Ask[(int)Ware.Lodging], usual)))); continue; }
            int asks = SpareBed(f, m, Taken(i) + OffTheRoad(i), who.DealingsWith(i)); if (asks > 0) all.Add(new(i, false, asks));
        }
        return all.OrderBy(b => b.Price).ToList();
        int Taken(int family) => _settlers.Count(o => o != who && o.Bed == family);
    }
    /// <summary>
    /// What a household with room asks of somebody for the night, or nothing where it has no bed to spare or takes no strangers in. It asks
    /// less the more it could do with the coin and the better it knows them. The same for a played person and for a villager on the road.
    /// </summary>
    int SpareBed(Family f, Market m, int taken, int dealings)
    {
        int spare = f.Home!.Design.Beds * 2 - f.Members.Count - Families.Count(g => !g.Gone && g.LodgesWith == f.Id && !Roofed(g)) * 2 - taken; if (spare < 1) return 0;
        double usual = Math.Max(m.Price[(int)Ware.Lodging], Trouble * m.DaysPay), purse = f.Coins / (Comfort * m.DaysPay * Math.Max(1, Adults(f))), wants = 0.45 + 0.5 * Math.Min(1, purse) - 0.05 * Math.Min(5, dealings);
        return purse > 1.5 && dealings < 2 ? 0 : Math.Max(1, (int)(usual * wants));      // those who are well off do not take in strangers
    }
    /// <summary>Villagers on the road who sleep in this household's spare beds tonight.</summary>
    int OffTheRoad(int family) { int n = 0; foreach (var g in Families) if (g.Trip is { } t && t.Host == family && t.BedDay == Day) n++; return n; }
    /// <summary>Takes a bed from tonight, paid each night until they leave it or cannot pay.</summary>
    public bool TakeBed(Settler who, int family)
    {
        if (!_settlers.Contains(who) || family < 0 || family >= Families.Count || Beds(who, Families[family].Place).FirstOrDefault(b => b.Family == family) is not { Price: > 0 } b || who.Coins < b.Price) return false;
        who.Bed = family; who.BedCosts = b.Price; Know(who, family); who.Touch(); return true;
    }
    public void LeaveBed(Settler who) { who.Bed = -1; who.BedCosts = 0; who.Touch(); }

    /// <summary>A night's rest mends once: what lying down has given since the last night is not given again by it.</summary>
    void Sleep(Settler who) { int was = who.Health, lain = who.RestMended; who.RestMended = 0; who.EasedToday = 0; TheNight(who); if (lain > 0 && who.Health > was) who.Restore(Math.Max(was, who.Health - lain)); }
    void TheNight(Settler who)
    {
        who.SleptUnder = -1; if (_berths.Count > 0 && SleepsAsFriend(who)) return; if (_hostels.Count > 0 && SleepsAsGuest(who)) return;
        if (who.Lodges) return;
        // Under their own roof nobody is paid, and a bed kept elsewhere stands empty for the night.
        if (_berths.Count > 0 && SleepsAt(who) is { } own) { SleepsAtHome(who, own); return; }
        // A son or daughter sleeps under the family's roof when night finds them near it, for nothing.
        if (AtKin(who, out _)) { who.Slept = Night.Home; who.SleptHomeOn = Day; who.NightWord = "You slept at home, under your family's roof."; if (who.DaysHungry == 0) who.Restore(Math.Min(100, who.Health + BedMends)); return; }
        if (who.Bed >= 0)
        {
            var f = Families[who.Bed];
            if (f.Gone || !Roofed(f) || Shuns(f, who) || who.Coins < who.BedCosts) LeaveBed(who);
            else
            {
                var s = Places[Places[f.Place].Market.Seat]; who.Pay(-who.BedCosts); long got = Levy(s, who.BedCosts); f.Coins += got; f.Took += got; f.Stock[(int)Ware.Lodging] = Math.Max(0, f.Stock[(int)Ware.Lodging] - 1);
                if (f.Members.Exists(k => Souls[k].Calling == Job.Innkeeper)) { s.Market.SoldToday[(int)Ware.Lodging]++; s.Market.PaidToday[(int)Ware.Lodging] += who.BedCosts; }
                who.Slept = Night.Bed; if (who.DaysHungry == 0) who.Restore(Math.Min(100, who.Health + BedMends)); return;
            }
        }
        if (NightInATent(who)) return;
        if (Season != 3) { who.Slept = Night.Sky; return; }
        if (NightFire(who)) { who.Slept = Night.Fire; return; }
        // A night in the frost takes whoever was weak already.
        who.Slept = Night.Frozen; if (who.Health <= ColdLeaves) Edge(who, "cold"); who.Weaken(ColdBites, ColdLeaves);
    }

    /// <summary>The beds a household has to let for a night: those under its own roof that nobody of theirs or lodging with them sleeps in, and a houseful more if it has built an inn. Without any, an innkeeper has only cheer to sell.</summary>
    public int BedsToLet(Family f)
    {
        int beds = Roofed(f) ? Math.Max(0, f.Home!.Beds * 2 - f.Members.Count - 2 * Families.Count(g => !g.Gone && g.LodgesWith == f.Id && !Roofed(g))) : 0;
        foreach (var w in Works) if (w.Owner == f.Id && w.Done && w.Plan is "inn" or "waystation") beds += Rooms.OfPlan(w.Plan)?.Beds.Length ?? 0;      // the beds that stand in it, two to a bed
        return beds;
    }

    // ---- a stall that buys ----

    /// <summary>Has whoever minds the stall buy a thing until there are so many of it, at no more than so much each. Nought stops it.</summary>
    public bool SetBid(Booth b, Ware w, int upTo, int most)
    {
        if (!b.Stands || Callings.Service(w) || upTo < 0 || most < 0 || most > 1_000_000) return false; b.Fill[(int)w] = most == 0 ? 0 : upTo; b.Gives[(int)w] = upTo == 0 ? 0 : most; b.Keeper.Touch(); return true;
    }
    void StallBuys(Booth b, Market m)
    {
        foreach (int w in Callings.Goods)
        {
            double lacks = Math.Min(b.Fill[w] - b.Books.Stock[w], (Booth.Holds - b.Weight) / Math.Max(0.1, Callings.Weighs[w])); if (lacks < 0.5) continue;
            // Whole ones only, and the wages stay in the till.
            long wages = Math.Min(b.Books.Coins, b.Wage); b.Books.Coins -= wages; Buy(b.Books, null, m, (Ware)w, Math.Floor(lacks), b.Gives[w], dealer: true); b.Books.Coins += wages;
            if (b.Books.Ask[w] == 0) b.Books.Ask[w] = Math.Max(1, (int)(m.Price[w] * 1.2));
        }
    }
}
