using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A troll clan lives by what it brings in, like anybody else.</summary>
public class Clans
{
    /// <summary>
    /// Three lands, years four to fourteen, every clan every day. When the pot is short it is the youngest who go without, and never a grown troll
    /// while a young one eats; so no clan lies down together, unfit to a troll, as they used to. And no whelp is born to a clan that is living its store down.
    /// </summary>
    [Fact]
    public void AClanThatOutgrowsWhatItBringsInGoesShortFromTheYoungestUpAndDoesNotLieDownTogether()
    {
        int whelps = 0, starved = 0, starvedYoung = 0, shortDays = 0;
        foreach (int seed in new[] { 5, 7, 11 })
        {
            var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(4 * World.DaysPerYear); var known = new HashSet<int>(r.Clans.SelectMany(c => c.Members));
            while (r.Day < 14 * World.DaysPerYear)
            {
                int day = r.Day; var was = r.Clans.Where(c => c.Living).ToDictionary(c => c.Id, c => c.Members.ToDictionary(i => i, i => r.Souls[i].Health));
                r.StepDay();
                foreach (var c in r.Clans)
                {
                    if (!was.TryGetValue(c.Id, out var before)) { foreach (int i in c.Members) known.Add(i); continue; }
                    // Who clearly went without that day (two hundredths weaker, as hunger takes it) and who clearly ate (stronger than the day before).
                    var went = new List<Soul>(); var ate = new List<Soul>();
                    foreach (var (i, h) in before)
                    {
                        var p = r.Souls[i]; if (!p.Alive) { if (h <= 0.05) { starved++; if (p.Years(day) < 14) starvedYoung++; } continue; }
                        if (p.Health < h - 1e-9 && p.Health > h - 0.02 - 1e-9) went.Add(p); else if (p.Health > h + 1e-9) ate.Add(p);
                    }
                    if (went.Count > 0) shortDays++;
                    foreach (var p in went)
                    {
                        if (p.Years(day) >= 14) Assert.False(ate.Exists(o => o.Years(day) < 14), $"land {seed}, day {day}: a grown troll of {c.Name} goes short while a young one eats");
                        else Assert.False(ate.Exists(o => o.Years(day) < 14 && o.BornDay > p.BornDay), $"land {seed}, day {day}: a young troll of {c.Name} goes short while a younger one eats");
                    }
                    // A whelp is somebody under a year old whom no clan had the day before.
                    foreach (int i in c.Members) if (known.Add(i) && r.Souls[i].Years(day) < 1) { whelps++; Assert.True(c.Thrives, $"land {seed}, day {day}: a whelp is born to {c.Name}, which has less a mouth than a month ago"); }
                    int grown = c.Members.Count(i => r.Souls[i].Years(day) >= 14);
                    if (grown >= 6) Assert.True(c.Members.Exists(i => r.Souls[i].Years(day) >= 14 && r.Souls[i].Health > 0.6), $"land {seed}, day {day}: none of the {grown} grown trolls of {c.Name} is fit");
                }
            }
        }
        // Clans still grow, and the pot is still short at times: it is then that the rule shows.
        Assert.True(whelps > 30, $"{whelps} whelps"); Assert.True(shortDays > 150, $"{shortDays} short days");
        // Those who starve are the young, nearly to the last.
        Assert.True(starved > 0 && starvedYoung * 10 >= starved * 9, $"{starvedYoung} of {starved} who starved were young");
    }
}
