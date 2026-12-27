using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

public class Animals
{
    [Fact]
    public void EveryAnimalIsOneAnimalAndLasts()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); r.RunDays(3 * World.DaysPerYear);
        var fams = r.Families.Where(f => !f.Gone).ToList(); var all = fams.SelectMany(f => f.Animals).ToList(); Assert.True(all.Count > 20);
        // As many as each household's herd, stall, yoke and stable come to, and no animal twice.
        foreach (var f in fams) Assert.Equal((int)f.Herd + (int)f.Stock[(int)Ware.Beast] + f.Oxen + f.Horses + f.Foals.Count, f.Animals.Count);
        Assert.Equal(all.Count, all.Select(a => a.Id).Distinct().Count()); Assert.Equal(fams.Sum(f => f.Oxen), all.Count(a => a.Yoked));
        Assert.Contains(all, a => a.Dam >= 0 && a.Bred >= 0);      // some were born here, to a dam somebody can name
        // Half a year on, most of them are still the same animals, with the coats they had.
        var were = all.ToDictionary(a => a.Id, a => a.Marks); r.RunDays(World.DaysPerYear / 2); var now = r.Families.Where(f => !f.Gone).SelectMany(f => f.Animals).ToList();
        Assert.True(now.Count(a => were.TryGetValue(a.Id, out uint marks) && marks == a.Marks) > were.Count / 2);
    }
}
