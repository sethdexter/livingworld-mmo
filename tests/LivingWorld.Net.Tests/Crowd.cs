using System.Diagnostics;
using LivingWorld.Net;
using LivingWorld.Sim;
using Xunit;

/// <summary>Many players in one village at once, all walking and talking: what a turn of the server costs then.</summary>
public class Crowd
{
    // Run by hand with CROWD=1: it takes minutes and measures, where the others check. It writes what it found to the file named in CROWD_OUT.
    [Fact]
    public void ALandFullOfPlayersIsServedInTime()
    {
        if (Environment.GetEnvironmentVariable("CROWD") != "1") return;
        var said = new List<string>(); int[] sizes = { 1, 16, 32, 64, 128 };
        using var host = new Host(new HostOptions { Port = 0, Years = 8, MostPlayers = 200, Kin = true }); var all = new List<Visit>(); var dice = new Random(1); var clock = Stopwatch.StartNew(); double last = 0;
        void Turn(List<double>? took) { var t = Stopwatch.StartNew(); host.Step(); took?.Add(t.Elapsed.TotalMilliseconds); double now = clock.Elapsed.TotalSeconds; foreach (var v in all) v.Step(now - last); last = now; }
        foreach (int size in sizes)
        {
            while (all.Count < size) { all.Add(new Visit("127.0.0.1", host.Port)); for (int i = 0; i < 4; i++) { Turn(null); Thread.Sleep(2); } }
            var until = Stopwatch.StartNew(); while (until.Elapsed.TotalSeconds < 60 && all.Any(v => v.Now == null)) { Turn(null); Thread.Sleep(2); }
            int inside = all.Count(v => v.Now != null); var took = new List<double>(); var run = Stopwatch.StartNew(); int turns = 0;
            // Everybody walks a step in some direction fifteen times a second and says something now and then, as a game would.
            while (run.Elapsed.TotalSeconds < 20)
            {
                if (turns % 4 == 0) foreach (var v in all) if (v.Now != null) { double a = dice.NextDouble() * Math.PI * 2; v.Stand(new Point(v.At.X + 0.25 * Math.Cos(a), v.At.Y + 0.25 * Math.Sin(a)), 0, (float)a, Gait.Walk); if (dice.Next(400) == 0) v.Say("Good day to you."); }
                Turn(took); turns++; Thread.Sleep(Math.Max(0, 16 - (int)took[^1]));
            }
            took.Sort(); said.Add($"{size} players ({inside} inside): a turn takes {took.Average():0.0} ms on average, {took[(int)(took.Count * 0.99)]:0.0} ms at worst in a hundred, {took[^1]:0.0} ms at the very worst; {turns / run.Elapsed.TotalSeconds:0} turns a second; the worst hour of the land took {host.WorstHour:0} ms.");
            File.WriteAllLines(Environment.GetEnvironmentVariable("CROWD_OUT") ?? Path.Combine(Path.GetTempPath(), "crowd.txt"), said);
        }
        foreach (var v in all) v.Dispose();
    }
}
