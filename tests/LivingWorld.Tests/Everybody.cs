using LivingWorld.Sim;

public class Everybody
{
    /// <summary>Whoever lives is always somewhere to be seen: out in the open, or at a place of their own under a roof, trolls in their huts as well as people.</summary>
    [Fact]
    public void Nobody_who_lives_is_ever_hidden()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3 })) { HourSeconds = 600 }; frames.Skip(24 * (World.DaysPerYear * 2 + 20)); var r = frames.Realm; int trolls = 0, asleep = 0;
        for (int h = 0; h < 24; h++)
        {
            var f = frames.Next(); var lying = new List<(int Id, Point At)>(); var told = new HashSet<int>();
            for (int i = 0; i < f.Count; i++)
            {
                var w = f.Walkers[i]; bool troll = r.Souls[w.Id].Clan >= 0; told.Add(w.Id);
                for (double t = 0; t < 1; t += 0.05)
                {
                    if (t >= w.FallsAt || w.At(t, out _, out _, out _)) continue;
                    Assert.True(w.Inside(t, 1 / (1.3 * 600), out var at, out bool moving), $"{(troll ? "troll" : r.Souls[w.Id].Calling.ToString())} {w.Id} is nowhere at {f.Hour + t:0.00}");
                    if (!troll || moving) continue; trolls++; if (at.Pose == Pose.Sleeps) { asleep++; if (t == 0) lying.Add((w.Id, at.At)); }
                }
            }
            for (int i = 0; i < lying.Count; i++) for (int k = 0; k < i; k++) Assert.True(Map.Distance(lying[i].At, lying[k].At) > 0.8, "two trolls lie on one another");
            foreach (var p in r.Souls) if (p.Alive && !p.Played && p.Clan >= 0) Assert.True(told.Contains(p.Id), $"troll {p.Id} is left out at {f.Hour}");
        }
        Assert.True(trolls > 100 && asleep > 50, $"{trolls} looks at trolls in their huts, {asleep} asleep");
    }
}
