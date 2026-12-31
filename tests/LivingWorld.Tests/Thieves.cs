using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

public sealed class Thieves(Xunit.Abstractions.ITestOutputHelper output)
{
    static Realm Land(int seed) => new(new RealmOptions { Seed = seed, Island = true, Wolves = true, Coaches = true });

    [Theory, InlineData(1), InlineData(2), InlineData(3), InlineData(4)]
    public void TheftInTown(int seed)
    {
        var r = Land(seed); var all = new List<Theft>(); int jailed = 0, people = 0;
        for (int d = 0; d < 5 * World.DaysPerYear; d++)
        {
            r.StepDay(); people += r.People;
            foreach (var x in r.Lifts.Where(x => x.Day == d)) { all.Add(x); if (x.Taken && r.Souls[x.Thief].JailedOn == d) jailed++; }
        }
        output.WriteLine($"seed {seed} mean {people/600.0:F1} end {r.People} total {all.Count} kinds {string.Join(",", Enum.GetValues<Lift>().Select(k => all.Count(x => x.What == k)))} seen {all.Count(x => x.SeenBy >= 0)} taken {all.Count(x => x.Taken)} jailed {jailed} distinct {all.Select(x => x.Thief).Distinct().Count()}");
        Assert.Equal(r.CoinsBrought, r.CountCoins());
        Assert.Equal(3, all.Select(x => x.What).Distinct().Count()); Assert.Contains(all, x => x.SeenBy >= 0); Assert.Contains(all, x => x.SeenBy < 0);
        Assert.True(all.Select(x => x.Thief).Distinct().Count() < r.People / 2); Assert.True(jailed > 0);
    }

    /// <summary>What the rules settle is acted out: the thief is at the door, stall or purse on the hour, and whoever is taken stands bound and is walked off if they are held.</summary>
    [Fact]
    public void TheftsAreSeenToHappen()
    {
        var land = new RealmFrames(Land(3)) { HourSeconds = 600 }; var r = land.Realm; land.Skip(4 * World.DaysPerYear * 24); int lifts = 0, shown = 0, there = 0, taken = 0, bound = 0, held = 0, away = 0; var kinds = new HashSet<Lift>(); var why = new List<string>();
        for (int d = 0; d < 40; d++)
        {
            var today = new List<RealmFrames.Thieving>();
            for (int h = 0; h < 24; h++)
            {
                var f = land.Next(); if (h == 0) { today = land.Thievings.ToList(); lifts += r.Lifts.Count(x => x.Day == f.Day); shown += today.Count; }
                Walker? Of(int id) { for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Id == id) return f.Walkers[i]; return null; }
                foreach (var t in today)
                {
                    if ((int)t.At == h) { kinds.Add(t.What.What); if (Of(t.What.Thief) is { } w && w.At(t.At + 0.02 - h, out var at, out _, out _) && Map.Distance(at, t.Where) < 1.5) there++; else why.Add($"day {d} {t.What.What} at {t.At:0.00}: {(Of(t.What.Thief) is { } q && q.At(t.At + 0.02 - h, out var o, out _, out _) ? $"{Map.Distance(o, t.Where):0} m off" : "within")}"); }
                    if (t.What.Taken && (int)(t.Until - 0.02) == h) { taken++; if (Of(t.What.Thief) is { } w && w.PoseAt(t.Until - 0.02 - h) == Pose.Bound) bound++; else why.Add($"day {d} not bound"); }
                    if (t.What.Taken && h == 23 && r.Souls[t.What.Thief].Jail >= 0) { held++; if (r.HeldNow.Contains(t.What.Thief)) away++; }
                }
            }
        }
        output.WriteLine($"{lifts} thefts, {shown} shown, {there} there, {taken} taken, {bound} bound, {held} held; {string.Join("; ", why)}");
        Assert.True(shown > 0.6 * lifts, $"{shown} of {lifts}"); Assert.True(there >= 0.9 * shown, string.Join("; ", why)); Assert.Equal(taken, bound); Assert.Equal(held, away); Assert.True(kinds.Count > 1);
    }
}
