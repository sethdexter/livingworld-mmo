using System.Security.Cryptography;
using LiteNetLib;
using LiteNetLib.Utils;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>A player's end of the line: joins a server, keeps the hour that is on and the one to come, and knows who is about. It draws nothing.</summary>
public sealed class Visit : IDisposable
{
    readonly EventBasedNetListener _ears = new(); readonly NetManager _net; NetPeer? _peer;
    readonly Dictionary<long, Frame> _hours = new(); Frame _last = new(); long _hour = -1;
    int _puts, _stepped; readonly List<(Point At, float Up)> _steps = new();

    public int Me { get; private set; } = -1; public Land Land { get; private set; } = null!; public int Seed { get; private set; } public double SecondsPerHour { get; private set; } = 600;
    /// <summary>Where the server says this player is: on arrival, and whenever it puts them back.</summary>
    public Point At { get; private set; }
    /// <summary>The hour that is on, without its people, and how far through it we are. Null until the first one is here.</summary>
    public Frame? Now { get; private set; } public double Part { get; private set; }
    /// <summary>Everybody in sight as last heard, by the number they go by here. Nothing says who among them is a player.</summary>
    public IReadOnlyDictionary<int, Seen> About => _about; readonly Dictionary<int, Seen> _about = new(); readonly Dictionary<int, double> _heardAt = new(); double _time, _sweptAt;
    /// <summary>Word of somebody has come; somebody has gone out of sight.</summary>
    public event Action<Seen>? Saw; public event Action<int>? Lost;
    void Forget(int id) { _heardAt.Remove(id); if (_about.Remove(id)) Lost?.Invoke(id); }
    /// <summary>Why we are not there, once we are not.</summary>
    public string? Gone { get; private set; }
    /// <summary>True if we are gone only because the line broke or the server stopped, so that it is worth coming back.</summary>
    public bool Dropped { get; private set; }
    /// <summary>How much longer than it should the next word of those near by sometimes keeps us waiting, in seconds. Whoever draws them that much later sees them move without a stop.</summary>
    public double Unsteady { get; private set; } double _folkAt = -1;
    public int Ping => _peer?.Ping ?? 0; public long BytesIn { get; private set; }
    /// <summary>A new hour has begun; the server has put us back; somebody has spoken: the number they go by, or 0 for ourselves.</summary>
    public event Action<Frame>? Turned; public event Action<Point>? Put; public event Action<int, string>? Said;
    /// <summary>Somebody near spoke: who (0 oneself, -1 somebody out of sight), how loud (0 a whisper, 1 talk, 2 a yell) and what came of it as far as here.</summary>
    public event Action<int, int, string>? Spoke;

    /// <summary>What the server last said of us: what F does here, our purse, the way to a job; and the page it has open for us, or null.</summary>
    /// <summary>What they have on them. Null until it is told.</summary>
    public Belongings? Bag { get; private set; }
    public Standing Stands { get; private set; } = new("", "", "", default, Busy.None, default, 0, Arm.None, false, 0, 0, false); public Sheet? Page { get; private set; }
    /// <summary>Workshops and heaps of the players' within sight.</summary>
    public Thing[] Things { get; private set; } = Array.Empty<Thing>();
    /// <summary>The page has changed, or closed; the server has something to tell us.</summary>
    public event Action<Sheet?>? Paged; public event Action<string>? Told;

    /// <summary>Something has happened to our own body.</summary>
    public event Action<Blow>? Felt;
    /// <summary>Somebody near has brought a tree down: where it stood, and where they stand.</summary>
    public event Action<Point, Point>? TreeFell;
    public event Action? SeamsChanged;
    /// <summary>How our own body is, as last told.</summary>
    /// <summary>What we could do, as last told: our jobs, what is worth doing near by, and what to work towards. "heart:" and "way:" with an id pick one.</summary>
    public Aims Aims { get; private set; } = Aims.None;
    /// <summary>The strips of ground that stand pegged out for us: ours while they are bare, and what we could have.</summary>
    public Point[][] Pegs { get; private set; } = Array.Empty<Point[]>();
    public event Action? Aimed;
    public Body Body { get; private set; } = new(1, 1, 0, 0, 1); public event Action? BodyTold;

