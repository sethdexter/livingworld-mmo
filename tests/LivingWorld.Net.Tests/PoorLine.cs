using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using LivingWorld.Net;
using LivingWorld.Sim;
using static SharedLand;

/// <summary>The same land over a bad connection: every message takes a while, some overtake others and some never come.</summary>
public class PoorLine
{
    /// <summary>The way between one game and the server: a delay each way, some more by chance, and a share that is lost.</summary>
    internal sealed class Way : IDisposable
    {
        readonly UdpClient _in = new(new IPEndPoint(IPAddress.Loopback, 0)), _out = new(new IPEndPoint(IPAddress.Loopback, 0)); readonly CancellationTokenSource _stop = new(); readonly Random _dice = new(7); IPEndPoint? _game; int _lost;
        public int Port => ((IPEndPoint)_in.Client.LocalEndPoint!).Port; public int Lost => _lost;
        /// <summary>True while nothing at all gets through.</summary>
        public volatile bool Cut;
        public Way(int server, int delay, int jitter, double loss)
        {
            var to = new IPEndPoint(IPAddress.Loopback, server); Run(_in, async b => await _out.SendAsync(b, to), r => _game = r); Run(_out, async b => { if (_game != null) await _in.SendAsync(b, _game); }, _ => { });
            void Run(UdpClient from, Func<byte[], Task> on, Action<IPEndPoint> who) => Task.Run(async () =>
            {
                while (!_stop.IsCancellationRequested)
                {
                    var r = await from.ReceiveAsync(_stop.Token); who(r.RemoteEndPoint); int wait; lock (_dice) { if (Cut || _dice.NextDouble() < loss) { _lost++; continue; } wait = delay + _dice.Next(jitter + 1); }
                    _ = Task.Run(async () => { try { await Task.Delay(wait); await on(r.Buffer); } catch (ObjectDisposedException) { } });
                }
            });
        }
        public void Dispose() { _stop.Cancel(); _in.Dispose(); _out.Dispose(); }
    }
    /// <summary>As far away as the other side of an ocean, over bad wireless: a quarter of a second there and back, and one in twenty lost.</summary>
    internal static Way Bad(Host host) => new(host.Port, 100, 50, 0.05);

    [Fact]
    public void ARunnerIsNotPutBackAndIsSeenToRunSmoothly()
    {
        using var host = Land(); using var wa = Bad(host); using var wb = Bad(host); using var a = new Visit("127.0.0.1", wa.Port); using var b = new Visit("127.0.0.1", wb.Port); var both = new[] { a, b }; var t = Stopwatch.StartNew();
        Assert.True(Until(host, both, () => Met(host, a, b) && a.Stands.Purse != "", 60), $"{a.Gone} {b.Gone}"); Assert.True(t.Elapsed.TotalSeconds < 30, $"{t.Elapsed.TotalSeconds:0.0} s to get in");
        var field = SharedFights.Field(host); SharedFights.Place(host, a, field); SharedFights.Place(host, b, new(field.X + 10, field.Y)); Until(host, both, () => false, 1); int puts = host.PutBack; var gaps = new List<double>(); double heard = -1; var clock = Stopwatch.StartNew(); int number = host.NumberOf(b.Me, a.Me); Assert.NotEqual(0, number);
        b.Saw += s => { if (s.Id != number) return; double now = clock.Elapsed.TotalSeconds; if (heard >= 0) gaps.Add(now - heard); heard = now; }; double sent = 0, far = 0;
        // Eight seconds at a run, up and down.
        Until(host, both, () => { double now = clock.Elapsed.TotalSeconds; if (now > sent + 1 / 15.0) { sent = now; far = now * Protocol.Fastest % 40; if (far > 20) far = 40 - far; a.Stand(new(field.X, field.Y + far), 0, 0, Gait.Run); } return now > 8; });
        Assert.Equal(puts, host.PutBack); Assert.Null(a.Gone); gaps.Sort(); Assert.True(gaps.Count > 55, $"heard {gaps.Count} times"); Assert.True(gaps[(int)(gaps.Count * 0.95)] < 0.26, $"19 of 20 gaps under {gaps[(int)(gaps.Count * 0.95)]:0.00} s, longest {gaps[^1]:0.00}"); Assert.InRange(b.Unsteady, 0.03, 0.3);
        Assert.True(Until(host, both, () => { a.Stand(new(field.X, field.Y + far), 0, 0, Gait.Stand); return Mate(host, b, a) is { } m && Math.Abs(m.Y - field.Y - far) < 0.05; }, 5)); Assert.True(wa.Lost + wb.Lost > 20);
    }

