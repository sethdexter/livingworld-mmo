using LivingWorld.Sim;
using Xunit;
using Xunit.Abstractions;

public class CallsSeen(ITestOutputHelper o)
{
    /// <summary>What one household settles with another by the day is walked: the caller is out at the other's door, saying why.</summary>
    [Fact]
    public void Whoever_has_a_reason_to_call_is_seen_on_the_way()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3 })) { HourSeconds = 600 }; frames.Skip(24 * World.DaysPerYear * 4); var r = frames.Realm;
        var kinds = new SortedDictionary<string, int>(); var seen = new HashSet<(int, int)>(); int made = 0, out_ = 0; var due = new List<Call>();
        for (int h = 0; h < 24 * 60; h++)
        {
            var f = frames.Next(); if (f.Hour == 0) { made += due.Count; due = r.Calls.ToList(); foreach (var g in due.GroupBy(c => c.Says.Split(" ").Take(3).Aggregate((a, b) => a + " " + b))) o.WriteLine($"called: made {g.Key} {g.Count()}"); }
            for (int i = 0; i < f.Count; i++)
            {
                var w = f.Walkers[i];
                foreach (var c in due) if (c.Who == w.Id && !seen.Contains((c.Who, c.GetHashCode())) && Enumerable.Range(0, 20).Any(q => w.At(q / 20.0, out var at, out _, out _) && Map.Distance(at, c.At) < 4)) { seen.Add((c.Who, c.GetHashCode())); out_++; var k = c.Says.StartsWith("Goes to ask") && c.Says.EndsWith("help") ? "Goes to ask for help" : c.Says.Split(" the ")[0].Split(' ') is var s ? string.Join(' ', s.Take(3)) : ""; kinds[k] = kinds.GetValueOrDefault(k) + 1; }
            }
        }
        foreach (var (k, n) in kinds) o.WriteLine($"called: {n,4}  {k}");
        o.WriteLine($"called: {out_} seen of {made}");
        Assert.True(out_ > 30 && kinds.Count >= 3, $"{out_} of {made} seen, {kinds.Count} kinds");
    }
}
