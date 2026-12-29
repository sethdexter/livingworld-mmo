using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>People and oxen drink, the water is carried, and wells are dug where the carrying is worth saving.</summary>
public class Water
{
    static IEnumerable<Family> Living(Realm r) => r.Families.Where(f => !f.Gone && f.Members.Count > 0);
    static int Wells(Settlement s) => s.Works.Count(w => w.Plan == "well" && w.Done);

    [Fact]
    public void CarryingWaterTakesMoreOfTheDayTheFartherItIs()
    {
        var r = new Realm(new RealmOptions { Seed = 2, Trolls = false }); r.RunDays(4 * World.DaysPerYear + 9); var here = Living(r).ToHashSet(); r.StepDay(); var all = Living(r).Where(here.Contains).ToList();       // whoever comes to the land today draws their first water tomorrow
        Assert.All(all, f => { Assert.NotEqual(Spring.None, f.WaterFrom); Assert.InRange(f.Fetching, 0.0001, 0.35); Assert.True(f.WaterFar < 3000); });
        // Hours each of them carries, for every person who drinks: the farthest fifth beside the nearest.
        double Each(Family f) => f.Fetching * f.Members.Count(i => r.Souls[i].Years(r.Day) >= 8) / f.Members.Count; var by = all.OrderBy(f => f.WaterFar).ToList(); int fifth = Math.Max(1, by.Count / 5);
        Assert.True(by[^1].WaterFar > by[0].WaterFar + 20); Assert.True(by.TakeLast(fifth).Average(Each) > by.Take(fifth).Average(Each) * 1.1, $"{by.TakeLast(fifth).Average(Each):0.0000} against {by.Take(fifth).Average(Each):0.0000}");
        Assert.All(r.Places.Where(s => s.Living), s => Assert.InRange(s.WellsGave, 0.0, 1.0)); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void InTheSummerOfAPoorYearTheBrooksStopAndTheWellsStandLow()
    {
        for (int seed = 1; seed < 60; seed++)
        {
            var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.StepDay();
            // A stretch of brook with no river and no well anywhere near it.
            Point? brook = null; for (int c = 0; c < r.Land.Kind.Length && brook == null; c += 7)
                if (r.Land.Kind[c] == Terrain.Brook && Land.Round(Land.Middle(c), 260).All(k => r.Land.Kind[k] != Terrain.River) && r.Places.All(s => Map.Distance(s.Centre, Land.Middle(c)) > 500)) brook = Land.Middle(c);
            if (brook is not { } at || Sky.Kind(seed, at, 0) >= 0.8 || !r.Places.Exists(s => s.Living) || Sky.Kind(seed, r.Places.First(s => s.Living).Centre, 0) >= 0.8) continue; var who = r.Settle(100); var town = r.Places.First(s => s.Living);
            Assert.False(r.BrooksDry(at)); Assert.Equal(1, r.WellsStand(town.Centre)); Assert.True(r.Drink(who, at)); Assert.Equal(Settler.SkinHolds, who.Skin);
            r.RunDays(World.DaysPerYear / 4 + 4); Assert.True(r.BrooksDry(at)); Assert.InRange(r.WellsStand(town.Centre), 0.4, 0.7); Assert.DoesNotContain(Living(r).Where(f => r.Places[f.Place] == town), f => f.WaterFrom == Spring.Brook); Assert.Contains(r.Events, e => e.Kind == "drought");
            Assert.True(who.DaysDry > 0); Assert.False(r.Drink(who, at)); Assert.True(r.Drink(who, town.Centre));
            r.RunDays(World.DaysPerYear / 4 + 3); Assert.False(r.BrooksDry(at)); Assert.Equal(0, who.DaysDry); Assert.True(r.Drink(r.Settle(), at)); return;
        }
        Assert.Fail("no land began with a poor year");
    }

    [Fact]
    public void WhoeverPlaysGoesThirstyWithoutWaterAndDrinksAtAWell()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(20); var s = r.Places.First(p => p.Living); var who = r.Settle(100); who.Take(Ware.Bread, 12);
        // Dry ground a long way from any water.
        Point dry = default; for (int c = 0; c < r.Land.Kind.Length; c += 13) if (r.Land.Kind[c] == Terrain.Meadow && Land.Round(Land.Middle(c), 260).All(k => r.Land.Kind[k] is not (Terrain.Brook or Terrain.River)) && r.Places.All(p => Map.Distance(p.Centre, Land.Middle(c)) > 600)) { dry = Land.Middle(c); break; }
        // Nobody has said where they are: they are taken to look after themselves. Out in the dry the skin lasts a day.
        Assert.Equal(1, who.Skin); r.RunDays(3); Assert.Equal(0, who.DaysDry); Assert.Equal(1, who.Skin); Assert.False(r.Drink(who, dry));
        r.StepDay(); Assert.Equal(0, who.DaysDry); Assert.Equal(0, who.Skin); r.StepDay(); Assert.Equal(1, who.DaysDry); Assert.Equal(100, who.Health); r.StepDay(); Assert.Equal(2, who.DaysDry); Assert.True(who.Health < 100);
        Assert.False(r.Drink(who, dry)); Assert.Equal(2, who.DaysDry); Assert.True(r.Drink(who, s.Centre)); Assert.Equal(0, who.DaysDry); Assert.Equal(Settler.SkinHolds, who.Skin); Assert.False(r.Drink(who, s.Centre));
        // By the well they want for nothing and the skin stays full. Away from it again it lasts two days.
        int health = who.Health; r.RunDays(3); Assert.Equal(0, who.DaysDry); Assert.Equal(health, who.Health); Assert.Equal(Settler.SkinHolds, who.Skin);
        Assert.False(r.Drink(who, dry)); r.RunDays(2); Assert.Equal(0, who.DaysDry); r.StepDay(); Assert.Equal(1, who.DaysDry);
        // A mug of ale does as well, for a day.
        who.Take(Ware.Ale, 1); r.StepDay(); Assert.Equal(0, who.DaysDry); Assert.Equal(0, who.Has(Ware.Ale));
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = who })); Assert.Equal(who.Skin, back.You!.Skin); Assert.Equal(r.Families.Sum(f => f.Fetching), back.Land.Realm.Families.Sum(f => f.Fetching));
    }

    [Theory, InlineData(3), InlineData(5)]
    public void AWellIsDugWhereTheCarryingIsFarAndNotWhereABrookRunsByTheDoor(int seed)
    {
        var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); var first = r.Places.Where(s => s.Living).Select(s => s.Id).ToHashSet(); var most = new Dictionary<int, int>();
        for (int d = 0; d < 12 * World.DaysPerYear + 100; d++) { r.StepDay(); if (d % 30 == 0) foreach (var s in r.Places) most[s.Id] = Math.Max(most.GetValueOrDefault(s.Id), s.People); }
        var later = r.Places.Where(s => s.Living && !first.Contains(s.Id) && s.Families.Count >= 3).ToList(); Assert.NotEmpty(later);
        // Those who have none do not miss it: their water is near.
        foreach (var s in later.Where(s => !s.Works.Any(w => w.Plan == "well"))) Assert.All(s.Families.Select(i => r.Families[i]).Where(f => !f.Gone), f => Assert.True(f.WaterFar < 260, $"{s.Name}: {f.WaterFar:0} m with no well"));
        // And nobody digs more of them than there are people to draw from them. A well stays when people leave, so it is the most a place ever had that counts.
        Assert.All(r.Places.Where(s => s.Living), s => Assert.True(Wells(s) <= 2 + Math.Max(s.People, most.GetValueOrDefault(s.Id)) / 10, $"{s.Name}: {Wells(s)} wells for {s.People} people, {most.GetValueOrDefault(s.Id)} at most"));
        Assert.True(r.Places.Where(s => s.Living).Sum(Wells) > first.Count, "nobody dug a well");
    }
}
