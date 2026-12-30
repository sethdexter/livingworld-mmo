using LivingWorld.Sim;
using Xunit;

/// <summary>Eating when one likes, and meals shared: the food is real, and goes from the one to the other.</summary>
public class Meals
{
    static Realm Land() { var r = new Realm(new RealmOptions { Seed = 1, Trolls = false }); r.RunDays(World.DaysPerYear); return r; }

    [Fact]
    public void AnybodyEatsWhenTheyLikeAndIsNoLongerHungry()
    {
        var r = Land(); var who = r.Settle(0); for (int d = 0; d < 20 && who.DaysHungry < 2; d++) r.StepDay(); Assert.True(who.DaysHungry > 0);
        who.Take(Ware.Bread, 6); who.Take(Ware.Flour, 1); r.Eat(who, Ware.Flour); Assert.Equal(1, who.Has(Ware.Flour)); Assert.True(who.DaysHungry > 0);
        r.Eat(who, Ware.Bread); Assert.Equal(0, who.DaysHungry); Assert.Equal(5, who.Has(Ware.Bread));
        r.Eat(who, Ware.Bread); Assert.Contains("full", r.Eat(who, Ware.Bread)); Assert.Contains("no more good", r.Eat(who, Ware.Bread)); Assert.Equal(2, who.Has(Ware.Bread));
        who.Spend(Ware.Bread, who.Has(Ware.Bread)); r.RunDays(3); Assert.Equal(0, who.DaysHungry); r.StepDay(); Assert.Equal(1, who.DaysHungry);       // what they ate lasts them three days
    }

    [Fact]
    public void AMealGoesRoundOneEachAndAVillagersShareSparesTheirLarder()
    {
        var r = Land(); var host = r.Settle(0); var guest = r.Settle(0); var f = r.Families.First(f => !f.Gone && f.Members.Count > 0 && !r.Shuns(f, host)); int soul = f.Members[0]; float had = f.Stock[(int)Ware.Cheese];
        host.Take(Ware.Cheese, 1); var alone = r.ShareMeal(host, Ware.Cheese, new[] { guest }, Array.Empty<int>()); Assert.Empty(alone.Players); Assert.Equal(1, host.Has(Ware.Cheese));
        host.Take(Ware.Cheese, 4); var none = r.ShareMeal(host, Ware.Cheese, new[] { host }, Array.Empty<int>()); Assert.Empty(none.Players); Assert.Equal(5, host.Has(Ware.Cheese));
        var (_, players, folk) = r.ShareMeal(host, Ware.Cheese, new[] { guest }, new[] { soul }); Assert.Equal(guest, Assert.Single(players)); Assert.Equal(soul, Assert.Single(folk));
        Assert.Equal(2, host.Has(Ware.Cheese)); Assert.Equal(1, guest.Mouthfuls); Assert.Equal(1, host.Mouthfuls); Assert.Equal(had + 1, f.Stock[(int)Ware.Cheese], 3);
        Assert.Empty(r.ShareMeal(host, Ware.Cheese, Array.Empty<Settler>(), new[] { soul }).Folk);       // one share a day
    }

    [Fact]
    public void AVillagerGivesAShareOutOfTheirOwnLarderOnceADay()
    {
        var r = Land(); var guest = r.Settle(0); var f = r.Families.First(f => !f.Gone && f.Members.Count > 0 && r.WhyNoPlace(guest, f.Members[0]) == null);
        double had = f.Stock.Take((int)Ware.Cheese + 1).Sum(); r.EatWith(guest, f.Members[0]); Assert.Equal(1, guest.Mouthfuls); Assert.Equal(had - 1, f.Stock.Take((int)Ware.Cheese + 1).Sum(), 2);
        Assert.NotNull(r.WhyNoPlace(guest, f.Members[0])); Assert.NotNull(r.WhyNoPlace(r.Settle(0), f.Members[0])); r.StepDay(); Assert.True(r.WhyNoPlace(guest, f.Members[0]) != "You have been a guest at a meal today.");
    }
}