    [Fact]
    public void WhatIsAskedForIsDoneOnceAndTheTalkArrives()
    {
        using var host = Land(); using var wa = Bad(host); using var wb = Bad(host); using var a = new Visit("127.0.0.1", wa.Port); using var b = new Visit("127.0.0.1", wb.Port); var both = new[] { a, b };
        Assert.True(Until(host, both, () => Met(host, a, b) && a.Stands.Purse != "", 60)); var ann = host.Realm.Settlers[a.Me - 1]; var bob = host.Realm.Settlers[b.Me - 1]; var field = SharedFights.Field(host); SharedFights.Place(host, a, field); SharedFights.Place(host, b, new(field.X + 1.5, field.Y), field);
        ann.Take(Ware.Bread, 9); Until(host, both, () => false, 1.5); Assert.True(Until(host, both, () => a.Stands.Prompt.Contains("speak to whoever"))); a.Do("use"); Assert.True(Until(host, both, () => a.Page != null)); long hers = ann.Coins; Assert.True(Until(host, both, () => b.Stands.Prompt.Contains("speak to whoever"))); b.Do("use"); a.Do("coins:100"); Assert.True(Until(host, both, () => b.Page?.Box?.TheirCoins == 100 && a.Page?.Box?.Can == true, 5)); b.Do($"shake:{b.Page!.Box!.Stamp}"); Assert.True(Until(host, both, () => a.Page?.Box?.TheyShook == true, 5)); a.Do($"shake:{a.Page!.Box!.Stamp}"); Assert.True(Until(host, both, () => ann.Coins == hers - 100)); Until(host, both, () => false, 1.5); Assert.Equal(hers - 100, ann.Coins);
        var heard = new List<string>(); b.Said += (_, x) => heard.Add(x); for (int i = 0; i < 5; i++) { a.Say($"word {i}"); Until(host, both, () => false, 0.8); } Assert.True(Until(host, both, () => heard.Count == 5, 5)); Assert.Equal(new[] { "word 0", "word 1", "word 2", "word 3", "word 4" }, heard);
        // And a blow falls, once.
        a.Do("close"); ann.GiveArm(); a.Do("arm"); Assert.True(Until(host, both, () => a.Stands.Arm == Arm.Axe)); a.Strike(0); Assert.True(Until(host, both, () => bob.Health < 100, 4)); int left = bob.Health; Until(host, both, () => false, 1.5); Assert.Equal(left, bob.Health);
    }

    [Fact]
    public void AShortBreakIsWaitedOutAndALongOneIsNot()
    {
        using var host = Land(); using var way = new Way(host.Port, 40, 10, 0); using var a = new Visit("127.0.0.1", way.Port); var one = new[] { a }; Assert.True(Until(host, one, () => a.Now != null && a.Stands.Purse != "", 40)); var home = a.At; double sent = 0; var t = Stopwatch.StartNew();
        // Five seconds of nothing, while they walk on. They are where they walked to when the line is back.
        way.Cut = true; bool Walks() { double now = t.Elapsed.TotalSeconds; if (now > sent + 0.066) { sent = now; a.Stand(new(home.X + Math.Min(5, now), home.Y), 0, 0, Gait.Walk); } return false; }
        Until(host, one, Walks, 5); way.Cut = false; int puts = host.PutBack; Until(host, one, Walks, 3); Assert.Null(a.Gone); Assert.Equal(1, host.Players); Assert.Equal(puts, host.PutBack);
        way.Cut = true; Assert.True(Until(host, one, () => a.Gone != null && host.Players == 0, 20)); Assert.Equal("The line to the server is lost.", a.Gone); Assert.True(a.Dropped);
    }

    [Fact]
    public void WhoeverComesBackBeforeTheServerHasNoticedIsLetIn()
    {
        using var host = Land(); string secret = Visit.NewSecret(); using var way = new Way(host.Port, 20, 5, 0); using var a = new Visit("127.0.0.1", way.Port, secret); Assert.True(Until(host, new[] { a }, () => a.Now != null, 40)); int who = a.Who; long coins = host.Realm.Settlers[who].Coins;
        // While the first is still heard from, a second window is not let in.
        using (var twin = new Visit("127.0.0.1", host.Port, secret)) { Assert.True(Until(host, new[] { a, twin }, () => twin.Gone != null)); Assert.Contains("another window", twin.Gone); Assert.False(twin.Dropped); }
        way.Cut = true; Until(host, new[] { a }, () => false, 4.5); Assert.Equal(1, host.Players); using var again = new Visit("127.0.0.1", host.Port, secret);
        Assert.True(Until(host, new[] { again }, () => again.Now != null && again.Stands.Purse != ""), again.Gone); Assert.Equal(1, host.Players); Assert.Equal(who, again.Who); Assert.Equal(coins, host.Realm.Settlers[who].Coins); Until(host, new[] { again }, () => false, 8); Assert.Equal(1, host.Players); Assert.Null(again.Gone);
    }
}
