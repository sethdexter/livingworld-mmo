using LivingWorld.Sim;
namespace LivingWorld.Tests;

public class FrameTests
{
    [Fact]
    public void Frames_join_up_and_do_not_change_the_world()
    {
        var plain = new World(new WorldOptions { Seed = 5, People = 2000 });
        var world = new World(new WorldOptions { Seed = 5, People = 2000 });
        var maker = new FrameMaker(world);
        maker.Skip(24 * 60); plain.RunDays(60);
        var last = new Dictionary<int, Point>();
        int battles = 0;
        for (int hour = 0; hour < 24 * 70; hour++)
        {
            var f = maker.Next(); plain.StepHour();
            battles += f.Battles.Length;
            var next = new Dictionary<int, Point>();
            for (int i = 0; i < f.Count; i++)
            {
                var x = f.Walkers[i];
                x.At(0, out var a, out _, out _); x.At(1, out var b, out _, out _);
                Assert.True(next.TryAdd(x.Id, b), "drawn twice");
                if (last.TryGetValue(x.Id, out var was)) Assert.True(Map.Distance(was, a) < 1, $"{x.Look} {x.Id} jumped {Map.Distance(was, a):0} m on day {f.Day} hour {f.Hour}");
                var prev = a;
                for (double t = 0.02; t <= 1; t += 0.02) { x.At(t, out var c, out _, out _); Assert.True(Map.Distance(prev, c) < 160, $"{x.Look} moved {Map.Distance(prev, c):0} m in a minute"); prev = c; }
            }
            last = next;
        }
        Assert.True(battles > 0);
        Assert.Equal(plain.Fingerprint(), world.Fingerprint());
    }
}
