using LivingWorld.Sim;
namespace LivingWorld.Net;

// Wolves and boar among several players. Where they are, how many, how hungry, and whether they come for somebody is the land's own business
// (RealmWolves.cs), and how they fight is Fray's. This part walks them from where they were to where they are, the same for everybody who
// sees them. A pack that comes, comes for one player; whoever stands by them can help.
public sealed partial class Host
{
    /// <summary>One of them near a player: where it stands just now, and where it has a mind to be.</summary>
    sealed class Roamer { public int Id, Pack; public Point At, Home; public double Facing, Drawn, Pace, Bolts, Size; public double Until; public bool Gone; public bool Wolf => Realm.IsWolf(Id); }
    readonly Dictionary<int, Roamer> _roam = new();
    /// <summary>Which player a pack has made up its mind to come for, and until when one that has not will not think of it again.</summary>
    readonly Dictionary<int, Guest> _hunts = new(); readonly Dictionary<int, double> _shy = new();
    readonly List<(int Id, Point At, double Facing, double Size, double Since, int Until)> _carcasses = new();
    int _roamHour = -1; double _mindAt; bool _roamed;
    /// <summary>As when playing alone: how far off they are kept up with, how near a pack takes notice of somebody, how near they let anybody come whom they do not want, and how far their howling carries.</summary>
    const double KeepsUp = 420, Scents = 75, Shies = 24, Carries = 2200;

    static bool IsBeast(int id) => Realm.IsWolf(id) || Realm.IsBoar(id) || Realm.IsDark(id);
    /// <summary>What those in a fight amount to, in trolls, for whoever is thinking of joining it.</summary>
    static int Weigh(Fray fray) => (int)Math.Ceiling(fray.Foes.Where(f => f.Doing != FoeDoing.Leaving).Sum(f => f.Breed == Breed.Wolf ? 0.35 : f.Breed == Breed.Boar ? 0.5 : 1));
    /// <summary>Whether a beast could go for them at all.</summary>
    bool AtLarge(Guest g) => g.Deals.Me.Health > 0 && !g.Brawl.Rooted(_time) && g.Up < OutOfReach && !Solid(g.At);

    /// <summary>Carries them on. The gate is held, and the fights come after.</summary>
    void Wilds(double delta)
    {
        if (!Realm.Wolves && !Realm.DarkThings || _guests.Count == 0) return; int hour = _now.Day * 24 + _now.Hour;
        if (hour != _roamHour || _guests.Values.Any(g => Map.Distance(g.At, g.WildAt) > 80)) LookForWild(hour);
        if (Realm.DarkThings) { Encounters(delta); Lookouts(); }
        if (_time >= _mindAt) { _mindAt = _time + 0.7; Minds(); }
        foreach (var r in _roam.Values.ToArray())
        {
            if (_guests.Values.FirstOrDefault(g => g.Brawl.Fray.Find(r.Id) != null)?.Brawl.Fray.Find(r.Id) is { } foe) { r.At = foe.At; r.Facing = foe.Facing; r.Pace = delta > 0 ? r.Pace * 0.7 + 0.3 * Math.Max(0, foe.Walked - r.Drawn) / delta : 0; r.Drawn = foe.Walked; if (!r.Wolf) r.Home = foe.At; continue; }
            r.Drawn = 0; var near = _guests.Values.MinBy(g => Map.Distance(g.At, r.At))!; double far = Map.Distance(r.At, near.At); if (r.Gone && far > 130) { _roam.Remove(r.Id); continue; }
            // With nobody to see it, it is simply where it means to be.
            if (!Realm.IsDark(r.Id) && far > Protocol.SeesPeople + 40 && !_hunts.ContainsKey(r.Pack)) { r.At = r.Home; r.Pace = 0; r.Bolts = 0; continue; }
            double away = Math.Atan2(r.At.Y - near.At.Y, r.At.X - near.At.X), pace = 1.6; var to = r.Home;
            if (Realm.IsDark(r.Id))
            {
                if (_time > r.Until || far > KeepsUp) { _roam.Remove(r.Id); continue; }
                var breed = Breed.Of(Realm.KindOf(r.Id)); var target = _guests.Values.Where(g => g.DangerAt <= _time && AtLarge(g)).MinBy(g => Map.Distance(r.At, g.At));
                if (target != null && Map.Distance(target.At, r.At) < Scents)
                {
                    to = target.At; pace = 6.5;
                    if (Map.Distance(to, r.At) < breed.Notice && Open(r.At, to) && target.Brawl.Fray.Join(r.Id, r.At, r.Facing, breed)) { target.Deals.Do("close", _time); continue; }
                }
                Goes(r, to, pace * delta, delta); continue;
            }
            // Left to itself it noses about its own ground, a new spot every twelve seconds; a wolf lies up through the day.
            if (!(r.Wolf && _now.Hour is >= 9 and < 16)) { double spot = r.Id * 2.4 + (int)(_time / 12 + r.Id * 0.618) * 2.4; to = new Point(to.X + 4 * Math.Cos(spot), to.Y + 4 * Math.Sin(spot)); }
            if (r.Wolf && _hunts.TryGetValue(r.Pack, out var prey))
            {
                // They come on together and spread out, and those there is no room for go round and wait.
                double gap = Map.Distance(r.At, prey.At); if (gap < Breed.Wolf.Notice * 0.75 && prey.Brawl.Fray.Join(r.Id, r.At, r.Facing, Breed.Wolf)) { prey.Deals.Do("close", _time); continue; }
                double a = r.Id * 2.4 + _time * 0.45 * (r.Id % 2 == 0 ? 1 : -1), off = gap > 26 ? 0 : 9; to = new Point(prey.At.X + off * Math.Cos(a), prey.At.Y + off * Math.Sin(a)); pace = 6.5;
            }
            else if (!r.Wolf && AtLarge(near) && far < Breed.Boar.Notice && (r.Bolts > 0 ? far < 2.6 : Realm.BoarStands(r.Id)) && near.Brawl.Fray.Join(r.Id, r.At, away + Math.PI, Breed.Boar)) { near.Deals.Do("close", _time); continue; }
            else if (r.Wolf ? far < Shies : r.Bolts > 0 || far < 10.5 && !Realm.BoarStands(r.Id)) { if (!r.Wolf && r.Bolts <= 0) r.Bolts = 5; to = new Point(r.At.X + 20 * Math.Cos(away), r.At.Y + 20 * Math.Sin(away)); pace = r.Wolf ? 5 : 6.4; }
            else if (Map.Distance(r.At, r.Home) > 25) pace = r.Wolf ? 4.5 : 3;
            if (r.Bolts > 0 && (r.Bolts -= delta) <= 0) { r.Home = r.At; r.Bolts = 0; }
            Goes(r, to, pace * delta, delta);
        }
        _carcasses.RemoveAll(c => c.Until <= hour);
    }
    static Figure WildFigure(int id) => Realm.IsDark(id) ? (Figure)((int)Figure.Goblin + (int)Realm.KindOf(id)) : Realm.IsWolf(id) ? Figure.Wolf : Figure.Boar;

