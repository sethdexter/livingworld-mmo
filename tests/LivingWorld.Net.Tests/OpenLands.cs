using System.Net;
using LiteNetLib;
using LiteNetLib.Utils;
using LivingWorld.Net;
using static SharedLand;

public class OpenLands
{
    static NetDataReader Call(string word, string key) { var w = new NetDataWriter(); w.Put(word); w.Put(key); return new(w.CopyData()); }
    static readonly IPEndPoint Near = new(IPAddress.Parse("192.168.1.7"), 5000);

    [Fact]
    public void AnOpenLandIsFoundAndIsGoneFromTheListOnceItIsShut()
    {
        var host = Land(); using var looks = new Nearby(host.Port); int port = host.Port;
        void Go(Func<bool> so, bool open) { for (var end = DateTime.UtcNow.AddSeconds(5); !so() && DateTime.UtcNow < end; Thread.Sleep(10)) { if (open) host.Step(); looks.Step(0.05); } }
        Go(() => looks.Lands.Count > 0, true); var l = Assert.Single(looks.Lands); Assert.Equal((port, true, 0, host.Realm.Year + 1), (l.Port, l.Fits, l.Here, l.Year));
        host.Dispose(); Go(() => looks.Lands.Count == 0, false); Assert.Empty(looks.Lands);
    }

    [Fact]
    public void AServerAnswersOnlyThoseNearWhoAskAsAGameDoesAndNeverWithMoreThanItWasSent()
    {
        var call = Call("living-world?", Protocol.Key); int sent = call.AvailableBytes; var back = Nearby.Answer(Near, call, UnconnectedMessageType.Broadcast, 17, 2); Assert.NotNull(back); Assert.True(back!.Length <= sent);
        var other = Nearby.Answer(Near, Call("living-world?", "living-world of another make"), UnconnectedMessageType.Broadcast, 17, 2); Assert.NotNull(other); var said = new NetDataReader(other!.CopyData()); said.GetString(); Assert.False(said.GetBool());
        foreach (var far in new[] { "8.8.8.8", "172.32.0.1", "2001:db8::1", "::ffff:8.8.8.8" }) Assert.Null(Nearby.Answer(new(IPAddress.Parse(far), 5000), Call("living-world?", Protocol.Key), UnconnectedMessageType.Broadcast, 17, 2));
        Assert.NotNull(Nearby.Answer(Near, Call("living-world?", Protocol.Key), UnconnectedMessageType.BasicMessage, 17, 2)); Assert.Null(Nearby.Answer(new(IPAddress.Parse("8.8.8.8"), 5000), Call("living-world?", Protocol.Key), UnconnectedMessageType.BasicMessage, 17, 2)); Assert.Null(Nearby.Answer(Near, Call("who is there?", Protocol.Key), UnconnectedMessageType.Broadcast, 17, 2));
        Assert.Null(Nearby.Answer(Near, new NetDataReader(new byte[] { 9 }), UnconnectedMessageType.Broadcast, 17, 2)); Assert.Null(Nearby.Answer(Near, Call("living-world?", ""), UnconnectedMessageType.Broadcast, 17, 2));
    }
}
