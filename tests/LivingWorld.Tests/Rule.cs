using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Somebody leads a village for as long as most of its households do as they say, and what they ask is gathered at the doors.</summary>
public class Rule
{
    static Realm Grown(int years = 2) { var r = new Realm(new RealmOptions { Seed = 3 }); r.RunDays(years * World.DaysPerYear); return r; }

    [Fact]
    public void AVillageComesToFollowSomebodyAndTheirTaxGoesFromTheHousesToItsChest()
    {
        var r = Grown(); int rounds = 0; Settlement? led = null;
        for (int d = 0; d < 120; d++)
        {
            r.RunDays(1); Assert.Equal(r.CoinsBrought, r.CountCoins());
            foreach (var s in r.Places.Where(s => s.Leader >= 0))
            {
                Assert.True(s.Families.Count >= 3); if (s.TaxedOn < r.Day - 1 || s.TaxedOn <= 0 || s.TaxCalls.Count == 0) continue; rounds++; led = s;
                Assert.All(s.TaxCalls, c => { Assert.InRange(c.Paid, 0, c.Asked); if (c.Said == TaxSaid.Refuses) Assert.Equal(0, c.Paid); if (c.Said == TaxSaid.Pays) Assert.Equal(c.Asked, c.Paid); });
            }
        }
        Assert.True(rounds > 3, $"the tax was gathered {rounds} times"); Assert.StartsWith(led!.Name, r.RuleOf(led.Id));
    }

    [Fact]
    public void APlayedPersonLeadsWhereMostFollowThemAndLosesThemByAskingTooMuch()
    {
        var r = Grown(); var me = r.SettleAsChild()!; int i = me.Soul; Assert.Null(r.LedBy(me)); var home = r.Places[r.Families[r.Souls[i].Family].Place];
        int head = r.Souls.First(p => r.CanAskToFollow(me, p.Id)).Id; Assert.Contains(r.Souls[head].Name, r.AskToFollow(me, head)); Assert.False(r.CanOrder(me, head)); Assert.Equal("They do not take that from you.", r.OrderTax(me, head, false, 5));
        r.Acclaim(me); Assert.Same(home, r.LedBy(me)); Assert.Equal(i, home.Leader); Assert.Equal(0, home.HouseTax); int other = home.Families.Select(f => r.Head(r.Families[f])!.Id).First(p => p != i);
        for (int k = 0; k < 12; k++) r.OrderTax(me, other, false, 5); Assert.Equal(0.6, home.HouseTax, 3); r.OrderTax(me, other, true, -100); Assert.Equal(0, home.SaleTax);
        r.RunDays(40); Assert.NotEqual(i, home.Leader); Assert.Equal(r.CoinsBrought, r.CountCoins());
        r.Acclaim(me); r.StandDown(me); Assert.Null(r.LedBy(me));
    }
}
