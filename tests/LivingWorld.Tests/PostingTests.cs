using LivingWorld.Sim;
using Xunit;

public class PostingTests
{
    [Fact]
    public void WhatIsAskedForIsPaidInGoodsAndNothingIsMadeOrLost()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); r.RunDays(4 * World.DaysPerYear);
        var goods = r.Places.Where(p => p.Living).SelectMany(p => r.Board(p.Id)).Where(j => j.Measure > 0).ToList(); Assert.NotEmpty(goods);
        var who = r.Settle(); var j = goods.First(x => x.Target < 0 && r.WhyNot(who, x, true) == null); var f = r.Families[j.Client];
        float had = f.Stock[(int)j.Wages]; long coins = f.Coins;
        var t = r.TakeJob(who, j)!; Assert.Equal(coins, f.Coins); Assert.Equal(had - j.Measure, f.Stock[(int)j.Wages], 3);
        r.GiveUp(t); Assert.Equal(had, f.Stock[(int)j.Wages], 3);

        // Once they have it some other way the job is called off; and what has just been bought off them is not asked for.
        who = r.Settle(); var again = r.TakeJob(who, j)!; f.Stock[(int)j.What] += j.Count; r.Work(again, j.At); Assert.NotEqual(JobState.Open, again.State); Assert.Equal(had, f.Stock[(int)j.Wages], 3);
        var buyer = r.Settle(100000); var (house, b) = r.Families.Where(x => !x.Gone).SelectMany(x => r.Dealing(buyer, x.Id).Where(y => y.Sells).Select(y => (x, y))).First();
        Assert.True(r.BuyFrom(buyer, house.Id, b.What, b.Count).Count > 0); Assert.DoesNotContain(r.Board(house.Place), x => x.Kind == TaskKind.Bring && x.Client == house.Id && x.What == b.What);

        var s = r.Places.First(p => p.Living); var asker = r.Settle(); var other = r.Settle(); var at = s.Centre;
        Assert.Equal(20, asker.Take(Ware.Log, 20)); r.Post(asker, at, Ware.Herb, 2, Ware.Log, 10); var p = Assert.Single(r.Postings); Assert.Equal(10, asker.Has(Ware.Log));
        other.Take(Ware.Herb, 2); r.Supply(other, at, p.Id); Assert.True(p.Met); Assert.Equal(10, other.Has(Ware.Log)); Assert.Equal(0, other.Has(Ware.Herb));
        r.Collect(asker, at, p.Id); Assert.Equal(2, asker.Has(Ware.Herb)); Assert.Empty(r.Postings);
        r.Post(asker, at, Ware.Herb, 2, Ware.Log, 10); p = Assert.Single(r.Postings); asker.Take(Ware.Herb, 2); Assert.Equal("That has been seen to.", r.Supply(other, at, p.Id)); Assert.True(p.Off); r.Collect(asker, at, p.Id); Assert.Equal(10, asker.Has(Ware.Log));
    }
}
