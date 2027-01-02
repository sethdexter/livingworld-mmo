using System.Security.Cryptography;
using LiteNetLib;
using LiteNetLib.Utils;
using LivingWorld.Sim;
namespace LivingWorld.Net;

public sealed class HostOptions
{
    public int Port = Protocol.Port, Seed = 1, MostPlayers = 64;
    /// <summary>Whether a new land is one island. A land that is kept stays as it was made.</summary>
    public bool Island;
    /// <summary>How long an hour of the land takes. There is one clock for everybody, so nobody can stop it or skip.</summary>
    public double SecondsPerHour = 600;
    /// <summary>How many years a new land has behind it before anybody comes.</summary>
    public int Years = 5;
    /// <summary>The hour of the day a new land opens at.</summary>
    public int Opens = 7;
    /// <summary>Where the land is kept, or null not to keep it.</summary>
    public string? File;
    public double SaveEvery = 300;
    /// <summary>What somebody has to know to be let in, or nothing if anybody may come.</summary>
    public string Password = "";
    /// <summary>What a player who is killed by another lets fall. Change it here, or with --falls everything, goods or nothing.</summary>
    public Falls Falls = Falls.Everything;
    /// <summary>True if building by hand takes nothing from the pack. For trying things out.</summary>
    public bool FreeBuilding;
    /// <summary>For trying things out: somebody new has 100,000 in their purse.</summary>
    public bool Rich;
    /// <summary>Whether there are wolves and boar in the woods. A land that had none has them from the day it is opened with this.</summary>
    public bool Wolves, Travel, Dark;
    /// <summary>Somebody new begins as a grown son in a household of the land, with what it spares them, and not as a grown stranger with a purse.</summary>
    public bool Kin;
    /// <summary>For trying things out and for pictures: somebody new comes as a grown stranger with a bow, arrows, mail, cloth and a dose, by the post of a guard who watches a road if there is one.</summary>
    public bool Outfit;
    /// <summary>For trying it: who comes in has coins and a few planks, and stands in a place that has planks to sell.</summary>
    public bool Loads;
    /// <summary>For the pictures: newcomers have a horse, and stand by a herder on theirs.</summary>
    public bool Horses;
    /// <summary>For the same: the first who comes is a grown stranger with finished workshops in a village and stuff for a piece at each, and the others stand by.</summary>
    public bool Benches;
    /// <summary>For pictures: the first village has a mint open, and whoever comes has a forge beside it and silver.</summary>
    public bool Mint;
    /// <summary>For trying things out and for pictures: somebody new has a day's building agreed on a house that is going up, and comes to stand at its door.</summary>
    public bool Builds;
    /// <summary>For pictures: whoever joins has given their word on a day in a household's field, and stands on it.</summary>
    public bool DayWork;
    /// <summary>For the picture run: the first two newcomers stand by a passenger wagon, one with the whole wagon paid for, so that it goes in the morning, and one with a seat.</summary>
    public bool Rides;
    /// <summary>For looking at a wagon company: the first two who come have a finished wagon each by the largest market, and three of the village wait for a ride.</summary>
    public bool Company;
    /// <summary>For trying things out and for pictures: whoever is new carries what a tent takes, is hurt enough for sleep to mend, and stands on free ground at a village's edge, the next of them beside the first.</summary>
    public bool Camps;
    /// <summary>Puts whoever is new where robbers next stop somebody on the road, or by their camp, or by those who are held: for pictures.</summary>
    public string Robbers = "";
    /// <summary>For pictures: the land goes on, a day at a time, to a night that somebody spends beside a road for want of an inn, and whoever is new stands by them.</summary>
    public bool Roughs;
    /// <summary>For pictures: whoever comes new stands in the inn that has most company at that hour.</summary>
    public bool Taps;
    /// <summary>For pictures: the land goes on to a morning when somebody is out gathering the tax, and whoever comes new stands by a door they will call at. Acclaimed: they stand at their own door instead, and lead the village. Helps: a morning when whoever leads takes from the village's chest, beside it.</summary>
    public bool Rules, Acclaimed, Helps;
    /// <summary>With Rules: a morning when a guard goes with whoever gathers it. Acclaimed: they stand by somebody they could take on as a guard.</summary>
    public bool Guarded;
    /// <summary>For pictures: the land has somebody who leads a village and is away, and whoever comes new stands by its chest while the steward looks to it.</summary>
    public bool Steward;
    /// <summary>Whether death is for good: on in every land that is played, off in the tests. Off: what would have been a death is counted and they come round.</summary>
    public bool DeathIsFinal;
}