    /// <summary>Everything built by hand near us: whose yard it is in, and whether we may build on it. The number goes up when it changes. A lot is a new one each time it has changed.</summary>
    public IReadOnlyDictionary<(int Yard, int X, int Z), (bool May, Lot Lot)> Built => _built; public int BuiltVersion { get; private set; } readonly Dictionary<(int Yard, int X, int Z), (bool May, Lot Lot)> _built = new();
    /// <summary>What is marked out near us and not up yet, whoever's it is.</summary>
    public Marked[] Marks { get; private set; } = Array.Empty<Marked>(); public int MarksVersion { get; private set; }
    readonly Dictionary<(Lot Lot, Laid Piece), DoorIs> _doors = new();
    /// <summary>How a door of a house in <see cref="Built"/> is to us.</summary>
    public DoorIs Door(Lot lot, Laid piece) => _doors.GetValueOrDefault((lot, piece)) & DoorIs.Open;
    /// <summary>Whether a lock hangs on it, for everybody to see.</summary>
    public bool DoorLocked(Lot lot, Laid piece) => (_doors.GetValueOrDefault((lot, piece)) & DoorIs.HasLock) != 0;
    readonly HashSet<int> _open = new();
    /// <summary>Where a door was last opened or shut near us. The number goes up each time.</summary>
    public Point? DoorMoved { get; private set; } public int DoorsMoved { get; private set; }
    /// <summary>Whether the door of one of the land's own buildings stands open: a home by its place in <see cref="Frame.Homes"/>, whatever was put up together by -1 less its number.</summary>
    public bool DoorOpen(int building) => _open.Contains(building);
    /// <summary>The number of our own yard.</summary>
    public int Who { get; private set; } = -1;
    /// <summary>The land's answer to whether a spot may be built on: where, why not, or nothing, and what the village wants for the square by the day.</summary>
    public event Action<float, float, string, float>? Site;

    /// <summary>Asks for a piece to be put up in a yard, aimed at a spot (metres east and south) as the builder's hand points.</summary>
    public void PutUp(int yard, string piece, float x, float z, int floor, int turns) => Ask(Hand.Put, yard, Array.IndexOf(Yards.Names, piece), x, z, floor, turns);
    /// <summary>Asks for a plan to be marked out in a yard, aimed at a spot. What is marked out comes back in <see cref="Standing.Chalk"/>; "raise" sets to work on it.</summary>
    public void MarkOut(int yard, HousePlan plan, float x, float z, int turns) => Ask(Hand.Mark, yard, HousePlan.All.ToList().IndexOf(plan), x, z, 0, turns);
    /// <summary>Asks for the piece nearest to a spot on a floor to come down. With a chest in hand, for the chest there to come apart.</summary>
    public void TakeDown(int yard, float x, float z, int floor, string? inHand = null) => Ask(Hand.Take, yard, Math.Max(0, Array.IndexOf(Yards.Names, inHand)), x, z, floor, 0);
    /// <summary>Asks for what we put up last to come down again.</summary>
    public void TakeBack() => Ask(Hand.Undo, 0, 0, 0, 0, 0, 0);
    /// <summary>Asks whether a spot may be built on. The answer comes as <see cref="Site"/>.</summary>
    public void AskSite(int yard, float x, float z, string? piece = null) => Ask(Hand.May, yard, Math.Max(0, Array.IndexOf(Yards.Names, piece)), x, z, 0, 0);
    void Ask(Hand hand, int yard, int piece, float x, float z, int floor, int turns)
    {
        if (piece < 0) return; var w = new NetDataWriter(); w.Put((byte)Asks.Hand); w.Put((byte)hand); w.Put(yard); w.Put((ushort)piece); w.Put(x); w.Put(z); w.Put((byte)floor); w.Put((byte)((turns % 8 + 8) % 8)); Send(w, DeliveryMethod.ReliableOrdered);
    }

