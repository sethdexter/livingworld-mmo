using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

public class HaulOrderTests
{
    [Fact]
    public void PostPartialDropAndCancelRefundsEscrow()
    {
        var realm = new Realm(new RealmOptions { Seed = 42 });
        var poster = realm.Settle(100);
        var carrier = realm.Settle(0);
        carrier.Take(Ware.Stone, 3);

        var order = realm.PostHaul(poster, 0, new Point(10, 10), Ware.Stone, 8, 10);
        Assert.NotNull(order);
        Assert.Equal(20, poster.Coins);

        int delivered = realm.DropHaul(carrier, order!.Id);
        Assert.Equal(3, delivered);
        Assert.Equal(30, carrier.Coins);
        Assert.Equal(5, order.Needed);

        Assert.True(realm.CancelHaul(poster, order.Id));
        Assert.Equal(70, poster.Coins);
        Assert.Empty(realm.Hauls);
    }
}