/// <summary>
/// The one place where the land runs when it is shared. It steps the simulation by its own clock, sends each player what is about
/// them, and holds where every player is: a player's game says where it would like to be, and is put back if that cannot be.
/// </summary>
public sealed partial class Host : IDisposable
{
    /// <summary>Somebody at the gate: the line to them once it is sealed, and who they say they are, once they have said it.</summary>
    sealed class Knock { public required byte[] Key; public Sealed? Line; public string? Who; public double At; }
    /// <summary>A player who is here now.</summary>
    sealed class Guest
    {
        public float[]? SeamLeft;
        public required NetPeer Peer; /* How others last saw them, for the body they leave. */ public (Figure Figure, ushort Seed) Worn; public required int Id; public required Sealed Line; public bool Rode;
        /// <summary>Their line is gone, and there is nobody left to tell anything.</summary>
        public bool Gone;
        /// <summary>The open doors of the land's own buildings they were last told of.</summary>
        public int[] DoorsTold = Array.Empty<int>();
        /// <summary>The outlines they were last told of. Null if there were none.</summary>
        public byte[]? Marks;
        public Point At; public float Up, Facing; public Gait Gait; public double SlySince;
        /// <summary>How far they may still go before they have gone too fast, in metres.</summary>
        public double Leave = 4; public int Puts, Stepped; public double Says = 4, NotedAt = -99;
        /// <summary>Up to where their steps have worn the ground.</summary>
        public Point? Trod; public Treading.Stride Stride = new();
        /// <summary>Whether there was no way out on foot from where they are, when that was last looked at.</summary>
        public bool ShutIn; public double ShutInAt = -9;
        /// <summary>The last hour they have been sent.</summary>
        public Frame Sent = Nothing;
        /// <summary>What everybody has been sent who has just come. One for all, so that the land is packed once for whoever comes in the same hour.</summary>
        internal static readonly Frame Nothing = new();
        /// <summary>What they themselves go by in <see cref="LookAbout"/>, everybody they see, the numbers those go by, and who has just gone out of sight.</summary>
        public long Face; public readonly Dictionary<long, Beheld> Sees = new(); public readonly HashSet<ushort> Taken = new(); public readonly List<(ushort Id, int At)> Lost = new();
        /// <summary>Who they are in the land, and the secret by which they are known again.</summary>
        public required string Secret; public required Dealings Deals;
        public Standing? Stood; public string? Shown; public Thing[] Laid = Array.Empty<Thing>(); public required Brawl Brawl; public float? Blow; public double BlowAt;
        public double PagedAt, AimedAt = -9, Asks = 10; public byte[]? Aims, Bag; public Point[][] Pegged = Array.Empty<Point[]>(); public double PeggedAt = -9; public Point WildAt; public int HowledAt = -9; public double DangerAt; public readonly Queue<string> Wants = new();
        /// <summary>Which of the land's settlers they are, what they have asked of the builder's hand, what they have put up on this visit, and what they have been told stands.</summary>
        public required int Who; public double Hands = 12; public readonly Queue<Wish> Wishes = new(); public readonly List<(Yard Yard, Lot Lot, Laid Piece)> Built = new(); public readonly Dictionary<Lot, (int Keeper, int Version, bool May, int Doors)> Shows = new();
    }

    readonly HostOptions _o; readonly Action<string> _log; readonly NetManager _net; readonly EventBasedNetListener _ears = new();
    readonly Dictionary<NetPeer, Guest> _guests = new(); readonly Dictionary<NetPeer, Knock> _knocked = new(); readonly ECDsa _self; readonly Dictionary<string, Known> _known = new(); readonly object _gate = new(); readonly Random _dice = new();
    readonly RealmFrames _frames; Frame _now, _ready = null!; Task<Frame>? _next; bool _hasReady; double _part; int _ids;
    double _time, _savedAt; Task? _saving; readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew(); double _last;
    readonly List<(Frame Was, Frame Now, byte[] Bytes)> _packed = new();

    public Realm Realm => _frames.Realm;
    /// <summary>For looking on from outside: what goes out, how long the busiest hour took to work out, how many are here.</summary>
    public long BytesOut { get; private set; } public double WorstHour { get; private set; } public int Players => _guests.Count; public int LargestJoin { get; private set; } public int PutBack { get; private set; }
    public int Port => _net.LocalPort;
    public (long Hour, double Part) Clock => (Protocol.HourOf(_now), _part);

