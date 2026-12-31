using LivingWorld.Net;
using LivingWorld.Sim;
namespace LivingWorld.Net.Tests;

public class Ice
{
    [Fact]
    public void AHardWinterBearsOnARiverAndNeverOnTheSea()
    {
        var iced = Enumerable.Range(0, 100).Where(y => Sky.Iced(3, y * World.DaysPerYear + 100)).ToArray(); Assert.InRange(iced.Length, 20, 50);
        int hard = iced[0] * World.DaysPerYear; Assert.False(Sky.Iced(3, hard + 94)); Assert.True(Sky.Iced(3, hard + World.DaysPerYear - 1)); Assert.False(Sky.Iced(3, hard + World.DaysPerYear));
        var r = new Realm(new RealmOptions { Seed = 3, Wolves = false, Trolls = false }); var f = new RealmFrames(r).Next();
        Point Some(Terrain k) => Land.Middle(Array.IndexOf(r.Land.Kind, k)); Point river = Some(Terrain.River), sea = Some(Terrain.Sea);
        Assert.True(Protocol.Deep(r.Land, f, river));
        while (!Sky.Iced(3, r.Day)) r.StepDay();
        f = new RealmFrames(r).Next(); Assert.False(Protocol.Deep(r.Land, f, river)); Assert.True(Protocol.Deep(r.Land, f, sea)); Assert.True(r.Over.Iced);
        while (Sky.Iced(3, r.Day)) r.StepDay();
        f = new RealmFrames(r).Next(); Assert.True(Protocol.Deep(r.Land, f, river)); Assert.False(r.Over.Iced);
    }
}
