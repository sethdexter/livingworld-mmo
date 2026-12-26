using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using LivingWorld.Net;

/// <summary>Asking a router to let friends in, tried on one that is made up here and answers as real ones do.</summary>
public class Routers
{
    /// <summary>A router on this computer. Knows says what address it has on the internet; the rest is how it behaves.</summary>
    sealed class Made : IDisposable
    {
        readonly UdpClient _calls = new(new IPEndPoint(IPAddress.Loopback, 0)); readonly TcpListener _orders = new(IPAddress.Loopback, 0); readonly CancellationTokenSource _stop = new();
        public string Knows = "81.2.69.142", Taken = "", Sends = ""; public bool NoHours, No; public readonly List<string> Asked = new(); public string Open = ""; public int Lease = -1;
        public IPEndPoint At => (IPEndPoint)_calls.Client.LocalEndPoint!; int Port => ((IPEndPoint)_orders.LocalEndpoint).Port;
        public Made() { _orders.Start(); _ = Calls(); _ = Orders(); }
        async Task Calls() { try { while (true) { var c = await _calls.ReceiveAsync(_stop.Token); if (Encoding.ASCII.GetString(c.Buffer).StartsWith("M-SEARCH")) await _calls.SendAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nCACHE-CONTROL: max-age=120\r\nLocation: {(Sends != "" ? Sends : $"http://127.0.0.1:{Port}/root.xml")}\r\nST: x\r\n\r\n"), c.RemoteEndPoint); } } catch (Exception) { } }
        async Task Orders() { try { while (true) { using var c = await _orders.AcceptTcpClientAsync(_stop.Token); await One(c.GetStream()); } } catch (Exception) { } }
        async Task One(NetworkStream s)
        {
            var got = new StringBuilder(); var b = new byte[4096]; int need = -1; string head = "";
            while (true) { int n = await s.ReadAsync(b); if (n == 0) break; got.Append(Encoding.UTF8.GetString(b, 0, n)); int end = got.ToString().IndexOf("\r\n\r\n"); if (end < 0) continue; head = got.ToString()[..end]; need = Regex.Match(head, @"Content-Length: (\d+)", RegexOptions.IgnoreCase) is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0; if (got.Length >= end + 4 + need) break; }
            string all = got.ToString(), say; int code = 200; string Of(string name) => Regex.Match(all, $"<{name}>([^<]*)</{name}>").Groups[1].Value;
            if (head.StartsWith("GET")) say = "<?xml version=\"1.0\"?><root xmlns=\"urn:schemas-upnp-org:device-1-0\"><device><deviceList><device><serviceList><service><serviceType>urn:schemas-upnp-org:service:WANIPConnection:1</serviceType><controlURL>/ctl/IPConn</controlURL></service></serviceList></device></deviceList></device></root>";
            else
            {
                string what = Regex.Match(head, "SOAPAction: \"urn:schemas-upnp-org:service:WANIPConnection:1#(\\w+)\"").Groups[1].Value; lock (Asked) Asked.Add(what); string inside = ""; int no = 0;
                switch (what)
                {
                    case "GetSpecificPortMappingEntry": if (Taken == "") no = 714; else inside = $"<NewInternalClient>{Taken}</NewInternalClient>"; break;
                    case "GetExternalIPAddress": inside = $"<NewExternalIPAddress>{Knows}</NewExternalIPAddress>"; break;
                    case "AddPortMapping": if (No) no = 606; else if (NoHours && Of("NewLeaseDuration") != "0") no = 725; else { Lease = int.Parse(Of("NewLeaseDuration")); Open = $"{Of("NewProtocol")} {Of("NewExternalPort")} to {Of("NewInternalClient")}:{Of("NewInternalPort")}"; } break;
                    case "DeletePortMapping": Open = ""; break;
                }
                code = no == 0 ? 200 : 500; say = no == 0 ? $"<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\"><s:Body><u:{what}Response xmlns:u=\"urn:schemas-upnp-org:service:WANIPConnection:1\">{inside}</u:{what}Response></s:Body></s:Envelope>"
                    : $"<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\"><s:Body><s:Fault><detail><UPnPError xmlns=\"urn:schemas-upnp-org:control-1-0\"><errorCode>{no}</errorCode></UPnPError></detail></s:Fault></s:Body></s:Envelope>";
            }
            await s.WriteAsync(Encoding.UTF8.GetBytes($"HTTP/1.1 {code} x\r\nContent-Type: text/xml\r\nContent-Length: {Encoding.UTF8.GetByteCount(say)}\r\nConnection: close\r\n\r\n{say}"));
        }
        public Router Ask(int lease = 3600) { var r = new Router(24610, lease, At, new[] { IPAddress.Loopback }); for (int i = 0; i < 800 && !r.Known; i++) Thread.Sleep(10); Assert.True(r.Known); return r; }
        public void Dispose() { _stop.Cancel(); _calls.Dispose(); _orders.Stop(); }
    }

    [Theory, InlineData(false), InlineData(true)]
    public void ARouterLetsFriendsInForAsLongAsTheLandIsOpen(bool noHours)
    {
        using var made = new Made { NoHours = noHours }; var r = made.Ask(); Assert.Equal("81.2.69.142", r.Outside); Assert.Equal("UDP 24610 to 127.0.0.1:24610", made.Open); Assert.Equal(noHours ? 0 : 3600, made.Lease);
        r.Dispose(); Assert.Equal("", made.Open); Assert.Null(r.Outside);
    }

    [Fact]
    public void ItIsAskedAgainBeforeTheTimeRunsOut()
    {
        using var made = new Made(); using var r = made.Ask(1); Thread.Sleep(1200); lock (made.Asked) Assert.InRange(made.Asked.Count(a => a == "AddPortMapping"), 3, 6);
    }

    [Theory, InlineData("100.72.3.4"), InlineData("192.168.0.2"), InlineData("10.1.1.1")]
    public void WhereAProviderSharesAnAddressNothingIsOpenedAndTheySaySo(string shared)
    {
        using var made = new Made { Knows = shared }; using var r = made.Ask(); Assert.Null(r.Outside); Assert.Contains("shares one address", r.Says); Assert.Equal("", made.Open);
    }

    [Fact]
    public void APortThatIsAnotherComputersStaysTheirs()
    {
        using var made = new Made { Taken = "192.168.1.44" }; var r = made.Ask(); Assert.Null(r.Outside); Assert.Contains("192.168.1.44", r.Says); r.Dispose(); Assert.DoesNotContain("AddPortMapping", made.Asked); Assert.DoesNotContain("DeletePortMapping", made.Asked);
    }

    [Fact]
    public void ARouterThatRefusesOrDoesNotSayIsNotBelieved()
    {
        using var no = new Made { No = true }; using (var r = no.Ask()) { Assert.Null(r.Outside); Assert.Contains("606", r.Says); }
        using var odd = new Made { Knows = "<b>your address</b>" }; using (var r = odd.Ask()) { Assert.Null(r.Outside); Assert.Contains("does not say at which address", r.Says); }
    }

    /// <summary>Whoever answers cannot send this computer elsewhere.</summary>
    [Theory, InlineData("http://169.254.169.254/latest"), InlineData("http://localhost:1/root.xml"), InlineData("file:///etc/passwd"), InlineData("nonsense")]
    public void NobodyIsSentElsewhereByAnAnswer(string elsewhere)
    {
        using var made = new Made { Sends = elsewhere }; using var r = made.Ask(); Assert.Null(r.Outside); Assert.Contains("No router answered", r.Says); Assert.Empty(made.Asked);
    }
}
