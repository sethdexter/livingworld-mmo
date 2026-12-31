using LivingWorld.Sim;
namespace LivingWorld.Tests;

public class Dark
{
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Years(int seed)
    {
        foreach (bool dark in new[] { false, true })
        {
            var r = new Realm(new RealmOptions { Seed = seed, Island = true, Wolves = true, Coaches = true, Dark = dark });
            r.RunDays(3 * World.DaysPerYear);
            Console.WriteLine($"seed {seed} dark {dark}: people {r.People}, deaths {r.Deaths}, raids {r.DarkRaids}, road attacks {r.DarkRoads}, killed by them {r.DarkDeaths}");
            Assert.True(r.People > 16);
            Assert.Equal(dark, r.DarkRaids > 0);
            Assert.Equal(dark, r.DarkRoads > 0);
        }
    }
}
