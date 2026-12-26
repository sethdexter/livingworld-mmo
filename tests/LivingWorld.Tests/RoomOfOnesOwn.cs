using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>People who stand out of doors keep ground of their own, whatever brought them to the same spot.</summary>
public class RoomOfOnesOwn
{
    [Theory, InlineData(2, 9), InlineData(3, 6)]
    public void NobodyStandsInsideAnotherPerson(int seed, int years)
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = seed })); frames.Skip(years * World.DaysPerYear * 24);
        int standing = 0, heaped = 0, nowhere = 0;
        for (int h = 0; h < 4 * 24; h++)
        {
            var f = frames.Next(); var still = new List<Point>();
            for (int i = 0; i < f.Count; i++)
            {
                var w = f.Walkers[i]; if (w.HiddenAfter || w.Path != null && w.Stop > 0.97f) continue;
                // Nobody is sent to the middle of the map for want of somewhere to be.
                if (Math.Abs(w.To.X) < 1 && Math.Abs(w.To.Y) < 1) nowhere++;
                still.Add(w.To);
            }
            standing += still.Count;
            var by = still.Select((q, i) => (q, i)).ToLookup(x => ((int)Math.Floor(x.q.X / 2), (int)Math.Floor(x.q.Y / 2)));
            for (int i = 0; i < still.Count; i++)
            {
                int cx = (int)Math.Floor(still[i].X / 2), cy = (int)Math.Floor(still[i].Y / 2);
                for (int x = cx - 1; x <= cx + 1; x++) for (int y = cy - 1; y <= cy + 1; y++) foreach (var (q, j) in by[(x, y)]) if (j > i && Map.Distance(q, still[i]) < 0.45) heaped++;
            }
        }
        Assert.True(standing > 1000, $"only {standing} standings in four days");
        Assert.Equal(0, nowhere);
        Assert.True(heaped == 0, $"{heaped} pairs of people stood within 0.45 m of each other, out of {standing} standings");
    }
}