    void Encounters(double delta)
    {
        bool night = _now.Hour is < Realm.DawnAt or >= Realm.NightFrom;
        foreach (var g in _guests.Values)
        {
            if (g.DangerAt == 0) g.DangerAt = _time + Realm.Grace;
            if (g.DangerAt > _time || !AtLarge(g)) continue;
            foreach (var raid in Realm.Incursions)
            {
                if (_now.Hour < raid.Hour || _now.Hour >= raid.Hour + 2 || raid.Count == 0) continue;
                var place = Realm.Places[raid.Place]; double reach = place.Streets.Reach + 25;
                if (Map.Distance(g.At, place.Centre) > reach + 60 || _roam.Values.Any(r => r.Pack == raid.First)) continue;
                Arrive(place.Centre, reach, raid.First, raid.Count, raid);
            }
            if (_dice.NextDouble() >= delta / (night ? Realm.NightSeconds : Realm.DaySeconds) || Realm.PlaceAt(g.At) != null || _roam.Values.Any(r => Realm.IsDark(r.Id) && Map.Distance(r.At, g.At) < Scents)) continue;
            if (!Land.Round(g.At, 35).Any(k => Realm.Tread.Broad(k) > 0)) continue;
            var kind = Realm.ThreatAt(night, _dice.Next(6));
            if (kind == Threat.Bear && !Land.Round(g.At, 60).Any(k => Realm.Land.Trees[k] >= 60) && _dice.Next(5) != 0) kind = Threat.Goblin;
            Arrive(g.At, 34, Realm.NewBand(kind), Realm.Band(kind, _dice.Next(4)), null);
        }
    }
    void Arrive(Point to, double radius, int first, int count, Realm.Incursion? raid)
    {
        var kind = Realm.KindOf(first); var spots = new List<Point>();
        for (int attempt = 0; attempt < 20; attempt++)
        {
            spots.Clear(); double a = _dice.NextDouble() * 2 * Math.PI;
            for (int i = 0; i < count; i++)
            {
                double way = a + i * 2.2 / radius; var p = new Point(to.X + radius * Math.Cos(way), to.Y + radius * Math.Sin(way));
                if (Land.At(p) < 0 || Realm.Land.Wet(p) || Solid(p) || _houses.Near(p) || Realm.BuiltBy(p) != null || _guests.Values.Any(g => Map.Distance(g.At, p) < 18)) break;
                spots.Add(p);
            }
            if (spots.Count == count) break;
        }
        if (spots.Count != count) return;
        for (int i = 0; i < count; i++)
        {
            int id = first + i * 4; if (raid != null && !raid.Standing(id)) continue;
            _roam[id] = new Roamer { Id = id, Pack = first, At = spots[i], Home = to, Size = 1, Until = _time + (raid == null ? 110 : 2 * _o.SecondsPerHour) };
        }
        string who = kind == Threat.Goblin ? "Goblins" : $"A {Breed.Of(kind).Name}";
        foreach (var g in _guests.Values) if (Map.Distance(g.At, to) <= radius + 60)
        {
            Tell(g, Blow.Hunted); g.Deals.Say($"{who}. {(raid == null ? "On the road ahead!" : $"At {Realm.Places[raid.Place].Name}!")}");
        }
    }

