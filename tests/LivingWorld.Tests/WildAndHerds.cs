using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Fish, game, greens, clay, stone and beasts are used up, and only what lives comes back.</summary>
public class WildAndHerds
{
    static Realm Grown(int years, int seed = 3, bool trolls = false) { var r = new Realm(new RealmOptions { Seed = seed, Trolls = trolls }); r.RunDays(years * World.DaysPerYear); return r; }

    [Fact]
    public void WhatIsTakenIsGoneAndGrowsBackFromWhatWasLeft()
    {
        var w = new Realm(new RealmOptions { Seed = 3 }).WildStock;
        var full = Enumerable.Range(0, WildStock.Side * WildStock.Side).Where(i => w.Full(Wild.Fish, i) > 2000).OrderByDescending(i => w.Full(Wild.Fish, i)).ToList(); int a = full[0]; double all = w.Full(Wild.Fish, a);
        Assert.Equal(1, w.Finds(Wild.Fish, a), 3);
        Assert.Equal(all * 0.8, w.Take(Wild.Fish, a, all * 0.8), 0); Assert.InRange(w.Finds(Wild.Fish, a), 0.3, 0.7);
        Assert.True(w.Take(Wild.Fish, a, all) < all * 0.21); Assert.Equal(0, w.Left(Wild.Fish, a), 3); Assert.Equal(0, w.Take(Wild.Fish, a, 5), 3);
        for (int d = 0; d < 60; d++) w.Grow(1); double some = w.Share(Wild.Fish, a); Assert.InRange(some, 0.001, 0.8);
        for (int d = 0; d < 5 * World.DaysPerYear; d++) w.Grow(d / 30 % 4); Assert.True(w.Share(Wild.Fish, a) > some);
    }

    [Fact]
    public void ClayComesBackOnlyVerySlowlyAndGrassNotInWinter()
    {
        var w = new Realm(new RealmOptions { Seed = 3 }).WildStock; int Best(Wild k) => Enumerable.Range(0, WildStock.Side * WildStock.Side).OrderByDescending(i => w.Full(k, i)).First(); int c = Best(Wild.Clay), g = Best(Wild.Grass);
        w.Take(Wild.Clay, c, 1e9); w.Take(Wild.Grass, g, w.Full(Wild.Grass, g) * 0.7); double grass = w.Share(Wild.Grass, g);
        for (int d = 0; d < 30; d++) w.Grow(3); Assert.Equal(grass, w.Share(Wild.Grass, g), 3);
        for (int d = 0; d < 30; d++) w.Grow(0); Assert.True(w.Share(Wild.Grass, g) > grass + 0.1);
        for (int d = 0; d < 60; d++) w.Grow(1); Assert.InRange(w.Share(Wild.Clay, c), 0.015, 0.025);
    }

    [Fact]
    public void PeopleLeaveLessOfItWhereTheyLiveThanWhereNobodyDoes()
    {
        var r = Grown(10); var near = r.Places.Where(s => s.Living).SelectMany(s => Land.Round(s.Centre, 1000).Select(WildStock.Of)).ToHashSet();
        var far = Enumerable.Range(0, WildStock.Side * WildStock.Side).Where(i => !r.Places.Any(s => Map.Distance(s.Centre, Land.Middle(i / WildStock.Side * WildStock.Cells * Land.Side + i % WildStock.Side * WildStock.Cells)) < 4000)).ToList();
        double Least(Wild w, IEnumerable<int> of) => of.Where(i => r.WildStock.Full(w, i) > 0).Min(i => r.WildStock.Share(w, i));
        Assert.True(Least(Wild.Fish, near) < Least(Wild.Fish, far) - 0.05); Assert.True(Least(Wild.Game, near) < Least(Wild.Game, far)); Assert.True(Least(Wild.Grass, near) < 0.97);
        Assert.True(r.Land.Seams.Any(s => !s.Ore && s.Left > 0 && s.Left < 200_000));
    }

    [Fact]
    public void TheirBeastsBreedAndAreFedAndDoNotOutgrowTheirPeople()
    {
        var r = Grown(1, 5); double first = r.Families.Where(f => !f.Gone).Sum(f => f.Herd); Assert.True(first > 50);
        r.RunDays(7 * World.DaysPerYear); var kept = r.Families.Where(f => !f.Gone).ToList(); double head = kept.Sum(f => f.Herd); Assert.All(r.Families, f => Assert.True(f.Herd >= 0));
        Assert.InRange(head / r.People, 0.15, 8); Assert.Contains(r.Places, s => s.Living && s.Hay > 0); Assert.True(kept.Average(f => f.Hunger) < 0.05);
        Assert.True(r.Markets.Sum(m => m.Made[(int)Ware.Beast]) > 0);
    }

