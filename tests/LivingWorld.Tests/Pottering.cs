using LivingWorld.Sim;
using Xunit.Abstractions;

public class Pottering(ITestOutputHelper say)
{
    /// <summary>Children run about and workers go to and fro, nobody jumps or walks through a house, and everybody is back in their place when their next errand begins.</summary>
    [Fact]
    public void Nobody_stands_like_a_post_and_nobody_jumps()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })) { HourSeconds = 600 }; frames.Skip(24 * (World.DaysPerYear * 3 + 20) + 9); var r = frames.Realm;
        int plays = 0, runs = 0, works = 0, strolls = 0, pranks = 0, walls = 0, asked = 0, stops = 0, talks = 0, reaches = 0, inside = 0, crosses = 0; double hops = 0; double worst = 0; var last = new Dictionary<int, Point>(); double slowest = 0;
        for (int h = 0; h < 6; h++)
        {
            var t0 = System.Diagnostics.Stopwatch.StartNew(); var f = frames.Next(); slowest = Math.Max(slowest, t0.Elapsed.TotalMilliseconds); pranks += f.Pranks.Length; Assert.All(f.Pranks, p => Assert.True(r.Souls[p.Child].Years(r.Day) is >= 5 and < 14));
            for (int i = 0; i < f.Count; i++)
            {
                var w = f.Walkers[i];
                // Under a roof: from one thing to the next with time enough to walk there, and in their own place again when the hour is out.
                if (w.Nooks is { } nooks && r.Souls[w.Id].Clan < 0)
                {
                    for (int k = 1; k < nooks.Count; k++) if (w.Path == null) hops = Math.Max(hops, Map.Distance(nooks[k - 1].At, nooks[k].At) / 1.3 - ((k + 1 < nooks.Count ? nooks[k + 1].From : 1) - nooks[k].From) * 600);
                    if (nooks[0].Works && w.Path == null) for (int s = 0; s < 600; s++) { if (!w.Inside(s / 600.0, 1 / (1.3 * 600), out var at, out bool moving)) continue; inside++; if (moving) crosses++; else if (at.Pose == Pose.Reaches) reaches++; else if (at.Pose is Pose.Talks or Pose.Serves) talks++; }
                }
                if (w.Rounds == null) { last.Remove(w.Id); if (w.At(1, out var end, out _, out _)) last[w.Id] = end; continue; }
                var streets = r.Places[r.Families[r.Souls[w.Id].Family].Place].Streets; Point? was = last.TryGetValue(w.Id, out var l) ? l : null;
                for (int s = 0; s <= 600; s++)
                {
                    double t = s / 600.0; if (!w.At(t, out var at, out _, out bool moving)) { was = null; continue; }
                    if (was is { } q) worst = Math.Max(worst, Map.Distance(q, at)); was = at; if (w.RoundAt(t) is not { } on) continue;
                    if (moving && !streets.Open(at)) walls++;
                    if (w.Look == Look.Child && w.PoseAt(t) == Pose.Plays) { plays++; if (on.Going is Going.Runs or Going.Creeps) runs++; } else if (w.WorksAt(t)) { works++; if (moving) strolls++; }
                }
                if (was is { } done) last[w.Id] = done; else last.Remove(w.Id);
                // Whoever is stepped up to stops, and gets back without a jump.
                if (w.RoundAt(0.4) == null) continue; w.At(0.4, out var stood, out _, out _); w.Waits(0.4, 0.02, 1 / (1.4 * 600)); w.At(0.415, out var still, out _, out _); asked++; if (Map.Distance(stood, still) < 0.01) stops++; var before = stood;
                for (double t = 0.4; t <= 1; t += 1 / 600.0) { if (!w.At(t, out var at, out _, out _)) break; Assert.True(Map.Distance(before, at) < 9, $"{w.Id} jumps {Map.Distance(before, at):0.0} m at {t:0.000}"); before = at; }
            }
        }
        say.WriteLine($"children playing run {100.0 * runs / plays:0}% of the time, workers go to and fro {100.0 * strolls / works:0}%, {pranks} pranks, at most {worst:0.0} m in a second, {walls} steps in walls, slowest hour {slowest:0} ms for {r.People}; {stops} of {asked} stop when stepped up to; at work indoors {100.0 * crosses / inside:0}% walking, {100.0 * reaches / inside:0}% at a chest or barrel, {100.0 * talks / inside:0}% with somebody, latest {hops:0.0} s");
        Assert.True(runs > 0.3 * plays && strolls > 0.08 * works && pranks > 0); Assert.True(worst < 9); Assert.True(stops > 0.6 * asked); Assert.True(crosses > 0.05 * inside && reaches > 0.05 * inside && hops < 0.5); Assert.True(walls < 0.02 * (runs + strolls));
    }
}
