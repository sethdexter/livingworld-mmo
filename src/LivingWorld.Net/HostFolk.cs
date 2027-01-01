using System.Buffers.Binary;
using System.Security.Cryptography;
using LiteNetLib;
using LiteNetLib.Utils;
using LivingWorld.Sim;
namespace LivingWorld.Net;

// Who is in sight, told to each player ten times a second. Everybody goes through here and comes out alike: a game that has been
// meddled with can read all that is sent to it, so nothing sent may say who is a player, who somebody is, or where they mean to go.
public sealed partial class Host
{
    /// <summary>Somebody as one player has them: the number they go by there, what was last said of them and when.</summary>
    sealed class Beheld { public ushort Id; public Glimpse Last; public int SaidAt = int.MinValue / 2, SeenAt; }

    const double Cell = 100;
    readonly Dictionary<(int X, int Y), List<(long Key, Glimpse Is, Point At, bool Indoors)>> _about = new(); readonly byte[] _salt; int _tick; long _faces = 1L << 40; double _folkAt;

    /// <summary>
    /// Height and colours, the same for somebody every time and to everybody. There are few enough that thousands share each,
    /// so it does for a witness and not for a list of who is who.
    /// </summary>
    ushort Seed(long who, int clothes = 0) { Span<byte> all = stackalloc byte[12], made = stackalloc byte[32]; BinaryPrimitives.WriteInt64LittleEndian(all, who); BinaryPrimitives.WriteInt32LittleEndian(all[8..], clothes); HMACSHA256.HashData(_salt, all, made); return (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(made) & 0xFFF); }
    readonly Dictionary<(long, int), ushort> _seeds = new();
    ushort SeedOf(long who, int clothes = 0) => _seeds.TryGetValue((who, clothes), out ushort s) ? s : _seeds[(who, clothes)] = Seed(who, clothes);

    /// <summary>A player's own looks: the figure goes by the seed, so the first that gives a man or a woman as they are. A grown stranger is a man.</summary>
    ushort OwnSeed(int who, Settler s) { ushort seed = SeedOf(-2L - who - (1L << 41), s.Look); while (Folk.Woman(seed) != (Realm.PersonOf(s)?.Woman ?? false)) seed++; return seed; }

    /// <summary>Whose hood is up in the hour on show, whatever they are about.</summary>
    readonly HashSet<int> _hoods = new(); Frame? _hoodsOf;
    /// <summary>What a player looks like with a thing in hand, to others and to themselves: dressed as one person, it is that person's figure and looks.
    /// shortcut: a boy or girl is drawn without what they hold, like the land's own children; give the child figures tools when they have them.</summary>
    (Figure Figure, ushort Seed) LooksOf(Guest g, Arm arm)
    {
        var me = g.Deals.Me; if (arm == Arm.None && Realm.TakenFor(me) is { } other) { ushort theirs = SeedOf(other.Id); return (Folk.Of(other.Calling == Job.Guard ? Look.Guard : Look.Commoner, other.Calling, theirs), theirs); }
        ushort seed = OwnSeed(g.Who, me);
        return (Realm.Child(me) ? Realm.PersonOf(me)!.Woman ? Figure.Girl : Figure.Boy : arm == Arm.None && me.DressedAs != Job.None ? Folk.Of(me.DressedAs == Job.Guard ? Look.Guard : Look.Commoner, me.DressedAs, seed) : Folk.With(arm, seed), seed);
    }