    /// <summary>The key by which this server is known, once it has shown it. Keep it and give it to the next visit, which then talks to no other.</summary>
    public byte[]? ServerKey { get; private set; } readonly byte[]? _known; readonly Func<byte[], string?>? _who;
    /// <summary>True if we turned round because it is not the land that was at this address before.</summary>
    public bool Another { get; private set; } readonly ECDiffieHellman _key = Sealed.NewKey(); Sealed? _line;
    void Send(NetDataWriter w, DeliveryMethod how) { if (_line != null) _peer?.Send(_line.Seal(w.AsReadOnlySpan(), how), how); }
    void Leave(string why) { Gone ??= why; _peer?.Disconnect(); }
    /// <summary>The server's half of the keys. Who we are is said only to the server we know, and only once nobody else can hear it.</summary>
    void Agree(NetDataReader from)
    {
        byte[] theirs, self, sign; try { theirs = from.GetBytesWithLength(); self = from.GetBytesWithLength(); sign = from.GetBytesWithLength(); } catch (Exception e) when (e is not CryptographicException) { throw new CryptographicException("Not a greeting."); }
        byte[] said = Sealed.Said(Sealed.Shown(_key), theirs); using (var its = ECDsa.Create()) { its.ImportSubjectPublicKeyInfo(self, out _); if (!its.VerifyHash(said, sign)) throw new CryptographicException("Not signed by them."); }
        if (_known != null && !_known.AsSpan().SequenceEqual(self)) { Leave("This is not the server you played on before, so nothing was told to it."); return; }
        if (_who != null) { if (_who(self) is { } secret) _secret = secret; else { Another = true; Leave("Another land answers here than the last time, so it was told nothing. If your friend has opened another land, join it all the same. If they have not, somebody may be passing for them to get at the password."); return; } }
        ServerKey = self; _line = Sealed.Agree(_key, theirs, said, false); var w = new NetDataWriter(); w.Put(_secret); w.Put(_password); Send(w, DeliveryMethod.ReliableOrdered);
    }

    /// <param name="server">The key the server had last time, or null if we have not been there.</param>
    /// <param name="who">Says by the server's key what it knows this player by, in place of the secret, or null to turn round without a word.</param>
    /// <param name="secret">What this player is known by on this server, from one visit to the next. Whoever has it is them. Leave it out to come as a stranger.</param>
    public Visit(string host, int port = Protocol.Port, string? secret = null, byte[]? server = null, string password = "", Func<byte[], string?>? who = null)
    {
        _known = server; _who = who;
        _net = new NetManager(_ears) { AutoRecycle = true, UpdateTime = 10, DisconnectTimeout = 10_000 };
        _ears.NetworkReceiveEvent += (_, from, _, how) =>
        {
            BytesIn += from.AvailableBytes;
            try { if (_line == null) Agree(from); else if (_line.Open(from.GetRemainingBytesSpan(), how) is { } said) Hear(new NetDataReader(said)); }
            catch (CryptographicException) { Leave("The line to the server is not to be trusted. Somebody may be meddling with it."); }
        };
        _ears.PeerDisconnectedEvent += (_, why) =>
        {
            // A server that is still growing its land does not answer yet, so go on knocking.
            if (why.Reason == DisconnectReason.ConnectionFailed && Now == null && _tries++ < Tries) { Knock(); return; }
            if (why.Reason == DisconnectReason.UnknownHost) { Gone ??= $"There is no computer called {_host}. Look at the address once more."; return; }
            string? said = null; try { if (why.AdditionalData is { AvailableBytes: > 0 } d) said = d.GetString(200); } catch (Exception) { }
            Dropped = Gone == null && said == null && why.Reason != DisconnectReason.ConnectionFailed; Gone ??= said ?? (why.Reason == DisconnectReason.ConnectionFailed ? Address.NoAnswer(_host, _port) : "The line to the server is lost.");
        };
        _host = host; _port = port; _secret = secret ?? NewSecret(); _password = password.Length > Protocol.PasswordAtMost ? password[..Protocol.PasswordAtMost] : password; _net.Start(); Knock();
    }
    public static string NewSecret() => Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
    /// <summary>One try takes about five seconds.</summary>
    const int Tries = 24; readonly string _host, _password; string _secret; readonly int _port; int _tries;
    void Knock() { var w = new NetDataWriter(); w.Put(Protocol.Key); w.PutBytesWithLength(Sealed.Shown(_key)); _peer = _net.Connect(_host, _port, w); }

