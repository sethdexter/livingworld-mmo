using LivingWorld.Net;
using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Net.Tests;

public class OfflinePersistenceTests
{
    [Fact]
    public void FallenCorpseSurvivesSaveAndReopenAndExpiresAfterTwentyFourHours()
    {
        var r = new Realm(new RealmOptions { Seed = 1, Trolls = false });
        var frames = new RealmFrames(r);
        frames.Skip(24 * 5 + 8);
        var shown = frames.Next();
        double hour = Protocol.HourOf(shown) + 0.25;
        var spot = r.Places[0].Centre;

        r.AddFallenBody((byte)Figure.Townsman, 321, spot, 1.25, hour);
        Assert.Single(r.ActiveFallenBodies(hour + 1));

        var kept = Keeping.Read(Keeping.Write(new Kept { Land = frames, Shown = shown, Part = 0.25, Seed = 1 }));
        var back = kept.Land.Realm;
        var active = back.ActiveFallenBodies(hour + 23.9);
        var body = Assert.Single(active);
        Assert.Equal((byte)Figure.Townsman, body.Figure);
        Assert.Equal((ushort)321, body.Seed);
        Assert.Equal(spot.X, body.At.X, 3);
        Assert.Equal(spot.Y, body.At.Y, 3);
        Assert.Equal(1.25, body.Facing, 3);

        Assert.Empty(back.ActiveFallenBodies(hour + 24.1));

        string dir = Path.Combine(Path.GetTempPath(), "fallen-" + Guid.NewGuid().ToString("N")), file = Path.Combine(dir, "a.land");
        Directory.CreateDirectory(dir);
        try
        {
            using (var host = new Host(new HostOptions { Port = 0, Years = 0, File = file, DeathIsFinal = true }))
            {
                using var a = new Visit("127.0.0.1", host.Port);
                Assert.True(SharedLand.Until(host, new[] { a }, () => a.Now != null, 40), a.Gone);
                double nowHour = host.Clock.Hour + host.Clock.Part;
                host.Realm.AddFallenBody((byte)Figure.Townsman, 277, a.At, 0.5, nowHour);
                Assert.True(SharedLand.Until(host, new[] { a }, () => a.About.Values.Any(s => s.Does == Does.Fall && s.Seed == 277), 10));
                typeof(Host).GetMethod("Save", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(host, new object[] { true });
            }
            using (var reopened = new Host(new HostOptions { Port = 0, Years = 0, File = file, DeathIsFinal = true }))
            {
                using var b = new Visit("127.0.0.1", reopened.Port);
                Assert.True(SharedLand.Until(reopened, new[] { b }, () => b.Now != null, 40), b.Gone);
                var bodyAt = Assert.Single(reopened.Realm.ActiveFallenBodies(reopened.Clock.Hour + reopened.Clock.Part)).At;
                SharedFights.Place(reopened, b, new Point(bodyAt.X + 2, bodyAt.Y));
                Assert.True(SharedLand.Until(reopened, new[] { b }, () => b.About.Values.Any(s => s.Does == Does.Fall && s.Seed == 277), 10));
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void OfflineSleeperWithFoodOrCoinSurvivesMultipleDaysAndReceivesOneWakeNote()
    {
        var r = new Realm(new RealmOptions { Seed = 2, Trolls = false });
        r.RunDays(World.DaysPerYear);
        var town = r.Places.First(p => p.Living);

        // Sleeper with pack food (Lodges = false exercises full hunger path as well as offline Lodges = true).
        var withFood = r.Settle(0);
        withFood.Take(Ware.Bread, 12);
        r.LieDown(withFood, town.Centre, 0);
        Assert.Equal(r.Day, withFood.SleptSinceDay);

        // Sleeper with coin only near a living settlement.
        var withCoin = r.Settle(500);
        withCoin.Lodges = true;
        r.LieDown(withCoin, town.Centre, 0);
        Assert.Equal(r.Day, withCoin.SleptSinceDay);

        // Sleeper at home with food in their home chest.
        var atHome = r.Settle(0);
        Point[] patch = null!;
        for (int i = 0; i < 900; i++)
        {
            var p = new Point(town.Centre.X + (10 + i * 0.2) * Math.Cos(i * 2.4), town.Centre.Y + (10 + i * 0.2) * Math.Sin(i * 2.4));
            var all = Enumerable.Range(0, 9).Select(k => new Point(Math.Round(p.X / 2) * 2 + 1 + 2 * (k % 3), Math.Round(p.Y / 2) * 2 + 1 + 2 * (k / 3))).ToArray();
            if (all.All(c => r.WhyNotBuild(atHome, c) == null) && r.WouldBeInTheWay(atHome, all) == null) { patch = all; break; }
        }
        r.SetBuilt(atHome, patch);
        atHome.Take(Ware.Plank, Realm.PlanksForAChest + Realm.PlanksForABed); atHome.Take(Ware.Cloth, Realm.ClothForABed); atHome.Take(Ware.Hammer, 1); atHome.Take(Ware.Bread, 12);
        var chest = r.MakeChest(atHome, patch[4]);
        var bed = r.MakeBed(atHome, patch[5]);
        Assert.NotNull(chest);
        Assert.NotNull(bed);
        Assert.Equal(12, r.PutIn(chest, atHome, Ware.Bread, 12));
        Assert.Equal(0, atHome.Has(Ware.Bread));
        r.LieDown(atHome, patch[4], 0);
        Assert.True(atHome.LiesAtHome);

        for (int d = 0; d < 6; d++) r.StepDay();

        foreach (var s in new[] { withFood, withCoin, atHome })
        {
            Assert.Equal(0, s.DaysHungry);
            Assert.Equal(100, s.Health);
            Assert.Equal(1, s.WhileAsleep.Count(x => x == "You kept yourself fed while you were away."));
        }
        Assert.True(withFood.Has(Ware.Bread) < 12);
        Assert.True(withCoin.Coins < 500);
        Assert.True(chest!.Has(Ware.Bread) < 12);
        Assert.Equal(r.CoinsBrought, r.CountCoins());

        string woke = r.Wake(withCoin);
        Assert.Contains("You kept yourself fed while you were away.", woke);
        Assert.Equal(-1, withCoin.SleptSinceDay);
        Assert.Null(withCoin.LiesAt);
    }
}
