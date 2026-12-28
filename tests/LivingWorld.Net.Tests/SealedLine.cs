using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using LiteNetLib;
using LivingWorld.Net;
using static SharedLand;

public class SealedLine
{
    /// <summary>Somebody on the way between a game and the server, who hears all of it and may change it.</summary>
    sealed class Listener : IDisposable
    {
        readonly UdpClient _in = new(new IPEndPoint(IPAddress.Loopback, 0)), _out = new(new IPEndPoint(IPAddress.Loopback, 0)); readonly List<byte[]> _all = new(); readonly CancellationTokenSource _stop = new(); IPEndPoint? _game; public Func<byte[], byte[]?> Down = b => b;
        public int Port => ((IPEndPoint)_in.Client.LocalEndPoint!).Port;
        public Listener(int server)
        {
            var to = new IPEndPoint(IPAddress.Loopback, server);
            Task.Run(async () => { while (!_stop.IsCancellationRequested) { var r = await _in.ReceiveAsync(_stop.Token); _game = r.RemoteEndPoint; Keep(r.Buffer); await _out.SendAsync(r.Buffer, to); } });
            Task.Run(async () => { while (!_stop.IsCancellationRequested) { var r = await _out.ReceiveAsync(_stop.Token); Keep(r.Buffer); if (_game != null && Down(r.Buffer) is { } b) await _in.SendAsync(b, _game); } });
        }
        void Keep(byte[] b) { lock (_all) _all.Add(b); }
        public bool Heard(string text) { var what = Encoding.UTF8.GetBytes(text); lock (_all) return _all.Any(b => b.AsSpan().IndexOf(what) >= 0); }
        public int Count { get { lock (_all) return _all.Count; } }
        public void Dispose() { _stop.Cancel(); _in.Dispose(); _out.Dispose(); }
    }

    [Fact]
    public void AWhisperATalkAndAYellEachCarryTheirOwnWayAndAWallBreaksTheWords()
    {
        Assert.True(Protocol.Whispers < Protocol.Talks && Protocol.Talks < Protocol.Yells); Assert.Equal(Protocol.Yells, Protocol.Carries(2)); Assert.Equal(Protocol.Whispers, Protocol.Carries(0));
        string said = "The chest is under the stairs and the key hangs by the door", through = Protocol.Broken(said, 7);
        Assert.Equal(through, Protocol.Broken(said, 7)); Assert.Contains("…", through); Assert.NotEqual(said, through); Assert.Contains(through.Split(' '), w => w != "…" && said.Contains(w));
        using var host = Land(); string secret = Visit.NewSecret(); using var a = new Visit("127.0.0.1", host.Port, secret); (int Who, int Loud, string Text)? heard = null; a.Spoke += (who, loud, t) => heard = (who, loud, t);
        Assert.True(Until(host, new[] { a }, () => a.Now != null, 40), a.Gone); a.Say("/y Wolves at the fold!"); Assert.True(Until(host, new[] { a }, () => heard != null)); Assert.Equal((0, 2, "Wolves at the fold!"), heard!.Value);
        heard = null; a.Say("/w not so loud"); Assert.True(Until(host, new[] { a }, () => heard != null)); Assert.Equal((0, 0, "not so loud"), heard!.Value);
    }

    [Fact]
    public void WhoeverListensHearsNeitherWordsNorSecrets()
    {
        using var host = Land(); using var spy = new Listener(host.Port); string secret = Visit.NewSecret(); using var a = new Visit("127.0.0.1", spy.Port, secret); string? heard = null; a.Said += (_, t) => heard = t;
        Assert.True(Until(host, new[] { a }, () => a.Now != null, 40), a.Gone); a.Say("The chest is under the stairs."); Assert.True(Until(host, new[] { a }, () => heard != null)); Assert.Equal("The chest is under the stairs.", heard);
        Assert.True(spy.Count > 20); Assert.False(spy.Heard("under the stairs")); Assert.False(spy.Heard(secret)); Assert.True(spy.Heard("living-world"));      // the last shows that it does listen
    }

    [Fact]
    public void AServerThatIsNotTheOneWeKnowIsToldNothing()
    {
        string dir = Directory.CreateTempSubdirectory().FullName, file = Path.Combine(dir, "land");
        try
        {
            byte[] key; using (var host = Land(file: file)) { using var a = new Visit("127.0.0.1", host.Port); Assert.True(Until(host, new[] { a }, () => a.Now != null, 40)); key = a.ServerKey!; host.Run(new CancellationToken(true)); }
            using (var host = Land(file: file)) { using var a = new Visit("127.0.0.1", host.Port, server: key); Assert.True(Until(host, new[] { a }, () => a.Now != null, 40), a.Gone); }
            using (var other = Land()) { using var a = new Visit("127.0.0.1", other.Port, server: key); Assert.True(Until(other, new[] { a }, () => a.Gone != null)); Assert.Contains("not the server", a.Gone); Assert.Equal(0, other.Players); }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void WhatIsChangedOrSentAgainIsNotTaken()
    {
        using var a = Sealed.NewKey(); using var b = Sealed.NewKey(); byte[] said = Sealed.Said(Sealed.Shown(a), Sealed.Shown(b)); using var game = Sealed.Agree(a, Sealed.Shown(b), said, false); using var server = Sealed.Agree(b, Sealed.Shown(a), said, true); var words = Encoding.UTF8.GetBytes("Well met.");
        var one = game.Seal(words, DeliveryMethod.ReliableOrdered); Assert.Equal(words, server.Open(one, DeliveryMethod.ReliableOrdered)); Assert.ThrowsAny<CryptographicException>(() => server.Open(one, DeliveryMethod.ReliableOrdered));
        var two = game.Seal(words, DeliveryMethod.ReliableOrdered); Assert.NotEqual(one, two); two[3] ^= 1; Assert.ThrowsAny<CryptographicException>(() => server.Open(two, DeliveryMethod.ReliableOrdered)); two[3] ^= 1; Assert.Equal(words, server.Open(two, DeliveryMethod.ReliableOrdered));
        var x = game.Seal(words, DeliveryMethod.Sequenced); var y = game.Seal(words, DeliveryMethod.Sequenced); Assert.Equal(words, server.Open(y, DeliveryMethod.Sequenced)); Assert.Null(server.Open(x, DeliveryMethod.Sequenced)); Assert.Null(server.Open(y, DeliveryMethod.Sequenced));
        Assert.ThrowsAny<CryptographicException>(() => game.Open(game.Seal(words, DeliveryMethod.ReliableOrdered), DeliveryMethod.ReliableOrdered));        // nor does our own come back to us as theirs
    }
}

public class Passwords
{
    [Fact]
    public void OnlyWhoeverKnowsThePasswordComesInAndGuessingIsShutOut()
    {
        using var host = new Host(new HostOptions { Port = 0, Years = 1, Password = "blackthorn" }); string? Try(string password) { using var v = new Visit("127.0.0.1", host.Port, password: password); Assert.True(Until(host, new[] { v }, () => v.Now != null || v.Gone != null, 40)); Assert.False(v.Dropped); return v.Gone; }
        Assert.Contains("asks for a password", Try("")); Assert.Contains("not the password", Try("Blackthorn")); Assert.Equal(0, host.Players); Assert.Empty(host.Realm.Settlers);
        Assert.Null(Try("blackthorn"));         // which forgives what was wrong before
        for (int i = 0; i < 5; i++) Assert.Contains("not the password", Try("guess " + i)); Assert.Contains("Too many", Try("blackthorn")); Assert.Single(host.Realm.Settlers);
    }
}
