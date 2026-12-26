using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Xml;
using System.Xml.Linq;
namespace LivingWorld.Net;

/// <summary>
/// Asks the router of the house to let one UDP port through to this computer, so that friends can come from the internet, and takes it back
/// when it is disposed of. It is done only when a player asks for it. Most home routers understand this (UPnP); it can be switched off there.
/// Nothing outside the house is asked: the router itself knows the address the house has on the internet.
/// What a router says is taken from the network, so none of it is trusted: only a router that is near is spoken to, at the address it answered from.
/// </summary>
public sealed class Router : IDisposable
{
    const int Most = 1 << 18; const string Wants = "urn:schemas-upnp-org:service:";
    readonly int _port, _lease; readonly IPEndPoint _ask; readonly IPAddress[] _from; readonly CancellationTokenSource _stop = new(); readonly Task _runs;
    readonly HttpClient _http = new(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = Most };
    volatile string? _outside; volatile string _says = "Asking your router to let others in from the internet…"; volatile bool _known;

    /// <summary>What friends type to come from the internet. Null as long as they cannot, or if the router will not say.</summary>
    public string? Outside => _outside;
    /// <summary>How it stands, for whoever asked.</summary>
    public string Says => _says;
    /// <summary>Whether the router has answered, or nobody has.</summary>
    public bool Known => _known;

    /// <param name="port">The port of the server on this computer, and of the house on the internet.</param>
    /// <param name="ask">Whom to call out to, if not every router on the network, and from which addresses of this computer. For tests.</param>
    public Router(int port, int lease = 3600, IPEndPoint? ask = null, IPAddress[]? from = null)
    {
        _port = port; _lease = lease; _ask = ask ?? new(IPAddress.Parse("239.255.255.250"), 1900); _from = from ?? Address.Here().Select(IPAddress.Parse).ToArray(); _runs = Task.Run(Run);
    }

    /// <summary>A door in the router: where it takes orders, which kind it is, and which address of this computer it knows.</summary>
    sealed record Gate(Uri At, string Kind, IPAddress Me);
    /// <summary>The router has refused, with its own number for why.</summary>
    sealed class Refused(int code) : Exception($"The router refused ({code}).") { public int Code => code; }

    async Task Run()
    {
        Gate? open = null;
        try
        {
            var gate = await Find(); if (gate == null) { Tell(null, "No router answered. If it has a setting called UPnP, switch that on, or let the port through by hand."); return; }
            var there = await Try(gate, "GetSpecificPortMappingEntry", Which()); if (there != null && there.GetValueOrDefault("NewInternalClient") is { Length: > 0 } other && other != gate.Me.ToString()) { Tell(null, $"Your router already lets port {_port} through to another computer, {(IPAddress.TryParse(other, out var o) ? o.ToString() : "it does not say which")}."); return; }
            var said = await Try(gate, "GetExternalIPAddress"); string? outside = said != null && IPAddress.TryParse(said.GetValueOrDefault("NewExternalIPAddress"), out var ip) && ip.AddressFamily == AddressFamily.InterNetwork && !ip.Equals(IPAddress.Any) ? ip.ToString() : null;
            // The provider has put a router of its own before this one, which nobody here can ask for anything.
            if (outside != null && Shared(IPAddress.Parse(outside))) { Tell(null, "Your internet provider shares one address among several homes, so nobody can reach you from outside this way. Ask the provider for an address of your own, or let a friend open the land."); return; }
            int lease = _lease;
            while (true)
            {
                try { await Do(gate, "AddPortMapping", Which().Concat(new[] { ("NewInternalPort", _port.ToString()), ("NewInternalClient", gate.Me.ToString()), ("NewEnabled", "1"), ("NewPortMappingDescription", "Living World"), ("NewLeaseDuration", lease.ToString()) }).ToArray()); }
                catch (Refused e) when (e.Code == 725 && lease > 0) { lease = 0; continue; }       // it knows no hours, only until it is taken back
                open = gate;
                Tell(outside == null ? null : _port == Protocol.Port ? outside : $"{outside}:{_port}", outside == null ? "Your router lets friends in from the internet, but does not say at which address. A page that shows your internet address will tell you." : "Your router lets friends in from the internet.");
                await Task.Delay(lease == 0 ? Timeout.InfiniteTimeSpan : TimeSpan.FromSeconds(lease / 3.0), _stop.Token);
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
        catch (Refused e) { Tell(null, e.Code == 718 ? $"Your router already lets port {_port} through to another computer." : $"Your router will not let others in when a game asks for it (it says {e.Code}). The port can still be let through by hand."); }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or SocketException or XmlException or UriFormatException or InvalidOperationException) { Tell(null, "Your router could not be made to understand. The port can still be let through by hand."); }
        finally
        {
            // Tried even if the last word with the router went wrong: a door is not left open behind them.
            if (open != null) try { using var last = new CancellationTokenSource(3000); await Do(open, "DeletePortMapping", Which(), last.Token); } catch (Exception) { }
            _outside = null;
        }
    }
    void Tell(string? outside, string says) { _outside = outside; _says = says; _known = true; }
    (string, string)[] Which() => new[] { ("NewRemoteHost", ""), ("NewExternalPort", _port.ToString()), ("NewProtocol", "UDP") };
    /// <summary>An address that is not the house's own on the internet: one of a network in a house, or of those a provider keeps to itself (100.64 to 100.127).</summary>
    static bool Shared(IPAddress a) { var b = a.GetAddressBytes(); return b[0] == 100 && b[1] is >= 64 and < 128 || b[0] == 10 || b[0] == 127 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] is >= 16 and < 32 || b[0] == 169 && b[1] == 254; }