    [Theory, InlineData(3), InlineData(5), InlineData(8)]
    public void HerdsAreSeenWhereTheirHerdersAreAndClearOfHouses(int seed)
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = seed, Trolls = false })); var r = frames.Realm; int with = 0, yards = 0, kinds = 0, same = 0; Herd[]? last = null; frames.Skip(24 * 70);       // so that it is summer each time, when they are out
        for (int year = 0; year < 10; year += 2)
        {
            frames.Skip(24 * 230 + 12); var f = frames.Next(); same += ReferenceEquals(f.Herds, frames.Next().Herds) ? 1 : 0; foreach (var h in f.Herds) kinds |= 1 << (int)h.Kind;
            double head = r.Families.Where(x => !x.Gone).Sum(x => x.Herd + x.Oxen); int seen = f.Herds.Sum(h => h.Beasts); Assert.InRange(seen, head * 0.6 - 10, head * 1.25 + 10);
            foreach (var h in f.Herds)
            {
                Assert.True(h.Beasts > 0 && !r.Land.Wet(h.At));
                if (h.Herder >= 0 && h.Kind != Beast.Ox) { with++; Assert.Contains(f.Walkers.Take(f.Count), w => w.Id == h.Herder); Assert.Equal(Job.Herder, r.Souls[h.Herder].Acting); Assert.True(Map.Distance(r.Souls[h.Herder].At, h.At) < 1); }
                if (h.Family >= 0 && h.Herder < 0) { yards++; Assert.True(r.Families[h.Family].Byre is { } shed ? Map.Distance(shed.Place.At, h.At) < 6 : Map.Distance(r.HomeOf(r.Families[h.Family]), h.At) < 25); Assert.DoesNotContain(r.Houses, x => x.Pitch.Covers(h.At, 2)); }
            }
            Assert.NotSame(last, f.Herds); last = f.Herds; frames.Skip(24 * 9);
        }
        Assert.Equal(5, same); Assert.True(with > 0 && yards > 10); Assert.True(System.Numerics.BitOperations.PopCount((uint)kinds) >= 2 && (kinds & 1) != 0);
    }

    [Fact]
    public void BeastsWithoutHayAndGrassGoHungryAndDwindle()
    {
        var r = Grown(3, 5); while (r.Season != 3) r.StepDay(); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.Flock).First(); double Head() => s.Families.Sum(i => r.Families[i].Herd); double before = Head();
        for (int d = 0; d < 28; d++) { s.Hay = 0; foreach (int c in Land.Round(s.Centre, 2600).Select(WildStock.Of).Distinct()) r.WildStock.Take(Wild.Grass, c, 1e9); r.StepDay(); }
        Assert.True(s.Fat < 0.3); Assert.True(Head() < before * 0.75, $"{before:0} head, then {Head():0}");
    }

    [Fact]
    public void TrollsWhoStripTheirValleyGoHungry()
    {
        // The same land twice, and in one of them the wild about one camp is stripped bare. Hungry trolls go for the villages and the roads,
        // which feeds them too: so the camps furthest from anybody, and only where they took nothing from people and none of them came or went.
        int seen = 0;
        foreach (int seed in new[] { 4, 1, 2, 3 })
        {
            var land = Grown(1, seed, true); var far = land.Clans.Where(c => c.Living && c.Members.Count > 0).OrderByDescending(c => land.Places.Where(p => p.Living).Min(p => Map.Distance(p.Centre, c.Camp))).Select(c => c.Id).Take(2).ToList();
            foreach (int id in far)
            {
                (double Food, bool Alone) Left(bool bare)
                {
                    var r = Grown(1, seed, true); var clan = r.Clans.First(c => c.Id == id); int n = clan.Members.Count, events = r.Events.Count; long coins = clan.Coins; clan.Food = 20 * n;
                    for (int d = 0; d < 6; d++) { if (bare) foreach (int c in Land.Round(clan.Camp, 2200).Select(WildStock.Of).Distinct()) { r.WildStock.Take(Wild.Game, c, 1e9); r.WildStock.Take(Wild.Greens, c, 1e9); } r.StepDay(); }
                    return (clan.Food / n, clan.Living && clan.Members.Count == n && clan.Coins == coins && !r.Events.Skip(events).Any(e => e.Text.Contains(clan.Name)));
                }
                var fed = Left(false); var bare = Left(true); if (!fed.Alone || !bare.Alone) continue;
                seen++; Assert.True(bare.Food < fed.Food - 2, $"{fed.Food:0.0} days of food, and {bare.Food:0.0} where nothing is left");
            }
            if (seen > 0) break;
        }
        Assert.True(seen > 0, "no camp was left alone for six days in four lands");
    }

    [Fact]
    public void WellsAreMendedBeforeTheyFallIn()
    {
        var r = Grown(16); var wells = r.Works.Where(w => w.Plan == "well" && r.Places[w.Settlement].Living).ToList();
        int fell = r.Events.Count(e => e.Text.StartsWith("The well") && e.Text.Contains("ruin")), good = wells.Count(w => w.Done); Assert.True(good > wells.Count * 0.7 && fell <= wells.Count * 0.4, $"{good} of {wells.Count} wells stand, and {fell} fell in in sixteen years");
    }
}
