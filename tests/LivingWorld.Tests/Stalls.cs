using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Where the stalls of a market stand: together, in rows and clusters, and mostly where they stood the day before.</summary>
public class Stalls
{
    [Fact]
    public void StallsGatherInRowsAndKeepTheirPlaces()
    {
        var r = new Realm(new RealmOptions { Seed = 2 }); r.RunDays(6 * World.DaysPerYear); var frames = new RealmFrames(r);
        int stalls = 0, beside = 0, came = 0, same = 0, inRows = 0; var was = new Dictionary<(int Place, int Family), Point>();
        for (int h = 0; h < 24 * 14; h++)
        {
            var f = frames.Next(); if (f.Hour != 11) continue; var now = new Dictionary<(int, int), Point>();
            foreach (var m in r.Markets)
            {
                var s = r.Places[m.Seat]; var here = f.Counters.Where(c => Map.Distance(c.At, s.Centre) < 120).ToList();
                foreach (var c in here)
                {
                    now[(s.Id, c.Family)] = c.At;
                    // On open ground, clear of the well, and never on top of one another.
                    Assert.False(s.Streets.OnPlot(c.At, 1)); Assert.False(r.Land.Wet(c.At)); Assert.True(Map.Distance(c.At, s.Centre) >= 4);
                    foreach (var o in here) if (o.Family != c.Family) Assert.True(Map.Distance(o.At, c.At) >= 2.4, $"two stalls {Map.Distance(o.At, c.At):0.00} m apart at {s.Name}");
                    if (here.Count < 4) continue; stalls++;
                    // Next to another or one place along, behind one, or facing one across the way.
                    if (here.Any(o => o.Family != c.Family && Map.Distance(o.At, c.At) is var d && (d < 2 * RealmFrames.StallApart + 0.6 || d < RealmFrames.StallAcross + 0.8 && Math.Cos(o.Facing - c.Facing) < -0.7))) beside++;
                    // Side by side with one that looks the same way: a row.
                    if (here.Any(o => o.Family != c.Family && Map.Distance(o.At, c.At) < RealmFrames.StallApart + 0.6 && Math.Cos(o.Facing - c.Facing) > 0.9)) inRows++;
                }
            }
            foreach (var (k, p) in now) if (was.TryGetValue(k, out var q)) { came++; if (Map.Distance(p, q) < 0.01) same++; }
            was = now;
        }
        Assert.True(stalls > 100, $"only {stalls} stalls seen");
        Assert.True(beside >= 0.85 * stalls, $"{beside} of {stalls} stalls stand with another");
        Assert.True(inRows >= 0.5 * stalls, $"{inRows} of {stalls} stalls stand in a row");
        Assert.True(came > 50 && same >= 0.7 * came, $"{same} of {came} are where they were the day before");
    }
}
