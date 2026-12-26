using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>People can count as well as trolls can: against a raid they stand only where the band would run before they give way.</summary>
public class Raids
{
    sealed record Seen(int Stood, int Lost, int FellStanding, int Unopposed, int FellUnopposed, int Robbed, int Alone, string? Wrong);

    /// <summary>Every raid of nine years in one land, looked at on the evening of its day.</summary>
    static Seen Watch(int seed)
    {
        var r = new Realm(new RealmOptions { Seed = seed }); int stood = 0, lost = 0, fellStanding = 0, unopposed = 0, fellUnopposed = 0, robbed = 0, alone = 0; string? wrong = null;
        // A raid is settled when its day is over, so each is looked at a day later.
        for (int d = 0, from = 0, to = 0; d < 9 * World.DaysPerYear; d++)
        {
            from = to; to = r.Fights.Count; r.StepDay();
            foreach (var x in r.Fights.Skip(from).Take(to - from))
            {
                var s = r.Places[x.Place]; if (x.CalledOff || Map.Distance(x.At, s.Centre) > 1500) continue;         // a march on a camp is another matter
                int fell = x.Fallen.Count(i => r.Souls[i].Clan < 0);
                if (x.Defenders.Count == 0) { unopposed++; fellUnopposed += fell; if (x.TrollsWon) robbed++; continue; }
                stood++; fellStanding += fell; if (x.TrollsWon) lost++; if (x.Defenders.Count <= 3) alone++;
                // At the very most each of them counts as an armed guard behind a whole wall, and a troll at the least as one that can hardly stand. Even so
                // reckoned, a third of the band must be down no later than a third of them: otherwise they would not have stood.
                double ours = x.Defenders.Sum(i => r.Souls[i].Calling == Job.Guard ? 1.3 : 0.6) * (s.Wall is { Whole: true } ? 1.9 : 1), theirs = x.Trolls.Count * 1.8 * 0.7;
                double toBreakThem = (x.Trolls.Count - x.Trolls.Count * 2 / 3) / (ours * 0.055), toBreakUs = (x.Defenders.Count - x.Defenders.Count * 2 / 3) / (theirs * 0.07);
                if (toBreakUs < toBreakThem * 0.999) wrong ??= $"land {seed}, day {x.Day}, {s.Name}: {x.Defenders.Count} stood against {x.Trolls.Count} trolls, who would have them down in {toBreakUs:0.0} clashes where they need {toBreakThem:0.0}";
            }
        }
        Assert.Equal(r.CoinsBrought, r.CountCoins()); return new(stood, lost, fellStanding, unopposed, fellUnopposed, robbed, alone, wrong);
    }

    [Fact]
    public void PeopleStandAgainstARaidOnlyWhereTheBandWouldRunFirst()
    {
        var lands = new[] { 4, 6, 7, 8 }.AsParallel().AsOrdered().Select(Watch).ToArray(); int stood = lands.Sum(x => x.Stood), lost = lands.Sum(x => x.Lost), unopposed = lands.Sum(x => x.Unopposed);
        Assert.All(lands, x => Assert.True(x.Wrong == null, x.Wrong));
        // Nobody stands alone, or two or three together, against a band: trolls come four at the least.
        Assert.Equal(0, lands.Sum(x => x.Alone));
        // Where nobody stands nobody dies, and the trolls carry off what they came for.
        Assert.True(unopposed > 20, $"{unopposed} raids nobody stood against"); Assert.Equal(0, lands.Sum(x => x.FellUnopposed)); Assert.Equal(unopposed, lands.Sum(x => x.Robbed));
        // Where a village does stand it has reason to: it drives them off more often than not. (As the lands were, trolls won nine raids in ten.)
        Assert.True(stood > 3, $"{stood} raids were stood against in four lands"); Assert.True(lost * 2 < stood, $"the trolls won {lost} of the {stood} raids that were stood against");
    }
}
