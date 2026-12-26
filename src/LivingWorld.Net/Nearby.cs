using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using LiteNetLib;
using LiteNetLib.Utils;
namespace LivingWorld.Net;

/// <summary>A land open to others on the same network, as far as its server says before anybody comes in.</summary>
public readonly record struct OpenLand(string Host, int Port, int Year, int Here, bool Fits);

/// <summary>
/// Finds the lands that are open in the same house: calls out to every computer on the network now and then, and lists whoever answers.
/// A server answers nobody further away, and never with more than it was sent, so that it cannot be used to flood others.
/// </summary>
public sealed class Nearby : IDisposable
{
    const string Calls = "living-world?", Answers = "living-world!"; const double Every = 2, Silent = 7;
    readonly EventBasedNetListener _ears = new(); readonly NetManager _net; readonly int _port; double _time, _askAt, _lookAt; volatile IPAddress[] _all = Array.Empty<IPAddress>(); volatile string[]? _own; readonly Dictionary<(string, int), (OpenLand Land, double At)> _lands = new();

    /// <summary>Those that have answered of late.</summary>
    public IReadOnlyList<OpenLand> Lands { get; private set; } = Array.Empty<OpenLand>();

    public Nearby(int port = Protocol.Port)
    {
        _port = port; _net = new NetManager(_ears) { AutoRecycle = true, UnconnectedMessagesEnabled = true, IPv6Enabled = false };
        _ears.ConnectionRequestEvent += r => r.Reject();
        _ears.NetworkReceiveUnconnectedEvent += (from, said, how) =>
        {
            if (how != UnconnectedMessageType.BasicMessage || !IsNear(from.Address)) return;
            try { if (said.GetString(20) != Answers) return; bool fits = said.GetBool(); int year = said.GetInt(), here = said.GetUShort(); var key = (from.Address.ToString(), from.Port); if (_lands.Count < 20 || _lands.ContainsKey(key)) _lands[key] = (new(key.Item1, key.Item2, year, here, fits), _time); } catch (Exception) { }
        };
        _net.Start();
    }

    /// <summary>Call it every frame.</summary>
    public void Step(double delta)
    {
        _time += delta; _net.PollEvents();
        // Which networks there are is asked away from the screen, since Windows may take its time over it.
        if (_time >= _lookAt) { _lookAt = _time + 20; Task.Run(() => { try { _own = Address.Here(); _all = Address.Everybody(); } catch (NetworkInformationException) { _own ??= Array.Empty<string>(); } }); }
        if (_time >= _askAt)
        {
            _askAt = _time + Every; var w = new NetDataWriter(); w.Put(Calls); w.Put(Protocol.Key); try { _net.SendBroadcast(w, _port); } catch (SocketException) { }       // on no network
            foreach (var a in _all.Append(IPAddress.Loopback)) try { _net.SendUnconnectedMessage(w, new IPEndPoint(a, _port)); } catch (SocketException) { }
        }
        foreach (var (key, l) in _lands) if (_time > l.At + Silent) _lands.Remove(key);
        // A land on this very computer answers once for each of its addresses. It is listed once, by the one that others can use, if there is one.
        if (_own is not { } own) return; int Rank(string at) => Array.IndexOf(own, at) is >= 0 and var i ? i : own.Length; bool Own(OpenLand l) => own.Contains(l.Host) || IPAddress.Parse(l.Host) is var a && IPAddress.IsLoopback(a);
        var now = _lands.Values.Select(l => l.Land).GroupBy(l => Own(l) ? (":", l.Port) : (l.Host, l.Port)).Select(g => g.MinBy(l => Rank(l.Host))).OrderBy(l => l.Host, StringComparer.Ordinal).ThenBy(l => l.Port).ToArray(); if (!now.SequenceEqual(Lands)) Lands = now;
    }
    public void Dispose() => _net.Stop();

    /// <summary>The server's half: what to say to whoever calls, or null for nothing.</summary>
    internal static NetDataWriter? Answer(IPEndPoint from, NetDataReader said, UnconnectedMessageType how, int year, int here)
    {
        if (how is not (UnconnectedMessageType.Broadcast or UnconnectedMessageType.BasicMessage) || !IsNear(from.Address)) return null; string key; try { if (said.GetString(20) != Calls) return null; key = said.GetString(100); } catch (Exception) { return null; }
        if (key.Length < 12) return null; var w = new NetDataWriter(); w.Put(Answers); w.Put(key == Protocol.Key); w.Put(year); w.Put((ushort)here); return w;
    }

    /// <summary>Whether an address is one that only computers on the same network have.</summary>
    internal static bool IsNear(IPAddress a)
    {
        if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4(); if (IPAddress.IsLoopback(a)) return true; if (a.AddressFamily != AddressFamily.InterNetwork) return a.IsIPv6LinkLocal || a.IsIPv6UniqueLocal;
        var b = a.GetAddressBytes(); return b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] is >= 16 and < 32 || b[0] == 169 && b[1] == 254 || Address.Here().Contains(a.ToString());
    }
}
