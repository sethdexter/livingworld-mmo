using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Corn on trust in spring: seed, and what a household eats while it sows, from a neighbour with grain lying, made good from the harvest.</summary>
public class SeedCorn
{
    static List<Croft> Ground(Realm r, Family f) => r.Fields.Where(x => x.Family == f.Id).ToList();
    static double Bears(Realm r, Family f) => Ground(r, f).Where(x => x.Rough <= 0).Sum(x => Croft.Yields * x.Size * x.Soil * (0.5 + 0.55 * x.Heart));
    static void Empty(Family f) { for (int w = 0; w <= (int)Ware.Cheese; w++) f.Stock[w] = 0; }

    /// A household with ground and nothing in the house, on the first day of spring, in a village where somebody has grain lying.
    static (Realm R, Family F, Family Rich) Poor(int seed, int years)
    {
        var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.RunDays(years * World.DaysPerYear); Assert.Equal(0, r.Day % World.DaysPerYear);
        foreach (var s in r.Places.Where(p => p.Living).OrderByDescending(p => p.People))
        {
            var here = s.Families.Select(i => r.Families[i]).Where(f => !f.Gone && f.Members.Count > 0).ToList();
            var f = here.Where(x => r.Head(x) is { Calling: Job.Farmer, Sick: false } && r.SeedOwedBy(x) == 0 && Ground(r, x) is { Count: > 0 } g && g.All(c => c.Rough <= 0 && !c.Tired) && x.Trip == null).OrderBy(x => Ground(r, x).Sum(c => c.Size)).FirstOrDefault();
            var rich = here.Where(x => x != f && Ground(r, x).Count > 0).OrderByDescending(x => x.Stock[(int)Ware.Grain]).FirstOrDefault(); if (f == null || rich == null) continue;
            Empty(f); rich.Stock[(int)Ware.Grain] += 3000; return (r, f, rich);
        }
        throw new Xunit.Sdk.XunitException("no village with a farming household to try it on");
    }

