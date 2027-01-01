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
    /// <summary>How a tale told in an inn begins.</summary>
    static readonly string[] Tales =
    {
        "My grandfather swore the trolls once came down as far as the mill, and it was a goose that saw them off.", "There was a carter who slept one night on the fells and woke with his cart turned to face home.",
        "They say the first well here was dug by a woman alone, in one winter, for a wager.", "I knew a man who sold the same horse three times in a day, and bought it back the fourth.",
        "Before any of us there was a house on the hill, and nobody will tell you who put it up.", "A fisher pulled up a pot of coins once, and put it back, for whose it might be.",
    };
    /// <summary>What everybody new comes with. Counted as brought into the land, like what any newcomer brings.</summary>
    public const long NewcomersCoins = 500;
    /// <summary>A player who has been here before: which of the land's settlers they are, where they stood, and the real seconds they still had to stand in the stocks.</summary>
    internal sealed record Known(int Who, double X, double Y, double Stocks = 0, bool Roped = false);
    internal static string Hidden(string secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    /// <summary>Where a player already in the land stands: somebody new appears there. A returning one stays where they were.</summary>
    Point? ByAnother => _guests.Values.FirstOrDefault()?.At;

    Guest Enter(NetPeer peer, int id)
    {
        string secret = _knocked[peer].Who!; Settler who; Point at; double stocks = 0; bool roped = false; string woke = "";
        lock (_gate)
        {
            // A land put back from an older copy may not know somebody any more. They begin again.
            if (_known.TryGetValue(secret, out var k) && k.Who < Realm.Settlers.Count) { who = Realm.Settlers[k.Who]; at = new Point(k.X, k.Y); stocks = k.Stocks; roped = k.Roped && stocks > 0; }
            else if (_o.Horses) { who = Realm.Settle(NewcomersCoins); Realm.OutfitHorse(who); at = _now.Walkers.Where(w => w is { Rides: true, Works: true }).Select(w => _frames.Where(w.Id, _part, _now)?.At).FirstOrDefault(p => p != null) is { } by ? Clear(new Point(by.X + 5, by.Y)) : Arrival(); }
            else if (_o.Outfit) { who = Realm.Settle(NewcomersCoins); Realm.Outfit(who); at = Realm.Souls.Where(p => p is { Alive: true, Calling: Job.Guard, Family: >= 0 }).OrderBy(p => Realm.NightWatch(p, Realm.Day) ? 1 : 0).Select(p => Realm.PostOf(Realm.Places[Realm.Families[p.Family].Place], p.Id)).FirstOrDefault(p => p != null) is { } post ? Clear(post.Looks) : Realm.Works.FirstOrDefault(w => w is { Plan: Realm.NoticeBoard, Done: true }) is { } board ? Clear(new Point(board.Place.At.X + 3 * Math.Cos(board.Place.Facing), board.Place.At.Y + 3 * Math.Sin(board.Place.Facing))) : Arrival(); }
            else if (_o.Loads && Realm.Settle(NewcomersCoins * 4) is { } buys && Realm.Places.Where(s => s.Living).OrderByDescending(s => s.People).FirstOrDefault(s => Realm.LoadOffer(buys, s.Centre, 13, _ => true) is { Planks: 13 }) is { } sells) { who = buys; who.Take(Ware.Plank, 5); at = Clear(sells.Centre); }
            else if (_o.Mint && Realm.Mints.FirstOrDefault(x => x.Work >= 0) is { } mint) { who = Realm.Settle(NewcomersCoins * 4); at = Realm.OutfitForge(who, Realm.Works.First(w => w.Id == mint.Work)); }
            else if (_riders.TryDequeue(out var rides)) { who = rides; at = Realm.CoachesOf(rides).FirstOrDefault() is { } own ? new Point(own.Stand.X + 2.5 * Math.Cos(own.Facing + Math.PI / 2), own.Stand.Y + 2.5 * Math.Sin(own.Facing + Math.PI / 2)) : _riderAt; }
            else if (_o.Benches) { who = Realm.Settle(NewcomersCoins); at = Clear(Realm.Benches.Count > 0 ? Realm.Benches[0].At : Realm.OutfitBenches(who)); }
            else if (_o.Builds && Realm.Places.Where(p => p.Living).SelectMany(p => Realm.Board(p.Id)).Where(j => j.Kind == TaskKind.Build && j.Target < 0 && j.Client >= 0 && Realm.Families[j.Client].Home is { Complete: false } h && h.Quota().Count >= 2).OrderBy(j => Realm.Houses.Where(o => !o.Complete && o.Standing(Realm.Day - 1, out int today) != null && today > 0).Select(o => Map.Distance(o.Pitch.Door, j.At)).DefaultIfEmpty(0).Min()).Cast<RealmJob?>().FirstOrDefault() is { } site) { who = Realm.Settle(NewcomersCoins); Realm.TakeJob(who, site); at = site.At; }
            else if (_o.DayWork && Realm.Places.Where(p => p.Living).SelectMany(p => Realm.Board(p.Id)).FirstOrDefault(j => j.Kind == TaskKind.Field) is { } field) { who = Realm.Settle(NewcomersCoins); Realm.TakeJob(who, field); at = field.At; }
            else if (_o.Roughs && RoughTonight() is { } rough && _frames.Where(rough.Who, _part, _now) is { Indoors: false } lies) { who = Realm.Settle(NewcomersCoins); who.Take(Ware.Log, 1); at = new Point(lies.At.X + 2.5, lies.At.Y - 2.5); _log($"roughs: {Realm.Souls[rough.Who].Name} is beside the road at {lies.At.X:0}, {lies.At.Y:0} ({_frames.Busy(rough.Who)})"); }
            else if (_o.Taps && Realm.Works.Where(x => x.Done && x.Plan is "inn" or "waystation").Select(x => (Inn: x, In: Enumerable.Range(0, Realm.Souls.Count).Count(i => Realm.Souls[i].Alive && _frames.Busy(i).Contains("in the inn") && _frames.Where(i, _part, _now) is { } w && Map.Distance(w.At, x.Place.At) < 10))).OrderByDescending(x => x.In).FirstOrDefault() is { Inn: { } tap } best)
            { who = Realm.Settle(NewcomersCoins); at = tap.Place.At; if (tap.Owner >= 0) Realm.TakeBed(who, tap.Owner); _log($"taps: {best.In} in the inn at {Realm.Places[tap.Settlement].Name}: {string.Join("; ", Enumerable.Range(0, Realm.Souls.Count).Where(i => Realm.Souls[i].Alive && _frames.Busy(i).Contains("in the inn")).Take(8).Select(i => _frames.Busy(i)))}"); }
            else if (_o.Robbers != "" && Robbery() is { } seen) { who = Realm.Settle(NewcomersCoins); at = _o.Robbers == "guard" ? TakesOn(who) ?? seen : seen; }
            else if (_o.Camps) { who = Realm.Settle(NewcomersCoins); who.Take(Ware.Cloth, Realm.ClothForATent); who.Take(Ware.Log, Realm.PolesForATent); Realm.Hurt(who, 30); at = _camp is { } first ? new Point(first.X + 3, first.Y - 3) : (_camp = Camping(who)).Value; }
            else if (_o.Helps && Realm.Places.Find(AtIt) is { } richer) { who = Realm.Settle(NewcomersCoins); at = Clear(new(richer.AtChest.X + 1.6, richer.AtChest.Y + 1.6)); _log($"helps: {Realm.Souls[richer.Takings[^1].Who].Name} takes {richer.Takings[^1].Coins} in {richer.Name}, known to {richer.Takings[^1].Known.Count}"); }
            else if (_o.Steward && KeptInSight() is { } kept) { who = Realm.Settle(NewcomersCoins); at = new(kept.AtChest.X + 1.6, kept.AtChest.Y + 1.6); _log($"steward: {Realm.StewardInWords(kept.Steward)}"); }
            else if (_o.Rules && !_o.Acclaimed && Realm.Places.Where(Gathering).OrderBy(s => LedInSight(s) ? 0 : 1).FirstOrDefault() is { } asked) { who = Realm.Settle(NewcomersCoins); at = Clear(asked.TaxCalls[0].At); _log($"rule: {Realm.RuleOf(asked.Id)} {Realm.Souls[asked.Collector].Name} calls at {asked.TaxCalls.Count} doors: {string.Join(", ", asked.TaxCalls.GroupBy(c => c.Said).Select(g => $"{g.Key} {g.Count()}"))}"); }
            else if (_o.Kin && Realm.SettleAsChild() is { } born) { who = born; at = ByAnother ?? Clear(Realm.HomeOf(Realm.KinOf(born)!)); }
            else { who = Realm.Settle(_o.Kin ? 0 : NewcomersCoins); at = ByAnother ?? Arrival(); }
            Realm.GrowUp(who);
            if (_o.Rich && !_known.ContainsKey(secret))
            {
                Realm.Endow(who, 100_000);
                Realm.OutfitRich(who);
            }
            if (_o.Acclaimed)
            {
                // Guarded: newcomers are tried until one leads a place that can pay somebody who stands still by them.
                Realm.Acclaim(who); bool Hires(Soul p) => Realm.CanName(who, p.Id) && Realm.GuardPay(who, p.Id) is { } wage && Realm.LedBy(who)!.Treasury >= wage * Realm.GuardDays && _frames.Where(p.Id, _part, _now) is { } near && _frames.Where(p.Id, 0.3, _now) is { } then && Map.Distance(near.At, then.At) < 0.3;
                if (_o.Guarded) for (int i = 0; i < 40 && !Realm.Souls.Exists(Hires) && Realm.SettleAsChild() is { } next; i++) { who = next; Realm.GrowUp(who); Realm.Acclaim(who); }
                foreach (var p in Realm.Souls) if ((_o.Guarded ? Hires(p) : Realm.CanAskToFollow(who, p.Id)) && _frames.Where(p.Id, _part, _now) is { } stands && (_o.Guarded || !stands.Indoors) && !_now.Counters.Any(c => Map.Distance(c.At, stands.At) < 5)) { at = _o.Guarded ? new(stands.At.X + 0.7, stands.At.Y) : Clear(stands.At); if (_o.Guarded) _log($"rule: {p.Name} could guard {Realm.LedBy(who)!.Name}"); break; }
                if (_o.Helps && Realm.LedBy(who) is { } led) at = led.AtChest;
            }
            if (_o.FreeBuilding && who.Has(Ware.Hammer) == 0) { who.Take(Ware.Plank, 5); who.Take(Ware.Hammer, 1); who.Take(Ware.Bread, 3); }       // enough for a chest on the floor they get for nothing
            // They wake where their body lies, which may not be where they lay down, and hear what befell it.
            if (who.LiesAt is { } lay) at = lay; woke = Realm.Wake(who); _abed.Remove(who);
            // Away long enough, they got up and lived on with their household: they are taken up where the day has them.
            if (Realm.LivedOn(who) is { } lived) { at = Clear(_frames.Where(lived.Id, _part, _now)?.At ?? (Realm.KinOf(who) is { } kin ? Realm.HomeOf(kin) : at)); woke = (woke + " " + Realm.TakeUp(who)).Trim(); }
            who.Lodges = false; who.ComeRound();       // if they left while they lay there
        }
        int self = Realm.Settlers.ToList().IndexOf(who); var guest = new Guest { Peer = peer, Line = _knocked[peer].Line!, Id = id, Who = self, At = at, Secret = secret, Deals = new Dealings(_frames, who) { Yards = _yards, Who = self }, Brawl = new Brawl { Fray = new Fray(who) { Winds = true }, Roped = roped, HeldUntil = stocks > 0 ? _time + stocks : 0 } };
        guest.Deals.Houses = _houses; guest.Deals.Replies = (soul, text) => { if (Whereabouts(soul) is { } from) Says(soul, from, text, 1); }; guest.Deals.Barged = household => Intrudes(guest, household, false); guest.Deals.Knocks = (key, household, door) => Knocked(guest, key, household, door); guest.Deals.DoorOpens = d => OpensNow(guest, d); guest.Deals.Swung = () => _yardsAt = 0; guest.Deals.Roams = RoamsAt; guest.Deals.ShutIn = () => ShutIn(guest); guest.Deals.ClimbOut = () => ClimbOut(guest); guest.Deals.Demand = id => Demand(guest, id); guest.Deals.AnswersThem = how => AnswersThem(guest, how);
        guest.Deals.Free = _o.FreeBuilding; guest.Deals.Standing = (p, yard) => YardFor(guest, yard) is var y && y.Lots.Refusal(Aimed(y, p)) != null; guest.Deals.Wants = (p, yard) => YardFor(guest, yard) is var y && MarkAt(y, Aimed(y, p)) is { } m ? Lacking(y, m.Lot, m.Piece) : new(Lots.PartOf(p.Piece)!.Planks, Lots.PartOf(p.Piece)!.Blocks, Lots.PartOf(p.Piece)!.Many, Lots.PartOf(p.Piece)!.Of); guest.Deals.Marks = () => MarkHere(guest); guest.Deals.LaysHere = () => LayHere(guest); guest.Deals.MarkPage = () => MarkPage(guest); guest.Deals.MarkDo = w => MarkDo(guest, w); guest.Deals.PutUp = (p, yard) => PutUp(guest, YardFor(guest, yard), new(Hand.Put, yard, Array.IndexOf(Yards.Names, p.Piece), p.X, p.Z, p.Floor, p.Turns));
        guest.Deals.Stirred = sleeper => Stirs(guest, sleeper); guest.Deals.Finishes = victim => Finish(guest, victim); guest.Deals.Binds = victim => Ties(guest, victim); guest.Deals.Frees = id => CutsLoose(guest, id); guest.Deals.TellsThem = (who, text) => _guests.Values.FirstOrDefault(o => o.Deals.Me == who)?.Deals.Say(text); if (woke != "") guest.Deals.Say(woke); return guest;
    }

    /// <summary>What is left of a day in the stocks is waited out in the land, not away from it. A game whose line broke hears as well that they are free, if the last it knew was otherwise.</summary>
    void Stocks(Guest g)
    {
        bool held = g.Brawl.HeldUntil > _time; Tell(g, held ? Blow.Held : Blow.Freed); if (held && g.Brawl.Roped) Tell(g, Blow.Roped); if (held) g.Deals.Say($"You are still held. {Math.Ceiling(g.Brawl.HeldUntil - _time):0} seconds are left.");
    }

    /// <summary>Whoever is away is taken to have found bed and board: nobody starves or freezes because they went to work.</summary>
    /// <summary>What one pass of a player wears off the ground. A villager's walk wears ten times as much, but stands for many: about thirty passes over one spot make a path that nothing is sown on.</summary>
    const float StepWears = 0.02f;
    /// <summary>A player's own steps wear the ground as everybody's do. Whoever was put somewhere else did not walk there, and upstairs nobody treads grass.</summary>
    void Treads(Guest g)
    {
        double far = g.Trod is { } from ? Map.Distance(from, g.At) : 99; if (far < Treading.Fine) return;
        if (far < 12 && g.Up < 0.5) Realm.Tread.Walk(new() { g.Trod!.Value, g.At }, StepWears, g.Stride); g.Trod = g.At;
    }
    void Leaves(Guest g) { lock (_gate) { Quits(g); _stopped.Remove(g.Who); g.Deals.Forsake(); g.Deals.Me.Lodges = true; g.At = Realm.LieDown(g.Deals.Me, g.At, g.Facing); Note(g); } }
    void Note(Guest g) => _known[g.Secret] = new(Realm.Settlers.ToList().IndexOf(g.Deals.Me), g.At.X, g.At.Y, Math.Max(0, g.Brawl.HeldUntil - _time), g.Brawl.Roped);

    string Book() { lock (_gate) { GoneNow(); foreach (var g in _guests.Values) Note(g); } return JsonSerializer.Serialize(_known); }
    void Remember()
    {
        if (_o.File == null || !File.Exists(_o.File + ".players")) return;
        try { foreach (var (secret, k) in JsonSerializer.Deserialize<Dictionary<string, Known>>(File.ReadAllText(_o.File + ".players"))!) if (k.Who >= 0) _known[secret] = k; } catch (JsonException) { _log("Nobody can be known again: the list of players could not be read."); }
        foreach (var k in _known.Values) if (k.Who < Realm.Settlers.Count && Realm.LivedOn(Realm.Settlers[k.Who]) == null) { Realm.Settlers[k.Who].Lodges = true; Realm.LieDown(Realm.Settlers[k.Who], new Point(k.X, k.Y), 0); }
    }

    double _seenAt, _spokeAt; readonly Dictionary<int, double> _lastSpoke = new();
    /// <summary>
    /// People of the land who stand talking say what their household has last heard, aloud, as anybody speaks: whoever is within
    /// earshot hears it and whoever is not does not. Nobody says anything they have not heard, and nobody says it twice in a minute.
    /// </summary>
    void VillagersSpeak()
    {
        if (_guests.Count == 0) return; var realm = _frames.Realm;
        foreach (var g in _guests.Values)
        {
            // A warning of the weather comes before any news.
            foreach (bool sky in new[] { true, false }) { bool said = false; for (int i = 0; i < _now.Count && !said; i++)
            {
                ref readonly var w = ref _now.Walkers[i]; if (!w.At(_part, out var at, out _, out bool moving) || moving && !sky) continue; bool talks = w.PoseAt(_part) is Pose.Talks or Pose.Drinks;
                double far = Map.Distance(at, g.At); if (far > Protocol.Talks || _lastSpoke.TryGetValue(w.Id, out double last) && _time < last + 60) continue;
                var p = realm.Souls[w.Id]; if (!p.Alive || p.Clan >= 0 || p.Family < 0) continue;
                // An old farmer who feels the weather turn says so to whoever is by, whatever they are at.
                string? says = !sky ? null : w.PoseAt(_part) != Pose.Sleeps && realm.ReadsSkies(p) ? realm.ReadsTheSky(at, Protocol.HourOf(_now) + _part) : null;
                // Whoever stands up in an inn to tell a tale is heard telling it.
                if (says == null && !sky && w.PoseAt(_part) == Pose.Talks && realm.Works.Any(x => x.Done && x.Plan is "inn" or "waystation" && Map.Distance(x.Place.At, at) < 8)) says = Tales[(int)((uint)(w.Id * 17 + realm.Day) % (uint)Tales.Length)];
                if (says == null) { if (sky || !talks || realm.Families[p.Family].Heard is not { Count: > 0 } heard) continue; var told = heard[(int)((uint)(w.Id * 31 + realm.Day) % (uint)heard.Count)]; if (realm.Day - told.Day > Realm.NewsStale) continue; says = told.Text; }
                _lastSpoke[w.Id] = _time;
                foreach (var o in _guests.Values)
                {
                    bool wall = _frames.WallBetween(o.At, at); int who = NumberOfSoul(o.Id, w.Id); if (who <= 0 || Map.Distance(o.At, at) > Protocol.Talks * (wall ? 0.5 : 1)) continue;
                    var m = new NetDataWriter(); m.Put((byte)Tells.Heard); m.Put(who); m.Put(false); m.Put((byte)1); m.Put(wall ? Protocol.Broken(says, o.Id) : says); Send(o, m);
                }
                said = true;      // one voice at a time near each listener
            } if (said) break; }
        }
        if (_lastSpoke.Count > 400) foreach (int id in _lastSpoke.Where(x => _time > x.Value + 60).Select(x => x.Key).ToList()) _lastSpoke.Remove(id);
    }
    /// <summary>Does what the players have asked for, and five times a second tells them how they stand.</summary>
    void See(double delta)
    {
        foreach (var g in _guests.Values) { g.Asks = Math.Min(10, g.Asks + delta * 8); g.Hands = Math.Min(12, g.Hands + delta * 12); g.Says = Math.Min(4, g.Says + delta * 2); }
        _owed = Math.Min(_owed + delta, 0.5); bool look = _time >= _seenAt + 0.2, fight = _owed >= 1 / 60.0; if (!look && !fight && _guests.Values.All(g => g.Wants.Count == 0 && g.Wishes.Count == 0)) return;
        // If the coming hour is being worked out this moment, it waits for the next step rather than hold up everybody's feet.
        if (!Monitor.TryEnter(_gate)) return;
        try
        {
            foreach (var b in Realm.Booths)
                b.AtCounter = b.Stands && b.Plot is { } plot && _guests.Values.Any(g => g.Deals.Me == b.Keeper && Map.Distance(g.At, plot) <= 2.5);
            if (fight) { Fights(_owed); _owed = 0; }
            if (look) { _seenAt = _time; foreach (var g in _guests.Values) Treads(g); }
            if (_time >= _thingsAt + 1) { _thingsAt = _time; PulledApart(); LayOut(); Watches(); WalkedIn(); }
            if (_time >= _spokeAt + 4) { _spokeAt = _time; VillagersSpeak(); }
            foreach (var g in _guests.Values) { g.Deals.Bound = g.Brawl.Roped && g.Brawl.HeldUntil > _time && g.Brawl.DownAt < 0; g.Deals.At = g.At; g.Deals.Facing = g.Facing; g.Deals.Up = g.Up; g.Deals.Near = _guests.Values.Where(o => o != g && o.Deals.Me.RestsFrom <= 0 && (!o.Brawl.Rooted(_time) || o.Brawl.Roped && o.Brawl.DownAt < 0) && Map.Distance(o.At, g.At) < Realm.HandsReach).Select(o => (o.Id, o.Deals)).ToList(); g.Deals.Asleep = AsleepBy(g); g.Deals.Fallen = _guests.Values.Where(o => o != g && o.Brawl is { LaidBy: not null, DownAt: >= 0 } && Map.Distance(o.At, g.At) < Realm.HandsReach * 2).Select(o => (o.Deals.Me, o.At, Recently(o.Deals.Me, g.Deals.Me))).ToList(); }
            Porters(_time - _portersAt); AnswerDoors(_time - _portersAt); _portersAt = _time; ShowMarks();
            foreach (var g in _guests.Values)
            {
                try
                {
                    var d = g.Deals; d.At = g.At; d.Now = _now; d.Part = _part; d.InHand = g.Brawl.Arm; Build(g); bool did = g.Wants.Count > 0; if (!did && !look) continue;
                    while (g.Wants.TryDequeue(out var what)) if (what == "arm") NextArm(g); else if (what.StartsWith("bag:hold:")) NextArm(g, int.TryParse(what[9..], out int hold) ? hold : -1); else if (!g.Brawl.Rooted(_time) && what.StartsWith("/write ")) d.Wrote(what[7..]); else if (!g.Brawl.Rooted(_time)) { d.Do(what, _time); if (what.StartsWith("heart:") || what.StartsWith("way:")) g.AimedAt = -9; }
                    d.Puffed = g.Brawl.Fray.Wind.Spent; d.Goes(_time);
                    // Down from a wagon they stand beside it, or where it had them if there is a wall or deep water, and their own screen is told so.
                    if (d.Mounts is { } box) { d.Mounts = null; g.Facing = (float)d.MountsFacing; Move(g, box); }
                    bool rides = d.Doing is Busy.Ride or Busy.Drive; if (g.Rode && !rides) Move(g, Map.Distance(g.At, d.Off) > 4 || Protocol.Deep(Realm.Land, _now, d.Off) || _yards.Between(g.At, d.Off, 0, false, g.Who) || _houses.Between(g.At, d.Off, 0) ? g.At : d.Off); g.Rode = rides;
                    if (did || d.Stale || d.Reading && _time >= g.PagedAt + 1 || !d.Reading && g.Shown != null) { d.Stale = false; ShowPage(g); }
                    var seams = Realm.Land.Seams;
                    NetDataWriter? changes = null;
                    for (int i = 0; i < seams.Count; i++)
                    {
                        float left = (float)seams[i].Left;
                        if (g.SeamLeft != null && g.SeamLeft[i] == left) continue;
                        if (changes == null) { changes = new NetDataWriter(); changes.Put((byte)Tells.Seams); }
                        changes.Put(checked((ushort)i)); changes.Put(left);
                        (g.SeamLeft ??= new float[seams.Count])[i] = left;
                    }
                    int stoneTotal = Realm.Land.StandingStones.Count + Realm.RaisedStones.Count;
                    var exList = Realm.Excavations;
                    int totalTracked = seams.Count + stoneTotal + exList.Count;
                    static float PackExcState(Excavation e) => (e.Depth & 0xF) | ((e.Props & 0xF) << 4) | (e.Flooded ? 256 : 0) | (e.BadAir ? 512 : 0) | (e.Collapsed ? 1024 : 0) | (e.TunnelToId > 0 ? 2048 : 0);
                    for (int i = 0; i < Realm.Land.StandingStones.Count; i++)
                    {
                        float intact = Realm.RemovedStones.Contains(i) ? 0f : 1f;
                        if (g.SeamLeft != null && g.SeamLeft.Length >= seams.Count + i + 1 && g.SeamLeft[seams.Count + i] == intact) continue;
                        if (changes == null) { changes = new NetDataWriter(); changes.Put((byte)Tells.Seams); }
                        changes.Put((ushort)(0x8000 | i)); changes.Put(intact);
                    }
                    for (int i = 0; i < Realm.RaisedStones.Count; i++)
                    {
                        var rs = Realm.RaisedStones[i];
                        int slot = seams.Count + Realm.Land.StandingStones.Count + i;
                        if (g.SeamLeft != null && g.SeamLeft.Length > slot && g.SeamLeft[slot] == (float)rs.X) continue;
                        if (changes == null) { changes = new NetDataWriter(); changes.Put((byte)Tells.Seams); }
                        changes.Put((ushort)(0xC000 | i)); changes.Put((float)rs.X); changes.Put((float)rs.Y);
                    }
                    for (int i = 0; i < exList.Count && i < 0x3FFF; i++)
                    {
                        var ex = exList[i]; float packed = PackExcState(ex) + 1f;
                        int slot = seams.Count + stoneTotal + i;
                        if (g.SeamLeft != null && g.SeamLeft.Length > slot && g.SeamLeft[slot] == packed) continue;
                        if (changes == null) { changes = new NetDataWriter(); changes.Put((byte)Tells.Seams); }
                        changes.Put((ushort)(0x4000 | i));
                        changes.Put((float)ex.At.X); changes.Put((float)ex.At.Y);
                        changes.Put((byte)((ex.Depth & 0xF) | ((ex.Props & 0xF) << 4)));
                        changes.Put((byte)((ex.Flooded ? 1 : 0) | (ex.BadAir ? 2 : 0) | (ex.Collapsed ? 4 : 0) | (ex.TunnelToId > 0 ? 8 : 0)));
                    }
                    if (g.SeamLeft == null || g.SeamLeft.Length < totalTracked) Array.Resize(ref g.SeamLeft, totalTracked);
                    for (int i = 0; i < Realm.Land.StandingStones.Count; i++) g.SeamLeft[seams.Count + i] = Realm.RemovedStones.Contains(i) ? 0f : 1f;
                    for (int i = 0; i < Realm.RaisedStones.Count; i++) g.SeamLeft[seams.Count + Realm.Land.StandingStones.Count + i] = (float)Realm.RaisedStones[i].X;
                    for (int i = 0; i < exList.Count && i < 0x3FFF; i++) g.SeamLeft[seams.Count + stoneTotal + i] = PackExcState(exList[i]) + 1f;
                    if (changes != null) Send(g, changes);
                    if (d.Downed) { d.Downed = false; Tell(g, Blow.TreeDown);
                        // Everybody near sees that same tree fall, whoever felled it.
                        foreach (var o in _guests.Values) if (o != g && Map.Distance(o.At, d.CutAt) < 150) { var w = new NetDataWriter(); w.Put((byte)Tells.Tree); w.Put((float)d.CutAt.X); w.Put((float)d.CutAt.Y); w.Put((float)g.At.X); w.Put((float)g.At.Y); Send(o, w); }
                    } if (d.Barren) { d.Barren = false; Tell(g, Blow.NoTree); } if (d.Bell) { d.Bell = false; Tell(g, Blow.Bell); } if (d.Bettered) { d.Bettered = false; Tell(g, Blow.Better); }
                    if (d.Beside >= 0 && g.Gait == Gait.Stand) for (int i = 0; i < _now.Count; i++) if (_now.Walkers[i].Id == d.Beside) { _now.Walkers[i].Waits(_part, 2 / _o.SecondsPerHour, 1 / (1.4 * _o.SecondsPerHour)); break; }      // whoever is stepped up to stops for them
                    var (looks, looksSeed) = LooksOf(g, Arm.None); var s = d.Stands() with { Looks = looks, Seed = looksSeed, Holds = HoldOf(g, looksSeed) }; if (s != g.Stood) { g.Stood = s; var w = new NetDataWriter(); w.Put((byte)Tells.Stands); w.Put(s.Prompt); w.Put(s.Purse); w.Put(s.Way); w.Put((float)s.To.X); w.Put((float)s.To.Y); w.Put((byte)s.Doing); w.Put(s.Along.Led); w.Put(s.Along.Flags); w.Put(s.Swifter); w.Put((byte)s.Arm); w.Put(s.Limps); w.Put(s.Planks); w.Put(s.Blocks); w.Put(s.Hooded); w.Put(s.Chalk.Plan); w.Put(s.Chalk.Yard); w.Put(s.Chalk.X); w.Put(s.Chalk.Z); w.Put(s.Chalk.Turns); w.Put(s.Pace); w.Put(s.Armour); w.Put((byte)s.Shows); w.Put(s.Arrows); w.Put(s.Limbs); w.Put((float)s.Lies.X); w.Put((float)s.Lies.Y); w.Put((byte)s.Hands); w.Put(s.Torch); w.Put((byte)s.Looks); w.Put((ushort)s.Seed); w.Put((byte)s.Holds); w.Put(s.Bench); w.Put(s.LiesUp); w.Put(s.LiesFacing); w.Put(s.Lantern); w.Put(s.Drunk); if (s.Doing == Busy.Lie) { var z = s.Sleep; w.Put(z.Where); w.Put(z.Says); w.Put(z.Hours); w.Put(z.Health); w.Put(z.Mended); w.Put(z.Work); w.Put(z.Eased); } Send(g, w); }
                    var bag = Belongings.Pack(d.Me, g.Brawl.Arm, MarksOn(d.Me), Realm.CartOf(d.Me), g.At, d.InOpen()); if (g.Bag == null || !bag.AsSpan().SequenceEqual(g.Bag)) { g.Bag = bag; var w = new NetDataWriter(); w.Put(bag); Send(g, w); }
                    if (_time >= g.PeggedAt + 0.4) TellPegs(g);
                    if (d.Word() is { } word) { var w = new NetDataWriter(); w.Put((byte)Tells.Word); w.Put(word); Send(g, w); }
                }
                catch (Exception e) { _log($"Player {g.Id} asked for something broken: {e.Message}"); g.Wants.Clear(); g.Wishes.Clear(); g.Peer.Disconnect(); }
            }
            TellAims();
            if (_guests.Values.Any(g => g.Deals.Rebuilt || g.Deals.Tilled)) { foreach (var g in _guests.Values) g.Deals.Rebuilt = g.Deals.Tilled = false; TellHomes(); }
        }
        finally { Monitor.Exit(_gate); }
    }
    double _thingsAt;
    /// <summary>How long what somebody could do is left as it was told, in seconds.</summary>
    const double AimsHold = 3, AimsShare = 0.05;
    /// <summary>When it may next be found out for anybody. Every door of a village is asked, so with many players it takes no more than that share of the time, and each is told less often.</summary>
    double _aimsAt;
    /// <summary>Tells one player at a time what they could do, whoever has waited longest, and only if it has changed.</summary>
    void TellAims()
    {
        if (_time < _aimsAt || _guests.Values.Where(g => _time >= g.AimedAt + AimsHold && !g.Brawl.Rooted(_time)).MinBy(g => g.AimedAt) is not { } g) return; g.AimedAt = _time; long began = System.Diagnostics.Stopwatch.GetTimestamp(); var packed = g.Deals.Aims().Pack(); _aimsAt = _time + System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalSeconds / AimsShare; if (g.Aims != null && packed.AsSpan().SequenceEqual(g.Aims)) return;
        g.Aims = packed; var w = new NetDataWriter(); w.Put(packed); Send(g, w);
    }
    /// <summary>Tells somebody of the ground that is pegged out for them, if it is other ground than before.</summary>
    void TellPegs(Guest g)
    {
        g.PeggedAt = _time; var all = g.Deals.Pegs().Take(50).ToArray(); if (all.Length == g.Pegged.Length && all.Zip(g.Pegged).All(p => p.First.AsSpan().SequenceEqual(p.Second))) return; g.Pegged = all.Select(e => e.ToArray()).ToArray();
        var w = new NetDataWriter(); w.Put((byte)Tells.Pegs); w.Put((byte)all.Length); foreach (var e in all) { int n = Math.Min(e.Length, 255); w.Put((byte)n); for (int i = 0; i < n; i++) { w.Put((float)e[i].X); w.Put((float)e[i].Y); } } Send(g, w);
    }
    /// <summary>Tells everybody of the workshops and heaps within sight, when anything about them has changed.</summary>
    void LayOut()
    {
        var all = Realm.Benches.Select(b => { var c = Realm.BenchOf(b.Job); double lies = 0; for (int i = 0; i < c.Kit.Length; i++) lies += b.Gear.In[i] / c.Kit[i].N / c.Kit.Length; return new Thing(b.Job, (float)b.At.X, (float)b.At.Y, b.Gear.Ready ? 1 : (float)Math.Min(0.99, 0.12 + 0.3 * lies + 0.57 * b.Gear.Built / c.KitDays), Thing.Lay(Realm.PieceOn(b, _time)), b.Shop ? 1 : 0); })
            .Concat(Realm.Settlers.Select(Realm.HoldingOf).Where(h => h is { Strips.Count: > 0 }).Select(h => new Thing(Job.None, (float)h!.At.X, (float)h.At.Y, 0, h.Has(Ware.Grain), h.Has(Ware.Log))).Where(t => t.Grain + t.Logs > 0))
            // What somebody dropped lies there as a heap: a sack for so much of it, and one at least.
            .Concat(Realm.Spills.Where(s => s.Has(Ware.Log) > 0).Select(s => new Thing(Job.None, (float)s.At.X, (float)s.At.Y, 0, 0, 2 * s.Has(Ware.Log)))).Concat(Realm.Spills.Where(s => !s.OnlyLogs).Select(s => new Thing(Job.None, (float)s.At.X, (float)s.At.Y, 1, s.Wares, s.Things, Own.Lying)))
            .Concat(Realm.Chests.Select(c => new Thing(Job.None, (float)c.At.X, (float)c.At.Y, 1, c.Kind == Vessel.Cart ? (int)Math.Round(c.Facing * 180 / Math.PI) : c.Turn, c.Kind >= Vessel.Cart ? Along.Heaped(c.Load) : 0, Thing.Of(c.Kind))))      // the way a cart points goes in the place of the grain, and how full it is in that of the logs
            .Concat(_frames.Stores().Select(s => new Thing(Job.None, (float)s.At.X, (float)s.At.Y, 1, 0, 0, Own.Chest)))      // every household's chest, drawn as anybody's is
            .Concat(_frames.Casks().Select(c => new Thing(Job.None, (float)c.X, (float)c.Y, 1, 0, 0, Own.Barrel)))      // an inn's ale, cask by cask
            .Concat(Realm.OwnBeds.Select(b => new Thing(Job.None, (float)b.At.X, (float)b.At.Y, 1, b.Turn, 0, Own.Bed))).Concat(Realm.Hearths.Select(h => new Thing(Job.None, (float)h.At.X, (float)h.At.Y, 1, h.Turn, Realm.LogsIn(h, Protocol.HourOf(_now) % 24 + _part), Own.Hearth)))
            .Concat(Realm.Bars.Where(b => Realm.InnAt(b.At)?.Landlord != b.Keeper).Select(b => new Thing(Job.None, (float)b.At.X, (float)b.At.Y, b.Ready ? 1 : (float)Math.Clamp(b.Done / Realm.BarDays, 0.12, 0.99), b.Turn, 0, Own.Bar)))
            .Concat(Realm.OwnTents.Select(t => new Thing(Job.None, (float)t.At.X, (float)t.At.Y, 1, (int)Math.Round(t.Facing * 180 / Math.PI), 0, Own.Tent)))      // which way it opens goes in the place of the grain, in degrees
            .Concat(Dealings.Wagons(Realm, _frames, _now, _part).Where(w => !w.Hitched).Select(w => new Thing(Job.Coachman, (float)w.At.X, (float)w.At.Y, (float)w.C.Built, (int)Math.Round(w.Facing * 180 / Math.PI), 0, Own.Wagon)))      // a passenger wagon that stands idle, unhitched; the way it points goes in the place of the grain
            .Concat(_now.Carts.Where(c => _part >= c.From && _part < c.Until).Select(c => new Thing(Job.None, (float)c.At.X, (float)c.At.Y, c.By switch { Team.Ox => 2, Team.Horse => 3, _ => 1 }, (int)Math.Round(c.Facing * 180 / Math.PI), Along.Heaped(c.Kg), Own.Cart)))      // every household's cart where it stands: 2 and 3 for how far it is built say that the ox or the horse is still before it
            .Concat(Realm.Campfires.Select(f => new Thing(Job.None, (float)f.At.X, (float)f.At.Y, 1, 0, 0, Realm.Burns(f, Protocol.HourOf(_now) % 24 + _part) ? Own.Fire : Own.Ashes)))
            // The scales stand outside a mint while it strikes, for whoever brings silver to be weighed.
            .Concat(Realm.Mints.Where(x => x.Work >= 0 && !x.Shut).Select(x => Realm.Works.First(w => w.Id == x.Work)).Select(w => (Plot: w.Place, Turn: w.Place.Facing)).Select(p => new Thing(Job.None, (float)(p.Plot.At.X + 5.0 * Math.Cos(p.Turn) - 1.6 * Math.Sin(p.Turn)), (float)(p.Plot.At.Y + 5.0 * Math.Sin(p.Turn) + 1.6 * Math.Cos(p.Turn)), 1, 0, 0, Own.Scales)))
            .Concat(Realm.LeaveSigns().Select(p => new Thing(Job.None, (float)p.X, (float)p.Y, 1, 0, 0, Own.Sign))).ToList();
        foreach (var g in _guests.Values)
        {
            var near = all.Where(t => Map.Distance(new(t.X, t.Y), g.At) <= Protocol.SeesThings).OrderBy(t => t.Own == Own.Wagon ? 0 : 1).Concat(Realm.Hoards.Where(h => Realm.SeesDug(g.Deals.Me, h) && Map.Distance(h.At, g.At) <= Protocol.SeesThings).Select(h => new Thing(Job.None, (float)h.At.X, (float)h.At.Y, 1, 0, 0, Own.Dug))).Take(200).ToArray(); if (near.SequenceEqual(g.Laid)) continue; g.Laid = near;
            var w = new NetDataWriter(); w.Put((byte)Tells.Things); w.Put((byte)near.Length); foreach (var t in near) { w.Put((short)t.Craft); w.Put(t.X); w.Put(t.Y); w.Put(t.Built); w.Put(t.Grain); w.Put(t.Logs); w.Put((byte)t.Own); } Send(g, w);
        }
    }
    void ShowPage(Guest g)
    {
        g.PagedAt = _time; var page = g.Deals.Write(); string? now = page == null ? null : page.Title + "\n" + page.Note + "\n" + string.Join("\n", page.Lines.Select(l => l.Text + "|" + string.Join("|", l.Knobs))) + (page.Box is { } b ? $"\n{b}{string.Join("|", b.Yours)}/{string.Join("|", b.Theirs)}/{string.Join("|", b.Pledges)}" : "");
        if (now == g.Shown) return; g.Shown = now; Send(g, Protocol.PackPage(page));
    }
}
