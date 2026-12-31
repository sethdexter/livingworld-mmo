using LivingWorld.Sim;
namespace LivingWorld.Tests;

public class RealTools
{
    [Fact]
    public void ToolsAreMadeAndBoughtAndHousesGetIronAndLocks()
    {
        var r = new Realm(new RealmOptions { Seed = 1 }); var made = new double[Callings.Wares]; for (int d = 0; d < 3 * World.DaysPerYear; d++) { r.StepDay(); foreach (var m in r.Markets) for (int w = 0; w < made.Length; w++) made[w] += m.Made[w]; }
        Assert.True(made[(int)Ware.Iron] > 0); Assert.True(Callings.Crafted.Count(c => Callings.Tool(c.What) && made[(int)c.What] > 0) > 5, "hardly any kind of tool was made"); Assert.True(made[(int)Ware.Lock] > 0);
        Assert.Contains(r.Houses, h => h.Iron > 0); Assert.Contains(r.Houses, h => h.Locked);
        // Whoever works at a trade mostly has its tools.
        var trades = r.Families.Where(f => !f.Gone).SelectMany(f => f.Members.Select(i => r.Souls[i].Calling).Distinct().Where(j => Callings.ToolsOf(j).Length > 0).Select(j => f.Stock[(int)Callings.ToolsOf(j)[0]] > 0)).ToList(); Assert.True(trades.Count(t => t) > trades.Count * 0.6, $"{trades.Count(t => t)} of {trades.Count}");
    }

    [Fact]
    public void EveryTradeHasAToolThatSomebodyMakes()
    {
        foreach (var c in Callings.All) foreach (var t in Callings.ToolsOf(c.Job)) Assert.NotNull(Callings.Making(t));
        foreach (var c in Callings.Crafted) Assert.Equal(Callings.Tool(c.What), c.What != Ware.Lock);
        Assert.Contains(Realm.Handworks, h => h.Gives == Ware.Lock); Assert.Contains(Realm.Handworks, h => h.Gives == Ware.Pan); Assert.True(Realm.Handworks.Length < 255); Assert.True(Callings.Wares <= (int)Bags.As(Arm.None), "goods have run into the numbers of weapons");
    }
}
