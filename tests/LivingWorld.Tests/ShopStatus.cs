using LivingWorld.Sim;

public class ShopStatus
{
    [Fact]
    public void PersonalBenchCannotHireUntilShopStatusIsAssignedAndRevokingRefundsTill()
    {
        var r = new Realm(new RealmOptions { Seed = 1 }); r.RunDays(World.DaysPerYear * 2);
        var s = r.Places.First(p => p.Living && p.Works.Count > 0);
        var who = r.Settle(2000);
        var spot = new Point(s.Centre.X + 8, s.Centre.Y + 8);
        for (int i = 0; i < 8 && r.NoShop(who, spot) != null; i++) spot = new(s.Centre.X + 8 + i * 5, s.Centre.Y + 8);
        var bench = r.BeginShop(who, spot, Job.Baker);
        Assert.NotNull(bench);
        Assert.False(bench!.Shop);

        // Personal bench cannot hire.
        Assert.False(r.SeekHand(who, spot, 500));
        Assert.Equal(0, r.FillTill(who, spot, 200));

        // Assigning shop status enables hiring and till; revoking clears Most and refunds Till.
        long before = who.Coins;
        Assert.True(r.SetShop(who, spot, true));
        Assert.True(bench.Shop);
        Assert.Equal(200, r.FillTill(who, spot, 200));
        Assert.True(r.SeekHand(who, spot, 500));
        Assert.Equal(500, bench.Most);

        Assert.True(r.SetShop(who, spot, false));
        Assert.False(bench.Shop);
        Assert.Equal(0, bench.Most);
        Assert.Equal(0, bench.Till);
        Assert.Equal(before, who.Coins);
        Assert.False(r.SeekHand(who, spot, 500));
        Assert.Equal(0, r.FillTill(who, spot, 200));
    }
}
