using LivingWorld.Sim;
using Xunit;
namespace LivingWorld.Tests;

public class LaidOutFields
{
    [Fact]
    public void SomebodySetsOutAFieldWhereAndAsBigAsTheyLike()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(4 * World.DaysPerYear); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var who = r.Settle(1000); long coins = who.Coins;
        Assert.NotNull(r.LayField(who, s.Centre, 0, 24, 3)); Assert.NotNull(r.LayField(who, s.Centre, double.NaN, 24, 3)); Assert.NotNull(r.LayField(who, s.Centre, 0, 24, 99)); Assert.Null(r.HoldingOf(who));
        Point at = default; bool laid = false; for (int i = 0; i < 600 && !laid; i++) { double a = i * 2.4, q = 80 + i; at = new(s.Centre.X + q * Math.Cos(a), s.Centre.Y + q * Math.Sin(a)); laid = r.LayField(who, at, 0.7, 24, 3) == null; }
        Assert.True(laid); var h = r.HoldingOf(who)!; Assert.Equal(3, h.Strips.Count); Assert.Equal(coins, who.Coins);
        Assert.All(h.Strips, x => { Assert.Equal(Footing.Yours, r.GroundAt(who, x.At).What); Assert.InRange(x.Size * Croft.Acre, 119, 121); });
        Assert.Equal(Footing.Yours, r.GroundAt(who, at).What);
        Assert.NotNull(r.LayField(r.Settle(1000), at, 0, 24, 1));
    }
}