    /// <summary>Everybody who is about, at this moment.</summary>
    void LookAbout()
    {
        _frames.Taken = _guests.Values.Select(g => g.Deals.Body).OfType<(Point At, double Up, double Facing)>().Select(b => (b.At, (float)b.Up)).Concat(Realm.Settlers.Where(s => s.LiesUp > 0 && s.LiesAt != null).Select(s => (s.LiesAt!.Value, s.LiesUp))).ToArray();
        foreach (var (id, meal) in _frames.Meals) if (Environment.TickCount64 >= meal.Until) _frames.Meals.Remove(id);
        foreach (var some in _about.Values) some.Clear(); if (_seeds.Count > 100_000) _seeds.Clear(); var loose = new HashSet<int>();
        // Whoever is played is shown as their player moves them, never as the hour's frame last walked them.
        foreach (var played in _guests.Values) if (Realm.PersonOf(played.Deals.Me) is { } inPerson) loose.Add(inPerson.Id);
        WhoRules(); if (_hoodsOf != _now) { _hoodsOf = _now; _hoods.Clear(); for (int i = 0; i < _now.Count; i++) if (_now.Walkers[i].Hooded) _hoods.Add(_now.Walkers[i].Id); }
        foreach (var g in _guests.Values)
        {
            var b = g.Brawl;
            foreach (var f in b.Fray.Foes) { if (IsBeast(f.Id)) continue; var (does, k) = f.Doing switch { FoeDoing.Swinging => (Does.Strike, f.Clock / Combat.TrollSwing), FoeDoing.Reeling => (Does.Reel, f.Clock), FoeDoing.Down => (Does.Down, f.Clock / Combat.TrollDown), FoeDoing.Resting => (Does.Stand, 0), _ => (Does.Walk, 0) }; loose.Add(f.Id); Put(f.Id, Figure.TrollWarrior, SeedOf(f.Id), f.At, f.Facing, does, k, 1); }
            foreach (var a in b.Fray.Allies)
            {
                var (look, job) = b.Beside.GetValueOrDefault(a.Id); var (does, k) = a.Doing switch { AllyDoing.Swinging => (Does.Strike, a.Clock / Combat.Of(a.Arm).Seconds), AllyDoing.Reeling => (Does.Reel, a.Clock), AllyDoing.Resting => (Does.Stand, 0), AllyDoing.Leaving => (Does.Walk, 0), _ => (Does.Run, 0) };
                ushort seed = SeedOf(a.Id); var figure = Folk.Of(look, job, seed); if (a.Doing is not (AllyDoing.Running or AllyDoing.Leaving) && Folk.Holds(figure) != a.Arm) figure = Folk.With(a.Arm, seed); loose.Add(a.Id); Put(a.Id, figure, seed, a.At, a.Facing, does, k, 1);
            }
            foreach (var (id, r) in b.Rivals)
            {
                var (does, k) = r.Doing switch { AllyDoing.Swinging => (Does.Strike, r.Clock / Combat.Of(r.Arm).Seconds), AllyDoing.Reeling => (Does.Reel, r.Clock), AllyDoing.Resting => (Does.Stand, 0), _ => (r.Goes.Wind.Spent ? Does.Walk : Does.Run, 0) };
                loose.Add(id); Put(id, Folk.With(r.Arm, SeedOf(id)), SeedOf(id), r.Goes.At, r.Goes.Facing, does, k, 1);
            }
            foreach (var (id, c) in b.Escort) { loose.Add(id); double since = _time - c.Swings; bool swings = since < 0.9; Put(id, Hired(id), SeedOf(id), c.At, c.Facing, swings ? Does.Strike : c.Asked || b.Stopped is { Blows: true } && _time > c.Swings + 2 ? Does.Walk : Does.Stand, swings ? since / 0.9 : 0, 1); }
            if (b.Led is { } led) { var (at, facing) = Behind(led); var p = Realm.Souls[led.By]; loose.Add(led.By); Put(led.By, Folk.Of(p.Calling == Job.Guard ? Look.Guard : Look.Commoner, p.Calling, SeedOf(led.By)), SeedOf(led.By), at, facing, Does.Walk, 0, 1); }
            foreach (var (id, c) in b.Chasers) { loose.Add(id); bool reels = _time < c.ReelsUntil; Put(id, Figure.Guard, SeedOf(id), c.At, c.Facing, reels ? Does.Reel : c.Wind.Spent ? Does.Walk : Does.Run, reels ? Combat.Winded - (c.ReelsUntil - _time) : 0, 1); }
        }
        // Whoever was paid to bring a load comes with it on the shoulder.
        foreach (var (id, p) in _porters) { if (!loose.Add(id)) continue; ushort looks = SeedOf(id); var figure = Folk.Of(Look.Commoner, Realm.Souls[id].Calling, looks); Lay(id, Seen(id, figure, looks, p.At, p.Facing, Does.Walk, 0, 1, new Slung(Arm.None, Arm.None, 1, Load: p.Gone > p.Empty ? Shouldered.Planks : Shouldered.Nothing)), p.At); }
        // Whoever was knocked for walks to the door, and back again when they are done there.
        foreach (var a in _answers) if (!a.There && loose.Add(a.Who)) { bool walks = _time >= a.Starts; var p = Realm.Souls[a.Who]; ushort looks = SeedOf(a.Who); double all = TownPlan.Length(a.Way), left = all < 0.1 ? 0 : a.Goes ? a.Gone / all : 1 - a.Gone / all; Lay(a.Who, Glimpse.Of(Folk.Of(Look.Commoner, p.Calling, looks, false), looks, a.At, a.Up * Math.Clamp(left, 0, 1), a.Facing, walks ? Does.Walk : Does.Stand, size: 1), a.At, true); }
        // A wagon whose owner has the reins, and those of the land who sit in it or are just getting down.
        foreach (var c in Realm.CoachList)
        {
            if (c.Owner == null) continue; if (c.TakenUp.Count > 0 && Protocol.HourOf(_now) > c.DownFrom) { c.DownFrom = long.MaxValue; Realm.AllDown(c); }
            if (c.Held != null) Lay(WagonKey(c), Glimpse.Of(Figure.Coach, (ushort)(c.Id * 7919 + 13), c.Stand, 0, c.Facing, Does.Seated), c.Stand);
            for (int k = 0; k < c.TakenUp.Count; k++) { int id = c.TakenUp[k]; if (!loose.Add(id) || !Realm.Souls[id].Alive) continue; var (bench, high) = Dealings.BenchAt(c.Stand, c.Facing, k); ushort who = SeedOf(id); var p = Realm.Souls[id]; var sitter = Folk.Of(Look.Commoner, p.Calling, who, false); Lay(id, Glimpse.Of(sitter, who, bench, high, c.Facing, Does.Seated, size: 1, armour: MailOf(sitter)), bench); }
        }
        for (int i = 0; i < _now.Count; i++)
        {
            ref readonly var w = ref _now.Walkers[i]; if (loose.Contains(w.Id)) continue;
            if (!w.At(_part, out var at, out double facing, out bool moving))
            {
                // Out of sight under a roof they are still somewhere, at whatever they are doing: told to whoever is near enough to look in.
                if (w.Inside(_part, 1 / (1.3 * _o.SecondsPerHour), out var nook, out bool crossing)) { bool cries = _stares.TryGetValue(w.Id, out var thief); if (cries) { nook = nook with { Facing = (float)Math.Atan2(thief.At.At.Y - nook.At.Y, thief.At.At.X - nook.At.X), Pose = nook.Pose == Pose.Sleeps ? Pose.Sits : Pose.Talks, Works = false }; crossing = false; } ushort who = SeedOf(w.Id); var worn = Folk.Of(w.Look, w.Job, who, false); var shared = cries || crossing ? Does.Stand : AtShared(w.Id, Folk.Of(nook.Pose)); Lay(w.Id, Glimpse.Of(worn, who, nook.At, nook.Up, nook.Facing, crossing ? Realm.Tipsy(Realm.Souls[w.Id], _now.Hour) ? Does.Stagger : Does.Walk : shared != Does.Stand ? shared : nook.Works ? Folk.WorkOf(worn, w.Job) : Folk.Of(nook.Pose), size: w.Size > 0 ? w.Size : 1, armour: MailOf(worn), slung: nook.Pose == Pose.Sleeps ? default : Slung.Of(worn, w.Job, who, false), hold: crossing || nook.Pose == Pose.Sleeps ? Hold.None : shared != Does.Stand ? Morsel(w.Id, worn) : Tools.For(w.Job, worn, nook.Works ? Folk.WorkOf(worn, w.Job) : Folk.Of(nook.Pose), who, _now.Day, nook.Works, false, Realm.ToolsAtHand(w.Id), Realm.HasPan(w.Id))), nook.At, true); }
                continue;
            }
            bool stares = !moving && _stares.ContainsKey(w.Id); if (!moving && _turned.TryGetValue(w.Id, out var look)) facing = Math.Atan2(look.Y - at.Y, look.X - at.X);
            ushort seed = SeedOf(w.Id);
            // Whoever rides in a wagon sits on its bench, behind the horse the driver is told with.
            if (w.Coach >= 2) { var (bench, high) = Dealings.BenchAt(at, facing, w.Coach - 2); var sitter = Folk.Of(w.Look, w.Job, seed, false); Lay(w.Id, Glimpse.Of(sitter, seed, bench, high, facing, Does.Seated, size: w.Size > 0 ? w.Size : 1, armour: MailOf(sitter)), bench); continue; }
            var figure = w.Coach == 1 ? Figure.Coach : w.Look == Look.Carter && w.ByHorse ? Figure.HorseWagon : Folk.Of(w.Look, Realm.Souls[w.Id].Jail >= 0 || !moving && w.PoseAt(_part) is Pose.Bound or Pose.Stocks ? Job.None : w.Job, seed, w.Fights || w.Look == Look.Commoner && Realm.OnHire(w.Id)); double through = 0; Does does;
            if (_part >= w.FallsAt) { does = Does.Fall; through = (_part - w.FallsAt) * _o.SecondsPerHour; }
            else if (moving && w.RoundAt(_part) is { } round) does = round.Going switch { Going.Runs => Does.Run, Going.Creeps => Does.Creep, _ => Does.Walk };
            else if (moving && Realm.Souls[w.Id].Jail >= 0) does = Does.Bound;      // whoever is held goes nowhere but with their hands tied
            else if (moving) does = w.Look is not (Look.Troll or Look.TrollWarrior or Look.Carter) && (w.Fights || w.Speed / _o.SecondsPerHour > Hurries) ? Does.Run : Does.Walk;
            else does = w.Fights && _part >= w.Stop ? Does.Fray : w.WorksAt(_part) && Folk.WorkOf(figure, w.Job) is not Does.Stand and var work ? work : Folk.Of(w.PoseAt(_part));
            if (does == Does.Chop && w.PoseAt(_part) == Pose.Chops) figure = Figure.Woodcutter;     // the axe comes with the figure, as when a player fells
            bool logs = moving && _part >= w.LogsFrom && _part < w.LogsTo; if (logs && does == Does.Run) does = Does.Walk;
            var (creeps, bears) = ThiefLook(w.Id, moving); if (creeps && does == Does.Walk) does = Does.Creep;
            // Whoever minds a stall sells what they have made: nobody saws or hammers behind the counter.
            if (does == Does.Walk && w.Id >= 0 && !w.Rides && w.HaulAt(_part) == null && Realm.Tipsy(Realm.Souls[w.Id], _now.Hour)) does = Does.Stagger;
            bool sells = !moving && w.WorksAt(_part) && _now.Counters.Any(c => Map.Distance(c.At, at) < 2); if (sells && does < Does.Strike) does = Does.Serve;
            var shares = moving || stares || does is Does.Fall or Does.Fray ? Does.Stand : AtShared(w.Id, does); if (shares != Does.Stand) does = shares;
            // Whoever fell indoors lies on the floor there.
            if (does == Does.Fall && w.Nooks is { Count: 1 } on) { Lay(w.Id, Glimpse.Of(figure, seed, at, on[0].Up, facing, does, through, size: w.Size > 0 ? w.Size : 1, armour: MailOf(figure)), at, true); continue; }
            if (stares && does != Does.Fall) does = Does.Talk;      // they have dropped what they were at, and are calling out
            // Whoever has the household's cart has it as a player has theirs, and nothing else in hand or on the shoulder. What a wagon on the road has aboard is told the same way.
            if (w.HaulAt(_part) is { } haul && does is Does.Walk or Does.Run or Does.Stand) { Lay(w.Id, Seen(w.Id, figure, seed, at, facing, does, 0, w.Size > 0 ? w.Size : 1, along: new Along(0, haul.By == Team.Horse, false, true, haul.By == Team.Horse, haul.By == Team.Hand, Along.Heaped(haul.Kg))), at); continue; }
            if (figure is Figure.Wagon or Figure.HorseWagon) { Lay(w.Id, Seen(w.Id, figure, seed, at, facing, does, through, 1, along: new Along(0, false, false, false, false, false, Along.Heaped(CargoOf(w.Id)))), at); continue; }
            // On a horse of their household's, as a player on theirs. Where they get down to eat or talk it stands by them.
            bool sits = w.Rides && (does is Does.Stand or Does.Walk or Does.Run or Does.Creep); var along = w.Rides && does < Does.Strike ? new Along(0, true, sits, false, false) : default;
            Lay(w.Id, Seen(w.Id, figure, seed, at, facing, does, through, w.Size > 0 ? w.Size : 1, does is Does.Fall or Does.Sleep ? default : Slung.Of(figure, w.Job, seed, moving && !w.Rides, w.WorksBefore && w.Path != null) is var on_ && bears == Hold.Grain ? on_ with { Load = Shouldered.Sack } : logs ? on_ with { Load = Shouldered.Logs } : on_, w.Fights || does >= Does.Strike ? Hold.None : bears == Hold.TaxBag || _gathers.Contains(w.Id) ? Hold.TaxBag : shares != Does.Stand ? Morsel(w.Id, figure) : Rules(w.Id, does, Tools.For(w.Job, figure, does, seed, _now.Day, !moving && !sells && w.WorksAt(_part), true, Realm.ToolsAtHand(w.Id), Realm.HasPan(w.Id))),
                !moving && does == Does.Talk && _gathers.Contains(w.Id) ? Realm.PaysInCoin(at) ? Palm.Coins : Palm.Goods : !moving && does == Does.Talk ? RightIn(w.Id, at) : Palm.Nothing, along), at);
        }
        SeeWild(Put);
        // The dead lie as they fell, in what they wore. One who fell this hour is among the walkers still.
        foreach (var d in _now.Bodies) { long who = d.Id >= 0 ? d.Id : -1L - (Glimpse.Whole(d.At.X) * 1_000_003L ^ Glimpse.Whole(d.At.Y) & 0xFFFFFF); ushort seed = SeedOf(who); Put(who, Folk.Of(d.Look, d.Job, seed, true), seed, d.At, d.Facing, Does.Fall, 5, 1); }
        foreach (var g in _guests.Values)
        {
            if (g.Deals.Bench(_now, _part) is { } carried) g.At = carried;
            var hands = g.Deals.Handling; var arm = hands != Does.Stand ? hands == Does.Hammer ? Arm.Hammer : Arm.None : g.Deals.Doing == Busy.Mine ? Arm.Pick : g.Deals.Doing is Busy.Fell or Busy.Clear or Busy.Split ? Arm.Axe : g.Deals.Doing == Busy.Raise ? Arm.Hammer : g.Deals.Doing == Busy.Knock ? Arm.None : g.Deals.Doing is Busy.Fish or Busy.Hunt ? Arm.Spear : g.Brawl.Arm; var held = HoldOf(g, LooksOf(g, Arm.None).Item2); if (held is not (Hold.None or Hold.Dagger)) arm = Arm.None; var (worn, seed) = g.Worn = LooksOf(g, arm); var act = ActOf(g, out float through); var along = g.Stood?.Along ?? default; if (g.Deals.Drives is { } team) { Lay(g.Face, Glimpse.Of(worn, seed, Dealings.BenchAt(team.Stand, team.Facing, Dealings.OnTheBox).At, Dealings.BenchAt(default, 0, Dealings.OnTheBox).Up, team.Facing, Does.Seated, 0, along, hooded: g.Deals.Me.Hooded, armour: worn == Figure.Guard ? MailOf(worn) : g.Deals.Me.ArmourLeft > 0 ? (int)g.Deals.Me.Armour : 0, limbs: Lost.Bits(g.Deals.Me.LostLimbs)), g.At); continue; }
            var does = act != Does.Stand ? act : hands != Does.Stand ? hands : g.Deals.Doing != Busy.None ? Folk.At(g.Deals.Doing) : g.Gait switch { Gait.Walk => Realm.PersonOf(g.Deals.Me) is { } me && Realm.Tipsy(me, _now.Hour) ? Does.Stagger : Does.Walk, Gait.Run => Does.Run, Gait.Climb => Does.Climb, Gait.Crouch or Gait.Creep => Does.Creep, Gait.Sneak => Does.Sneak, _ => Does.Stand };
            // Whoever passes for a guard is seen in a guard's mail, whatever is under it.
            // Whoever lies down to sleep is seen where they lie: on the bed, if it is one, and on the ground along their tent, head inside.
            var body = g.Deals.Body; if (g.Deals.Doing == Busy.Lie && body is { } lies) { Lay(g.Face, Glimpse.Of(worn, seed, lies.At, lies.Up, lies.Facing, Does.Sleep, 5, along, hooded: g.Deals.Me.Hooded, armour: g.Deals.Me.ArmourLeft > 0 ? (int)g.Deals.Me.Armour : 0, limbs: Lost.Bits(g.Deals.Me.LostLimbs)), lies.At); continue; }
            if (does == Does.Stand && held == Hold.None && Realm.Booths.Any(b => b.Grocer && b.AtCounter && b.Keeper == g.Deals.Me)) { does = Does.Serve; held = Hold.Scoop; }
            Lay(g.Face, Glimpse.Of(worn, seed, body?.At ?? g.At, g.Deals.Doing == Busy.Ride ? Dealings.BenchAt(g.At, 0, g.Deals.OnBench).Up : body?.Up ?? g.Up, body?.Facing ?? g.Facing, does, through, along, hooded: g.Deals.Me.Hooded, armour: worn == Figure.Guard ? MailOf(worn) : g.Deals.Me.ArmourLeft > 0 ? (int)g.Deals.Me.Armour : 0, shows: g.Deals.Shows, limbs: Lost.Bits(g.Deals.Me.LostLimbs), limps: g.Deals.Me.Limps || Realm.WoundLeft(g.Deals.Me) > 0, lit: g.Deals.Me.TorchLit && HeldUp(does), lantern: g.Deals.Me.ByLantern, slung: does == Does.Fall ? default : Slung.Of(g.Deals.Me.Bears, arm, g.Deals.Me.On, g.Deals.Me.Weight, g.Deals.Me.OnFoot) with { Marks = MarksOn(g.Deals.Me), Load = Slung.Over(g.Deals.Me.Has, g.Deals.Me.Has(Stuff.Block), g.Deals.Me.Hitched || g.Deals.Me.HasHorse) }, hold: does is Does.Fall or Does.Bound or Does.Stocks ? Hold.None : held), body?.At ?? g.At);
        }
        SeeAsleep((key, g, at) => Lay(key, g, at)); var dead = Realm.ActiveFallenBodies(FallenHour); for (int i = 0; i < dead.Count; i++) { var d = dead[i]; Lay(-6_000_000_000_000_000L - (Glimpse.Whole(d.At.X) * 1_000_003L ^ Glimpse.Whole(d.At.Y) & 0xFFFFFF) - d.Seed * 997L - i, Glimpse.Of((Figure)d.Figure, d.Seed, d.At, 0, d.Facing, Does.Fall, 5), d.At); }
        void Put(long key, Figure figure, ushort seed, Point at, double facing, Does does, double through, double size) => Lay(key, Seen(key, figure, seed, at, facing, does, through, size), at);
        Glimpse Seen(long key, Figure figure, ushort seed, Point at, double facing, Does does, double through, double size, Slung slung = default, Hold hold = Hold.None, Palm shows = Palm.Nothing, Along along = default) => Glimpse.Of(figure, seed, at, 0, facing, does, through, along, size: size, shows: shows, hooded: key is >= 0 and <= int.MaxValue && _hoods.Contains((int)key), armour: MailOf(figure), limps: Hurt(key), lit: key is >= 0 and <= int.MaxValue && (_torches.Contains((int)key) || _lanterns.Contains((int)key)) && HeldUp(does), lantern: key is >= 0 and <= int.MaxValue && _lanterns.Contains((int)key), slung: does is Does.Fall or Does.Sleep || key is < 0 or > int.MaxValue ? slung : slung with { Marks = MarksOn((int)key, at) }, hold: hold);
        // One of the land who is badly hurt limps like a wounded player, so that a limp does not tell who is played.
        // Whoever was given a share of a meal is seen to eat it: on their bench, or on the ground.
        Does AtShared(int id, Does does) => !_frames.Meals.ContainsKey(id) || does is Does.Sleep or Does.Bound or Does.Stocks ? Does.Stand : does is Does.Seated or Does.Dine or Does.Chat or Does.Drink ? Does.Dine : Does.Eat;
        Hold Morsel(int id, Figure figure) => figure is Figure.Boy or Figure.Girl ? Hold.None : Tools.Food(_frames.Meals[id].What);
        bool Hurt(long key) => key >= 0 && key < Realm.Souls.Count && Realm.Souls[(int)key] is { Alive: true, Clan: < 0, Health: < 0.55f };
        // A guard of the land wears mail (Realm.GuardArmourTakes), and it is seen on them as anybody's is.
        static int MailOf(Figure figure) => figure == Figure.Guard ? (int)Armour.Mail : 0;
        void Lay(long key, Glimpse g, Point at, bool indoors = false) { var c = ((int)Math.Floor(at.X / Cell), (int)Math.Floor(at.Y / Cell)); if (!_about.TryGetValue(c, out var some)) _about[c] = some = new(); some.Add((key, g, at, indoors)); }
    }
    /// <summary>Whoever robs has a cloth over their face where they lie in wait, but not by their own fire or on an errand in a village. Whoever is hired to guard has a band on the arm.</summary>
    Marks MarksOn(int id, Point at) { if (id >= Realm.Souls.Count) return Marks.None; var p = Realm.Souls[id]; var band = p.Clan < 0 && p.Jail < 0 ? Realm.GangOf(p) : null; return (band != null && band.Runner != id && _hoods.Contains(id) && Map.Distance(at, band.Camp) > 25 ? Marks.Cloth : 0) | (Realm.OnHire(id) ? Marks.Band : 0); }
    /// <summary>Whoever is hired to guard a road or a cart stays in their own plain clothes, with a weapon in hand and the band on the arm: a village's uniform is for the village's guards.</summary>
    Figure Hired(int id) => Folk.Of(Look.Commoner, Job.Warrior, SeedOf(id), true);
    Marks MarksOn(Settler s) => (s.Hooded && Realm.BandOf(s) != null ? Marks.Cloth : 0) | (Realm.Sworn(s) || s.GuardsAt > 0 ? Marks.Band : 0);
    /// <summary>What a trader on the road has aboard, in kilograms.</summary>
    int CargoOf(int id) { if (Realm.Souls[id].Family is not (>= 0 and var f) || Realm.Families[f].Trip is not { } t) return 0; double kg = 0; for (int w = 0; w < t.Cargo.Length; w++) kg += t.Cargo[w] * Callings.Weighs[w]; return (int)kg; }
    static long WagonKey(Coach c) => -5_000_000_000_000_000L - c.Id;
    /// <summary>Metres a second above which somebody is running, as the game draws it.</summary>
    const double Hurries = 4.2;

