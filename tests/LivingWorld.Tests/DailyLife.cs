using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>
/// Off work, everybody is somewhere and at something: asleep, at the fire where the household's food is cooked and eaten, about the house,
/// with a neighbour, by a fire on the green. Nobody is put away in a house for want of anything to do, and no two days need be alike.
/// </summary>
public class DailyLife
{
    /// <summary>A land some years on, at a day of its year, with a first day already lived so that everybody has been to bed once.</summary>
    static RealmFrames Land(int seed, int years, int dayOfYear)
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = seed })); frames.Skip((years * World.DaysPerYear + dayOfYear) * 24);
        for (int h = 0; h < 24; h++) frames.Next(); return frames;
    }
    static bool Troll(Walker w) => w.Look is Look.Troll or Look.TrollWarrior;
    /// <summary>What somebody is at half way through the hour: seen or not, on the way or not, and their pose where they stand.</summary>
    static (bool Seen, bool Moving, Pose Pose, bool Works, Point At) Half(Walker w)
    {
        bool seen = w.At(0.5, out var at, out _, out _), arrived = w.Path == null || 0.5 >= w.Stop, before = w.Path != null && 0.5 <= w.Start;
        return (seen, !arrived && !before, arrived || before ? w.PoseAt(0.5) : Pose.None, arrived ? w.Works : before && w.WorksBefore, at);
    }
    /// <summary>Whether they are at this at any time in the hour.</summary>
    static bool Ever(Walker w, Pose pose)
    {
        if (w.PoseBefore == pose) return true; if (w.Stances != null) foreach (var s in w.Stances) if (s.Pose == pose) return true; return false;
    }

    [Theory, InlineData(2, 6), InlineData(5, 8)]
    public void ASummerDayIsLivedFromTheFirstFireToTheLast(int seed, int years)
    {
        var frames = Land(seed, years, 45); var r = frames.Realm; int days = 2;
        var asleep = new int[24]; var idle = new int[24]; var cooks = new int[24]; var sitsOut = new int[24]; var smoke = new int[24]; var fires = new int[24]; var all = new int[24];
        var seenOut = new HashSet<int>(); var walkers = new HashSet<int>(); var ate = new HashSet<(int, int)>(); var big = new HashSet<(int, int)>(); string stood = "";
        for (int h = 0; h < 24 * days; h++)
        {
            var f = frames.Next(); smoke[f.Hour] += f.Smoke.Length; fires[f.Hour] += f.Fires.Length;
            foreach (int house in f.Smoke) { Assert.InRange(house, 0, f.Homes.Length - 1); Assert.True(f.Homes[house].Livable, "smoke from a house nobody can live in yet"); }
            for (int i = 0; i < f.Count; i++)
            {
                var w = f.Walkers[i]; if (Troll(w)) continue; var (seen, moving, pose, works, _) = Half(w); all[f.Hour]++;
                if (r.Souls[w.Id].Years(r.Day) >= 5) { walkers.Add(w.Id); if (seen) seenOut.Add(w.Id); if (f.Hour == 12) big.Add((h / 24, w.Id)); if (f.Hour is >= 11 and <= 14 && Ever(w, Pose.Eats)) ate.Add((h / 24, w.Id)); }
                if (!seen && pose == Pose.Sleeps) asleep[f.Hour]++;
                if (Ever(w, Pose.Cooks)) cooks[f.Hour]++;
                if (seen && !moving && pose is Pose.Sits or Pose.Talks or Pose.Warms or Pose.Plays) sitsOut[f.Hour]++;
                // Whoever lies by their cart on the road is on a journey, and that is another matter.
                if (seen && !moving && pose == Pose.None && !works && w.Look != Look.Carter && f.Hour is >= 8 and <= 17) { idle[f.Hour]++; if (stood.Length < 300) stood += $" [{f.Hour}h {frames.Busy(w.Id)}]"; }
            }
        }
        int people = all[12];
        Assert.True(asleep[2] > 0.9 * all[2], $"at two in the night only {asleep[2]} of {all[2]} are asleep under a roof");
        Assert.True(Enumerable.Range(5, 4).Sum(h => cooks[h]) > 0.05 * people, "hardly anybody cooks in the morning");
        Assert.True(smoke[6] + smoke[7] > 0 && smoke[2] == 0, $"smoke at six and seven {smoke[6] + smoke[7]}, at two in the night {smoke[2]}");
        Assert.True(ate.Count > 0.6 * big.Count, $"only {ate.Count} of {big.Count} eat anything about midday");
        Assert.True(Enumerable.Range(16, 3).Sum(h => cooks[h]) > 0.05 * people, "hardly anybody cooks supper");
        Assert.True(sitsOut[19] > 0.12 * all[19], $"at seven of a summer evening only {sitsOut[19]} of {all[19]} sit, talk or play out of doors");
        Assert.True(fires[19] + fires[20] > 0, "not one fire burns out of doors of a summer evening");
        Assert.True(Enumerable.Range(8, 10).Sum(h => idle[h]) < 0.01 * Enumerable.Range(8, 10).Sum(h => all[h]), $"people stand about by day with nothing to do:{stood}");
        Assert.True(seenOut.Count > 0.85 * walkers.Count, $"only {seenOut.Count} of {walkers.Count} who can walk are seen out of doors in two days");
    }

    [Fact]
    public void AFireOnTheGreenIsLitBySomebodyAndOthersComeToIt()
    {
        var frames = Land(2, 6, 45); int lit = 0, alone = 0, most = 0; var lighters = new HashSet<string>();
        for (int h = 0; h < 24 * 4; h++)
        {
            var f = frames.Next(); if (f.Hour != 20) continue;
            foreach (var fire in f.Fires)
            {
                if (fire.Family >= 0 || fire.From > 0.5 || fire.Until < 0.5) continue; lit++; int round = 0;
                for (int i = 0; i < f.Count; i++)
                {
                    var w = f.Walkers[i]; if (Troll(w)) continue; var (seen, moving, pose, _, at) = Half(w); double far = Map.Distance(at, fire.At);
                    if (!seen || moving || far > 3.4) continue;
                    Assert.True(far > 1.2, $"somebody stands {far:0.0} m from the middle of a fire: {frames.Busy(w.Id)}");
                    if (pose is Pose.Sits or Pose.Plays or Pose.Warms) { round++; Assert.True(Math.Cos(w.Facing - Math.Atan2(fire.At.Y - at.Y, fire.At.X - at.X)) > 0.7, "somebody sits by the fire with their back to it"); }
                    if (frames.Busy(w.Id) == "Lights a fire on the green") lighters.Add($"{w.Id}");
                }
                if (round <= 1) alone++; most = Math.Max(most, round);
                Assert.True(round > 0, "a fire burns on the green with nobody by it");
            }
        }
        Assert.True(lit >= 6, $"only {lit} fires on the greens of the land in four evenings");
        Assert.True(most >= 4, $"the best-kept fire had {most} round it");
        Assert.True(alone < lit, "whoever lights a fire always sits alone by it");
        Assert.True(lighters.Count >= 3, $"the same {lighters.Count} people light the fire every evening");
    }

    [Fact]
    public void WhoeverHasNoRoofYetLivesRoundAFireBeforeTheTent()
    {
        // Half a year in, most households are still under canvas.
        var frames = Land(3, 0, 50); int fires = 0, cooked = 0, sat = 0;
        for (int h = 0; h < 24 * 2; h++)
        {
            var f = frames.Next();
            foreach (var fire in f.Fires)
            {
                if (fire.Family < 0) continue; fires++;
                for (int i = 0; i < f.Count; i++)
                {
                    var w = f.Walkers[i]; if (Troll(w) || frames.Realm.Souls[w.Id].Family != fire.Family) continue; var (seen, moving, pose, _, at) = Half(w);
                    if (!w.Indoors && w.Pose == Pose.Cooks) { cooked++; Assert.True(Map.Distance(w.To, fire.At) < 1.6, $"cooks {Map.Distance(w.To, fire.At):0.0} m from the household's fire"); }
                    if (!seen || moving) continue; double far = Map.Distance(at, fire.At);
                    if (pose is Pose.Eats or Pose.Sits or Pose.Warms && far < 3.4) sat++;
                }
            }
            Assert.Empty(f.Smoke.Where(i => !f.Homes[i].Livable));
        }
        Assert.True(fires > 10, $"only {fires} fire-hours by the tents in two days");
        Assert.True(cooked > 4, $"only {cooked} times was somebody seen cooking at the fire by their tent");
        Assert.True(sat > 3 * cooked, $"{sat} sat or ate by a tent's fire against {cooked} who cooked at one");
    }

    [Fact]
    public void NoTwoPeopleNeedSpendTheEveningAlike()
    {
        var frames = Land(2, 6, 45); var r = frames.Realm; var did = new Dictionary<int, HashSet<string>>(); var ways = new Dictionary<string, int>();
        for (int h = 0; h < 24 * 5; h++)
        {
            var f = frames.Next(); if (f.Hour != 20) continue;
            for (int i = 0; i < f.Count; i++)
            {
                var w = f.Walkers[i]; if (Troll(w) || r.Souls[w.Id].Years(r.Day) < 16) continue; string what = frames.Busy(w.Id); int the = what.IndexOf(" the ", StringComparison.Ordinal);
                // Whom they call on is by the way.
                if (what.StartsWith("Calls on") || what.StartsWith("Goes to sit by the ") && what.EndsWith("family's fire")) what = "Calls on somebody";
                if (!did.TryGetValue(w.Id, out var set)) did[w.Id] = set = new(); set.Add(what); ways[what] = ways.GetValueOrDefault(what) + 1;
            }
        }
        int common = ways.Count(x => x.Value >= 0.03 * ways.Values.Sum()), varied = did.Count(x => x.Value.Count >= 2);
        Assert.True(common >= 5, $"only {common} ways of spending an evening are at all common: {string.Join(", ", ways.OrderByDescending(x => x.Value).Take(8).Select(x => $"{x.Key} {x.Value}"))}");
        Assert.True(ways.Values.Max() < 0.5 * ways.Values.Sum(), "more than half of all evenings are spent the same way");
        Assert.True(varied > 0.5 * did.Count, $"only {varied} of {did.Count} did not do the same thing all five evenings");
    }

    [Fact]
    public void InWinterTheHearthsBurnAllDayAndFewSitOutOfDoors()
    {
        var summer = Land(2, 6, 45); var winter = Land(2, 6, 100); int[] Count(RealmFrames frames)
        {
            int smoke = 0, sit = 0, abed = 0, people = 0;
            for (int h = 0; h < 24; h++)
            {
                var f = frames.Next(); if (f.Hour == 10) smoke = f.Smoke.Length; if (f.Hour != 19) continue;
                for (int i = 0; i < f.Count; i++) { var w = f.Walkers[i]; if (Troll(w)) continue; var (seen, moving, pose, _, _) = Half(w); people++; if (seen && !moving && pose is Pose.Sits or Pose.Talks or Pose.Warms or Pose.Plays) sit++; if (!seen && pose == Pose.Sleeps) abed++; }
            }
            return new[] { smoke, sit, abed, people };
        }
        var s = Count(summer); var w = Count(winter);
        Assert.True(w[0] > 20 && w[0] > 10 * Math.Max(1, s[0]), $"chimneys smoking at ten in the morning: {w[0]} in winter, {s[0]} in summer");
        Assert.True(w[1] * 3 < s[1], $"out of doors at seven in the evening: {w[1]} in winter, {s[1]} in summer");
        Assert.True(w[2] > s[2], $"abed at seven in the evening: {w[2]} in winter, {s[2]} in summer");
    }
}
