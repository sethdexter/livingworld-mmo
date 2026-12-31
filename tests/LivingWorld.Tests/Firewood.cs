using LivingWorld.Sim;

public class Firewood
{
    /// <summary>A household low on wood has somebody seen walking out, chopping, and coming home with it on their shoulder.</summary>
    [Fact]
    public void Wood_is_cut_and_carried_home_in_sight()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3 })) { HourSeconds = 600 }; frames.Skip(24 * (World.DaysPerYear * 2 + 90)); var r = frames.Realm;
        var chopped = new HashSet<int>(); var carried = new HashSet<int>();
        for (int h = 0; h < 72; h++)
        {
            var f = frames.Next();
            for (int i = 0; i < f.Count; i++)
            {
                var w = f.Walkers[i];
                for (double t = 0; t < 1; t += 0.05)
                {
                    if (w.PoseAt(t) == Pose.Chops && w.At(t, out _, out _, out bool still) && !still) chopped.Add(w.Id);
                    if (t >= w.LogsFrom && t < w.LogsTo && w.At(t, out _, out _, out bool moving) && moving) carried.Add(w.Id);
                }
            }
        }
        Assert.True(chopped.Count > 0 && carried.Intersect(chopped).Any(), $"{chopped.Count} seen chopping, {carried.Count} seen carrying");
    }
}
