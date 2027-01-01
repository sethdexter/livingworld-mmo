using LivingWorld.Sim;
namespace LivingWorld.Tests;

public class Weathering
{
    [Fact]
    public void ItComesAndGoesAndOneValleyHasWhatTheNextHasNot()
    {
        var spots = Enumerable.Range(0, 25).Select(i => new Point(-6000 + i % 5 * 3000, -6000 + i / 5 * 3000)).ToArray(); int years = 6; var rain = new double[4]; double frosts = 0, storms = 0; int split = 0;
        foreach (var p in spots)
            for (int y = 0; y < years; y++)
                for (int d = 0; d < World.DaysPerYear; d++)
                {
                    int day = y * World.DaysPerYear + d; bool storm = false;
                    for (int h = 0; h < 24; h += 2) { var s = Sky.At(3, p, day * 24 + h); if (s.Rain > 0.1) rain[d / 30]++; storm |= s.Storm > 0.5; Assert.False(s.Rain > 0.01 && s.Drought >= 1); if (s.Rain > 0.3) Assert.True(s.Cloud > 0.2); }
                    if (storm) storms++; if (d < 30 && Sky.At(3, p, day * 24 + 4).Frost > 0.5) frosts++;
                }
        for (int y = 0; y < years; y++) { var kinds = spots.Select(p => Sky.Kind(3, p, y)).ToArray(); if (kinds.Min() < Sky.Dry && kinds.Max() > 1) split++; }
        string says = $"rain {string.Join(" ", rain.Select(r => $"{r / (spots.Length * years * 30 * 12):P0}"))}, storms a year {storms / spots.Length / years:0.0}, spring frosts a year {frosts / spots.Length / years:0.0}, years split {split} of {years}";
        Console.WriteLine(says);
        Assert.All(rain, r => Assert.InRange(r / (spots.Length * years * 30 * 12), 0.05, 0.4)); Assert.InRange(storms / spots.Length / years, 1, 10); Assert.InRange(frosts / spots.Length / years, 0.5, 8); Assert.True(split >= 2, says);
    }
}

public class StormyDays
{
    [Fact]
    public void AStormIsForetoldAndEmptiesTheVillage()
    {
        var r = new Realm(new RealmOptions { Seed = 1, Wolves = false, Trolls = false }); r.RunDays(3 * World.DaysPerYear); var frames = new RealmFrames(r);
        for (int n = 0; n < World.DaysPerYear; n++)
        {
            var s = r.Places.Where(p => p.Living && p.People > 12).OrderByDescending(p => r.StormOn(p.Centre, r.Day) is { From: > 9 and < 15 } x ? x.Until - x.From : 0).First(); var storm = r.StormOn(s.Centre, r.Day);
            if (storm is not { From: > 9 and < 15 } on || on.Until - on.From < 1) { r.StepDay(); continue; }
            Assert.Contains("storm", r.ReadsTheSky(s.Centre, r.Day * 24 + on.From - 3)); Assert.InRange(r.Souls.Count(p => p.Clan < 0 && p.Family >= 0 && r.Families[p.Family].Place == s.Id && r.ReadsSkies(p)), 1, 3);
            int Out(Frame f) => f.Walkers.Take(f.Count).Count(w => !w.HiddenAfter && r.Souls[w.Id] is { Clan: < 0, Family: >= 0 } p && r.Families[p.Family].Place == s.Id);
            int before = 0; for (int h = 0; h < 24; h++) { var f = frames.Next(); if (h == (int)on.From - 1) before = Out(f); if (h == (int)on.Until - 1) { Assert.True(before > 4 && Out(f) < before * 0.5, $"{before} out of doors before the storm and {Out(f)} in it"); return; } }
        }
        Assert.Fail("no storm by day in a year");
    }
}
