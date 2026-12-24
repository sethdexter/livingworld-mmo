using LivingWorld.Sim;
namespace LivingWorld.Tests;

public class OwnDays
{
    static World Town(int days = 12) { var w = new World(new WorldOptions { Seed = 1 }); w.RunDays(days); return w; }
    static List<Person> Folk(World w) => w.People.Where(p => p.Alive && p.Side == Side.Town).ToList();

    [Fact]
    public void People_differ_by_nature_and_keep_it()
    {
        var w = Town(1);
        var folk = Folk(w); var before = folk.ToDictionary(p => p.Id, p => p.Nature);
        Assert.True(folk.Select(p => p.Nature).Distinct().Count() > folk.Count * 0.99);
        w.RunDays(5);
        Assert.All(Folk(w).Where(p => before.ContainsKey(p.Id)), p => Assert.Equal(before[p.Id], p.Nature));
    }

    [Fact]
    public void No_single_hour_sends_most_of_the_town_to_work()
    {
        var w = Town(); while (w.Hour != 0) w.StepHour();
        var first = new Dictionary<int, int>();
        for (int h = 0; h < 24; h++)
        {
            int hour = w.Hour; w.StepHour();
            foreach (var p in Folk(w)) if (p.Place == Place.Work && p.Job != Job.Guard) first.TryAdd(p.Id, hour);
        }
        int most = first.Values.GroupBy(x => x).Max(g => g.Count());
        Assert.True(first.Count > 2000, $"{first.Count} worked");
        Assert.True(most < first.Count * 0.4, $"{most} of {first.Count} began in the same hour");
    }

    [Fact]
    public void Wagons_are_spread_along_the_road()
    {
        var w = Town(20); double widest = 0; int most = 0;
        for (int h = 0; h < 24; h++)
        {
            w.StepHour();
            var at = Folk(w).Where(p => p.Place == Place.Road).Select(p => w.PositionOf(p).Y).OrderBy(y => y).ToList();
            if (at.Count < 5) continue;
            most = Math.Max(most, at.Count);
            widest = Math.Max(widest, at[at.Count * 3 / 4] - at[at.Count / 4]);
        }
        Assert.True(most >= 5, "too few wagons to tell");
        Assert.True(widest > 2000, $"the middle half of the wagons never spread past {widest:0} m");
    }

    [Fact]
    public void Places_grow_without_spiral_or_ring_and_stay_where_they_are()
    {
        var centre = new Point(-330, -880);
        var at = Enumerable.Range(0, 200).Select(n => Map.Scatter(n, centre, 5)).ToList();
        Assert.Equal(at, Enumerable.Range(0, 200).Select(n => Map.Scatter(n, centre, 5)));
        // In a spiral the turn from one place to the next is always the same.
        var turns = at.Skip(1).Zip(at.Skip(2), (a, b) => (Angle(b) - Angle(a) + 4 * Math.PI) % (2 * Math.PI)).ToList();
        Assert.True(turns.GroupBy(t => (int)(t / 0.3)).Max(g => g.Count()) < turns.Count * 0.2);
        double Angle(Point p) => Math.Atan2(p.Y - centre.Y, p.X - centre.X);
    }

    [Fact]
    public void The_same_seed_gives_the_same_days()
    {
        World a = Town(3), b = Town(3);
        Assert.Equal(a.People.Select(p => (p.Seed, p.Place, a.PositionOf(p))), b.People.Select(p => (p.Seed, p.Place, b.PositionOf(p))));
    }
}
