using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A workshop of the player's own, by the rules everybody's works by.</summary>
public class OwnShop
{
    static (Realm R, Settler Who, Point At, Settlement S) Begin(int seed = 3, int days = 200)
    {
        var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); r.RunDays(days); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var who = r.Settle(50_000);
        for (int i = 0; i < 400; i++) { var at = new Point(s.Centre.X + (8 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (8 + i * 0.2) * Math.Sin(i * 2.4)); if (r.NoShop(who, at) == null) return (r, who, at, s); }
        throw new Exception("no room in the village");
    }
    static void Fill(Settler who, Ware w, int n) { while (n > 0 && who.Take(w, n) is > 0 and var k) n -= k; }

    [Fact]
    public void ALoomIsMadeOfPlanksAndDaysAndThenWeavesWool()
    {
        var (r, who, at, _) = Begin(); Assert.NotNull(r.NoShop(who, new(at.X + 5000, at.Y))); var x = r.BeginShop(who, at, Job.Weaver)!; Assert.NotEmpty(Realm.Lacks(x)); Assert.False(r.WorkShop(who, at).Done);
        Fill(who, Ware.Plank, 10); Fill(who, Ware.Iron, 1); Fill(who, Ware.Hammer, 1); int days = 0; while (!x.Gear.Ready && days < 20) { if (!r.WorkShop(who, at).Done) { Fill(who, Ware.Bread, 2); r.StepDay(); days++; } }
        Assert.True(x.Gear.Ready); Assert.InRange(days, 1, 12); Assert.Equal(0, who.Has(Ware.Plank)); Assert.Equal(1, who.Has(Ware.Hammer));
        Assert.False(r.WorkShop(who, at).Done); Fill(who, Ware.Wool, 12); int had = who.Has(Ware.Wool); for (int d = 0; d < 4; d++) { while (r.WorkShop(who, at).Done) { } Fill(who, Ware.Bread, 2); r.StepDay(); }
        int cloth = who.Has(Ware.Cloth) + x.Has(Ware.Cloth), used = had - who.Has(Ware.Wool); Assert.InRange(cloth, 4, 12); Assert.InRange(used, cloth, cloth + 2); Assert.True(x.Gear.Worn > 0 && who.CraftSkill(Job.Weaver) > 0.6); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void GearChangesHandsBothWays()
    {
        for (int seed = 1; seed < 9; seed++)
        {
            var (r, who, at, s) = Begin(seed, 3 * World.DaysPerYear); for (int d = 0; d < 60 && r.GearHere(who, at).Count == 0; d++) r.StepDay(); if (r.GearHere(who, at).Count == 0 || r.NoShop(who, at) != null) continue;
            var (family, job, price) = r.GearHere(who, at)[0]; long had = who.Coins; var x = r.BuyGear(who, at, family, job); Assert.NotNull(x); Assert.Equal(had - price, who.Coins); Assert.True(x!.Gear.Ready); Assert.DoesNotContain(x.Gear, r.Families[family].Gear);
            if (r.GearFetches(x) is { } to) { had = who.Coins; Assert.True(r.SellShop(x)); Assert.Equal(had + to.Price, who.Coins); } else r.LeaveShop(x);
            Assert.Empty(r.Benches); Assert.Contains(r.Families, f => f.Gear.Contains(x.Gear)); Assert.Equal(r.CoinsBrought, r.CountCoins()); return;
        }
        Assert.Fail("nobody had gear to spare");
    }

    [Fact]
    public void AWorkshopIsStillThereWhenTheLandIsOpenedAgain()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); frames.Skip(24 * 100); var r = frames.Realm; var s = r.Places.First(p => p.Living); var who = r.Settle(100); Bench? x = null;
        for (int i = 0; i < 400 && x == null; i++) x = r.BeginShop(who, new(s.Centre.X + (8 + i * 0.2) * Math.Cos(i * 2.4), s.Centre.Y + (8 + i * 0.2) * Math.Sin(i * 2.4)), Job.Weaver);
        Fill(who, Ware.Plank, 10); Fill(who, Ware.Iron, 1); Fill(who, Ware.Hammer, 1); Assert.True(r.WorkShop(who, x!.At).Done);
        var back = Keeping.Read(Keeping.Write(new Kept { Land = frames, You = who })); var y = Assert.Single(back.Land.Realm.Benches); Assert.Same(back.You, y.Keeper); Assert.Equal(x.At, y.At); Assert.Equal(x.Gear.Built, y.Gear.Built); Assert.Equal(x.Gear.In, y.Gear.In); Assert.True(back.Land.Realm.WorkShop(back.You!, y.At).Done);
    }
}
