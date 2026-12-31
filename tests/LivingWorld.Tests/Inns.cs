using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A bed for the night is a real bed that stands empty.</summary>
public class Inns
{
    [Fact]
    public void AnInnkeeperLetsOnlyBedsThatStandEmptyUnderTheirRoof()
    {
        // Two lands, and further ones only until some innkeeper somewhere has a bed to spare: in a land where every inn's household fills its house there is none to let.
        int let = 0;
        foreach (int seed in new[] { 2, 4, 1, 3 })
        {
        if (seed is 1 or 3 && let > 0) break;
        var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.RunDays(8 * World.DaysPerYear); var who = r.Settle(5_000); int inns = 0;
        foreach (var s in r.Places.Where(p => p.Living))
        {
            var beds = r.Beds(who, s.Id);
            foreach (int i in s.Families)
            {
                var f = r.Families[i]; if (f.Gone || !f.Members.Exists(k => r.Souls[k].Calling == Job.Innkeeper)) continue; inns++; int spare = r.BedsToLet(f);
                Assert.True(spare >= 0); if (!Realm.Roofed(f) && !r.Works.Exists(w => w.Owner == f.Id && w.Done && w.Plan is "inn" or "waystation")) Assert.Equal(0, spare);
                if (Realm.Roofed(f)) Assert.True(spare <= Math.Max(0, f.Home!.Design.Beds * 2 - f.Members.Count) + r.Works.Where(w => w.Owner == f.Id && w.Done && w.Plan is "inn" or "waystation").Sum(w => Rooms.OfPlan(w.Plan)!.Beds.Length));
                // They offer whoever plays a bed only while they have one.
                if (spare == 0) Assert.DoesNotContain(beds, b => b.Family == i && b.Inn); else { let++; if (!r.Shuns(f, who)) Assert.Contains(beds, b => b.Family == i && b.Inn); }
            }
        }
        Assert.True(inns > 0, "nobody keeps an inn"); Assert.Equal(r.CoinsBrought, r.CountCoins());
        }
        Assert.True(let > 0, "no innkeeper has a bed to let");
    }

