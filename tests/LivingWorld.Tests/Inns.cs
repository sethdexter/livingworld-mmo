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
                if (Realm.Roofed(f)) Assert.True(spare <= Math.Max(0, f.Home!.Design.Beds * 2 - f.Members.Count) + (r.Works.Exists(w => w.Owner == f.Id && w.Done && w.Plan is "inn" or "waystation") ? Realm.InnBeds : 0));
                // They offer whoever plays a bed only while they have one.
                if (spare == 0) Assert.DoesNotContain(beds, b => b.Family == i && b.Inn); else { let++; if (!r.Shuns(f, who)) Assert.Contains(beds, b => b.Family == i && b.Inn); }
            }
        }
        Assert.True(inns > 0, "nobody keeps an inn"); Assert.Equal(r.CoinsBrought, r.CountCoins());
        }
        Assert.True(let > 0, "no innkeeper has a bed to let");
    }

    /// <summary>The households of a market that keep an inn, and whether any of them kept the house today: somebody of them at the innkeeper's work.</summary>
    static (List<Family> Keep, bool Kept, int Beds) InnsOf(Realm r, Market m)
    {
        var keep = r.Families.Where(f => !f.Gone && r.Places[f.Place].Market == m && f.Members.Exists(k => r.Souls[k].Calling == Job.Innkeeper)).ToList();
        return (keep, keep.Exists(f => r.BedsToLet(f) >= 1 && f.Members.Exists(k => r.Souls[k] is { Doing: Doing.Work, Acting: Job.Innkeeper })), keep.Sum(r.BedsToLet));
    }

    /// <summary>A night's bed takes no ale. With not a mug in the land, whoever keeps an inn still keeps the house and lets what beds stand empty; no evening's cheer is to be had.</summary>
    [Fact]
    public void AnInnkeeperWhoHasRunDryStillLetsTheirBeds()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(8 * World.DaysPerYear); int let = 0;
        for (int d = 0; d < 20; d++)
        {
            // Every morning the ale is gone from every house and every cart, so that nobody has any to serve or to sell.
            foreach (var f in r.Families) { f.Stock[(int)Ware.Ale] = 0; if (f.Trip is { } t) t.Cargo[(int)Ware.Ale] = 0; }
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
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(8 * World.DaysPerYear); int home = 0;
        for (int d = 0; d < 40; d++)
        {
            r.StepDay();
            foreach (var m in r.Markets)
            {
                var (keep, kept, _) = InnsOf(r, m); if (!kept || keep.Exists(r.WentToMarket)) continue;
                home++; Assert.True(r.OnOffer(m, Ware.Lodging) + r.OnOffer(m, Ware.Cheer) > 0.5, $"day {r.Day}: the innkeepers of {r.Places[m.Seat].Name} kept the house, none of them went to market, and nothing of theirs was to be had");
            }
        }
        Assert.True(home >= 10, $"only {home} days on which innkeepers stayed at home"); Assert.Equal(r.CoinsBrought, r.CountCoins());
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
        r.RunDays(60); Reckoned("two months on"); int had = 0;
        foreach (var m in markets) { if (r.OnOffer(m, Ware.Lodging) < 0.5) continue; had++; Assert.True(m.Price[L] > m.Worth[L] * 0.15, $"a bed at {r.Places[m.Seat].Name} goes for {m.Price[L]:0.0}, reckoned at {m.Worth[L]:0.0}"); }
        Assert.True(had > 0, "no bed on offer anywhere"); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }
}
