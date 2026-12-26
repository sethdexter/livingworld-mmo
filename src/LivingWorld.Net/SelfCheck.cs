using System.Diagnostics;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>
/// Opens a small land on this computer, comes into it twice as a player would, and says step by step what works here. It is for a computer
/// the game has not been tried on: the line, the lock on it, the password, the way over the house's own network, saving and coming back.
/// It keeps to a folder of its own, which is gone afterwards, so no land of the player's is touched.
/// </summary>
public static class SelfCheck
{
    const string Password = "only for the check";

    /// <param name="dir">Where the land of the check may be written. It gets a folder of its own in there.</param>
    /// <returns>True if everything the game needs works. What only might matter is said, and is no failure.</returns>
    public static bool Run(string dir, Action<string> say)
    {
        bool all = true; var home = Path.Combine(dir, "living-world-check-" + Guid.NewGuid().ToString("N")[..8]);
        bool Step(string what, bool well, string? why = null) { say($"{(well ? "ok    " : "FAILED")}  {what}{(well || why == null ? "" : ": " + why)}"); all &= well; return well; }
        void Note(string what) => say($"note    {what}");
        try
        {
            Directory.CreateDirectory(home); var o = new HostOptions { Years = 1, File = Path.Combine(home, "check.land"), Password = Password };
            string me = Visit.NewSecret(); byte[]? key; Point left; int year;
            using (var open = new Opened(o, Note))
            {
                Step($"a land is open at port {open.Port}", true);
                using (var stranger = new Visit("127.0.0.1", open.Port, password: "a wrong one")) Step("a wrong password is refused", Until(() => stranger.Gone != null, 20, stranger) && stranger.Now == null, "it was let in, or never answered");
                using var a = new Visit("127.0.0.1", open.Port, me, password: Password);
                if (!Step("a player comes in", Until(() => a.Now != null, 40, a), a.Gone ?? "no land came")) return false;
                // The second comes by the address a friend in the same house would use, if this computer has one.
                var here = Address.Here(); if (here.Length == 0) Note("this computer is on no network, so the second player comes by the short way");
                using var b = new Visit(here.Length > 0 ? here[0] : "127.0.0.1", open.Port, password: Password);
                if (!Step($"another comes in{(here.Length > 0 ? " by the address for friends in the same house" : "")}", Until(() => b.Now != null, 40, a, b), b.Gone ?? "no land came")) return false;
                using (var looks = new Nearby(open.Port))
                {
                    var t = Stopwatch.StartNew(); double last = 0; bool seen = Until(() => { double now = t.Elapsed.TotalSeconds; looks.Step(now - last); last = now; return looks.Lands.Any(l => l.Port == open.Port && l.Fits); }, 6, a, b);
                    if (seen) Step("the land is found without typing an address", true); else Note("the land is not found by itself here, so friends in the same house have to type its address");
                }
                // They may have arrived out of earshot of each other, so one walks up to the other.
                string? heard = null; b.Said += (_, text) => heard = text; var from = a.At; var to = b.At; double far = Math.Max(Map.Distance(from, to), 0.1), said = 0; var walk = Stopwatch.StartNew();
                Step("one walks up to the other and is heard", Until(() =>
                {
                    double t = walk.Elapsed.TotalSeconds, part = Math.Min(1, t * 5 / far); a.Stand(Map.Between(from, to, part), 0, 1, part < 1 ? Gait.Run : Gait.Stand); if (part >= 1 && t > said + 1) { said = t; a.Say("Well met."); }
                    return heard == "Well met.";
                }, 20 + far / 5, a, b), a.Gone ?? b.Gone ?? "nothing was heard");
                key = a.ServerKey; left = to; year = open.Year; Note($"the way there and back takes {Math.Max(a.Ping, b.Ping)} ms");
            }
            if (!Step("the land is saved when it is shut", File.Exists(o.File), "there is no file")) return false;
            using (var again = new Opened(o, Note))
            {
                using var a = new Visit("127.0.0.1", again.Port, me, key, Password);
                Step("it opens again, and the player is back where they left", Until(() => a.Now != null, 40, a) && again.Year == year && Map.Distance(a.At, left) < 2, a.Gone ?? $"year {again.Year + 1}, {Map.Distance(a.At, left):0} m off");
            }
        }
        catch (Exception e) { Step("the check itself", false, $"{e.GetBaseException().GetType().Name}, {e.GetBaseException().Message}\n{e}"); }
        finally { try { if (Directory.Exists(home)) Directory.Delete(home, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Note($"its folder {home} could not be taken away: {e.Message}"); } }
        say(all ? "online check passed" : "online check FAILED"); return all;
    }

    static bool Until(Func<bool> so, double seconds, params Visit[] all)
    {
        var t = Stopwatch.StartNew(); double last = 0;
        while (t.Elapsed.TotalSeconds < seconds) { double now = t.Elapsed.TotalSeconds; foreach (var v in all) v.Step(now - last); last = now; if (so()) return true; Thread.Sleep(5); }
        return so();
    }

    /// <summary>A server on a thread of its own, as in the game. Its land is saved by the time it is put away.</summary>
    sealed class Opened : IDisposable
    {
        readonly Host _host; readonly Task _runs; readonly CancellationTokenSource _stop = new();
        public int Port { get; } public int Year { get; }
        public Opened(HostOptions o, Action<string> note)
        {
            try { _host = new Host(o); } catch (InvalidOperationException e) when (o.Port != 0) { note($"{e.Message} Another port is used for the check"); o.Port = 0; _host = new Host(o); }
            Port = _host.Port; Year = _host.Realm.Year; _runs = Task.Run(() => _host.Run(_stop.Token));
        }
        public void Dispose() { _stop.Cancel(); try { _runs.Wait(); } finally { _host.Dispose(); _stop.Dispose(); } }
    }
}
