// Players who press whatever they are offered, at random, for a long time: looks for errors, lost coins, dropped lines and growing memory.
// Arguments: seed, players, seconds, seconds per hour. The server is shut and opened again every third of the way.
using System.Diagnostics; using LivingWorld.Net; using LivingWorld.Sim;
int A(int i, int or) => args.Length > i ? int.Parse(args[i]) : or; int seed = A(0, 1), n = A(1, 16), secs = A(2, 500), hour = A(3, 2);
string file = $"/tmp/soak/land-{seed}/s.land"; if (Directory.Exists(Path.GetDirectoryName(file))) Directory.Delete(Path.GetDirectoryName(file)!, true);
var rnd = new Random(seed); var said = new Dictionary<string, int>(); var pressed = new Dictionary<string, int>(); var gone = new Dictionary<string, int>();
void Log(string s) { if (s.StartsWith("Player")) return; var k = s.Length > 300 ? s[..300] : s; said[k] = said.GetValueOrDefault(k) + 1; if (said[k] == 1) Console.WriteLine("  server: " + s); }
Host Open() => new(new HostOptions { Port = 0, Years = 12, Seed = seed, SecondsPerHour = hour, File = file, SaveEvery = 25, MostPlayers = n + 2, Wolves = true }, Log);
var h = Open(); var bots = Enumerable.Range(0, n).Select(_ => new Bot { Secret = Visit.NewSecret() }).ToArray();  string[] names = Lots.Parts.Select(p => p.Piece).Distinct().ToArray(); var all = Stopwatch.StartNew(); double last = 0, told = 0, worst = 0; int opened = 0, backs = 0;
void Bye(Bot b) { b.V?.Dispose(); b.V = null; }
while (all.Elapsed.TotalSeconds < secs)
{
    double now = all.Elapsed.TotalSeconds, dt = now - last; last = now; var s = Stopwatch.StartNew(); h.Step(); worst = Math.Max(worst, s.Elapsed.TotalMilliseconds);
    if (now > secs * (opened + 1) / 3.0 && opened < 2) { opened++; using (h) h.Run(new CancellationToken(true)); long c = h.Realm.CountCoins(); h = Open(); if (h.Realm.CountCoins() != c) Console.WriteLine($"BAD coins {c} before shutting, {h.Realm.CountCoins()} after"); foreach (var b in bots) Bye(b); }
    foreach (var b in bots)
    {
        if (b.V == null) { if (now > b.Next) { b.V = new Visit("127.0.0.1", h.Port, b.Secret); b.In = false; b.V.Put += at => b.At = at; b.V.Told += t => b.Word = t; b.Next = now + 1; } continue; }
        b.V.Step(dt); if (b.V.Gone is { } why) { gone[why] = gone.GetValueOrDefault(why) + 1; if (gone[why] == 1) Console.WriteLine($"  {now:0}s gone: {why} after '{b.Did}'"); Bye(b); b.Next = now + 2; continue; }
        if (b.V.Now == null) continue; if (!b.In) { b.In = true; b.At = b.V.At; b.Goal = b.At; backs++; }
        if (now > b.Stood + 0.07)
        {
            double d = Map.Distance(b.At, b.Goal), step = Math.Min(d, 4 * Math.Min(0.2, now - b.Stood)); b.Stood = now; if (d > 0.1 && b.V.Stands.Doing == Busy.None) b.At = Map.Between(b.At, b.Goal, step / d); b.V.Stand(b.At, 0, (float)(rnd.NextDouble() * 6), d > 0.1 ? Gait.Run : Gait.Stand);
        }
        if (now < b.Next) continue; b.Next = now + 0.25 + rnd.NextDouble() * 1.2; string did;
        if (b.V.Page?.Box is { } box && rnd.Next(3) > 0)
        {
            did = rnd.Next(8) switch { 0 or 1 when box.Yours.Length > 0 => $"put:{(int)box.Yours[rnd.Next(box.Yours.Length)].What}:{rnd.Next(5)}", 2 when box.Theirs.Length > 0 => $"lift:{(int)box.Theirs[rnd.Next(box.Theirs.Length)].What}:{rnd.Next(4)}", 3 => $"coins:{rnd.Next(-50, 100)}", 4 when box.Pledges.Length > 0 => $"want:{box.Pledges[rnd.Next(box.Pledges.Length)].Id}", 5 => "even", 6 when rnd.Next(5) == 0 => "clear", _ => $"shake:{box.Stamp}" };
            b.V.Do(did);
        }
        else if (b.V.Page is { } page && rnd.Next(12) > 0 && page.Lines.SelectMany(l => l.Knobs).Where(k => k.Can).ToArray() is { Length: > 0 } knobs) { did = knobs[rnd.Next(knobs.Length)].Id; b.V.Do(did); }
        else switch (rnd.Next(24))
        {
            case < 6: did = "use"; if (b.V.Stands.Doing == Busy.Fell) did = "cut:1"; else if (b.V.Stands.Prompt.StartsWith("F  fell")) did = FormattableString.Invariant($"tree:1.5:{b.V.At.X}:{b.V.At.Y}"); b.V.Do(did); break;
            case < 14: { did = "walk"; var near = b.V.About.Values.ToArray(); var things = b.V.Things; b.Goal = near.Length > 0 && rnd.Next(3) > 0 ? near[rnd.Next(near.Length)] is var q ? new Point(q.X + 0.6, q.Y) : b.At : things.Length > 0 && rnd.Next(2) == 0 ? things[rnd.Next(things.Length)] is var t ? new Point(t.X, t.Y + 1) : b.At : new Point(b.At.X + rnd.Next(-60, 61), b.At.Y + rnd.Next(-60, 61)); break; }
            case 14: did = new[] { "mine", "land", "shop", "horse", "arm" }[rnd.Next(5)]; b.V.Do(did); break;
            case 15: did = rnd.Next(2) == 0 ? "hunt" : "gather"; b.V.Do(did); break;
            case < 19: did = "strike"; b.V.Strike((float)(rnd.NextDouble() * 6.28)); break;
            case 19: did = "guard"; b.V.Guard(rnd.Next(2) == 0); break;
            case < 22: { string piece = names[rnd.Next(names.Length)]; did = "put " + piece; b.V.PutUp(b.V.Who, piece, (float)(Math.Round(b.At.X / 2) * 2 + rnd.Next(-2, 3) * 2), (float)-(Math.Round(b.At.Y / 2) * 2 + rnd.Next(-2, 3) * 2), 0, rnd.Next(4)); break; }
            case 22: if (b.V.Built.Count > 0) { var k = b.V.Built.Keys.ElementAt(rnd.Next(b.V.Built.Count)); did = "take"; b.V.TakeDown(k.Yard, k.X, k.Z, 0); } else did = "nothing"; break;
            default: if (rnd.Next(6) == 0) { did = "leave"; Bye(b); b.Next = now + rnd.Next(1, 20); } else { did = "say"; b.V.Say("Well met."); } break;
        }
        b.Did = did; string kind = did.Split(':')[0]; pressed[kind] = pressed.GetValueOrDefault(kind) + 1;
    }
    if (now > told + 60) { told = now; var c = h.Clock; Console.WriteLine($"{now:0}s hour {c.Hour}, players {h.Players}, people {h.Realm.People}, memory {GC.GetTotalMemory(true) / 1000000} MB, worst step {worst:0} ms, coins {(h.Realm.CountCoins() == h.Realm.CoinsBrought ? "right" : $"WRONG {h.Realm.CountCoins()} for {h.Realm.CoinsBrought}")}, came in {backs}, put back {h.PutBack}"); worst = 0; }
    Thread.Sleep(3);
}
Console.WriteLine("pressed: " + string.Join(", ", pressed.OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value}"))); Console.WriteLine("gone: " + string.Join(" | ", gone.Select(p => $"{p.Value}x {p.Key}"))); Console.WriteLine("log lines more than once: " + string.Join(" | ", said.Where(p => p.Value > 1).Select(p => $"{p.Value}x {p.Key}"))); h.Dispose();
sealed class Bot { public required string Secret; public Visit? V; public bool In; public Point At, Goal; public double Next, Stood; public string Did = "", Word = ""; }
