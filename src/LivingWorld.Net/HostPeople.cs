using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LiteNetLib;
using LiteNetLib.Utils;
using LivingWorld.Sim;
namespace LivingWorld.Net;

// Who the players are in the land, and what they ask to do there. One of them is let in at the gate at a time, so that two who want
// the same loaf are served one after the other. Dealings.cs has what may be done.
public sealed partial class Host
{
    /// <summary>What everybody new comes with. Counted as brought into the land, like what any newcomer brings.</summary>
    public const long NewcomersCoins = 500;
    /// <summary>A player who has been here before: which of the land's settlers they are, and where they stood.</summary>
    sealed record Known(int Who, double X, double Y);
    static string Hidden(string secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    Guest Enter(NetPeer peer, int id)
    {
        string secret = _knocked[peer]; Settler who; Point at;
        lock (_gate)
        {
            // A land put back from an older copy may not know somebody any more. They begin again.
            if (_known.TryGetValue(secret, out var k) && k.Who < Realm.Settlers.Count) { who = Realm.Settlers[k.Who]; at = new Point(k.X, k.Y); }
            else { who = Realm.Settle(NewcomersCoins); at = Arrival(); }
            who.Lodges = false;
        }
        return new Guest { Peer = peer, Id = id, At = at, Secret = secret, Deals = new Dealings(_frames, who) };
    }

    /// <summary>Whoever is away is taken to have found bed and board: nobody starves or freezes because they went to work.</summary>
    void Leaves(Guest g) { lock (_gate) { g.Deals.Me.Lodges = true; Note(g); } }
    void Note(Guest g) => _known[g.Secret] = new(Realm.Settlers.ToList().IndexOf(g.Deals.Me), g.At.X, g.At.Y);

    string Book() { lock (_gate) foreach (var g in _guests.Values) Note(g); return JsonSerializer.Serialize(_known); }
    void Remember()
    {
        if (_o.File == null || !File.Exists(_o.File + ".players")) return;
        try { foreach (var (secret, k) in JsonSerializer.Deserialize<Dictionary<string, Known>>(File.ReadAllText(_o.File + ".players"))!) if (k.Who >= 0) _known[secret] = k; } catch (JsonException) { _log("Nobody can be known again: the list of players could not be read."); }
        foreach (var k in _known.Values) if (k.Who < Realm.Settlers.Count) Realm.Settlers[k.Who].Lodges = true;
    }

    double _seenAt;
    /// <summary>Does what the players have asked for, and five times a second tells them how they stand.</summary>
    void See(double delta)
    {
        foreach (var g in _guests.Values) g.Asks = Math.Min(10, g.Asks + delta * 8);
        bool look = _time >= _seenAt + 0.2; if (!look && _guests.Values.All(g => g.Wants.Count == 0)) return;
        // If the coming hour is being worked out this moment, it waits for the next step rather than hold up everybody's feet.
        if (!Monitor.TryEnter(_gate)) return;
        try
        {
            if (look) _seenAt = _time;
            foreach (var g in _guests.Values)
            {
                var d = g.Deals; d.At = g.At; d.Now = _now; d.Part = _part; bool did = g.Wants.Count > 0; if (!did && !look) continue;
                while (g.Wants.TryDequeue(out var what)) d.Do(what, _time);
                d.Goes(_time);
                if (did || d.Reading && _time >= g.PagedAt + 1 || !d.Reading && g.Shown != null) ShowPage(g);
                var s = d.Stands(); if (s != g.Stood) { g.Stood = s; var w = new NetDataWriter(); w.Put((byte)Tells.Stands); w.Put(s.Prompt); w.Put(s.Purse); w.Put(s.Way); w.Put((float)s.To.X); w.Put((float)s.To.Y); w.Put((byte)s.Doing); Send(g, w); }
                if (d.Word() is { } word) { var w = new NetDataWriter(); w.Put((byte)Tells.Word); w.Put(word); Send(g, w); }
            }
        }
        finally { Monitor.Exit(_gate); }
    }
    void ShowPage(Guest g)
    {
        g.PagedAt = _time; var page = g.Deals.Write(); string? now = page == null ? null : page.Title + "\n" + page.Note + "\n" + string.Join("\n", page.Lines.Select(l => l.Text + "|" + string.Join("|", l.Knobs)));
        if (now == g.Shown) return; g.Shown = now; Send(g, Protocol.PackPage(page));
    }
}