    /// <summary>Takes in whatever has come and moves the clock on. Call it every frame.</summary>
    public void Step(double delta)
    {
        _net.PollEvents(); _time += delta; if (_time >= _sweptAt + 1) { _sweptAt = _time; foreach (var (id, at) in _heardAt) if (_time > at + 7) Forget(id); }
        if (Now == null) return;
        Part += delta / SecondsPerHour; if (Part < 1) return;
        if (_hours.TryGetValue(_hour + 1, out var next)) { _hours.Remove(_hour); _hour++; Part = Math.Min(Part - 1, 0.2); Turn(next); } else Part = 1;
    }

    /// <summary>Says where we are now. The server believes it if it can be.</summary>
    public void Stand(Point at, float up, float facing, Gait gait)
    {
        var w = new NetDataWriter(); w.Put((byte)Asks.At); w.Put(_puts); _steps.Add((at, up)); _stepped++; if (_steps.Count > Protocol.Steps) _steps.RemoveAt(0);
        w.Put(_stepped); w.Put((byte)_steps.Count); foreach (var (p, high) in _steps) { w.Put((float)p.X); w.Put((float)p.Y); w.Put(high); } w.Put(facing); w.Put((byte)gait); Send(w, DeliveryMethod.Sequenced);
    }
    /// <summary>Tells whoever keeps the land something about the game itself: what went wrong, what was not clear. No other player hears it.</summary>
    public void Note(string text) { var w = new NetDataWriter(); w.Put((byte)Asks.Note); w.Put(text.Length > Protocol.NoteAtMost ? text[..Protocol.NoteAtMost] : text); Send(w, DeliveryMethod.ReliableOrdered); }
    public void Say(string text) { var w = new NetDataWriter(); w.Put((byte)Asks.Say); w.Put(text.Length > Protocol.SayAtMost ? text[..Protocol.SayAtMost] : text); Send(w, DeliveryMethod.ReliableOrdered); }

    /// <summary>Asks the server for something: "use" for whatever is at hand, "mine", "hunt", "gather", "close", or a button of the page by its id.</summary>
    public void Do(string what) { var w = new NetDataWriter(); w.Put((byte)Asks.Do); w.Put(what); Send(w, DeliveryMethod.ReliableOrdered); }

    /// <summary>Strikes with what is in hand, toward an angle on the map. Whether it meets anything is for the server to say.</summary>
    public void Strike(float toward) { var w = new NetDataWriter(); w.Put((byte)Asks.Strike); w.Put(toward); Send(w, DeliveryMethod.ReliableOrdered); }
    /// <summary>Springs out of the way, toward an angle on the map.</summary>
    public void Spring(float toward) { var w = new NetDataWriter(); w.Put((byte)Asks.Spring); w.Put(toward); Send(w, DeliveryMethod.ReliableOrdered); }
    /// <summary>Raises a shield, or lets it down.</summary>
    public void Guard(bool up) { var w = new NetDataWriter(); w.Put((byte)Asks.Guard); w.Put(up); Send(w, DeliveryMethod.ReliableOrdered); }

    void Turn(Frame f) { Now = f; Turned?.Invoke(f); }