    void LookForWild(int hour)
    {
        bool turned = hour != _roamHour; _roamHour = hour; var here = new HashSet<int>();
        foreach (var g in _guests.Values)
        {
            g.WildAt = g.At;
            foreach (var c in Realm.Creatures(g.At, KeepsUp, _now.Hour))
            {
                if (!here.Add(c.Id)) continue; if (_roam.TryGetValue(c.Id, out var r)) { if (r.Wolf) r.Home = c.At; r.Gone = false; r.Size = c.Size; }
                else _roam[c.Id] = new Roamer { Id = c.Id, Pack = c.Pack, At = c.At, Home = c.At, Size = c.Size, Facing = c.Id * 2.4 % (2 * Math.PI) };
            }
            if (turned && _roamed && _now.Hour is < 5 or >= 20 && hour >= g.HowledAt + 2 && Realm.NearestPack(g.At, _now.Hour) < Carries) { g.HowledAt = hour; Tell(g, Blow.Howls); }
        }
        _roamed = true;
        // One that the land now has elsewhere walks off, and is let go once it is out of sight.
        foreach (var r in _roam.Values) if (!Realm.IsDark(r.Id) && !here.Contains(r.Id) && !r.Gone) { r.Gone = true; var near = _guests.Values.MinBy(g => Map.Distance(g.At, r.At))!; double a = Math.Atan2(r.At.Y - near.At.Y, r.At.X - near.At.X); r.Home = new Point(r.At.X + 200 * Math.Cos(a), r.At.Y + 200 * Math.Sin(a)); }
    }
    void Goes(Roamer r, Point to, double step, double delta)
    {
        double dx = to.X - r.At.X, dy = to.Y - r.At.Y, d = Math.Sqrt(dx * dx + dy * dy); r.Pace = 0; if (d < 0.7 || step <= 0) return; step = Math.Min(step, d); double way = Math.Atan2(dy, dx);
        foreach (double turn in new[] { 0, 0.7, -0.7, 1.4, -1.4 })
        {
            double c = Math.Cos(way + turn), s = Math.Sin(way + turn); var next = new Point(r.At.X + step * c, r.At.Y + step * s); if (Realm.Land.Wet(next) && !Realm.Land.Wet(r.At) || !Open(r.At, new Point(next.X + 0.6 * c, next.Y + 0.6 * s))) continue;
            r.Facing += Turn(r.Facing, way + turn) * Math.Min(1, delta * 7); r.At = next; r.Pace = step / delta; return;
        }
    }