    [Fact]
    public void AHouseholdWithGroundAndNoCornSowsOnTrustAndTheGiverHasTheirPartFirstAtHarvest()
    {
        var (r, f, rich) = Poor(1, 5); var s = r.Places[f.Place]; int G = (int)Ware.Grain; double size = Ground(r, f).Sum(x => x.Size), lent0 = r.SeedLent, good0 = r.SeedMadeGood;
        r.StepDay();
        // Given on the day, by a household of their own village, as if sold at the day's price; and it is corn, not coin.
        var owes = r.SeedDebts.Where(d => d.Who == f.Id).ToList(); Assert.True(owes.Count > 0, $"{r.Head(f)!.Name}'s household of {s.Name}, with {size:0.00} strips to sow and nothing in the house, was given nothing"); Assert.All(owes, d => { Assert.Equal(s.Id, r.Families[d.To].Place); Assert.True(d.Grain > 0); Assert.InRange(d.Worth / d.Grain / s.Market.Price[G], 0.8, 1.25); });
        Assert.True(r.SeedLent - lent0 >= owes.Sum(d => d.Grain) - 1e-6); Assert.Equal(r.CoinsBrought, r.CountCoins());
        // Their grown people are at the plough, not in the woods, and the page of each says what the household owes.
        var grown = f.Members.Select(i => r.Souls[i]).Where(p => p.Grown(r.Day) && !p.Sick).ToList(); Assert.Contains(grown, p => p.Doing == Doing.Work && p.Acting == Job.Farmer); Assert.DoesNotContain(grown, p => p.Doing == Doing.Forage);
        Assert.Contains(new RealmFrames(r).Describe(r.Head(f)!.Id).Facts, x => x.Contains("owes") && x.Contains("corn given on trust")); Assert.Contains(new RealmFrames(r).Describe(r.Head(r.Families[owes[0].To])!.Id).Facts, x => x.Contains("is owed"));
        // Never more than their ground should bear, and the ground does get sown.
        double most = 0; for (int d = 1; d < World.DaysPerYear / 4; d++) { r.StepDay(); if (f.Gone) break; most = Math.Max(most, r.SeedOwedBy(f) / r.Places[f.Place].Market.Price[G] / Math.Max(1e-9, Bears(r, f))); }
        Assert.False(f.Gone); Assert.True(most <= 1.05, $"they came to owe {most:0.00} of what their ground should bear"); double sown = Ground(r, f).Sum(x => x.Size * x.Sown); Assert.True(sown >= size * 0.9, $"only {sown:0.00} of {size:0.00} strips sown by summer");
        // A land kept and opened again remembers who owes whom.
        var kept = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r) })).Land.Realm; Assert.Equal(r.SeedDebts.Count, kept.SeedDebts.Count); Assert.Equal(r.SeedOwedBy(f), kept.SeedOwedBy(kept.Families[f.Id]), 6);
        // As it is reaped the giver has their part first; by winter it is made good.
        double owed = r.SeedOwedBy(f); Assert.True(owed > 0); while (r.Day % World.DaysPerYear != 3 * World.DaysPerYear / 4 + 5) r.StepDay();
        Assert.False(f.Gone); Assert.True(r.SeedOwedBy(f) < 0.5, $"still {r.SeedOwedBy(f):0} of {owed:0} coins' worth owed as winter comes, with {Ground(r, f).Sum(x => x.Size * x.Reaped):0.00} strips reaped"); Assert.True(r.SeedMadeGood > good0); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void NobodyIsTrustedWhoStillOwesForAnEarlierYear()
    {
        var (r, f, rich) = Poor(1, 5); r.StepDay(); Assert.True(r.SeedOwedBy(f) > 0);
        // Sown, and then the corn fails on every strip they have: nothing to reap, nothing to make it good with.
        while (r.Day % World.DaysPerYear != World.DaysPerYear / 4 + 5) r.StepDay(); foreach (var x in Ground(r, f)) x.Sown = 0;
        while (r.Day % World.DaysPerYear != 0) r.StepDay(); Assert.False(f.Gone); double old = r.SeedOwedBy(f); Assert.True(old > 0, "nothing was reaped and still nothing is owed");
        // Next spring the house is empty again. Nobody gives them anything more.
        Empty(f); rich.Stock[(int)Ware.Grain] += 3000; double lent = r.SeedLent; int debts = r.SeedDebts.Count(d => d.Who == f.Id); r.StepDay();
        Assert.Equal(debts, r.SeedDebts.Count(d => d.Who == f.Id)); Assert.True(r.SeedOwedBy(f) <= old + 1e-6); Assert.All(r.SeedDebts.Where(d => d.Who == f.Id), d => Assert.True(d.Day < r.Day - 1));
    }

    /// Winter, the pot is empty and nobody in the house has a coin: whoever holds ground is given the evening's meal by a neighbour, against the harvest.
    [Fact]
    public void WhoeverHoldsGroundIsGivenTheMealOnTrustWhenThePotIsEmpty()
    {
        var r = new Realm(new RealmOptions { Seed = 2, Trolls = false }); r.RunDays(5 * World.DaysPerYear + 3 * World.DaysPerYear / 4 + 5); int G = (int)Ware.Grain;
        Family? f = null, landless = null, rich = null; Settlement? s = null;
        foreach (var place in r.Places.Where(p => p.Living).OrderByDescending(p => p.People))
        {
            var here = place.Families.Select(i => r.Families[i]).Where(x => !x.Gone && x.Members.Count > 1 && x.Trip == null && r.SeedOwedBy(x) == 0).ToList();
            f = here.Where(x => Ground(r, x) is { Count: > 0 } g && g.All(c => c.Rough <= 0)).OrderByDescending(x => Bears(r, x)).Skip(1).FirstOrDefault(); landless = here.FirstOrDefault(x => Ground(r, x).Count == 0 && x != f);
            rich = here.Where(x => x != f && x != landless && Ground(r, x).Count > 0).OrderByDescending(x => x.Stock[G]).FirstOrDefault(); if (f != null && landless != null && rich != null) { s = place; break; }
        }
        Assert.True(s != null, "no village with a household on ground, one without and a third"); rich!.Stock[G] += 3000;
        var wild = Land.Round(s!.Centre, 2600).Select(WildStock.Of).Distinct().Select(c => (C: c, F: r.WildStock.Left(Wild.Fish, c), G: r.WildStock.Left(Wild.Greens, c), M: r.WildStock.Left(Wild.Game, c))).ToList();
        double hunger = f!.Hunger, other = landless!.Hunger; int earned = 0;
        for (int d = 0; d < 6; d++) { Empty(f); f.Coins = 0; Empty(landless); landless.Coins = 0; foreach (var x in wild) { r.WildStock.Take(Wild.Fish, x.C, 1e9); r.WildStock.Take(Wild.Greens, x.C, 1e9); r.WildStock.Take(Wild.Game, x.C, 1e9); } r.CoinsBrought = r.CountCoins(); r.StepDay(); if (!landless.Gone && landless.Members.Exists(i => r.Souls[i].Doing is Doing.Work or Doing.Forage or Doing.CutWood)) earned++; }
        foreach (var x in wild) { r.WildStock.Take(Wild.Fish, x.C, -x.F); r.WildStock.Take(Wild.Greens, x.C, -x.G); r.WildStock.Take(Wild.Game, x.C, -x.M); }
        // Those on ground owe for what they ate and went to bed fed; those without ground were given nothing: they went hungry, or lived on the day's work and what the woods gave.
        Assert.True(r.SeedOwedBy(f) > 0, $"{r.Head(f)!.Name}'s household of {s!.Name}, with ground that should bear {Bears(r, f):0} measures, was given no meal"); Assert.True(f.Hunger <= hunger + 0.05, $"they went hungry all the same: {hunger:0.00} to {f.Hunger:0.00}");
        Assert.Equal(0, r.SeedOwedBy(landless)); Assert.DoesNotContain(r.SeedDebts, d => d.Who == landless.Id); Assert.True(landless.Gone || landless.Hunger > other || earned >= 4, $"the household without ground did not go hungry on an empty pot, and somebody of theirs was at work on only {earned} of 6 days");
        Assert.All(r.SeedDebts.Where(d => d.Who == f.Id), d => Assert.Equal(s.Id, r.Families[d.To].Place)); Assert.True(r.SeedOwedBy(f) / s.Market.Price[G] <= Bears(r, f) * 1.05);
        // What was given in winter is this crop's: they are still trusted with seed in spring, and the harvest makes it good.
        while (r.Day % World.DaysPerYear != 0) r.StepDay(); Assert.False(f.Gone); double winter = r.SeedOwedBy(f); if (winter / r.Places[f.Place].Market.Price[G] < Bears(r, f) * 0.5) { for (int w = 0; w <= (int)Ware.Cheese; w++) f.Stock[w] = 0; double lent = r.SeedLent; r.StepDay(); Assert.True(r.SeedLent > lent && r.SeedOwedBy(f) > winter, "owing for a winter's bread, they were refused corn to sow on"); }
        while (r.Day % World.DaysPerYear != 3 * World.DaysPerYear / 4 + 5) r.StepDay(); Assert.False(f.Gone); Assert.True(r.SeedOwedBy(f) < 0.5, $"still {r.SeedOwedBy(f):0} coins' worth owed after the harvest");
    }

    [Fact]
    public void OverYearsMostOfWhatIsGivenOnTrustComesBack()
    {
        double lent = 0, good = 0; int debts = 0;
        foreach (int seed in new[] { 2, 3 })
        {
            var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(7 * World.DaysPerYear + 100); lent += r.SeedLent; good += r.SeedMadeGood; debts += r.SeedDebts.Count; Assert.Equal(r.CoinsBrought, r.CountCoins());
            Assert.All(r.SeedDebts, d => { Assert.False(r.Families[d.Who].Gone && r.Families[d.To].Gone); Assert.True(d.Worth > 0); Assert.NotEqual(d.Who, d.To); });
        }
        Assert.True(lent > 500, $"only {lent:0} measures given on trust in two lands in seven years"); Assert.True(good > lent * 0.7, $"{good:0} measures came back of {lent:0} given");
    }
}
