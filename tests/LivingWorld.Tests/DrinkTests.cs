using LivingWorld.Sim;
namespace LivingWorld.Tests;

public class Drink
{
    [Fact]
    public void SomeBecomeDrunkardsAndSomeSleepRoughButMostDoNot()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); int rough = 0, drunk = 0;
        for (int y = 0; y < 10; y++)
        {
            r.RunDays(World.DaysPerYear);
            var grown = r.Souls.Where(p => p.Alive && p.Clan < 0 && p.Years(r.Day) >= World.OfAge).ToList();
            drunk = Math.Max(drunk, grown.Count(p => p.Habit >= Realm.Drunkard)); rough = Math.Max(rough, grown.Count(p => p.Rough));
            Console.WriteLine($"year {y + 1}: {r.Families.Count(f => !f.Gone && f.CheeredOn >= r.Day - 1)} households drank, maxhabit {grown.Max(p => p.Habit)}, {grown.Count} grown, {grown.Count(p => p.Habit >= Realm.Hooked)} hooked, {grown.Count(p => p.Habit >= Realm.Drunkard)} drunkards, {grown.Count(p => p.Rough)} rough");
            Assert.All(grown, p => Assert.InRange(p.Habit, 0f, 1f));
            Assert.True(grown.Count(p => p.Habit >= Realm.Drunkard) < grown.Count / 4);
        }
        Assert.True(drunk > 0, "nobody ever took to drink"); Assert.True(rough > 0, "nobody was ever put out of doors");
    }
}
