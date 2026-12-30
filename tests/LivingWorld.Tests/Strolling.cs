using LivingWorld.Sim;
using Xunit;
using Xunit.Abstractions;

public class Strolling(ITestOutputHelper say)
{
    /// <summary>Of the time people of the land are seen on the move, nearly all is at a walk, and they still get to their work.</summary>
    [Fact]
    public void People_mostly_walk()
    {
        (double Fast, int Works) Day(double seconds)
        {
            var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })) { HourSeconds = seconds }; frames.Skip(24 * (World.DaysPerYear * 3 + 20) + 5); double all = 0, fast = 0; int works = 0;
            for (int h = 5; h < 21; h++)
            {
                var f = frames.Next();
                for (int i = 0; i < f.Count; i++) { var w = f.Walkers[i]; if (w.WorksAt(0.9)) works++; if (w.Path == null || w.Look is Look.Carter || w.Coach > 0) continue; double t = (w.Metres1 - w.Metres0) / Math.Max(1, w.Speed); all += t; if (w.Speed / 600 > 3) fast += t; }
            }
            return (fast / all, works);
        }
        var now = Day(600); var was = Day(0); say.WriteLine($"now {now.Fast:P0} fast, {now.Works} hours at work; at the old pace {was.Fast:P0}, {was.Works}");
        Assert.True(now.Fast < 0.1, $"{now.Fast:P0} at a run"); Assert.True(now.Works > was.Works * 0.85, $"{now.Works} of {was.Works} hours at work");
    }

    [Fact]
    public void Running_runs_out_and_comes_back()
    {
        var wind = new Wind(); int ran = 0; while (wind.Runs(true, 0.1) && ran < 1000) ran++; Assert.InRange(ran / 10.0, Wind.Lasts - 1, Wind.Lasts + 1); Assert.True(wind.Spent);
        for (int i = 0; i < 40; i++) Assert.False(wind.Runs(true, 0.1)); for (int i = 0; i < 15; i++) wind.Runs(false, 0.1); Assert.False(wind.Spent); Assert.True(wind.Runs(true, 0.1));
        // Hard work wears them out too, and out of breath they get it back though the work goes on waiting.
        var worker = new Wind(); int worked = 0; while (!worker.Spent && worked < 1000) { worker.Runs(false, 0.1, effort: 1 / 40.0); worked++; } Assert.InRange(worked, 395, 405); for (int i = 0; i < 55; i++) worker.Runs(false, 0.1, effort: 1 / 40.0); Assert.False(worker.Spent);
    }
}