    /// <summary>Whether each pack near somebody has a mind to come for them, now and then thought over again.</summary>
    void Minds()
    {
        foreach (var gone in _hunts.Where(h => !_guests.ContainsValue(h.Value) || !AtLarge(h.Value)).Select(h => h.Key).ToList()) _hunts.Remove(gone);
        foreach (var pack in _roam.Values.Where(r => r.Wolf && !r.Gone).GroupBy(r => r.Pack))
        {
            var all = pack.ToList(); if (_hunts.TryGetValue(pack.Key, out var prey)) { if (all.Min(r => Map.Distance(r.At, prey.At)) > Scents) _hunts.Remove(pack.Key); continue; }
            if (_shy.GetValueOrDefault(pack.Key) > _time) continue; bool thought = false;
            foreach (var g in _guests.Values.Where(AtLarge).Select(g => (g, far: all.Min(r => Map.Distance(r.At, g.At)))).Where(x => x.far <= Scents).OrderBy(x => x.far).Select(x => x.g))
            {
                thought = true; var near = all.MinBy(r => Map.Distance(r.At, g.At))!; int mates = all.Count(r => Map.Distance(r.At, near.At) < 30) - 1; if (!Realm.WolfComes(near.Id, 1, mates, g.Deals.Me, g.Brawl.Arm, Backers(g), g.At, _now.Hour)) continue;
                _hunts[pack.Key] = g; Tell(g, Blow.Hunted); g.Deals.Say($"Wolves. {(mates == 0 ? "One, and it has" : $"{mates + 1} of them, and they have")} your scent."); break;
            }
            if (thought && !_hunts.ContainsKey(pack.Key)) _shy[pack.Key] = _time + 3;
        }
        foreach (int id in _hunts.Keys.Where(id => !_roam.Values.Any(r => r.Wolf && r.Pack == id)).ToList()) _hunts.Remove(id);
    }
    /// <summary>People close enough for a wolf to think of them as with the player. It does not ask who is one.</summary>
    int Backers(Guest g)
    {
        int n = _guests.Values.Count(o => o != g && o.Brawl.DownAt < 0 && Map.Distance(o.At, g.At) < Company);
        for (int i = 0; i < _now.Count; i++) { ref readonly var w = ref _now.Walkers[i]; if (w.Look is not (Look.Troll or Look.TrollWarrior or Look.Child) && _part < w.FallsAt && w.At(_part, out var p, out _, out _) && Map.Distance(p, g.At) < Company) n++; }
        return n;
    }
    /// <summary>In a fight each thinks again as it is hurt and as the others fall. When one of a pack has had enough, so have the rest before long.</summary>
    void NerveOfBeasts(Guest g)
    {
        int folk = -1;
        foreach (var f in g.Brawl.Fray.Foes)
        {
            if (f.Breed != Breed.Wolf || f.Doing is FoeDoing.Leaving or FoeDoing.Swinging || !_roam.TryGetValue(f.Id, out var r)) continue; int mates = _roam.Values.Count(o => o.Wolf && o.Pack == r.Pack && o.Id != r.Id && Map.Distance(o.At, r.At) < 30); if (folk < 0) folk = Backers(g);
            if (!Realm.WolfGoes(f.Id, f.Health / (double)f.Breed.Health, mates, g.Deals.Me, g.Brawl.Arm, folk, g.At, _now.Hour)) continue; f.Doing = FoeDoing.Leaving; f.Clock = 0; f.Wary = 20; if (f.Hurt && mates > 0) continue;
            if (_hunts.Remove(r.Pack)) { _shy[r.Pack] = _time + 40; g.Deals.Say("The wolves have had enough."); }
        }
    }

    /// <summary>One is dead, by a player's hand or by that of somebody who came to their side.</summary>
    void Killed(Guest g, int id, Point at, double facing, int by)
    {
        bool wolf = Realm.IsWolf(id); double size = _roam.Remove(id, out var r) ? r.Size : 1; _carcasses.Add((id, at, facing, size, _time, _now.Day * 24 + _now.Hour + 10));
        if (Realm.IsDark(id)) { Realm.FellDark(id); g.Deals.Say($"The {Breed.Of(Realm.KindOf(id)).Name} is dead."); return; }
        if (by >= 0) { Realm.KilledBy(by, id); g.Deals.Say($"{Realm.Souls[by].Name} kills the {(wolf ? "wolf" : "boar")}."); return; }
        if (Realm.Kill(g.Deals.Me, id) is not { } got) return; string level = ""; if (got.Level > 0) { level = $" You are getting better at hunting (level {got.Level})."; Tell(g, Blow.Better); }
        g.Deals.Say(wolf ? $"The wolf is dead.{(got.Hide > 0 ? " You take its skin." : "")}{(got.Place >= 0 ? $" {Realm.Places[got.Place].Name} would pay for that: ask anybody there." : "")}{level}" : $"The boar is dead. {(got.Meat + got.Hide > 0 ? $"You take {got.Meat} meat and {got.Hide} hide." : "You cannot carry any of it.")}{level}");
    }
    /// <summary>Where one is that somebody follows, if it is near enough to anybody to be kept up with.</summary>
    Point? RoamsAt(int id) => _roam.TryGetValue(id, out var r) ? r.At : null;

    /// <summary>What there is of them to be seen at this moment, for whoever writes down who is about.</summary>
    void SeeWild(Action<long, Figure, ushort, Point, double, Does, double, double> put)
    {
        foreach (var r in _roam.Values)
        {
            Foe? foe = null; foreach (var g in _guests.Values) if ((foe = g.Brawl.Fray.Find(r.Id)) != null) break;
            var (does, k) = foe?.Doing switch { FoeDoing.Swinging => (Does.Strike, foe.Clock / foe.Breed.Swing), FoeDoing.Reeling => (Does.Reel, foe.Clock), FoeDoing.Down => (Does.Down, foe.Clock / foe.Breed.Down), _ => (r.Pace > 2.8 ? Does.Run : r.Pace > 0.3 ? Does.Walk : Does.Stand, 0) };
            put(r.Id, WildFigure(r.Id), SeedOf(r.Id), r.At, r.Facing, does, k, r.Size);
        }
        foreach (var c in _carcasses) put(c.Id, WildFigure(c.Id), SeedOf(c.Id), c.At, c.Facing, Does.Fall, _time - c.Since, c.Size);
    }
}
