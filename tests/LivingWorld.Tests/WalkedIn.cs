using System.Reflection;
using LivingWorld.Sim;

public class WalkedIn
{
    /// <summary>Whoever is taken is walked in the same day, tied, by somebody of the place who keeps a step behind them the whole way, and ends where they are held.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void WhoeverIsTakenIsWalkedInByAGuard(bool live)
    {
        var r = new Realm(new RealmOptions { Seed = 9 }); var frames = new RealmFrames(r) { HourSeconds = 600 }; frames.Skip(24 * World.DaysPerYear * 6 + (live ? 10 : 0)); if (live) frames.Next();
        var s = r.Places.Where(p => p.Living).OrderByDescending(p => r.JailOf(p) != null).ThenByDescending(p => p.People).First(); bool jail = r.JailOf(s) != null;
        var taken = r.Families.Where(f => !f.Gone && f.Place == s.Id).SelectMany(f => f.Members).Select(i => r.Souls[i]).First(p => p.Alive && p.Grown(r.Day) && !r.Away(p) && p.Calling != Job.Guard && p.Doing != Doing.Travel); int id = taken.Id;
        typeof(Realm).GetMethod("Jails", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(r, new object?[] { taken, s, null }); Assert.True(taken.Jail >= 0); var lane = r.Families.Where(f => !f.Gone && f.Place == s.Id).Select(f => r.Way(r.HomeOf(f), s.Centre)).MaxBy(TownPlan.Length)!; var caught = TownPlan.Along(lane, TownPlan.Length(lane) * 0.4); if (live) frames.Binds(id, caught);
        int looks = 0, nears = 0; Walker last = default; Point? was = null; double jumps = 0;
        for (int h = 0; h < (live ? 5 : 24); h++)
        {
            var f = frames.Next(); var all = Enumerable.Range(0, f.Count).Select(i => f.Walkers[i]).ToList(); last = all.Single(w => w.Id == id);
            for (double t = 0; t < 1; t += 0.01)
            {
                if (!last.At(t, out var at, out _, out bool moving)) { Assert.True(last.Inside(t, 1, out _, out _), $"nowhere at {f.Hour + t:0.00}: {last.Nooks?.Count} nooks, hidden {last.HiddenBefore} {last.HiddenAfter}, starts {last.Start}"); continue; }
                if (was is { } q) jumps = Math.Max(jumps, Map.Distance(q, at)); was = at; if (!moving) continue; looks++;
                if (all.Any(o => o.Id != id && o.At(t, out var by, out _, out bool goes) && goes && Map.Distance(by, at) < 3.5)) nears++;
            }
        }
        Assert.True(looks > 0 && nears > 0.8 * looks, $"the guard is by them at {nears} of {looks} looks, jail {jail}"); Assert.True(jumps < 45, $"jumps {jumps:0} m");
        var end = jail ? frames.CellFor(s, r.HeldNow.TakeWhile(i => i != id).Count(i => r.Souls[i].Jail == s.Id), true)!.Value.At : s.Centre; Assert.InRange(Map.Distance(last.To, end), 0, jail ? 0.5 : 8); Assert.Equal(jail, last.HiddenAfter);
    }
}
