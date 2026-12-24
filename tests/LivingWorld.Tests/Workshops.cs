using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>The gear crafts are done with: made of something, by somebody, worn by use and sold on.</summary>
public class Workshops
{
    static readonly Lazy<Realm> Grown = new(() => { var r = new Realm(new RealmOptions { Seed = 2, Trolls = false }); r.RunDays(8 * World.DaysPerYear); return r; });

    [Fact]
    public void NobodyComesWithGearAndItIsBuiltWhereCraftsAreFollowed()
    {
        var r = new Realm(new RealmOptions { Seed = 1, Trolls = false }); Assert.All(r.Families, f => Assert.DoesNotContain(f.Gear, g => g.Ready)); r.RunDays(6 * World.DaysPerYear);
        Assert.True(r.GearMade > 5, $"{r.GearMade} made"); Assert.Equal(r.CoinsBrought, r.CountCoins());
        var crafts = r.Families.Where(f => !f.Gone).SelectMany(f => f.Members.Where(i => Callings.Of(r.Souls[i].Calling) is { Kit.Length: > 0 } && r.Day - r.Souls[i].SinceDay > 120).Select(i => (f, r.Souls[i].Calling))).ToList();
        int has = crafts.Count(x => x.f.GearFor(x.Calling) != null); Assert.True(crafts.Count > 0 && has > crafts.Count * 0.6, $"{has} of {crafts.Count} have their gear");
    }

    [Fact]
    public void EverySetIsMadeOfWhatItTakes()
    {
        var all = Grown.Value.Families.SelectMany(f => f.Gear).ToList(); Assert.NotEmpty(all);
        foreach (var g in all.Where(g => g.Ready)) { var c = Callings.Of(g.Job)!; for (int k = 0; k < c.Kit.Length; k++) Assert.InRange(g.In[k], c.Kit[k].N - 0.06, c.Kit[k].N + 1e-3); Assert.True(g.Built >= c.KitDays); }
        Assert.Contains(all, g => g.Worn > 0);
    }

    [Fact]
    public void WhoeverGivesACraftUpSellsItsGearToSomebodyWhoNeedsIt()
    {
        int sold = 0; for (int seed = 1; seed <= 3 && sold == 0; seed++) { var r = new Realm(new RealmOptions { Seed = seed, Trolls = false }); for (int d = 0; d < 10 * World.DaysPerYear && r.GearSold == 0; d++) r.StepDay(); sold += r.GearSold; Assert.Equal(r.CoinsBrought, r.CountCoins()); }
        Assert.True(sold > 0);
    }
}
