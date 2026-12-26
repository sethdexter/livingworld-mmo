namespace LivingWorld.Net;

/// <summary>Where a server is, as somebody writes it down for a friend: "192.168.1.20", "play.example.org:24611" or "[fe80::1]:24610".</summary>
public static class Address
{
    /// <summary>Reads it as it was typed or pasted. False if it cannot be an address; without a port it is the usual one.</summary>
    public static bool Read(string text, out string host, out int port)
    {
        host = text.Trim(); port = Protocol.Port; string after = "";
        if (host.StartsWith('[')) { int shut = host.IndexOf(']'); if (shut < 0) return false; after = host[(shut + 1)..]; host = host[1..shut]; if (after != "" && after[0] != ':') return false; }
        else if (host.IndexOf(':') is >= 0 and var at && at == host.LastIndexOf(':')) { after = host[at..]; host = host[..at]; }       // with more than one it is an address of the newer kind, and has no port
        if (after != "" && (!int.TryParse(after.AsSpan(1), System.Globalization.NumberStyles.None, null, out port) || port is < 1 or > 65535)) return false;
        return Uri.CheckHostName(host) != UriHostNameType.Unknown;
    }

    /// <summary>What to look into when nobody answers at an address, for whoever tried it.</summary>
    public static string NoAnswer(string host, int port)
    {
        string where = port == Protocol.Port ? host : $"{host}:{port}", from; bool known = System.Net.IPAddress.TryParse(host, out var a); if (known && System.Net.IPAddress.IsLoopback(a!)) return "No server answers there.";
        from = known && Nearby.IsNear(a!) ? "That is an address in your own house: it works only on the same network. Ask whoever opened the land whether it is still open, and whether Windows on their computer lets the game through its firewall."
            : $"Ask whoever opened the land whether it is still open, whether their router lets UDP port {port} through (the page \"Play with others\" can ask the router for it), and whether Windows on their computer lets the game through its firewall.";
        return $"Nobody answers at {where}. {from}";
    }

    /// <summary>The addresses other computers in the same house can reach this one at.</summary>
    public static string[] Here() => Nets().Select(a => a.Address.ToString()).Distinct().ToArray();
    /// <summary>
    /// Where a call reaches everybody on each network this computer is on. A call to everybody at once leaves Windows by one network only,
    /// which may be one that only programs on the computer use.
    /// </summary>
    internal static System.Net.IPAddress[] Everybody() => Nets().Select(a =>
    {
        byte[] b = a.Address.GetAddressBytes(), m = a.IPv4Mask.GetAddressBytes(); for (int i = 0; i < 4; i++) b[i] |= (byte)~m[i]; return new System.Net.IPAddress(b);
    }).Distinct().ToArray();
    static IEnumerable<System.Net.NetworkInformation.UnicastIPAddressInformation> Nets() => System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up && n.NetworkInterfaceType != System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
        .Select(n => n.GetIPProperties()).OrderByDescending(p => p.GatewayAddresses.Count)        // what leads to the outside comes first, what only programs on this computer use comes last
        .SelectMany(p => p.UnicastAddresses).Where(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !a.Address.ToString().StartsWith("169.254."));
}
