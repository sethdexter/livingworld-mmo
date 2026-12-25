using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A village gives its own part of a fine to whoever brings in somebody it is looking for.</summary>
public class Bounty
{
    static readonly List<int> Nobody = new();
    static (Realm R, Settlement Village, Point At, int Saw) Land()
    {
        var r = new Realm(new RealmOptions { Seed = 1 }); r.RunDays(2); var village = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First();
        var family = r.Families[village.Families.First(i => !r.Families[i].Gone)]; return (r, village, village.Centre, Enumerable.Range(0, r.Souls.Count).First(i => r.Souls[i].Alive && r.Souls[i].Family == family.Id));
    }

    [Fact]
    public void WhoeverBringsInSomebodyAVillageLooksForHasTheVillagesPartOfTheFine()
    {
        var (r, village, at, saw) = Land(); var harmed = r.Settle(1000); var robber = r.Settle(1000); var hunter = r.Settle(100); foreach (var who in new[] { harmed, robber, hunter }) r.Drink(who, at);
        // Nobody is looked for: nothing to hear at the well, and nobody to bring in.
        Assert.Empty(r.WantedIn(village.Id)); Assert.Equal(0, r.PriceOn(robber, village.Id)); Assert.Contains("not looking", r.WhyNotBringIn(hunter, robber, village.Id));
        // Robbed of 200 to their face, and the village told: 300 and twice the loss are held against the robber. 200 of that go back to the one robbed; the other 500 are the village's, and that is the price.
        r.Wronged(CrimeKind.Robbery, robber, harmed, at, 200, Nobody); r.TellOf(harmed, at); Assert.Equal(700, r.FineOn(robber, village.Id));
        var wanted = Assert.Single(r.WantedIn(village.Id)); Assert.Same(robber, wanted.Who); Assert.Equal(500, wanted.Price); Assert.Equal("robbery", wanted.For); Assert.Equal(500, r.PriceOn(robber, village.Id));
        Assert.Empty(r.WantedIn(r.Places.First(p => p.Living && p != village).Id));
        // Not while they can walk away; and it takes blows, which a villager sees.
        Assert.Contains("on their feet", r.WhyNotBringIn(hunter, robber, village.Id)); Assert.Equal((0L, 0L), (r.BringIn(hunter, robber, village.Id).Paid, hunter.Coins - 100));
        r.Wronged(CrimeKind.Blows, hunter, robber, at, 0, new List<int> { saw }); r.Hurt(robber, 100); Assert.True(robber.Health <= 0); Assert.Single(r.WrongsDoneTo(robber));
        // Not from across the village, and not out in the wilds where there is nobody to take them.
        r.Drink(hunter, new Point(at.X + 30, at.Y)); Assert.Contains("Stand by them", r.WhyNotBringIn(hunter, robber, village.Id));
        var wilds = new Point(at.X + 50_000, at.Y); r.Drink(hunter, wilds); r.Drink(robber, wilds); Assert.Contains("Bring them to", r.WhyNotBringIn(hunter, robber, village.Id)); r.Drink(hunter, at); r.Drink(robber, at);
        // Brought in: the robber pays the 700, the one robbed has the 200 back, and the village's 500 go to whoever brought them in. No coin is made or lost.
        long all = r.CountCoins(); Assert.Null(r.WhyNotBringIn(hunter, robber, village.Id)); var got = r.BringIn(hunter, robber, village.Id);
        Assert.Equal((700L, 500L, 0), (got.Paid, got.Yours, got.Days)); Assert.Contains("500", got.Say); Assert.Equal(600, hunter.Coins); Assert.Equal(300, robber.Coins); Assert.Equal(1200, harmed.Coins); Assert.Equal(all, r.CountCoins());
        // It is settled, and the blows it took are held against nobody.
        Assert.Empty(r.WantedIn(village.Id)); Assert.False(r.LookedFor(robber, village.Id)); Assert.Empty(r.WrongsDoneTo(robber)); Assert.Equal(0, r.FineOn(hunter, village.Id)); Assert.Equal(1, r.BroughtIn);
        Assert.Contains("not looking", r.BringIn(hunter, robber, village.Id).Say); Assert.Equal(600, hunter.Coins);
    }

    [Fact]
    public void ABeggarIsWorthNothingAndSomebodyWantedThemselvesBringsNobodyIn()
    {
        var (r, village, at, saw) = Land(); var harmed = r.Settle(1000); var robber = r.Settle(150); var hunter = r.Settle(100); var other = r.Settle(100); foreach (var who in new[] { harmed, robber, hunter, other }) r.Drink(who, at);
        r.Wronged(CrimeKind.Robbery, robber, harmed, at, 200, Nobody); r.TellOf(harmed, at); Assert.Equal(500, r.PriceOn(robber, village.Id)); r.Hurt(robber, 100);
        // Whoever the village is looking for themselves is not heard.
        r.Wronged(CrimeKind.Theft, other, harmed, at, 10, Nobody); r.TellOf(harmed, at); Assert.Contains("wanted here yourself", r.WhyNotBringIn(other, robber, village.Id));
        // The price is what the village would have had. A robber with 150 coins pays those, they go to the one robbed, and the rest is worked off: nothing for whoever brought them in.
        long all = r.CountCoins(); var got = r.BringIn(hunter, robber, village.Id); Assert.Equal((150L, 0L, 2), (got.Paid, got.Yours, got.Days)); Assert.Contains("nothing in it for you", got.Say);
        Assert.Equal(100, hunter.Coins); Assert.Equal(0, robber.Coins); Assert.Equal(1150, harmed.Coins); Assert.Equal(all, r.CountCoins()); Assert.False(r.LookedFor(robber, village.Id));
        // Striking somebody down whom no village is looking for stays what it was.
        var bystander = r.Settle(500); r.Drink(bystander, at); r.Wronged(CrimeKind.Killing, hunter, bystander, at, 0, new List<int> { saw }); r.Hurt(bystander, 100);
        Assert.Contains("not looking", r.BringIn(hunter, bystander, village.Id).Say); Assert.Single(r.WrongsDoneTo(bystander));
    }
}