    /// <summary>Households go out from their villages and keep inns in open country on the roads, and get them built.</summary>
    [Fact]
    public void InnsGoUpOutOnTheRoads()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(5 * World.DaysPerYear);
        // Without trolls, who drive lonely households in to the villages. Out on the road: a place of a household or two that is nothing but its inn.
        var out_ = r.Works.Where(w => w.Plan == "waystation" && w.Done && w.Owner >= 0 && r.Places[w.Settlement] is { Living: true } s && s.Families.Count <= 2).ToList();
        Assert.True(out_.Count >= 2, $"{out_.Count} inns out on the roads");
    }

    /// <summary>The households of a market that keep an inn, and whether any of them kept the house today: somebody of them at the innkeeper's work.</summary>
    static (List<Family> Keep, bool Kept, int Beds) InnsOf(Realm r, Market m)
    {
        var keep = r.Families.Where(f => !f.Gone && r.Places[f.Place].Market == m && f.Members.Exists(k => r.Souls[k].Calling == Job.Innkeeper || r.Souls[k].Spare == Job.Innkeeper)).ToList();       // whoever keeps an inn beside their other work keeps one too
        return (keep, keep.Exists(f => r.BedsToLet(f) >= 1 && f.Members.Exists(k => r.Souls[k] is { Doing: Doing.Work, Acting: Job.Innkeeper })), keep.Sum(r.BedsToLet));
    }

    /// <summary>A night's bed takes no ale. With not a mug in the land and no grain to brew from, whoever keeps an inn still keeps the house and lets what beds stand empty; no evening's cheer is to be had.</summary>
    [Fact]
    public void AnInnkeeperWhoHasRunDryStillLetsTheirBeds()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(8 * World.DaysPerYear); int let = 0;
        for (int d = 0; d < 20; d++)
        {
            // Every morning the ale is gone from every house and every cart, so that nobody has any to serve or to sell.
            // Whoever keeps an inn would brew their own out of spare grain, so their grain is baked into bread: they eat, and have nothing to brew from.
            foreach (var f in r.Families)
            {
                f.Stock[(int)Ware.Ale] = 0; if (f.Trip is { } t) t.Cargo[(int)Ware.Ale] = 0;
                if (!f.Gone && f.Members.Exists(k => r.Souls[k].Calling == Job.Innkeeper || r.Souls[k].Spare == Job.Innkeeper)) { f.Stock[(int)Ware.Bread] += f.Stock[(int)Ware.Grain]; f.Stock[(int)Ware.Grain] = 0; }
            }
            r.StepDay(); if (d == 0) continue;
            foreach (var m in r.Markets)
            {
                var (keep, kept, beds) = InnsOf(r, m); Assert.True(r.OnOffer(m, Ware.Cheer) < 0.1, $"{r.OnOffer(m, Ware.Cheer):0.0} evenings of cheer on offer in a land without ale");
                Assert.True(r.OnOffer(m, Ware.Lodging) <= beds + 0.01, $"{r.OnOffer(m, Ware.Lodging):0.0} nights on offer and {beds} beds to let");
                if (kept) { let++; Assert.True(r.OnOffer(m, Ware.Lodging) > 0.5, $"an innkeeper with a bed to let kept the house at {r.Places[m.Seat].Name} and no bed was on offer"); }
            }
        }
        Assert.True(let >= 10, $"only {let} days on which an innkeeper without ale kept the house");
    }

    /// <summary>What a household serves at home is to be had there on the days it does not go to market too.</summary>
    [Fact]
    public void AnInnIsOpenOnDaysItsKeepersDoNotGoToMarket()
    {
        // A keeper who spends the day making or mending the house's kit serves nothing that day, so a few shut days are allowed for.
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(8 * World.DaysPerYear); int home = 0, shut = 0;
        for (int d = 0; d < 40; d++)
        {
            r.StepDay();
            foreach (var m in r.Markets)
            {
                var (keep, kept, _) = InnsOf(r, m); if (!kept || keep.Exists(r.WentToMarket)) continue;
                home++; if (r.OnOffer(m, Ware.Lodging) + r.OnOffer(m, Ware.Cheer) <= 0.5) shut++;
            }
        }
        Assert.True(home >= 10, $"only {home} days on which innkeepers stayed at home"); Assert.True(shut * 5 <= home, $"on {shut} of {home} days innkeepers kept the house, none of them went to market, and nothing of theirs was to be had"); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void ABedAndAnEveningsCheerAreEachWorthTheirPartOfTheKeepersDayWhateverEitherGoesFor()
    {
        var r = new Realm(new RealmOptions { Seed = 2 }); r.RunDays(8 * World.DaysPerYear); int L = (int)Ware.Lodging, C = (int)Ware.Cheer; var markets = r.Markets.Where(m => r.Places[m.Seat].Living).ToList(); Assert.NotEmpty(markets);
        // A keeper's day is half the beds and half the bar: six beds to the one half, twenty-four evenings and the ale in them to the other.
        void Reckoned(string when)
        {
            foreach (var m in markets)
            {
                Assert.True(m.Worth[L] / m.DaysPay is > 0.07 and < 0.13, $"{when} a bed at {r.Places[m.Seat].Name} is reckoned at {m.Worth[L]:0.0} with {m.DaysPay:0} a day's pay");
                Assert.True(m.Worth[C] / m.DaysPay is > 0.02 and < 0.3, $"{when} an evening's cheer at {r.Places[m.Seat].Name} is reckoned at {m.Worth[C]:0.0} with {m.DaysPay:0} a day's pay");
            }
        }
        Reckoned("in a land eight years old");
        // Beds given away for a month, everywhere: a bed is worth what it was, and so is cheer. Then cheer given away for a month.
        foreach (int w in new[] { L, C })
        {
            for (int d = 0; d < 30; d++) { foreach (var m in markets) m.Price[w] = 0.01; foreach (var f in r.Families) f.Ask[w] = 1; r.StepDay(); }
            Reckoned($"after a month of {(w == L ? "beds" : "cheer")} for nothing");
        }
        // Left alone, the keepers ask a fair part of that worth again within two months, wherever a bed is to be had.
        // (On a day when every bed in the land is let there is none on offer to look at: then the next day, for up to a month.)
        r.RunDays(60); Reckoned("two months on"); int had = 0;
        for (int d = 0; d < 30 && had == 0; d++)
        {
            if (d > 0) r.StepDay();
            foreach (var m in markets) { if (r.OnOffer(m, Ware.Lodging) < 0.5) continue; had++; Assert.True(m.Price[L] > m.Worth[L] * 0.15, $"a bed at {r.Places[m.Seat].Name} goes for {m.Price[L]:0.0}, reckoned at {m.Worth[L]:0.0}"); }
        }
        Assert.True(had > 0, "no bed on offer anywhere in a month"); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    /// A villager away at a far market who finds no bed at an inn is taken in by a household with a bed to spare, as a played person would be. Failing that they sleep under the cart, and are the worse for it.
    [Fact]
    public void WhoeverIsAwayAtAFarMarketSleepsAtTheInnOrWithAHouseholdThatHasABedToSpareOrUnderTheCart()
    {
        int inn = 0, household = 0, cart = 0, felt = 0; var say = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(new[] { 1, 2 }, seed =>
        {
            var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(5 * World.DaysPerYear); int inns = r.NightsAtAnInn, households = r.NightsWithAHousehold, carts = r.NightsUnderTheCart, seenInn = 0, seenHousehold = 0, seenCart = 0, seenFelt = 0;
            for (int d = 0; d < 2 * World.DaysPerYear; d++)
            {
                // Whoever is sick may be tended that day, which mends more than any bed: only the hale show what the night did.
                var before = new Dictionary<int, double>(); foreach (var f in r.Families) if (!f.Gone && f.Trip is { } t && !r.Souls[t.Who].Sick) before[t.Who] = r.Souls[t.Who].Health;
                var size = r.Families.Where(f => !f.Gone).ToDictionary(f => f.Id, f => f.Members.Count);       // orphans or a wedding can fill a house the same night
                var kept = r.Souls.Where(k => k.Calling == Job.Innkeeper).Select(k => k.Id).ToHashSet();       // a turn at the watch that ends that night makes a guard an innkeeper again
                r.StepDay(); if (r.CountCoins() != r.CoinsBrought) say.Add($"seed {seed}, day {r.Day}: {r.CountCoins() - r.CoinsBrought} coins made out of nothing");
                var guests = new Dictionary<int, int>();
                foreach (var f in r.Families)
                {
                    if (f.Gone || f.Trip is not { Stays: >= 0, Homeward: false } t || !r.Souls[t.Who].Alive) continue; var p = r.Souls[t.Who]; var village = r.Places[r.Places[t.To].Market.Seat];
                    if (t.BedDay != r.Day - 1) { seenCart++; if (before.TryGetValue(p.Id, out double was)) { if (p.Health > Math.Max(was, Realm.RestedWithoutABed) + 1e-9) say.Add($"seed {seed}, day {r.Day}: {p.Name} slept under the cart at {village.Name} and is better rested for it ({was:0.000} to {p.Health:0.000})"); if (was > Realm.RestedWithoutABed && p.Health < was) seenFelt++; } continue; }
                    if (t.Host < 0) { seenInn++; continue; }
                    seenHousehold++; var host = r.Families[t.Host]; if (host.Gone || host.Home == null) continue;       // the household that took them in died out or left its house that same night
                    guests[t.Host] = guests.GetValueOrDefault(t.Host) + 1;
                    if (host.Gone || host.Id == f.Id || host.Place != village.Id || !Realm.Roofed(host)) say.Add($"seed {seed}, day {r.Day}: {p.Name} is said to sleep with a household that is not one of {village.Name}'s under a roof");
                    if (host.Members.Any(i => r.Souls[i].Calling == Job.Innkeeper && kept.Contains(i))) say.Add($"seed {seed}, day {r.Day}: {p.Name} sleeps at an innkeeper's as if it were anybody's house");
                }
                // Nobody lets a bed they have not got (a child born that night may have taken one since).
                foreach (var (h, n) in guests) { var host = r.Families[h]; if (n > host.Home!.Design.Beds * 2 - Math.Min(host.Members.Count, size.GetValueOrDefault(h, host.Members.Count)) + 1) say.Add($"seed {seed}, day {r.Day}: {n} off the road sleep with a household of {host.Members.Count} that has {host.Home.Design.Beds * 2} places"); }
            }
            // What the land counts is what could be seen, but for whoever died or was waylaid before the day was out.
            foreach (var (name, seen, counted) in new[] { ("at an inn", seenInn, r.NightsAtAnInn - inns), ("with a household", seenHousehold, r.NightsWithAHousehold - households), ("under the cart", seenCart, r.NightsUnderTheCart - carts) })
                if (seen > counted || seen < counted * 0.9 - 2) say.Add($"seed {seed}: {seen} nights {name} seen, {counted} counted");
            Interlocked.Add(ref inn, seenInn); Interlocked.Add(ref household, seenHousehold); Interlocked.Add(ref cart, seenCart); Interlocked.Add(ref felt, seenFelt);
        });
        Assert.True(say.IsEmpty, string.Join("\n", say.Take(8)));
        Assert.True(inn > 0 && household > 0 && cart > 0, $"two lands, two years: {inn} nights at an inn, {household} with a household, {cart} under the cart");
        Assert.True(felt > 0, $"none of {cart} nights under the cart cost anybody their rest");
    }

    [Fact]
    public void AnInnkeeperWithNoAleToBeHadBrewsTheirOwnOutOfSpareGrain()
    {
        // Land 7: before innkeepers brewed, their houses were without ale on more than half their days there.
        var r = new Realm(new RealmOptions { Seed = 7 }); int ale = (int)Ware.Ale, grain = (int)Ware.Grain; long days = 0, dry = 0, dryOnGrain = 0;
        for (int d = 0; d < 8 * World.DaysPerYear; d++)
        {
            r.StepDay(); if (d < 4 * World.DaysPerYear) continue;
            foreach (var f in r.Families)
            {
                if (f.Gone || !f.Members.Exists(i => r.Souls[i] is { Alive: true, Calling: Job.Innkeeper })) continue; days++;
                if (f.Stock[ale] >= 1) continue; dry++;
                // Dry with a full granary: grain for more than the household eats in three days, and some ten mugs in it besides.
                if (f.Stock[grain] * Callings.Feeds[grain] > 3 * f.Members.Count + 2) dryOnGrain++;
            }
        }
        Assert.True(days > 500, $"only {days} innkeeper days");
        Assert.True(r.HomeBrewed > 50, $"{r.HomeBrewed:0} mugs brewed at home in eight years");
        Assert.True(dry < 0.4 * days, $"without ale on {dry} of {days} innkeeper days");
        // What was brewed in the morning may be drunk by evening, so some days still end dry on a full granary. Not most of them.
        Assert.True(dryOnGrain < 0.25 * dry + 5, $"{dryOnGrain} of {dry} dry days with grain to spare in the house");
        Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    /// Whoever the dark finds on the road with the cart, with no inn near, lies down beside it and sleeps as one without a bed does: seen
    /// lying there through the night, and never rested past nine tenths. An inn on the way is a bed, and whoever has one is within doors.
    [Theory, InlineData(2, 6, 40)]
    public void WhoeverTheDarkFindsOnTheRoadSleepsRoughBesideItAndIsSeenTo(int seed, int years, int days)
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = seed })); frames.Skip((years * World.DaysPerYear + 20) * 24); var r = frames.Realm;
        static bool OnTheRoad(Journey t) => t.Stays < 0 && (t.Homeward || t.Gone > 0) && t.Gone < t.Metres;
        int rough = 0, lying = 0, inn = 0, felt = 0; var say = new List<string>(); var before = new Dictionary<int, double>();
        for (int h = 0; h < days * 24; h++)
        {
            var f = frames.Next();
            // The day is reckoned at its first hour, the night at its end with it: what that night does shows against the evening before.
            if (f.Hour == 0)
                foreach (var g in r.Families)
                {
                    if (g.Gone || g.Trip is not { } t || !OnTheRoad(t) || t.BedDay == r.Day - 1 || !before.TryGetValue(t.Who, out double was) || r.Souls[t.Who] is not { Alive: true, Sick: false } p) continue;
                    if (p.Health > Math.Max(was, Realm.RestedWithoutABed) + 1e-9) say.Add($"day {r.Day}: {p.Name} sleeps beside the road and is better rested for it ({was:0.000} to {p.Health:0.000})");
                    if (was > Realm.RestedWithoutABed && p.Health < was) felt++;
                }
            if (f.Hour != 23) continue;
            foreach (var g in r.Families)
            {
                if (g.Gone || g.Trip is not { } t || !OnTheRoad(t) || !r.Souls[t.Who].Alive) continue;
                bool seen = false; var pose = Pose.None;
                for (int i = 0; i < f.Count; i++) if (f.Walkers[i] is var w && w.Id == t.Who) { seen = w.At(0.5, out _, out _, out _); pose = w.Path == null || 0.5 >= w.Stop ? w.PoseAt(0.5) : Pose.None; }
                if (t.BedDay == r.Day - 1) { inn++; if (seen) say.Add($"day {r.Day}: {r.Souls[t.Who].Name} has a bed at an inn on the road and is out of doors at midnight ({frames.Busy(t.Who)})"); }
                else { rough++; if (seen && pose == Pose.Sleeps) lying++; else say.Add($"day {r.Day}: {r.Souls[t.Who].Name} has no bed on the road and {(seen ? "is not lying down" : "is not to be seen")} at midnight ({frames.Busy(t.Who)})"); }
            }
            before.Clear(); foreach (var g in r.Families) if (!g.Gone && g.Trip is { } t && !r.Souls[t.Who].Sick) before[t.Who] = r.Souls[t.Who].Health;
        }
        Assert.True(say.Count == 0, $"{say.Count} wrong of {rough} nights beside the road and {inn} at an inn:\n" + string.Join("\n", say.Take(8)));
        Assert.True(rough > 0 && lying == rough, $"{days} days: {rough} nights beside the road, {lying} of them seen lying there, {inn} at an inn on the way");
        Assert.True(felt > 0, $"none of {rough} nights beside the road cost anybody their rest");
    }

    [Fact]
    public void AnInnIsWhereAVillageSpendsItsEveningsOverAleDiceAndTales()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3 })); frames.Skip((8 * World.DaysPerYear + 20) * 24); var r = frames.Realm; int ale = 0, dice = 0, tales = 0, evenings = 0, most = 0, dry = 0;
        for (int h = 0; h < 10 * 24; h++)
        {
            var f = frames.Next(); if (f.Hour != 20) continue; evenings++; int here = 0;
            for (int i = 0; i < r.Souls.Count; i++) { if (!r.Souls[i].Alive) continue; string at = frames.Busy(i); if (!at.Contains("in the inn")) continue; here++; if (at.Contains("for the company")) dry++; if (at.Contains("over ale")) Assert.True(r.Families[r.Souls[i].Family].CheeredOn > 0, "sits in the inn without having paid for an evening"); if (at.StartsWith("Tells")) tales++; else if (at.StartsWith("Plays")) dice++; else ale++; }
            most = Math.Max(most, here);
        }
        Assert.True(dry > 0, "nobody sits in the inn without a mug: it is not open to all"); Assert.True(ale > dry && dice > 0 && tales > 0 && most >= 4, $"over {evenings} evenings: {ale} over ale, {dice} at dice, {tales} telling a tale, {most} in the inns at most");
    }

    [Fact]
    public void AnInnsCasksAreTheAleItsKeepersHave()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3 })); frames.Skip((8 * World.DaysPerYear + 20) * 24); var r = frames.Realm;
        var inns = r.Works.Where(w => w.Done && w.Plan is "inn" or "waystation" && w.Owner >= 0 && !r.Families[w.Owner].Gone).ToList(); Assert.True(inns.Count > 0, string.Join(", ", r.Works.Where(w => w.Plan is "inn" or "waystation").Select(w => $"{w.Plan} done {w.Done} owner {w.Owner}")));
        foreach (var w in inns) r.Families[w.Owner].Stock[(int)Ware.Ale] = 0; int none = frames.Casks().Count(c => inns.Any(w => Map.Distance(c, w.Place.At) < 8));
        r.Families[inns[0].Owner].Stock[(int)Ware.Ale] = 13; int two = frames.Casks().Count(c => Map.Distance(c, inns[0].Place.At) < 8);
        Assert.True(none == 0 && two == 2, $"{none} casks with no ale, {two} with 13 mugs");
        Assert.Equal(inns.Count, inns.Select(Realm.HouseName).Distinct().Count()); Assert.Same(inns[0], r.InnOf(r.Families[inns[0].Owner]));
    }

    [Fact]
    public void AnInnIsBoughtOfItsKeepersWithADeedAndPaysItsLandlordAShare()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); for (int d = 0; d < 8 * World.DaysPerYear + 20; d++) r.StepDay();
        var inn = r.Works.Where(w => w.Done && w.Plan is "inn" or "waystation" && w.Owner >= 0 && !r.Families[w.Owner].Gone).OrderByDescending(w => r.Families[w.Owner].Stock[(int)Ware.Ale]).First(); var f = r.Families[inn.Owner];
        var who = r.Settle(100); Assert.Contains("coins for it", r.WhyNotBuy(who, inn)); Assert.False(r.BuyInn(who, inn, r.InnAsks(inn)));
        var rich = r.Settle(1_000_000); int price = r.InnAsks(inn); long had = f.Coins; Assert.False(r.BuyInn(rich, inn, price - 1)); Assert.True(r.BuyInn(rich, inn, price));
        Assert.Equal(1_000_000 - price, rich.Coins); Assert.Equal(had + price, f.Coins); Assert.Same(rich, inn.Landlord); Assert.Equal(inn.Owner, f.Id); Assert.Single(rich.Papers, p => p.Title == inn.Id + 1 && p.Text.Contains(Realm.HouseName(inn)));
        Assert.Contains("sold to somebody else", r.WhyNotBuy(who, inn));
        // Stealing or losing the paper moves nothing: the book decides.
        r.TearUp(rich, rich.Papers[0].Id); Assert.Same(rich, inn.Landlord);
        for (int d = 0; d < 60; d++) r.StepDay(); Assert.True(inn.Rent > 0, "sixty days and no share laid aside"); long share = inn.Rent, purse = rich.Coins; Assert.Equal(share, r.TakeRent(rich, inn)); Assert.Equal(purse + share, rich.Coins); Assert.Equal(0, inn.Rent);
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = rich })); Assert.Same(back.You, back.Land.Realm.Works.First(w => w.Id == inn.Id).Landlord);
        // Running it themselves: the keepers go, the bar behind the counter is the landlord's, a barrel can stand in the house; and they come back when asked.
        Assert.True(r.RunInn(rich, inn)); Assert.Equal(-1, inn.Owner); var bar = Assert.Single(r.Bars, b => b.Keeper == rich); Assert.True(bar.Ready); Assert.NotNull(r.BarOf(rich, bar.At)); Assert.Null(r.WhyNoChest(rich, inn.Place.At, Vessel.Barrel) is { } no && no.Contains("floor of your own") ? no : null);
        for (int d = 0; d < 5; d++) r.StepDay(); Assert.Equal(-1, inn.Owner); Assert.True(r.KeepersBack(rich, inn)); Assert.Equal(f.Id, inn.Owner); Assert.DoesNotContain(r.Bars, b => b.Keeper == rich);
        int gives = r.InnBack(inn); if (gives > 0) { purse = rich.Coins; Assert.True(r.SellInn(rich, inn, gives)); Assert.Null(inn.Landlord); Assert.True(rich.Coins >= purse + gives); }
    }

    [Fact]
    public void ABusyInnTakesOnAHandWhoServesAtItsBar()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3 })); frames.Skip((8 * World.DaysPerYear + 20) * 24); var r = frames.Realm; int served = 0;
        for (int h = 0; h < 60 * 24 && served == 0; h++)
        {
            var f = frames.Next(); if (f.Hour != 19) continue;
            // Custom nobody can meet and ale enough: what makes any workshop look for a helper.
            foreach (var w in r.Works) if (w.Done && w.Plan is "inn" or "waystation" && w.Owner >= 0 && !r.Families[w.Owner].Gone) { r.Families[w.Owner].Stock[(int)Ware.Ale] = 80; r.Families[w.Owner].Coins += 500; r.Places[w.Settlement].Market.Unmet[(int)Ware.Cheer] = 12; }
            for (int i = 0; i < r.Souls.Count; i++) if (r.Souls[i].Alive && frames.Busy(i).StartsWith("Serves at the bar for")) served++;
        }
        Assert.True(served > 0, "sixty days of unmet custom and no inn took anybody on");
    }

    [Fact]
    public void TheKeeperStandsBehindTheBarAndGuestsStandAtItAndAboutTheRoom()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3 })); frames.Skip((8 * World.DaysPerYear + 20) * 24); var r = frames.Realm; int kept = 0, atBar = 0, inRoom = 0, guests = 0; string seen = "";
        for (int h = 0; h < 6 * 24; h++)
        {
            var f = frames.Next(); if (f.Hour != 20) continue;
            foreach (var w in r.Works)
            {
                if (!w.Done || w.Plan is not ("inn" or "waystation") || Rooms.OfPlan(w.Plan) is not { } rooms) continue;
                foreach (var one in f.Walkers)
                {
                    if (!one.Inside(0.99, 0.0001, out var nook, out _) || Map.Distance(nook.At, w.Place.At) > 12) continue; string does = frames.Busy(one.Id);
                    if (does.StartsWith("Keeps the bar") || does.StartsWith("Serves at the bar")) { if (rooms.Work is { } spot && Map.Distance(Rooms.On(w.Place, spot).At, nook.At) < 0.3) kept++; else if (does.StartsWith("Keeps")) seen += $" keeper {Map.Distance(Rooms.On(w.Place, rooms.Work ?? default).At, nook.At):0.0} m off;"; }
                    else if (does.Contains("in the inn")) { guests++; if (rooms.Bar.Any(b => Map.Distance(Rooms.On(w.Place, b).At, nook.At) < 0.3)) atBar++; if (rooms.Covers(w.Place, nook.At)) inRoom++; else seen += $" guest {Map.Distance(nook.At, w.Place.At):0.0} m from the middle;"; }
                }
            }
        }
        Assert.True(kept > 0 && atBar > 0 && guests > 5 && inRoom == guests, $"{kept} keepers behind the bar, {guests} guests, {atBar} at the bar, {inRoom} in the room;{(seen.Length > 300 ? seen[..300] : seen)}");
    }

    [Fact]
    public void APassengerWagonGoesWhenItIsPaidForAndIsSeenOnTheRoadWithItsDriver()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Island = true, Wolves = true, Coaches = true })); var r = frames.Realm;
        frames.Skip(15 * World.DaysPerYear * 24, x => x.Day > 9 * World.DaysPerYear && x.CoachList.Any(c => !c.OnTheRoad && c.At == c.Home && x.CoachAt(c.Stand, 0.1) == c && x.CoachGoes(c).Any()));
        var wagon = r.CoachList.FirstOrDefault(c => !c.OnTheRoad && c.At == c.Home && r.CoachAt(c.Stand, 0.1) == c && r.CoachGoes(c).Any()); Assert.True(wagon != null, "nobody in the land has a wagon on the road in fifteen years");
        var goes = r.CoachGoes(wagon!).First(); var poor = r.Settle(0); Assert.Contains("coins", r.TakeSeat(poor, wagon!, goes.To, false));
        var who = r.Settle(1_000_000); int runs = wagon!.Runs; Assert.Null(r.TakeSeat(who, wagon, goes.To, true)); Assert.Equal(1_000_000 - Math.Max(goes.Whole, goes.Seat), who.Coins); Assert.NotNull(r.TakeSeat(who, wagon, goes.To, false));
        bool drove = false, paidFor = false; Settler? late = null; var stood = wagon.Stand; string where = "";
        for (int h = 0; h < 4 * 24 && !(drove && wagon.At == goes.To); h++)
        {
            var f = frames.Next(); if (r.SeatOf(who) is { } seat && seat.Leaves == f.Day) paidFor = true;
            if (f.Walkers.Any(w => w.Id == wagon.Driver && w.Coach == 1 && w.Look == Look.Carter && w.Path != null)) drove = true;
            if (r.RodeToday(wagon.Driver) is { } due && due.Day == f.Day && f.Hour % 24 < due.Hour) Assert.DoesNotContain(f.Walkers, w => w.Id == wagon.Driver && w.Coach == 1);      // not on the bench before the hour: the wagon still stands unhitched
            if (where == "" && r.RodeToday(wagon.Driver) is { } set) where = $"path starts {Map.Distance(wagon.Path![0], stood):0.0} m from where it stood, run day {set.Day} frame day {f.Day} hour {f.Hour}, from {set.From:0}";
            if (late == null && r.RodeToday(wagon.Driver) is { } run && wagon.Left == f.Day && f.Hour % 24 < run.Hour) { late = r.Settle(100_000); Assert.Null(r.TakeSeatToday(late, run)); Assert.Equal(100_000 - r.SeatToday(run), late.Coins); Assert.Equal(f.Day, r.SeatOf(late)!.Leaves); }
        }
        // It has come in: by the next hour whoever drove it is down from it and under a roof.
        Assert.DoesNotContain(Enumerable.Range(0, 12).Select(_ => frames.Next()).Where(f => r.RodeToday(wagon.Driver) is { } came && came.Day == f.Day && f.Hour % 24 >= came.In && came.To >= wagon.Metres - 1), f => f.Walkers.Any(w => w.Id == wagon.Driver && (w.Coach > 0 || !w.Indoors) && f.Hour % 24 > r.RodeToday(wagon.Driver)!.Value.In + 1));
        // A land kept on the day of a run, with seats paid, comes back with its wagons and whoever has paid.
        var third = r.Settle(1_000_000); if (r.CoachList.FirstOrDefault(c => r.CoachAt(c.Stand, 0.1) == c && r.CoachGoes(c).Any()) is { } idle) Assert.Null(r.TakeSeat(third, idle, r.CoachGoes(idle).First().To, false));
        var back = Keeping.Read(Keeping.Write(new Kept { Land = frames, You = third })); Assert.Equal(r.CoachList.Count, back.Land.Realm.CoachList.Count); Assert.Equal(r.SeatOf(third)?.Paid, back.Land.Realm.SeatOf(back.You!)?.Paid); back.Land.Skip(48);
        Assert.True(late != null && paidFor && drove && wagon.Runs > runs && (wagon.At == goes.To || wagon.OnTheRoad), $"paid run {paidFor}, driver seen driving {drove}, runs {runs} to {wagon.Runs}, at {wagon.At} for {goes.To}; {where}");
    }

    [Fact]
    public void NoVillageDigsItsWellsOnTopOfOneAnother()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); for (int d = 0; d < 14 * World.DaysPerYear; d++) r.StepDay(); int wells = 0;
        foreach (var s in r.Places) { var all = s.Works.Where(w => w.Plan == "well").ToList(); wells += all.Count; for (int a = 0; a < all.Count; a++) for (int b = a + 1; b < all.Count; b++) Assert.True(Map.Distance(all[a].Place.At, all[b].Place.At) >= 60, $"{s.Name} has two wells {Map.Distance(all[a].Place.At, all[b].Place.At):0} m apart"); }
        Assert.True(wells > 0, "no wells at all");
    }

    /// <summary>A wagon of a player's own: built of real stuff, drawn by a real horse, driven by themselves to another market with what there is to carry, and then by somebody of the land for pay.</summary>
    [Fact]
    public void AWagonOfOnesOwnIsBuiltDrivenAndHiredOut()
    {
        var r = new Realm(new RealmOptions { Seed = 1, Island = true, Coaches = true }); r.RunDays(9 * World.DaysPerYear); var who = r.Settle(20_000);
        // Where most waits to be carried.
        var kit = Callings.Of(Job.Coachman)!.Kit; Coach? c = null; int to = -1;
        for (int day = 0; day < 200 && to < 0; day++)
        {
            foreach (var s in r.Places.Where(s => s.Living && s.Market.Seat == s.Id)) for (int i = 0; i < 24 && c == null; i++)
            {
                double a = i * Math.PI / 12, far = s.Streets.SquareAt(a) - 4; var at = new Point(s.Centre.X + far * Math.Cos(a), s.Centre.Y + far * Math.Sin(a)); foreach (var (w, n) in kit) if (who.Has(w) < n) who.Take(w, (int)n);
                Assert.True(c != null || who.Has(Ware.Plank) >= 10); c = r.BeginWagon(who, at, a);
            }
            Assert.NotNull(c); Assert.Equal(0, who.Has(Ware.Leather)); if (!c!.Ready) { Assert.NotNull(r.WhyNoReins(who, c)); r.BuildsWagon(who, c); }
            else if (c.TeamOf == 0) { typeof(Settler).GetProperty("HasHorse")!.SetValue(who, true); typeof(Settler).GetProperty("HorseFed")!.SetValue(who, 1.0); int had = r.Horses; r.HorseIn(who, c); Assert.Equal(1, c.TeamOf); Assert.False(who.HasHorse); Assert.Equal(had, r.Horses); r.MoveTill(who, c, 5000); Assert.Equal(5000, c.Till); who.Take(Ware.Grain, 20); r.MoveCorn(who, c, 20); Assert.True(c.CornIn > 0); }
            else to = r.Offers(c).Where(o => o.Pays > 0).Select(o => (int?)o.To).FirstOrDefault() ?? -1;
            if (to < 0) r.StepDay();
        }
        Assert.True(to >= 0, "nobody had anything to send in 200 days"); int from = c!.At; long till = c.Till, all = r.CountCoins(); r.TakesReins(who, c); Assert.Same(who, c.Held); r.SetsOffFor(who, c, to, _ => true);
        Assert.True(c.Till > till); Assert.Equal(all, r.CountCoins()); Assert.Equal(to, c.Bound); int rode = c.TakenUp.Count;
        // A night on the way, and then in.
        var there = r.Places[to].Centre; var half = new Point((c.Stand.X + there.X) / 2, (c.Stand.Y + there.Y) / 2); Assert.Null(r.Rolled(c, half, 0)); r.StepDay(); Assert.Equal(to, c.Bound); Assert.Equal(rode, c.TakenUp.Count(i => r.Wayfarers.Any(w => w.Who == i && w.Coach == c.Id)));
        Assert.NotNull(r.Rolled(c, there, 0)); Assert.Equal(to, c.At); Assert.Null(c.Bound); Assert.DoesNotContain(r.Wayfarers, w => w.Coach == c.Id); r.LetsReins(c); r.AllDown(c);
        // Empty to the largest village, where somebody drives it from now on.
        r.TakesReins(who, c); r.Rolled(c, r.Places.Where(s => s.Living && s.Market.Seat == s.Id).OrderByDescending(s => s.Families.Count).First().Centre, 0); r.LetsReins(c);
        int driver = r.Souls.Where(p => p.Alive && r.DriverAsks(c, p.Id).No == null).Select(p => p.Id).First(); r.HiresDriver(who, c, driver); Assert.Equal(driver, c.Driver); Assert.NotNull(r.WhyNoReins(who, c)); int runs = c.Runs; string said = r.Sends(who, c, r.CoachGoes(c).First().To); Assert.True(c.Sent != null, said);
        for (int d = 0; d < 6 && c.Runs == runs; d++) { r.StepDay(); if (c.Driver < 0) { driver = r.Souls.Where(p => p.Alive && r.DriverAsks(c, p.Id).No == null).Select(p => p.Id).First(); r.HiresDriver(who, c, driver); } }
        Assert.True(c.Runs > runs, $"sent, and no journey in 6 days; till {c.Till}, horses {c.TeamOf}, fare {c.Fare:0.0}"); Assert.True(c.Wages > 0);
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })); Assert.Equal(c.Till, back.Land.Realm.CoachesOf(back.You!).Single().Till); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }
}
