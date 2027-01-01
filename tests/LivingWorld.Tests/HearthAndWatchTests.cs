using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

public class HearthAndWatchTests
{
    static void Fill(Settler who, Ware w, int n) { while (n > 0 && who.Take(w, n) is > 0 and var k) n -= k; }

    [Fact]
    public void LitFireOrHearthSparesRecipeFuelForHotAndOvenHandwork()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(200);
        var who = r.Settle(50_000); r.OutfitBenches(who);
        foreach (var w in new[] { Ware.Charcoal, Ware.Log, Ware.Ore, Ware.Flour }) who.Spend(w, who.Has(w));

        var smith = r.Benches.First(b => b.Keeper == who && b.Job == Job.Smith);
        var baker = r.Benches.First(b => b.Keeper == who && b.Job == Job.Baker);
        var spear = Realm.Handworks.First(h => h.Name == "spear");
        var loaves = Realm.Handworks.First(h => h.Name == "batch of loaves");

        Fill(who, Ware.Ore, 2); Fill(who, Ware.Flour, 8);
        Assert.False(r.HasLitForgeFire(smith.At, 12));
        Assert.Contains("charcoal", r.WhyNoHandwork(who, smith.At, spear, 12));
        Assert.Contains("log", r.WhyNoHandwork(who, baker.At, loaves, 12));

        // Light a campfire beside the smithy (costs 1 log, leaving 0 charcoal and 0 logs in pack).
        Fill(who, Ware.Log, 1);
        var fire = r.LightFire(who, new Point(smith.At.X + 1.2, smith.At.Y), 12);
        Assert.NotNull(fire);
        Assert.Equal(0, who.Has(Ware.Charcoal));
        Assert.Equal(0, who.Has(Ware.Log));
        Assert.True(r.HasLitForgeFire(smith.At, 12));

        // Hot handwork beside the lit campfire begins with 0 charcoal and consumes 0 charcoal.
        Fill(who, Ware.Charcoal, 2);
        Assert.Null(r.WhyNoHandwork(who, smith.At, spear, 12));
        Assert.Contains("in the fire", r.BeginHandwork(who, smith.At, spear, 100, 12));
        Assert.Equal(2, who.Has(Ware.Charcoal));
        Assert.Equal(0, who.Has(Ware.Ore));

        // Cancel piece by advancing until fire burns out, and verify fallback requires charcoal again.
        who.Spend(Ware.Charcoal, who.Has(Ware.Charcoal));
        var dagger = Realm.Handworks.First(h => h.Name == "dagger");
        typeof(Settler).GetProperty("Piece")!.SetValue(who, null);
        Fill(who, Ware.Ore, 1);
        Assert.False(r.HasLitForgeFire(smith.At, 20));
        Assert.Contains("charcoal", r.WhyNoHandwork(who, smith.At, dagger, 20));

        // Light a campfire beside the bakehouse: oven handwork begins with 0 logs and consumes 0 logs.
        Fill(who, Ware.Log, 1);
        var ovenFire = r.LightFire(who, new Point(baker.At.X + 1.2, baker.At.Y), 12);
        Assert.NotNull(ovenFire);
        Assert.Equal(0, who.Has(Ware.Log));
        Fill(who, Ware.Log, 2);
        Assert.Null(r.WhyNoHandwork(who, baker.At, loaves, 12));
        Assert.Contains("on the bench", r.BeginHandwork(who, baker.At, loaves, 200, 12));
        Assert.Equal(2, who.Has(Ware.Log));
        Assert.Equal(0, who.Has(Ware.Flour));