    /// <summary>Calls out from every address this computer has, and takes the first router that can do it.</summary>
    async Task<Gate?> Find()
    {
        var calls = new List<Task<Gate?>>(); foreach (var me in _from) calls.Add(Find(me));
        while (calls.Count > 0) { var done = await Task.WhenAny(calls); calls.Remove(done); if (await done is { } gate) return gate; }
        return null;
    }
    async Task<Gate?> Find(IPAddress me)
    {
        try
        {
            using var line = new UdpClient(new IPEndPoint(me, 0)); using var enough = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token); enough.CancelAfter(4000); var asked = new HashSet<Uri>();
            // A call may be lost, so it is made twice.
            for (int i = 0; i < 2; i++) foreach (int kind in new[] { 1, 2 }) await line.SendAsync(Encoding.ASCII.GetBytes($"M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: urn:schemas-upnp-org:device:InternetGatewayDevice:{kind}\r\n\r\n"), _ask, enough.Token);
            while (true)
            {
                UdpReceiveResult got; try { got = await line.ReceiveAsync(enough.Token); } catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset) { continue; }
                string? where = Encoding.ASCII.GetString(got.Buffer).Split('\n').FirstOrDefault(l => l.StartsWith("LOCATION:", StringComparison.OrdinalIgnoreCase))?[9..].Trim();
                if (!Nearby.IsNear(got.RemoteEndPoint.Address) || !Uri.TryCreate(where, UriKind.Absolute, out var at) || !Of(at, got.RemoteEndPoint.Address) || asked.Count >= 8 || !asked.Add(at)) continue;
                try { if (Read(await _http.GetStringAsync(at, enough.Token), at) is var (order, kind) && Of(order, got.RemoteEndPoint.Address)) return new(order, kind, me); }
                catch (Exception e) when (e is HttpRequestException or XmlException or UriFormatException || e is OperationCanceledException && !enough.IsCancellationRequested) { }
            }
        }
        catch (Exception e) when (e is OperationCanceledException or SocketException) { _stop.Token.ThrowIfCancellationRequested(); return null; }
    }
    static bool Of(Uri at, IPAddress who) => at.Scheme == "http" && IPAddress.TryParse(at.Host, out var a) && a.Equals(who);

    static XDocument Parse(string text) { using var from = XmlReader.Create(new StringReader(text), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = Most }); return XDocument.Load(from); }
    static (Uri, string)? Read(string text, Uri at)
    {
        var all = Parse(text); string? root = all.Descendants().FirstOrDefault(e => e.Name.LocalName == "URLBase")?.Value.Trim(); var from = string.IsNullOrEmpty(root) ? at : new Uri(root);
        foreach (string kind in new[] { "WANIPConnection:2", "WANIPConnection:1", "WANPPPConnection:1" })
            foreach (var s in all.Descendants().Where(e => e.Name.LocalName == "service"))
                if (s.Elements().FirstOrDefault(e => e.Name.LocalName == "serviceType")?.Value.Trim() == Wants + kind && s.Elements().FirstOrDefault(e => e.Name.LocalName == "controlURL")?.Value.Trim() is { Length: > 0 } order) return (new Uri(from, order), Wants + kind);
        return null;
    }

    /// <summary>As <see cref="Do"/>, for what may well be refused. Null if it was.</summary>
    async Task<Dictionary<string, string>?> Try(Gate gate, string what, params (string Name, string Value)[] with) { try { return await Do(gate, what, with); } catch (Refused) { return null; } }
    Task<Dictionary<string, string>> Do(Gate gate, string what, params (string Name, string Value)[] with) => Do(gate, what, with, _stop.Token);
    async Task<Dictionary<string, string>> Do(Gate gate, string what, (string Name, string Value)[] with, CancellationToken stop)
    {
        XNamespace soap = "http://schemas.xmlsoap.org/soap/envelope/", kind = gate.Kind;
        var order = new XElement(soap + "Envelope", new XAttribute(XNamespace.Xmlns + "s", soap), new XAttribute(soap + "encodingStyle", "http://schemas.xmlsoap.org/soap/encoding/"), new XElement(soap + "Body", new XElement(kind + what, new XAttribute(XNamespace.Xmlns + "u", kind), with.Select(w => new XElement(w.Name, w.Value)))));
        using var asks = new HttpRequestMessage(HttpMethod.Post, gate.At) { Content = new StringContent("<?xml version=\"1.0\"?>\r\n" + order.ToString(SaveOptions.DisableFormatting), Encoding.UTF8, "text/xml") }; asks.Headers.TryAddWithoutValidation("SOAPAction", $"\"{gate.Kind}#{what}\"");
        using var back = await _http.SendAsync(asks, stop); string text = await back.Content.ReadAsStringAsync(stop);
        if (!back.IsSuccessStatusCode) { int code = (int)back.StatusCode; try { if (int.TryParse(Parse(text).Descendants().FirstOrDefault(e => e.Name.LocalName == "errorCode")?.Value, out int own)) code = own; } catch (XmlException) { } throw new Refused(code); }
        var said = new Dictionary<string, string>(); foreach (var e in Parse(text).Descendants().Where(e => !e.HasElements)) said[e.Name.LocalName] = e.Value.Trim(); return said;
    }

    /// <summary>Has the router shut the port again, and waits for that a few seconds at most.</summary>
    public void Dispose() { _stop.Cancel(); try { _runs.Wait(4000); } catch (AggregateException) { } if (_runs.IsCompleted) _http.Dispose(); }
}
