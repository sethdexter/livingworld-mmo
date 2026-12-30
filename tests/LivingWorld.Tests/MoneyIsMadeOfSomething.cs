using LivingWorld.Sim;
using Xunit;
using Xunit.Abstractions;

namespace LivingWorld.Tests;

public class MoneyIsMadeOfSomething
{
    readonly ITestOutputHelper _out; public MoneyIsMadeOfSomething(ITestOutputHelper o) => _out = o;
    [Fact]
    public void GoodsBeforeAMintAndCoinAfterIt()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); r.RunDays(20); Assert.All(r.Markets, m => Assert.False(m.InCoin)); Assert.Equal(r.CoinsBrought, r.CountCoins());
        for (int y = 0; y < 7; y++)
        {
            r.RunDays(World.DaysPerYear); Assert.Equal(r.CoinsBrought, r.CountCoins());
            _out.WriteLine($"{y + 1}: {r.People} people, {r.CountCoins():N0} in all; " + string.Join("; ", r.Markets.Where(m => m.Pool.Count > 0).Select(m => $"{r.Places[m.Seat].Name} goods {m.Pool.Where(l => l.Goods).Sum(l => l.Count):N0} silver {m.Pool.Where(l => l.Of == Money.Silver).Sum(l => l.Count):N0} coin {m.Pool.Where(l => l.Coin).Sum(l => l.Count):N0}{(m.InCoin ? " IN COIN" : "")}")) + " | " + string.Join("; ", r.Mints.Select(x => $"{x.Name} {x.Standard:0.00} struck {x.Struck:N0}{(x.Shut ? " shut" : "")}")));
        }
        Assert.NotEmpty(r.Mints); Assert.Contains(r.Markets, m => m.InCoin);
    }
}
