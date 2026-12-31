using LivingWorld.Sim;
using Xunit.Abstractions;

public class Browsing(ITestOutputHelper say)
{
    /// <summary>In the daytime, villagers who keep no stall are to be seen stopped before them.</summary>
    [Theory, InlineData(1), InlineData(3), InlineData(5)]
    public void Villagers_stop_at_the_stalls_by_day(int seed)
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = seed, Trolls = false })) { HourSeconds = 600 }; frames.Skip(24 * (World.DaysPerYear * 4 + 20));
        const int Days = 10; var seen = new double[24]; var who = new HashSet<(int Day, int Id)>(); var keeps = new HashSet<int>();
        for (int h = 0; h < 24 * Days; h++)
        {
            var f = frames.Next(); Point Front(Counter c) => new(c.At.X + 2.2 * Math.Cos(c.Facing), c.At.Y + 2.2 * Math.Sin(c.Facing));
            for (int i = 0; i < f.Count; i++)
                for (int s = 0; s < 60; s++)
                {
                    var w = f.Walkers[i]; if (!w.At(s / 60.0, out var at, out _, out bool moving) || moving) continue;
                    if (f.Counters.Any(c => Map.Distance(c.At, at) < 1.6)) continue;
                    if (f.Counters.Any(c => Map.Distance(Front(c), at) < 1.4)) { seen[h % 24] += 1 / 60.0; who.Add((h / 24, w.Id)); }
                }
        }
        say.WriteLine($"seed {seed}, people {frames.Realm.People}: {who.Count / (double)Days:0.0} different people a day; before the stalls at any moment " + string.Join(", ", Enumerable.Range(8, 8).Select(h => $"{h}h {seen[h] / Days:0.0}")));
        Assert.True((seen[12] + seen[13]) / Days / 2 > 1.5);
    }
}