        // A lit player hearth within FireReach also counts as a lit forge fire.
        typeof(Settler).GetProperty("Piece")!.SetValue(who, null);
        var sq = new Point(Math.Floor((smith.At.X + 100) / 2) * 2 + 1, Math.Floor(smith.At.Y / 2) * 2 + 1);
        r.SetBuilt(who, new[] { sq });
        var hearth = r.MakeHearth(who, sq, brought: true);
        Assert.NotNull(hearth);
        Assert.False(r.HasLitForgeFire(hearth!.At, 12));
        Assert.Equal(1, r.FeedHearth(who, hearth, 12, 1));
        Assert.True(r.HasLitForgeFire(hearth.At, 12));
    }

    [Fact]
    public void GuardedTollVillageCollectsTravellerTollsIntoTreasuryWithoutPlayersAndRespectsPassDays()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false });
        var town = r.Places.First(p => p.Living);
        var other = r.Places.First(p => p.Living && p.Id != town.Id);

        // Appoint an unpaid watchman so guard wages do not drain the treasury during StepDay.
        var guard = r.Souls.First(p => p is { Alive: true, Clan: < 0, Family: >= 0, Played: false } && r.Families[p.Family].Place == town.Id && p.Years(r.Day) >= 20);
        var calling = typeof(Soul).GetMember("Calling")[0];
        if (calling is System.Reflection.PropertyInfo prop) prop.SetValue(guard, Job.Guard); else ((System.Reflection.FieldInfo)calling).SetValue(guard, Job.Guard);
        guard.Pay = 0; guard.SinceDay = r.Day;
        var setGuardsWanted = typeof(Settlement).GetProperty("GuardsWanted", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var setSaleTax = typeof(Settlement).GetProperty("SaleTax", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        setGuardsWanted.SetValue(town, 0);
        town.Dread = 0.95;
        setSaleTax.SetValue(town, 0.0);
        town.Dues = 0;

        var visitorFam = r.Families.First(f => !f.Gone && f.Place == other.Id);
        var visitor = r.Souls[visitorFam.Members.First(m => r.Souls[m].Years(r.Day) >= 20)];
        // Zero coins on all other households so only our visiting traveller can fund the town chest, and prevent any leader tax collection.
        foreach (var f in r.Families) if (f != visitorFam) f.Coins = 0;
        visitorFam.Coins = 500;
        visitorFam.Trip = new Journey
        {
            Who = visitor.Id,
            From = other.Id,
            To = town.Id,
            Path = new List<Point> { other.Centre, town.Centre },
            Metres = Map.Distance(other.Centre, town.Centre),
            Gone = Map.Distance(other.Centre, town.Centre),
            Packed = true,
            Stays = 15,
            Homeward = false
        };

        Assert.Empty(r.Settlers);
        long chestBefore = town.Treasury;
        long totalCoins = r.CountCoins();

        // Day 1: toll is collected into Treasury even with zero players / no Host.
        r.StepDay();
        Assert.Equal(chestBefore + Realm.Toll, town.Treasury);
        Assert.Equal(totalCoins, r.CountCoins());

        // Within PassDays, neither StepDay nor TryCollectTravellerToll double-charges the household.
        Assert.False(r.TryCollectTravellerToll(visitor.Id, guard.Id));
        var kept = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r) })).Land.Realm;
        var keptTown = kept.Places[town.Id];
        var keptFam = kept.Families[visitorFam.Id];
        setSaleTax.SetValue(keptTown, 0.0); keptTown.Dues = 0;

        for (int d = 0; d < Realm.PassDays; d++)
        {
            keptTown.Dread = 0.95;
            setSaleTax.SetValue(keptTown, 0.0); keptTown.Dues = 0;
            typeof(Settlement).GetProperty("HouseTax", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(keptTown, 0.0);
            foreach (var f in kept.Families) if (f != keptFam) f.Coins = 0;
            keptFam.Coins = 500;
            keptFam.Trip!.Stays = 15;
            keptTown.Treasury = 0;
            kept.StepDay();
            Assert.Equal(0, keptTown.Treasury);
        }

        // After PassDays elapse, the pass expires and the next day charges the toll again.
        keptTown.Dread = 0.95;
        setSaleTax.SetValue(keptTown, 0.0); keptTown.Dues = 0;
        typeof(Settlement).GetProperty("HouseTax", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(keptTown, 0.0);
        foreach (var f in kept.Families) if (f != keptFam) f.Coins = 0;
        keptFam.Coins = 500;
        keptFam.Trip!.Stays = 15;
        keptTown.Treasury = 0;
        long totalBefore = kept.CountCoins();
        kept.StepDay();
        Assert.Equal(Realm.Toll, keptTown.Treasury);
        Assert.Equal(totalBefore, kept.CountCoins());
    }
}