    public Host(HostOptions options, Action<string>? log = null)
    {
        _o = options; _log = log ?? (_ => { }); _yards.Bars = Bars;
        Kept? kept = _o.File != null ? Keeping.Load(_o.File, out _) : null;
        if (kept != null) { _frames = kept.Land; _now = kept.Shown; _part = kept.Part; if (kept.Ahead != null) _next = Task.FromResult(kept.Ahead); _o.Seed = kept.Seed; _frames.HourSeconds = _o.SecondsPerHour; _log($"The land of seed {_o.Seed} goes on, in year {Realm.Year + 1}."); }
        else
        {
            var realm = new Realm(new RealmOptions { Seed = _o.Seed, Island = _o.Island, Wolves = _o.Wolves, Dark = _o.Dark, Coaches = _o.Travel }); _frames = new RealmFrames(realm); _log($"A new land, seed {_o.Seed}. Letting {_o.Years} years go by.");
            _frames.HourSeconds = _o.SecondsPerHour; _frames.Skip(_o.Years * World.DaysPerYear * 24 + _o.Opens, r => { if (r.Day % (5 * World.DaysPerYear) == 0) _log($"The land is growing: {r.Day / World.DaysPerYear} of {_o.Years} years gone by."); return false; });
            // A first day lived hour by hour, so that everybody is where their days have taken them, and then on until the dark finds somebody on the road.
            // For the picture run: the whole wagon is paid for by whoever comes first, and the land goes on to the hour before it leaves.
            Coach? Idle() => Realm.CoachList.FirstOrDefault(c => Realm.CoachAt(c.Stand, 0.1) == c && c.At == c.Home && Realm.CoachGoes(c).Any()); if (_o.Rides) for (int d = 0; d < 3 * World.DaysPerYear && Idle() == null; d++) _frames.Skip(24);
            if (_o.Rides && Idle() is { } idle)
            {
                var goes = Realm.CoachGoes(idle).First(); var rider = Realm.Settle(Math.Max(goes.Whole, goes.Seat) + 100); var mate = Realm.Settle(goes.Seat); _riders.Enqueue(rider); _riders.Enqueue(mate); _riderAt = new Point(idle.Stand.X + 2.5 * Math.Cos(idle.Facing + Math.PI / 2), idle.Stand.Y + 2.5 * Math.Sin(idle.Facing + Math.PI / 2)); string? no = Realm.TakeSeat(rider, idle, goes.To, true) ?? Realm.TakeSeat(mate, idle, goes.To, false); Frame? f = null;
                for (int h = 0; h < 96 && !(f != null && Realm.RodeToday(idle.Driver) is { } run && run.Day == f.Day && f.Hour % 24 >= run.Hour - 2); h++) f = _frames.Next();
                _log($"rides: the wagon of {Realm.Places[idle.Home].Name} stood at {idle.Stand.X:0}, {idle.Stand.Y:0}, paid to {Realm.Places[goes.To].Name}, {goes.Metres:0} m ({no ?? "paid"}); it leaves at {Realm.RodeToday(idle.Driver)?.Hour}, now hour {f?.Hour % 24}; {Realm.CoachList.Count} wagons in the land");
            }
            if (_o.Company)
            {
                var big = Realm.Places.Where(s => s.Living && s.Market.Seat == s.Id).OrderByDescending(s => s.Families.Count).First(); for (int k = 0; k < 2; k++) { var who = Realm.Settle(5000); if (Realm.OutfitWagon(who, big) is not { } own) break; _riders.Enqueue(who); }
                var mine = Realm.CoachList.First(c => c.Owner != null); _frames.Skip(24); Realm.OutfitRiders(mine, Realm.Offers(mine).OrderByDescending(o => o.Pays).First().To, 3); for (int h = 0; h < 24; h++) if (_frames.Next().Hour % 24 == 8) break;
                _log($"company: in {big.Name}, {string.Join("; ", Realm.Offers(mine).Select(o => $"to {Realm.Places[o.To].Name} {o.Metres:0} m, {o.Riders.Count} riders, {o.Kg:0} kg, {o.Pays} coins"))}");
            }
            if (_o.Roughs) for (int d = 0; d < 60 && (d == 0 || RoughTonight() == null); d++) for (int h = 0; h < 24; h++) _frames.Next();
            if (_o.Mint) Realm.OutfitMint();
            if (_o.Horses) Realm.OutfitHorse();
            _now = _frames.Next(); if (_o.Horses) for (int h = 0; h < 72 && !(_now.Hour is > 8 and < 14 && _now.Walkers.Any(w => w is { Rides: true, Works: true })); h++) _now = _frames.Next();
            if (_o.Rules) for (int h = 0; h < 60 * 24 && !(_now.Hour == 9 && Realm.Places.Any(LedInSight)); h++) _now = _frames.Next();
            if (_o.Acclaimed) while (_now.Hour != 10) _now = _frames.Next();
            if (_o.Steward) LeavesASteward();
            if (_o.Helps && !_o.Acclaimed) for (int h = 0; h < 960 * 24 && !Realm.Places.Any(AtIt); h++) _now = _frames.Next();
            if (_o.Robbers != "") for (int h = 0; h < 24 * (_o.Robbers is "hanged" or "cell" ? 1200 : 20) && !Shows(); h++) _now = _frames.Next();
        }
        if (_o.Wolves) Realm.Wolves = true; if (_o.Dark) Realm.DarkThings = true; if (_o.Travel) Realm.Coaches = true; Realm.DeathIsFinal = _o.DeathIsFinal; _self = Self(); _salt = SHA256.HashData(_self.ExportECPrivateKey()); _net = new NetManager(_ears) { AutoRecycle = true, UpdateTime = 10, DisconnectTimeout = 10_000, BroadcastReceiveEnabled = true, UnconnectedMessagesEnabled = true };
        _ears.ConnectionRequestEvent += r =>
        {
            int admitted = _guests.Count + _coming.Count;
            if (admitted >= _o.MostPlayers) { Refuse(r, "The land is full."); return; }
            if (_knocked.Count - admitted >= Math.Max(32, _o.MostPlayers * 2)) { Refuse(r, "The gate is busy. Try again in a moment."); return; }
            if (_wrong.TryGetValue(r.RemoteEndPoint.Address, out var bad) && bad.Times >= Guesses && _time < bad.At + ShutOut) { Refuse(r, "Too many wrong passwords. Try again in a minute."); return; }
            string? key = null; byte[]? theirs = null; try { key = r.Data.GetString(100); theirs = r.Data.GetBytesWithLength(); } catch (Exception) { }
            if (key != Protocol.Key || theirs is not { Length: > 0 and < 200 }) { Refuse(r, "This game and the land you want to join are different versions. You both need the same build."); return; }
            _knocked[r.Accept()] = new Knock { Key = theirs, At = _time };
        };
        _ears.NetworkReceiveUnconnectedEvent += (from, said, how) => { if (Nearby.Answer(from, said, how, Realm.Year + 1, _guests.Count) is { } back) _net.SendUnconnectedMessage(back, from); };
        _ears.PeerConnectedEvent += p => { try { Greet(p); } catch (CryptographicException) { p.Disconnect(); } }; _ears.PeerDisconnectedEvent += (p, why) => Drop(p, why.Reason.ToString());
        _ears.NetworkReceiveEvent += (p, from, _, how) => { try { if (_knocked.GetValueOrDefault(p)?.Line is { } line && line.Open(from.GetRemainingBytesSpan(), how) is { } said) { var words = new NetDataReader(said); if (_guests.TryGetValue(p, out var g)) Hear(g, words); else if (_knocked[p].Who == null) Admit(p, words); } } catch (Exception e) { _log($"A message made no sense, so its sender is out: {e.Message}"); p.Disconnect(); } };
        Remember(); RememberBuilt(); if (!_net.Start(_o.Port)) throw new InvalidOperationException($"Port {_o.Port} is taken. Is a server running already?");
        _log($"{Realm.People} people in {_now.Places.Length} places. Listening on port {Port}. An hour lasts {_o.SecondsPerHour:0.#} seconds.");
    }
    static void Refuse(ConnectionRequest r, string why) { var w = new NetDataWriter(); w.Put(why); r.Reject(w); }

