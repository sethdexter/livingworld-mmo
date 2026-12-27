using LivingWorld.Net;
using LivingWorld.Sim;

public class Indoors
{
    /// <summary>Whoever is under a roof near a player is told of at what they are doing there, and can be spoken to by a player who steps up to them.</summary>
    [Fact]
    public void SomebodyAtTheirTableIsSeenThereAndAnswers()
    {
        using var host = SharedLand.Land(); using var b = new Visit("127.0.0.1", host.Port); var one = new[] { b };
        Assert.True(SharedLand.Until(host, one, () => b.Now != null && b.Stands.Purse.StartsWith("500 coins"), 40), b.Gone);
        // Sitting on a bench, eating at table and talking there are only ever done under a roof.
        static bool Within(Seen s) => s.Does is Does.Seated or Does.Dine or Does.Chat;
        string Sees() => string.Join(", ", b.About.Values.GroupBy(s => s.Does).Select(g => $"{g.Count()} {g.Key}"));
        Assert.True(SharedLand.Until(host, one, () => b.About.Values.Any(Within), 20), $"at {b.Now!.Hour:00}h sees {Sees()}");
        var them = b.About.Values.Where(Within).OrderBy(s => Map.Distance(new Point(s.X, s.Y), b.At)).First(); var goal = new Point(them.X, them.Y);
        var at = b.At; var clock = System.Diagnostics.Stopwatch.StartNew(); double last = 0;
        Assert.True(SharedLand.Until(host, one, () =>
        {
            double now = clock.Elapsed.TotalSeconds, step = Math.Min(0.3, (now - last) * 2.5), far = Map.Distance(at, goal); last = now;
            if (far > 0.9) { step = Math.Min(step, far - 0.8); at = new Point(at.X + (goal.X - at.X) / far * step, at.Y + (goal.Y - at.Y) / far * step); }
            b.Stand(at, 0, (float)Math.Atan2(goal.Y - at.Y, goal.X - at.X), Gait.Walk); return far < 1 && b.Stands.Prompt.Contains("speak to");
        }, 60), $"prompt '{b.Stands.Prompt}', {Map.Distance(at, goal):0.0} m off, sees {Sees()}");
        b.Do("use"); Assert.True(SharedLand.Until(host, one, () => b.Page != null), "no page"); Assert.NotEqual("", b.Page!.Title);
    }
}
