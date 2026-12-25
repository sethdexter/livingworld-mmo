using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

public class Gates
{
    [Fact]
    public void AGateKeepsItsWayInWhileTheVillageGrowsRoundIt()
    {
        // Every gate of every walled village in two lands, looked at each half year until year twelve: from twelve metres outside it there is a walk on open ground to the middle
        // of the village that is not twice as far as it looks. A gate is put where one can walk on in, and nobody builds across the way in from one or far lengthens it.
        // One gate behind a new row of houses for a few years is within what is asked here; two from the day the wall is drawn, as it used to be, is not.
        var counts = new (int Looks, int Bad, string Worst)[2];
        System.Threading.Tasks.Parallel.For(0, 2, k =>
        {
            var r = new Realm(new RealmOptions { Seed = k == 0 ? 1 : 9 }); r.RunDays(3 * World.DaysPerYear); int looks = 0, bad = 0; string worst = "";
            for (int half = 6; half < 24; half++)
            {
                r.RunDays(World.DaysPerYear / 2);
                foreach (var s in r.Places.Where(s => s.Living && s.Wall != null))
                {
                    Point? middle = null; for (int i = 0; i < 400 && middle == null; i++) { var q = new Point(s.Centre.X + Math.Cos(i * 0.7) * i * 0.05, s.Centre.Y + Math.Sin(i * 0.7) * i * 0.05); if (s.Streets.Open(q)) middle = q; }
                    if (middle == null) continue;
                    foreach (var g in s.Wall!.Gates)
                    {
                        var beyond = new Point(g.At.X + 12 * Math.Cos(g.Facing), g.At.Y + 12 * Math.Sin(g.Facing)); if (!s.Streets.Open(beyond)) continue; looks++;
                        var way = s.Streets.Way(beyond, middle.Value); double walked = 0; bool shut = false;
                        for (int i = 1; i < way.Count && !shut; i++)
                        {
                            foreach (var (a, b) in s.Wall.Runs) if (Crosses(way[i - 1], way[i], a, b)) shut = true;
                            double d = Map.Distance(way[i - 1], way[i]); walked += d; for (double t = 0.5; t < d - 0.5 && !shut; t += 0.5) if (!s.Streets.Open(Map.Between(way[i - 1], way[i], t / d))) shut = true;
                        }
                        if (shut || walked > 2 * Map.Distance(beyond, middle.Value) + 10) { bad++; worst = $"{s.Name} in year {r.Day / World.DaysPerYear}, the gate at {g.At.X:0},{g.At.Y:0}: {(shut ? "no way in" : $"{walked:0} m on foot for {Map.Distance(beyond, middle.Value):0} m")}"; }
                    }
                }
            }
            counts[k] = (looks, bad, worst);
        });
        int all = counts.Sum(c => c.Looks), wrong = counts.Sum(c => c.Bad);
        Assert.True(all >= 150, $"only {all} looks at gates in the two lands");
        Assert.True(wrong * 100 <= all * 3, $"{wrong} of {all} looks at a gate found no fair way in; the last: {string.Join("; ", counts.Select(c => c.Worst).Where(w => w != ""))}");
        static bool Crosses(Point a, Point b, Point c, Point d) { double S(Point p, Point q, Point r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X); return S(a, b, c) * S(a, b, d) < -1e-9 && S(c, d, a) * S(c, d, b) < -1e-9; }
    }
}
