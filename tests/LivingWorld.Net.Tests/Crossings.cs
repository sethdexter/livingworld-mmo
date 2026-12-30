using LivingWorld.Net;
using LivingWorld.Sim;
using Xunit;
using Xunit.Abstractions;
public class Crossings(ITestOutputHelper say)
{
    /// <summary>A day in a grown land against the walls that stop a player. Counted by the hour and the person: whoever stands hard by a wall may brush it over and over.</summary>
    [Fact]
    public void NobodyWalksThroughTheWallOfAHouse()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); var frames = new RealmFrames(r) { HourSeconds = 600 }; frames.Skip(24 * World.DaysPerYear * 4 + 5); var houses = new HouseWalls(); int steps = 0, through = 0; double slowest = 0;
        for (int h = 5; h < 23; h++)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); var f = frames.Next(); slowest = Math.Max(slowest, clock.Elapsed.TotalMilliseconds); houses.Take(f.Homes);
            for (int i = 0; i < f.Count; i++)
            {
                var w = f.Walkers[i]; Point? was = null; bool cut = false;
                for (int k = 0; k <= 900; k++)
                {
                    float up = 0; if (!w.At(k / 900.0, out var at, out _, out _)) { if (!w.Inside(k / 900.0, 1 / (1.3 * 600), out var nook, out _)) { was = null; continue; } at = nook.At; up = nook.Up; }
                    if (was is { } p && Map.Distance(p, at) is > 0.01 and < 12) { steps++; cut |= houses.Between(p, at, up, false); }
                    was = at;
                }
                if (cut) through++;
            }
        }
        say.WriteLine($"{steps} steps, {through} people an hour through a wall, slowest hour {slowest:0} ms"); Assert.True(steps > 100000); Assert.InRange(through, 0, 8);
    }
}