    void Hear(NetDataReader from)
    {
        var kind = (Tells)from.GetByte();
        switch (kind)
        {
            case Tells.Welcome:
                Me = from.GetInt(); Who = from.GetInt(); int seed = from.GetInt(); SecondsPerHour = from.GetFloat(); At = new Point(from.GetFloat(), from.GetFloat()); _hour = from.GetLong(); Part = from.GetFloat();
                Land = new Land(Seed = seed, island: from.GetBool(), rich: from.GetBool());
                return;
            case Tells.Ground: Protocol.UnpackGround(Land, from.GetRemainingBytesMemory()); return;
            case Tells.Seams:
                while (from.AvailableBytes > 0)
                {
                    ushort idx = from.GetUShort();
                    if ((idx & 0xC000) == 0xC000)
                    {
                        int ri = idx & 0x3FFF; var pt = new Point(from.GetFloat(), from.GetFloat());
                        while (Land.RitualStones.Count <= ri) Land.RitualStones.Add(pt);
                        Land.RitualStones[ri] = pt;
                    }
                    else if ((idx & 0x8000) != 0)
                    {
                        int si = idx & 0x3FFF; float state = from.GetFloat();
                        if (state <= 0) Land.RemovedStandingStones.Add(si); else Land.RemovedStandingStones.Remove(si);
                    }
                    else if ((idx & 0x4000) != 0)
                    {
                        int ei = idx & 0x3FFF; var pt = new Point(from.GetFloat(), from.GetFloat());
                        byte dp = from.GetByte(), fl = from.GetByte();
                        var ex = new Excavation { Id = ei + 1, At = pt, Depth = dp & 0xF, Props = (dp >> 4) & 0xF, Flooded = (fl & 1) != 0, BadAir = (fl & 2) != 0, Collapsed = (fl & 4) != 0, TunnelToId = (fl & 8) != 0 ? -1 : 0 };
                        while (Land.Excavations.Count <= ei) Land.Excavations.Add(new Excavation());
                        Land.Excavations[ei] = ex;
                    }
                    else Land.Seams[idx].Left = from.GetFloat();
                }
                SeamsChanged?.Invoke();
                return;
            case Tells.Hour:
                _last = Protocol.Unpack(_last, from.GetRemainingBytesMemory()); long hour = Protocol.HourOf(_last); _hours[hour] = _last;
                // The hour that is now, sent again: something in it was changed by hand.
                if (Now == null || hour == _hour) { _hour = hour; Turn(_last); }
                return;
            case Tells.Folk:
                // It goes up at once with a wait and comes down slowly. Long breaks are something else.
                if (_folkAt >= 0) { double late = Math.Min(_time - _folkAt - 0.1, 0.3); Unsteady = late > Unsteady ? late : Math.Max(0, Unsteady - (_time - _folkAt) * 0.01); } _folkAt = _time;
                long on = from.GetLong(); double part = from.GetFloat(); int x = from.GetInt(), y = from.GetInt(); for (int n = from.GetByte(); n > 0; n--) Forget(from.GetUShort());
                while (from.AvailableBytes > 0) { var s = Glimpse.Read(from, x, y); _about[s.Id] = s; _heardAt[s.Id] = _time; Saw?.Invoke(s); }
                // Our clock leans toward the server's, and jumps only if it is far out.
                if (on == _hour) { double off = part - Part; Part = Math.Abs(off) * SecondsPerHour > 1 ? part : Part + off * 0.1; }
                else if (on > _hour && _hours.ContainsKey(on) && Now != null) { foreach (long old in _hours.Keys.Where(h => h < on).ToList()) _hours.Remove(old); _hour = on; Part = part; Turn(_hours[on]); }
                return;
            case Tells.Put: _puts = from.GetInt(); _steps.Clear(); _stepped = 0; At = new Point(from.GetFloat(), from.GetFloat()); Put?.Invoke(At); return;
            case Tells.Stands: Stands = new(from.GetString(), from.GetString(), from.GetString(), new Point(from.GetFloat(), from.GetFloat()), (Busy)from.GetByte(), Along.Of(from.GetByte(), from.GetByte()), from.GetFloat(), (Arm)from.GetByte(), from.GetBool(), from.GetInt(), from.GetInt(), from.GetBool(), new Chalk(from.GetByte(), from.GetInt(), from.GetFloat(), from.GetFloat(), from.GetByte()), from.GetFloat(), from.GetByte(), (Palm)from.GetByte(), from.GetByte(), from.GetByte(), new Point(from.GetFloat(), from.GetFloat()), (Does)from.GetByte(), from.GetBool(), (Figure)from.GetByte(), from.GetUShort(), (Hold)from.GetByte(), from.GetByte(), LiesUp: from.GetFloat(), LiesFacing: from.GetFloat(), Lantern: from.GetBool(), Drunk: from.GetBool()); if (Stands.Doing == Busy.Lie) Stands = Stands with { Sleep = new(from.GetString(), from.GetString(), from.GetFloat(), from.GetByte(), from.GetByte(), from.GetByte(), from.GetByte()) }; return;
            case Tells.Things: var things = new Thing[from.GetByte()]; for (int i = 0; i < things.Length; i++) things[i] = new((Job)from.GetShort(), from.GetFloat(), from.GetFloat(), from.GetFloat(), from.GetInt(), from.GetInt(), (Own)from.GetByte()); Things = things; return;
            case Tells.Page: Page = Protocol.UnpackPage(from.GetRemainingBytesMemory()); Paged?.Invoke(Page); return;
            case Tells.Aims: Aims = Aims.Unpack(from.GetRemainingBytesMemory()); Aimed?.Invoke(); return;
            case Tells.Bag: Bag = Belongings.Unpack(from); return;
            case Tells.Pegs: { var all = new Point[from.GetByte()][]; for (int i = 0; i < all.Length; i++) { all[i] = new Point[from.GetByte()]; for (int k = 0; k < all[i].Length; k++) all[i][k] = new(from.GetFloat(), from.GetFloat()); } Pegs = all; return; }
            case Tells.Body: Body = new(from.GetFloat(), from.GetFloat(), from.GetFloat(), from.GetFloat(), from.GetFloat()); BodyTold?.Invoke(); return;
            case Tells.Tree: TreeFell?.Invoke(new(from.GetFloat(), from.GetFloat()), new(from.GetFloat(), from.GetFloat())); return;
            case Tells.Blow: Felt?.Invoke((Blow)from.GetByte()); return;
            case Tells.Built:
                using (var lots = new BinaryReader(Protocol.Open(from.GetRemainingBytesMemory()))) for (int i = lots.ReadInt32(); i > 0; i--) { var (yard, may, lot, doors) = Yards.Read(lots); if (_built.TryGetValue((yard, lot.X, lot.Z), out var was)) { if (lot.Pieces.Any(p => Yards.IsDoor(p) && was.Lot.Pieces.Contains(p) && (Door(was.Lot, p) == DoorIs.Open) != doors.Exists(d => d.Piece == p && (d.Is & DoorIs.Open) == DoorIs.Open))) { DoorMoved = new(lot.X, -lot.Z); DoorsMoved++; } foreach (var k in _doors.Keys.Where(k => k.Lot == was.Lot).ToList()) _doors.Remove(k); } foreach (var d in doors) _doors[(lot, d.Piece)] = d.Is; if (lot.Pieces.Count == 0) _built.Remove((yard, lot.X, lot.Z)); else _built[(yard, lot.X, lot.Z)] = (may, lot); }
                BuiltVersion++; return;
            case Tells.Marks: using (var marks = new BinaryReader(Protocol.Open(from.GetRemainingBytesMemory()))) { var all = new Marked[marks.ReadInt32()]; for (int i = 0; i < all.Length; i++) all[i] = Yards.ReadMark(marks); Marks = all; MarksVersion++; } return;
            case Tells.Doors:
                var stood = _open.ToHashSet(); _open.Clear(); while (from.AvailableBytes >= 4) _open.Add(from.GetInt()); stood.SymmetricExceptWith(_open);
                foreach (int k in stood) if ((k < 0 ? Now?.Works.Where(w => w.Id == -1 - k).Select(w => (Point?)w.Place.At).FirstOrDefault() : k < Now?.Homes.Length ? Now.Homes[k].Place.At : null) is { } of && Map.Distance(of, At) < 25) { DoorMoved = of; DoorsMoved++; break; }
                return;
            case Tells.Site: Site?.Invoke(from.GetFloat(), from.GetFloat(), from.GetString(), from.GetFloat()); return;
            case Tells.Word: Told?.Invoke(from.GetString()); return;
            case Tells.Heard: int who = from.GetInt(); if (from.GetBool()) who = 0; else if (who == 0) who = -1; int loud = from.GetByte(); string heard = from.GetString(Protocol.SayAtMost * 2); Said?.Invoke(who, heard); Spoke?.Invoke(who, loud, heard); return;
        }
    }
    public void Dispose() { _net.Stop(); _line?.Dispose(); _key.Dispose(); }
}
