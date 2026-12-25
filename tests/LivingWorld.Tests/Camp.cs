using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>The trolls who are no warriors make up their own minds: about the club, about standing or running, about staying.</summary>
public class Camp
{
    static Realm Grown(int seed, int years) { var r = new Realm(new RealmOptions { Seed = seed }); r.RunDays(years * World.DaysPerYear); return r; }
    static bool GrownUp(Realm r, int i) => r.Souls[i].Years(r.Day) >= 14;

    [Fact]
    public void TheRestlessTakeUpTheClubAndTheCarefulDoNot()
    {
        int camps = 0;
        for (int seed = 1; seed <= 4; seed++)
        {
            var r = Grown(seed, 4);
            foreach (var c in r.Clans.Where(c => c.Living && c.Lurk == null))
            {
                var grown = c.Members.Where(i => GrownUp(r, i)).Select(i => r.Souls[i]).ToList(); var clubs = grown.Where(p => p.Calling == Job.Warrior).ToList(); var others = grown.Where(p => p.Calling != Job.Warrior).ToList();
                Assert.All(c.Members.Where(i => !GrownUp(r, i)), i => Assert.NotEqual(Job.Warrior, r.Souls[i].Calling)); if (clubs.Count < 2 || others.Count < 2) continue; camps++;
                // Whoever carries one has a lower mark than anybody who does not, but for the little it takes to change one's mind.
                Assert.True(clubs.Max(r.ClubAt) < others.Min(r.ClubAt) + 0.09, $"{clubs.Max(r.ClubAt):0.00} against {others.Min(r.ClubAt):0.00}");
                Assert.True(clubs.Average(p => p.Nature.Restless - p.Nature.Careful) > others.Average(p => p.Nature.Restless - p.Nature.Careful));
            }
        }
        Assert.True(camps >= 2, $"{camps} camps with both");
    }

    [Fact]
    public void EachStandsOrRunsByWhatComesAndWhatItHasLearnedToFear()
    {
        var r = Grown(3, 4); var c = r.Clans.Where(c => c.Living && c.Lurk == null).OrderByDescending(c => c.Members.Count).First(); var who = r.Settle(100);
        var others = c.Members.Where(i => GrownUp(r, i) && r.Souls[i].Calling != Job.Warrior).ToList(); Assert.True(others.Count >= 4, $"{others.Count} who are no warriors");
        Assert.All(c.Members.Where(i => !GrownUp(r, i)), i => Assert.False(r.StandsFor(i, 0.1))); Assert.All(c.Members.Where(i => r.Souls[i].Calling == Job.Warrior && r.Souls[i].Health > 0.6), i => Assert.True(r.StandsFor(i, 1000)));
        // Against one stranger more of them stay than against a host, and nobody is braver against the host.
        Assert.All(others, i => Assert.True(r.Mettle(i, 500) <= r.Mettle(i, r.Menace(who)) + 1e-9)); int few = others.Count(i => r.StandsFor(i, r.Menace(who))), host = others.Count(i => r.StandsFor(i, 500)); Assert.True(few > host, $"{few} stand against one, {host} against a host");
        Assert.InRange(host, 0, others.Count - 1); Assert.True(others.Select(i => r.Mettle(i, 500)).Distinct().Count() > 1);
        // Somebody who has killed their own is run from sooner, and so is a place that has hurt them.
        c.Fears[who] = 1; Assert.All(others, i => Assert.True(r.Mettle(i, 2, -1, who) < r.Mettle(i, 2) - 0.2)); Assert.True(others.Count(i => r.StandsFor(i, r.Menace(who), -1, who)) <= few);
        // How near each of them is to running is their own nature: at some strength of what comes, the fear tips one who would have stood.
        Assert.Contains(Enumerable.Range(0, 60).Select(k => 0.5 * Math.Pow(1.15, k)), m => others.Count(i => r.StandsFor(i, m, -1, who)) < others.Count(i => r.StandsFor(i, m)));
    }

    [Fact]
    public void WhenPeopleMarchOnACampSomeStandAndSomeRun()
    {
        int marches = 0, ran = 0, stood = 0;
        for (int seed = 1; seed <= 6 && marches < 3; seed++)
        {
            var r = Grown(seed, 8); int before = r.Fights.Count; r.RunDays(4 * World.DaysPerYear); ran += r.Ran; stood += r.Stood;
            foreach (var f in r.Fights.Skip(before)) if (r.Events.Any(e => e.Day == f.Day && e.Kind == "battle" && e.Text.Contains("camp")))
            { marches++; Assert.All(f.Trolls, i => Assert.True(r.Souls[i].Years(f.Day) >= 14)); }
            Assert.Equal(r.CoinsBrought, r.CountCoins());
        }
        Assert.True(marches > 0, "nobody marched on a camp"); Assert.True(ran > 0, $"{ran} ran and {stood} stood in {marches} marches");
    }

    [Fact]
    public void ACampTakesNoticeOfAStrangerAndThoseWhoRanComeBack()
    {
        var f = new RealmFrames(new Realm(new RealmOptions { Seed = 3 })); f.Skip(24 * 4 * World.DaysPerYear + 10); var r = f.Realm; var who = r.Settle(100);
        var c = r.Clans.Where(c => c.Living && c.Lurk == null).OrderByDescending(c => c.Members.Count(i => r.Souls[i].Calling != Job.Warrior)).First(); var others = c.Members.Where(i => r.Souls[i].Calling != Job.Warrior).ToList();
        f.Next(); Assert.DoesNotContain(others, i => f.HasRun(i) || f.StaysBy(i));
        // Somebody they have reason to fear comes within sight of the huts.
        c.Fears[who] = 1; r.Drink(who, new(c.Camp.X + 80, c.Camp.Y)); var seen = f.Next(); int run = others.Count(f.HasRun), stay = others.Count(f.StaysBy); Assert.True(run > 0, $"{run} run, {stay} stay of {others.Count}"); Assert.Equal(others.Count, run + stay);
        Assert.All(others.Where(i => !GrownUp(r, i)), i => Assert.True(f.HasRun(i)));
        // Still only foragers to look at until the stranger is among the huts. Then those who stayed have something in their hands.
        var looks = Enumerable.Range(0, seen.Count).ToDictionary(i => seen.Walkers[i].Id, i => seen.Walkers[i].Look); Assert.All(others.Where(looks.ContainsKey), i => Assert.Equal(Look.Troll, looks[i]));
        r.Drink(who, new(c.Camp.X + 12, c.Camp.Y)); seen = f.Next(); looks = Enumerable.Range(0, seen.Count).ToDictionary(i => seen.Walkers[i].Id, i => seen.Walkers[i].Look);
        Assert.All(others.Where(i => looks.ContainsKey(i)), i => Assert.Equal(f.StaysBy(i) ? Look.TrollWarrior : Look.Troll, looks[i]));
        // An hour on, those who ran are well away from the camp.
        seen = f.Next(); var where = Enumerable.Range(0, seen.Count).Where(i => f.HasRun(seen.Walkers[i].Id)).Select(i => seen.Walkers[i].To).ToList(); if (where.Count > 0) Assert.True(where.Average(p => Map.Distance(p, c.Camp)) > 100, $"{where.Average(p => Map.Distance(p, c.Camp)):0} m off");
        // The stranger goes, and nobody is running any more.
        r.Drink(who, new(c.Camp.X + 2000, c.Camp.Y)); f.Next(); Assert.DoesNotContain(others, i => f.HasRun(i) || f.StaysBy(i));
    }
}