    /// <summary>Tells each player of everybody within sight: those near by ten times a second, the others less often, and at once who has gone.</summary>
    void TellOfFolk()
    {
        if (_time < _folkAt + 0.1 || _guests.Count == 0 || !Monitor.TryEnter(_gate)) return;
        try
        {
            _folkAt = _time; _tick++; LookAbout(); var fresh = new List<(ushort Id, Glimpse Is)>();
            foreach (var g in _guests.Values)
            {
                fresh.Clear(); int reach = (int)Math.Ceiling(Protocol.SeesPeople / Cell), cx = (int)Math.Floor(g.At.X / Cell), cy = (int)Math.Floor(g.At.Y / Cell);
                for (int x = cx - reach; x <= cx + reach; x++) for (int y = cy - reach; y <= cy + reach; y++)
                {
                    if (!_about.TryGetValue((x, y), out var some)) continue;
                    foreach (var (key, now, at, indoors) in some)
                    {
                        // Somebody under a roof is told of up to the storey the player stands on: the house they are in is opened above that.
                        double far = Map.Distance(at, g.At); if (key == g.Face || g.Deals.Drives is { } own && key == WagonKey(own) || far > (indoors ? Protocol.SeesIndoors : Protocol.SeesPeople) || indoors && now.Up > (g.Up + 2) * 100) continue;
                        if (!g.Sees.TryGetValue(key, out var k)) { ushort id; do id = (ushort)_dice.Next(1, 65536); while (!g.Taken.Add(id)); g.Sees[key] = k = new Beheld { Id = id }; }
                        if (k.SeenAt == _tick) continue; k.SeenAt = _tick;      // somebody who fell is in the hour twice as it turns
                        int every = Folk.Every(far); bool due = k.SaidAt < 0 || (_tick + k.Id) % every == 0; if (!due || now == k.Last && _tick - k.SaidAt < Folk.Again) continue;
                        k.Last = now; k.SaidAt = _tick; fresh.Add((k.Id, now));
                    }
                }
                foreach (var (key, k) in g.Sees) if (k.SeenAt != _tick) { g.Sees.Remove(key); g.Lost.Add((k.Id, _tick)); }
                // Said again for a while, since any one word may be lost. Only then may somebody else go by that number.
                g.Lost.RemoveAll(l => { if (_tick - l.At < 60) return false; g.Taken.Remove(l.Id); return true; });
                // By number, which is chance, so that not even the order says anything.
                fresh.Sort((a, b) => a.Id.CompareTo(b.Id)); var gone = g.Lost.Where(l => _tick - l.At < 6).Take(150).ToList(); int bx = Glimpse.Whole(g.At.X), by = Glimpse.Whole(g.At.Y), next = 0, room = g.Peer.GetMaxSinglePacketSize(DeliveryMethod.Sequenced) - Sealed.Tag - 8; bool first = true;
                do
                {
                    var w = new NetDataWriter(); w.Put((byte)Tells.Folk); w.Put(Protocol.HourOf(_now)); w.Put((float)_part); w.Put(bx); w.Put(by); w.Put((byte)(first ? gone.Count : 0)); if (first) foreach (var l in gone) w.Put(l.Id); first = false;
                    while (next < fresh.Count && w.Length + Glimpse.Most <= room) { fresh[next].Is.Write(w, fresh[next].Id, bx, by); next++; } Send(g, w, DeliveryMethod.Sequenced);
                } while (next < fresh.Count);
            }
        }
        finally { Monitor.Exit(_gate); }
    }
    /// <summary>They are somewhere else all at once, which no villager ever is. So whoever sees them there sees somebody new.</summary>
    void NewFace(Guest g) => g.Face = ++_faces;
    /// <summary>The number one player has for another, or 0 if they are not in sight.</summary>
    internal int NumberOf(int seer, int who) { var g = _guests.Values.First(g => g.Id == seer); var o = _guests.Values.FirstOrDefault(o => o.Id == who); return o != null && g.Sees.TryGetValue(o.Face, out var k) ? k.Id : 0; }
    internal int NumberOfSoul(int seer, int id) => _guests.Values.First(g => g.Id == seer).Sees.TryGetValue(id, out var k) ? k.Id : 0;

    Does ActOf(Guest g, out float through)
    {
        var b = g.Brawl; through = 0; if (b.DownAt >= 0) { through = (float)(_time - b.DownAt); return Does.Fall; } if (b.Fray.Swinging) { through = (float)b.Fray.SwingPart; return Does.Strike; }
        if (_time < b.HitAt + 0.35) { through = (float)(_time - b.HitAt); return Does.Reel; } if (b.HeldUntil > _time) return b.Roped ? Does.Bound : Does.Stocks; return Shielded(g) ? Does.Guard : Does.Stand;
    }
}