    /// <summary>Runs until told to stop, then saves.</summary>
    public void Run(CancellationToken stop) { while (!stop.IsCancellationRequested) { Step(); Thread.Sleep(10); } Save(true); }

    /// <summary>Everything there is to do at this moment. Call it many times a second.</summary>
    public void Step()
    {
        double now = _clock.Elapsed.TotalSeconds, delta = Math.Min(now - _last, 0.5); _last = now; _time = now;
        _net.PollEvents(); if (_knocked.Count > _guests.Count) foreach (var (p, k) in _knocked.ToArray()) if (k.Who == null && _time > k.At + 10) p.Disconnect();       // came to the gate and said nothing
        _part += delta / _o.SecondsPerHour;
        if (!_hasReady && _next == null && _part > 0.4) _next = Task.Run(() => { var t = System.Diagnostics.Stopwatch.StartNew(); Frame f; lock (_gate) f = _frames.Next(); WorstHour = Math.Max(WorstHour, t.Elapsed.TotalMilliseconds); return f; });
        // The coming hour goes out as soon as it is known, so that every game has it when the hour turns.
        if (_next is { IsCompleted: true }) { _ready = _next.GetAwaiter().GetResult(); _next = null; _hasReady = true; if (_rebuilt) { _rebuilt = false; lock (_gate) { _frames.HomesNow(_ready); _frames.FieldsNow(_ready); _frames.CountersNow(_ready); } } foreach (var g in _guests.Values) SendHour(g, _ready); }
        if (_part >= 1)
        {
            if (_hasReady) { _now = _ready; _hasReady = false; _part = Math.Min(_part - 1, 0.3); }
            else _part = 1;
        }
        foreach (var g in _guests.Values) if (!g.Brawl.Fray.Swinging) g.Leave = Math.Min(g.Leave + delta * (g.Stood?.Along is { } with && (with.Riding || with.Cart || g.Deals.Doing == Busy.Drive) ? Protocol.RidesBy : Protocol.Fastest) * (1 + (g.Stood?.Swifter ?? 0)) * Treading.Quickens(1.0) * 1.1 * (g.Gait >= Gait.Crouch ? Protocol.SlyPace : g.Stood?.Along.Cart == true || g.Brawl.Fray.Wind.Spent && g.Stood?.Along.Riding != true && g.Deals.Doing != Busy.Drive ? Protocol.WalksOfARun : 1), g.Gait >= Gait.Crouch ? 2 : 12);
        Thawed(); ComeAndGo(); See(delta); Torches(delta); TellOfFolk(); ShowBuilt();
        if (_o.File != null && _time >= _savedAt + _o.SaveEvery && _next == null && _saving is not { IsCompleted: false }) { _savedAt = _time; Save(false); }
    }

    // ---- coming in ----

