using LivingWorld.Sim;

namespace LivingWorld.Tests;

public class Repeatability
{
    [Fact]
    public void Same_seed_gives_the_same_world()
    {
        var a = new World(new WorldOptions { Seed = 7 }); var b = new World(new WorldOptions { Seed = 7 }); var c = new World(new WorldOptions { Seed = 8 });
        a.RunDays(40); b.RunDays(40); c.RunDays(40);
        Assert.Equal(a.Fingerprint(), b.Fingerprint());
        Assert.NotEqual(a.Fingerprint(), c.Fingerprint());
    }

    [Fact]
    public void Following_someone_does_not_change_what_happens()
    {
        var a = new World(new WorldOptions { Seed = 3, People = 2000, Trolls = 120 }); var b = new World(new WorldOptions { Seed = 3, People = 2000, Trolls = 120 });
        int notes = 0;
        b.Watcher = (_, _) => notes++;
        for (int h = 0; h < 24 * 20; h++) { a.StepHour(); b.StepHour(); foreach (var p in b.People.Take(200)) if (p.Alive) b.PositionOf(p); }
        Assert.True(notes > 1000);
        Assert.Equal(a.Fingerprint(), b.Fingerprint());
    }
}

public class Bookkeeping
{
    [Theory]
    [InlineData(1UL, 300)]
    [InlineData(2UL, 700)]
    public void Coins_are_moved_but_never_made_or_lost(ulong seed, int trolls)
    {
        var w = new World(new WorldOptions { Seed = seed, Trolls = trolls });
        for (int d = 0; d < 150; d++) { w.RunDays(1); Assert.Equal(w.CoinsAtStart, w.CountCoins()); }
    }

    [Fact]
    public void Records_stay_consistent()
    {
        var w = new World(new WorldOptions { Seed = 5, Trolls = 700 });
        for (int d = 0; d < 150; d++)
        {
            w.RunDays(1);
            Assert.All(w.Households, h => { Assert.True(h.Coins >= 0 && h.Bread >= 0 && h.Wood >= 0); });
            foreach (var p in w.People)
            {
                if (!p.Alive) continue;
                Assert.True(p.Stock >= 0 && p.Inputs >= 0);
                if (p.Side == Side.Town) Assert.Contains(p.Id, w.Households[p.Household].Members);
                if (p.Spouse >= 0) { Assert.Equal(p.Id, w.People[p.Spouse].Spouse); Assert.True(w.People[p.Spouse].Alive); }
            }
            foreach (var h in w.Households.Where(h => h.House >= 0)) Assert.Equal(h.Id, w.Houses[h.House].Household);
            foreach (var b in w.Bands) Assert.All(b.Members, id => Assert.True(w.People[id].Alive));
        }
    }
}

public class OneContinuousWorld
{
    [Fact]
    public void Nobody_teleports()
    {
        var w = new World(new WorldOptions { Seed = 4, Trolls = 500 });
        w.RunDays(20);
        var last = new Dictionary<int, (Point at, int home)>();
        double worst = 0; string who = "";
        for (int h = 0; h < 24 * 30; h++)
        {
            w.StepHour();
            // StepHour has already moved the clock on; positions describe the hour just lived.
            foreach (var p in w.People)
            {
                if (!p.Alive) { last.Remove(p.Id); continue; }
                int home = p.Side == Side.Town ? w.Households[p.Household].House : 0;
                var at = w.PositionOf(p);
                if (last.TryGetValue(p.Id, out var was) && was.home == home)
                {
                    double moved = Map.Distance(was.at, at);
                    if (moved > worst) { worst = moved; who = $"{p.Name} {p.Job} {p.LastPlace}->{p.Place} day {w.Day} hour {w.Hour}"; }
                }
                last[p.Id] = (at, home);
            }
        }
        Assert.True(worst < 6500, $"{who} moved {worst:0} m in an hour");
    }
}

public class LivingTown
{
    [Theory]
    [InlineData(11UL)]
    [InlineData(12UL)]
    [InlineData(13UL)]
    public void A_town_under_attack_lives_through_two_years(ulong seed)
    {
        var w = new World(new WorldOptions { Seed = seed });
        w.RunDays(240);
        Assert.All(w.History, d =>
        {
            Assert.InRange(d.Population, 9000, 13000);
            Assert.True(d.Hungry < d.Population / 20, $"day {d.Day}: {d.Hungry} hungry");
            Assert.InRange(d.Prices[(int)Good.Bread], 34, 540);     // a quarter to four times the starting price
            Assert.InRange(d.Trolls, 60, 900);
        });
        Assert.Contains(w.Events, e => e.Kind == "bridge");
        Assert.Contains(w.Events, e => e.Kind == "siege");
    }

    [Fact]
    public void The_war_is_still_alive_in_year_eight()
    {
        var w = new World(new WorldOptions { Seed = 1 });
        w.RunDays(960);
        Assert.Contains(w.Events, e => e.Day > 840 && e.Kind == "siege");
        Assert.Contains(w.Events, e => e.Day > 840 && e.Kind == "bridge");
        Assert.InRange(w.History[^1].Population, 9000, 14000);
    }
}