    /// <summary>The server's own key, by which a game knows it again. It is kept beside the land. A land that is not kept has a new one each time.</summary>
    ECDsa Self()
    {
        string? file = _o.File == null ? null : _o.File + ".key"; var key = ECDsa.Create(ECCurve.NamedCurves.nistP256); if (file == null) return key;
        if (File.Exists(file)) { key.ImportParameters(Sealed.ReadKey(File.ReadAllBytes(file))); return key; }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!); var how = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write }; if (!OperatingSystem.IsWindows()) how.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using (var to = new FileStream(file, how)) to.Write(key.ExportPkcs8PrivateKey()); return key;
    }
    /// <summary>Somebody has reached the gate. Both ends agree on keys before anything is said.</summary>
    void Greet(NetPeer peer)
    {
        if (!_knocked.TryGetValue(peer, out var k)) return; using var mine = Sealed.NewKey(); byte[] shown = Sealed.Shown(mine), said = Sealed.Said(k.Key, shown); k.Line = Sealed.Agree(mine, k.Key, said, true);
        var w = new NetDataWriter(); w.PutBytesWithLength(shown); w.PutBytesWithLength(_self.ExportSubjectPublicKeyInfo()); w.PutBytesWithLength(_self.SignHash(said)); peer.Send(w, DeliveryMethod.ReliableOrdered);
    }
    void Drop(NetPeer p, string why) { if (_guests.Remove(p, out var g)) { g.Gone = true; _leaving.Add(g); _log($"Player {g.Id} has left ({why}). {_guests.Count} here."); } if (_knocked.Remove(p, out var k)) k.Line?.Dispose(); }
    /// <summary>After so many wrong passwords from one address, nobody is let in from there for a while (seconds).</summary>
    const int Guesses = 5; const double ShutOut = 60; readonly Dictionary<System.Net.IPAddress, (int Times, double At)> _wrong = new();
    bool Knows(NetPeer peer, string password)
    {
        if (_o.Password == "") return true; if (CryptographicOperations.FixedTimeEquals(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(password)), SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(_o.Password)))) { _wrong.Remove(peer.Address); return true; }
        foreach (var (old, b) in _wrong) if (_time >= b.At + ShutOut) _wrong.Remove(old);
        _wrong[peer.Address] = (_wrong.GetValueOrDefault(peer.Address).Times + 1, _time); return false;
    }
    /// <summary>The first thing anybody says is who they are, and the password.</summary>
    void Admit(NetPeer peer, NetDataReader from)
    {
        string secret = from.GetString(64); if (secret.Length < 16) throw new InvalidDataException("nobody"); string who = Hidden(secret), password = from.GetString(Protocol.PasswordAtMost);
        if (!Knows(peer, password)) { var no = new NetDataWriter(); no.Put(password == "" ? "This land asks for a password." : "That is not the password of this land."); peer.Disconnect(no); return; }
        // Somebody whose line broke is back before the server has given up the old one. It has been silent for a while, or it would be another window.
        if (_knocked.FirstOrDefault(k => k.Value.Who == who).Key is { } old && old.TimeSinceLastPacket > 3000) { Drop(old, "they came back"); old.Disconnect(); }
        if (_knocked.Values.Any(k => k.Who == who)) { var w = new NetDataWriter(); w.Put("You are in this land already, from another window."); peer.Disconnect(w); return; }
        if (_guests.Count + _coming.Count >= _o.MostPlayers) { var full = new NetDataWriter(); full.Put("The land is full."); peer.Disconnect(full); return; }
        _knocked[peer].Who = who; _coming.Enqueue(peer);
    }

    /// <summary>Those who have been let in and are not in the land yet, and those whose line is gone and who are not out of it yet.</summary>
    readonly Queue<NetPeer> _coming = new(); readonly List<Guest> _leaving = new();
    /// <summary>All of an hour, as newcomers need it, packed away from everybody else's feet.</summary>
    (Frame Of, Task<byte[]> Bytes)? _whole;
    /// <summary>
    /// Whoever comes or goes changes the land, and so has to wait while an hour is worked out or the land is written down. They wait by
    /// themselves, a moment or two, and nobody else does.
    /// </summary>
    void ComeAndGo()
    {
        while (_coming.TryPeek(out var gone) && !_knocked.ContainsKey(gone)) _coming.Dequeue();
        if (_coming.Count == 0 && _leaving.Count == 0) return;
        if (_coming.Count > 0 && _whole?.Of != _now) { var now = _now; _whole = (now, Task.Run(() => Protocol.Pack(Guest.Nothing, now))); }
        if (!Monitor.TryEnter(_gate)) return;
        try
        {
            GoneNow(); if (_coming.Count == 0 || !_whole!.Value.Bytes.IsCompleted) return;
            if (!_packed.Exists(x => x.Was == Guest.Nothing && x.Now == _now)) _packed.Add((Guest.Nothing, _now, _whole.Value.Bytes.GetAwaiter().GetResult()));
            // One at a time, so that many who come at once do not make a long step between them.
            Come(_coming.Dequeue());
        }
        finally { Monitor.Exit(_gate); }
    }
    /// <summary>Those who have left are out of the land from here on. The gate is held.</summary>
    void GoneNow() { foreach (var g in _leaving) Leaves(g); _leaving.Clear(); }

    void Come(NetPeer peer)
    {
        var g = Enter(peer, ++_ids); NewFace(g); _guests[peer] = g;
        var w = new NetDataWriter(); w.Put((byte)Tells.Welcome); w.Put(g.Id); w.Put(g.Who); w.Put(_o.Seed); w.Put((float)_o.SecondsPerHour); w.Put((float)g.At.X); w.Put((float)g.At.Y); w.Put(Protocol.HourOf(_now)); w.Put((float)_part); w.Put(Realm.Land.Island); w.Put(Realm.Land.Rich);
        Send(g, w); Send(g, Protocol.PackGround(Realm.Land));
        SendHour(g, _now); if (_hasReady) SendHour(g, _ready); Stocks(g);
        _log($"Player {g.Id} has come, near {_now.Places.OrderBy(p => Map.Distance(p.Centre, g.At)).First().Name}. {_guests.Count} here.");
    }

    /// <summary>Somewhere dry and clear by the largest place.</summary>
    Point Arrival() => Clear(_now.Places.OrderByDescending(p => p.People).First().Centre);
    /// <summary>Somebody on the road with the cart whom the dark finds tonight with no inn near: they sleep beside the road.</summary>
    Journey? RoughTonight() => Realm.Families.Where(f => !f.Gone && f.Trip is { Stays: < 0 } t && (t.Homeward || t.Gone > 0) && t.Gone < t.Metres && t.BedDay != Realm.Day - 1 && Realm.Souls[t.Who].Alive).Select(f => f.Trip).FirstOrDefault();

    Point? _camp;
    /// <summary>Free ground at the edge of the biggest village, with room for a tent three steps north-west of it. For --camps.</summary>
    Point Camping(Settler who)
    {
        var v = Realm.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var c = v.Centre;
        // Beyond the last houses, with no roof near enough to hide it from above.
        for (int i = 0; i < 6000; i++) { double r = v.Streets.Reach + 6 + i * 0.05, a = i * 2.4; var p = new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a)); if (!v.Streets.OnPlot(p, 16) && Realm.WhyNotBuild(who, p) == null && Realm.WhyNotBuild(who, new Point(p.X + 3, p.Y - 3)) == null && Realm.WhyNoTent(who, new Point(p.X - 2.2, p.Y + 2.2)) == null) return p; }
        return Arrival();
    }
    Point Clear(Point centre)
    {
        for (int i = 0; i < 400; i++)
        {
            double a = 2 * Math.PI * _dice.NextDouble(), r = 6 + 10 * _dice.NextDouble() + i * 0.2; var p = new Point(centre.X + r * Math.Cos(a), centre.Y + r * Math.Sin(a));
            if (!Realm.Land.Wet(p) && !_now.Homes.Any(h => Map.Distance(h.Place.At, p) < 9) && !_now.Works.Any(w => w.Standing > 0 && Map.Distance(w.Place.At, p) < 9) && !_now.Counters.Any(c => Map.Distance(c.At, p) < 2.1)) return p;
        }
        return centre;
    }

    // ---- what a player's game says ----

    /// <summary>
    /// One step of a player's. What is known here: how far anybody can go, where the deep water is, and every wall that players or
    /// villagers have built. If it cannot be, they are put back where they were.
    /// </summary>
    bool Steps(Guest g, Point at, float up)
    {
        // In a wagon they are carried.
        if (g.Deals.Doing == Busy.Ride) return true;       // the server has them where the bench is (HostFolk); their own screen follows as it can
        double far = Map.Distance(at, g.At); g.Leave -= far; _houses.Take(_now.Homes); up = Bears(g, at, up); double feet = Math.Min(up, g.Up);
        if (g.Leave >= 0 && !(Protocol.Deep(Realm.Land, _now, at) && !Protocol.Deep(Realm.Land, _now, g.At)) && !_yards.Between(g.At, at, feet, false, g.Who) && !_houses.Between(g.At, at, feet)) { g.At = at; g.Up = Math.Clamp(up, 0, 40); return true; }
        g.Leave = Math.Max(g.Leave + far, 0); PutBack++; Put(g); return false;
    }
    void Put(Guest g) { g.Puts++; g.Stepped = 0; var w = new NetDataWriter(); w.Put((byte)Tells.Put); w.Put(g.Puts); w.Put((float)g.At.X); w.Put((float)g.At.Y); Send(g, w); }
    /// <summary>Whoever is in a river's deep water, as when the ice goes from under them or they come back after the thaw, is set on the nearest bank.</summary>
    void Thawed()
    {
        if (!Monitor.TryEnter(_gate)) return;
        try
        {
            foreach (var g in _guests.Values)
            {
                if (g.Deals.Doing == Busy.Ride || Realm.Land.KindAt(g.At) != Terrain.River || !Protocol.Deep(Realm.Land, _now, g.At)) continue;
                for (int i = 0; i < 16 * 200; i++)
                {
                    double r = 2 + i / 16 * 2, a = i % 16 * Math.PI / 8; var p = new Point(g.At.X + r * Math.Cos(a), g.At.Y + r * Math.Sin(a));
                    if (Realm.Land.Wet(p) || Solid(p)) continue; g.At = p; g.Up = 0; Put(g); break;
                }
            }
        }
        finally { Monitor.Exit(_gate); }
    }
    readonly HouseWalls _houses = new(); readonly Queue<Settler> _riders = new(); Point _riderAt;       // the picture run's riders, until they come
    /// <summary>As high as anybody gets in the open, on a step or a stone; how far from the middle of a building of the land's it may still bear them; and how far from a piece somebody built.</summary>
    const float OnFoot = 0.65f; const double WorkBears = 24, PieceBears = 3;
    /// <summary>
    /// How high up somebody can be who says so. High up there is a building under them, and in what players have built they got there by
    /// stairs or a ladder with no wall in between. Otherwise they are taken to stand lower, where walls stop them and blows reach them.
    /// </summary>
    float Bears(Guest g, Point at, float up)
    {
        if (up <= OnFoot) return Math.Max(0, up);
        float village = _houses.TopAt(at, _now);
        foreach (var w in _now.Works)
        {
            if (w.Standing <= 0 || Map.Distance(w.Place.At, at) >= WorkBears) continue;
            if (Rooms.OfPlan(w.Plan) is { } rooms) village = Math.Max(village, w.Standing >= w.Pieces && rooms.Covers(w.Place, at) && (rooms.Flight != null || rooms.Beds.Any(b => b.Y > 1)) ? Lots.Storey + 1.0f : 1.0f);
            else village = Math.Max(village, 1.5f);
        }
        foreach (var run in _now.Wall)
        {
            if (run.Kind == 0 || run.Raised <= 0) continue;
            double dx = run.B.X - run.A.X, dy = run.B.Y - run.A.Y, d2 = dx * dx + dy * dy, t = d2 < 1e-9 ? 0 : Math.Clamp(((at.X - run.A.X) * dx + (at.Y - run.A.Y) * dy) / d2, 0, 1);
            if (Map.Distance(at, new(run.A.X + t * dx, run.A.Y + t * dy)) < 4) village = Math.Max(village, (run.Kind == 2 ? 9.6f : 4.2f) * run.Raised + 1.0f);
        }
        if (village > 0) village = Math.Min(village, g.Up + 1.5f);
        bool floor = false, stairs = false; float top = 0;
        foreach (var yard in _yards.All) foreach (var lot in yard.Lots.All)
        {
            if (Math.Abs(lot.X - at.X) > Lot.Reach + PieceBears || Math.Abs(-lot.Z - at.Y) > Lot.Reach + PieceBears) continue;
            foreach (var p in lot.Pieces)
            {
                var spot = new Point(lot.X + p.X, -(lot.Z + p.Z)); if (Map.Distance(spot, at) > PieceBears) continue; bool climbs = Lots.PartOf(p.Piece)?.Role is Role.Stairs or Role.Ladder; if (!climbs && Lots.FloorOf(p) == 0) continue;
                floor = true; top = Math.Max(top, p.Y + (climbs ? Lots.Storey : 0) + 1); stairs |= climbs && up > p.Y - 0.5f && !_yards.Between(at, spot, p.Y, false, g.Who);
            }
        }
        float yardTop = !floor ? 0 : stairs ? top : Math.Max(OnFoot, Math.Min(top, g.Up));
        return Math.Min(up, Math.Max(OnFoot, Math.Max(village, yardTop)));
    }

    void Hear(Guest g, NetDataReader from)
    {
        switch ((Asks)from.GetByte())
        {
            case Asks.At:
                int puts = from.GetInt(), last = from.GetInt(), n = from.GetByte(); if (n is 0 or > Protocol.Steps) throw new InvalidDataException("no steps"); var steps = new (Point At, float Up)[n]; for (int i = 0; i < n; i++) steps[i] = (new(from.GetFloat(), from.GetFloat()), from.GetFloat());
                float facing = from.GetFloat(); var gait = (Gait)from.GetByte(); if (steps.Any(s => !double.IsFinite(s.At.X) || !double.IsFinite(s.At.Y) || !float.IsFinite(s.Up)) || !float.IsFinite(facing) || gait > Gait.Creep) throw new InvalidDataException("nowhere");
                if (puts != g.Puts || g.Brawl.Rooted(_time) && !Crawls(g, steps[n - 1].At)) return;       // sent before they knew that they had been put back, or struck down
                // The last few steps come each time, so that one that was lost on the way does not look like a leap through a corner.
                for (int i = Math.Max(0, n - Math.Max(0, last - g.Stepped)); i < n; i++) if (!Steps(g, steps[i].At, steps[i].Up)) return;
                g.Stepped = Math.Max(g.Stepped, last); // Whoever says they crouch or sneak is held to that pace from then on, and counts as low or quiet only once they have kept to it a moment.
                if (gait >= Gait.Crouch && g.Gait < Gait.Crouch) { g.SlySince = _time; g.Leave = Math.Min(g.Leave, 2); }
                g.Facing = (float)Math.IEEERemainder(facing, 2 * Math.PI); g.Gait = gait; bool settled = _time - g.SlySince >= 1.5; g.Deals.Low = settled && (gait is Gait.Crouch or Gait.Creep); g.Deals.Tread = gait == Gait.Run ? Stir.Loud : settled && (gait is Gait.Sneak or Gait.Creep) ? Stir.Soft : Stir.Plain; return;
            case Asks.Say:
                // Two a second, and a few at once: over a poor line what was said a second apart may come together, and none of it may be lost for that.
                string text = from.GetString(Protocol.SayAtMost * 2).Trim(); if (text.Length == 0 || text.Length > Protocol.SayAtMost || g.Says < 1) return; g.Says--;
                text = new string(text.Where(c => !char.IsControl(c)).ToArray());
                // "/w" before it is a whisper and "/y" a yell. Each carries its own way, and a wall between lets through half of it at half the distance.
                // "/write" before it is not said at all: it is written down, on a sheet, and is a paper in the writer's pack.
                if (text.StartsWith("/write ")) { if (g.Wants.Count < 8) g.Wants.Enqueue(text); return; }      // seen to in Step with whatever else they asked for
                int loud = 1; if (text.StartsWith("/w ")) { loud = 0; text = text[3..].Trim(); } else if (text.StartsWith("/y ")) { loud = 2; text = text[3..].Trim(); } if (text.Length == 0) return;
                lock (_gate)
                {
                    _houses.Take(_now.Homes);
                    bool ClosedDoorNear(Point p)
                    {
                        if (_houses.DoorBy(p, _now, 2.2) is { } hd && !_houses.Open.Contains(hd.Key)) return true;
                        foreach (var y in _yards.All) foreach (var lot in y.Lots.All) foreach (var (_, bw) in _yards.DoorsOf(lot))
                            if (bw.Door is { } d && Map.Distance(d, p) <= 2.2 && DoorAt(bw) is { Door: { Open: false, Broken: false } }) return true;
                        return false;
                    }
                    foreach (var o in _guests.Values)
                    {
                        bool wall = o != g && (_frames.WallBetween(o.At, g.At) || _houses.Between(o.At, g.At, Math.Min(o.Up, g.Up)) || _yards.Between(o.At, g.At, Math.Min(o.Up, g.Up), true));
                        bool eavesdrops = wall && (o.Deals.Low || o.Gait is Gait.Crouch or Gait.Sneak or Gait.Creep) && ClosedDoorNear(o.At);
                        double range = eavesdrops ? (loud == 0 ? 2 * Protocol.Whispers : Protocol.Carries(loud)) : Protocol.Carries(loud) * (wall ? 0.5 : 1);
                        if (wall && loud == 0 && !eavesdrops || Map.Distance(o.At, g.At) > range) continue;
                        bool muffled = wall && !(eavesdrops && loud >= 1);
                        var w = new NetDataWriter(); w.Put((byte)Tells.Heard); w.Put(o == g ? 0 : NumberOf(o.Id, g.Id)); w.Put(o == g); w.Put((byte)loud); w.Put(muffled ? Protocol.Broken(text, o.Id) : text); Send(o, w);
                    }
                }
                return;
            case Asks.Do:
                // Nobody presses more than this many buttons in a second. What is asked for is seen to in Step, in the order it came.
                string what = from.GetString(Protocol.DoAtMost); if (what.Length == 0 || g.Asks < 1 || g.Wants.Count >= 8) return; g.Asks--; g.Wants.Enqueue(what); return;
            case Asks.Note: NoteDown(g, from.GetString(Protocol.NoteAtMost * 2)); return;
            case Asks.Strike: Strike(g, from.GetFloat()); return;
            case Asks.Spring: Spring(g, from.GetFloat()); return;
            case Asks.Hand: HearHand(g, from); return;
            case Asks.Guard: { bool up = from.GetBool(); if (up && !g.Brawl.Guards && _time - g.Brawl.GuardAt >= Duel.ParryAgain) g.Brawl.GuardAt = _time; g.Brawl.Guards = up; return; }
            default: throw new InvalidDataException("nothing we know");
        }
    }

    /// <summary>Where the notes of a land's players are kept, beside the land.</summary>
    public static string NotesOf(string land) => land + ".notes.txt";
    /// <summary>The most that is kept of notes, in bytes, so that nobody fills the disk with them.</summary>
    const long NotesAtMost = 1_000_000;
    /// <summary>What a player has to say about the game goes into a file for whoever keeps the land, with where and when in the land it was.</summary>
    void NoteDown(Guest g, string text)
    {
        text = new string(text.Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim(); if (text.Length == 0 || text.Length > Protocol.NoteAtMost) return;
        if (_time < g.NotedAt + 2) { g.Deals.Say("One at a time. Try again in a moment."); return; } g.NotedAt = _time;
        int day = Math.Max(0, _now.Day); string where;
        lock (_gate) where = Realm.Places.Where(p => p.Living).OrderBy(p => Map.Distance(p.Centre, g.At)).FirstOrDefault() is { } near ? $"{Map.Distance(near.Centre, g.At):0} m from {near.Name}" : "far from anybody";
        string line = FormattableString.Invariant($"{DateTime.Now:yyyy-MM-dd HH:mm}  player {g.Who + 1}, year {day / World.DaysPerYear + 1}, day {day % World.DaysPerYear + 1}, {_now.Hour}:00, {where} ({g.At.X:0}, {g.At.Y:0}), line {g.Peer.Ping} ms: {text}");
        try
        {
            if (_o.File is not { } land || new FileInfo(NotesOf(land)) is { Exists: true, Length: > NotesAtMost }) { g.Deals.Say("This land keeps no more notes."); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(land))!); File.AppendAllText(NotesOf(land), line + Environment.NewLine); g.Deals.Say("Noted. Whoever keeps this land can read it.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _log($"A note could not be kept: {e.Message}"); g.Deals.Say("It could not be written down."); }
    }

    // ---- what is sent ----

    void Send(Guest g, NetDataWriter w, DeliveryMethod how = DeliveryMethod.ReliableOrdered) { if (g.Gone) return; var made = g.Line.Seal(w.AsReadOnlySpan(), how); g.Peer.Send(made, how); BytesOut += made.Length; }
    void Send(Guest g, byte[] all) { if (g.Gone) return; var made = g.Line.Seal(all, DeliveryMethod.ReliableOrdered); g.Peer.Send(made, DeliveryMethod.ReliableOrdered); BytesOut += made.Length; }

    /// <summary>
    /// Somebody has changed a house in the middle of an hour. Everybody is sent this hour again with the house as it stands now, and the one
    /// after it, which was looked at before. Only what differs goes over the line. The gate is held.
    /// </summary>
    void TellHomes()
    {
        var now = _now.Copy(); _frames.HomesNow(now); _frames.FieldsNow(now); _frames.CountersNow(now); _now = now; _rebuilt = _next != null; if (_hasReady) { _ready = _ready.Copy(); _frames.HomesNow(_ready); _frames.FieldsNow(_ready); _frames.CountersNow(_ready); }
        foreach (var g in _guests.Values) { SendHour(g, _now); if (_hasReady) SendHour(g, _ready); }
    }
    /// <summary>A house was changed while the coming hour was being worked out, which may not know of it.</summary>
    bool _rebuilt;
    void SendHour(Guest g, Frame f)
    {
        // Everybody who was here an hour ago needs the same difference, so it is worked out once.
        // Newcomers need the whole of it, and that is kept beside the difference. What leads to an hour that is over is of no more use.
        int at = _packed.FindIndex(x => x.Was == g.Sent && x.Now == f);
        if (at < 0) { _packed.RemoveAll(x => x.Now != _now && x.Now != _ready && x.Now != f); at = _packed.Count; _packed.Add((g.Sent, f, Protocol.Pack(g.Sent, f))); }
        byte[] all = _packed[at].Bytes; LargestJoin = Math.Max(LargestJoin, all.Length); Send(g, all); g.Sent = f;
    }

    // ---- keeping it ----

    void Save(bool wait)
    {
        if (_o.File == null) return;
        if (wait) { try { _saving?.Wait(); } catch (AggregateException) { } if (_next != null) { _ready = _next.GetAwaiter().GetResult(); _next = null; _hasReady = true; } }
        // Writing down a large land takes a third of a second. The gate is held for it, as for working out an hour: people walk on, and what they ask for waits.
        // This waits only until the gate is held, so that nothing happens between what the land says, who is known and what is built.
        string file = _o.File, book = Book(), deeds = Deeds(); var kept = new Kept { Land = _frames, Shown = _now, Ahead = _hasReady ? _ready : null, Part = _part, Seed = _o.Seed }; var held = new ManualResetEventSlim();
        _saving = Task.Run(() => { byte[] all; lock (_gate) { held.Set(); all = Keeping.Write(kept); } Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!); Keeping.Save(all, file); File.WriteAllText(file + ".players.new", book); File.Move(file + ".players.new", file + ".players", true); File.WriteAllText(file + ".built.new", deeds); File.Move(file + ".built.new", file + ".built", true); });
        _saving.ContinueWith(t => _log("The land could not be saved: " + t.Exception!.InnerException?.Message), TaskContinuationOptions.OnlyOnFaulted);
        held.Wait(); if (wait) { _saving.Wait(); _log("The land is saved."); }
    }
    public void Dispose() { _net.Stop(); foreach (var k in _knocked.Values) k.Line?.Dispose(); _self.Dispose(); }
}
