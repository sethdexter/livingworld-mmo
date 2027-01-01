namespace LivingWorld.Sim;

/// <summary>Trolls who live off one stretch of wild land, and what they remember of their neighbours.</summary>
public sealed partial class Clan
{
    public int Id; public string Name = ""; public Point Camp;
    public readonly List<int> Members = new();
    /// <summary>Days of food for one troll, and coin they have taken.</summary>
    public double Food; public long Coins;
    public readonly List<Plot> Huts = new();
    /// <summary>Logs dragged in for the next hut.</summary>
    internal double Poles;
    /// <summary>How sorely each place has hurt them, by its number. It fades.</summary>
    internal readonly Dictionary<int, double> Wary = new();
    /// <summary>How much they have come to fear somebody who has killed their own. It fades with the months.</summary>
    public readonly Dictionary<Settler, double> Fears = new();
    internal double Room; internal int StruckDay = -60, MovedDay;
    /// <summary>The days of food a mouth they had when they last took stock, a month back at most, and whether they had as much again by then: a clan that is living its store down does not whelp.</summary>
    internal double Kept; public bool Thrives = true;
    public Lair? Lurk;
    public int WarlordPlusOne;
    public Point? Stronghold;
    public string StrongholdKind = "";
    public bool Living => Members.Count > 0;
}

/// <summary>Trolls lying in wait beside a road, taking a share of whatever comes by.</summary>
public sealed class Lair { public Point At; public readonly List<int> Members = new(); public int Since; internal double Took; }

/// <summary>A fight on a given day and hour: where, who was in it and who fell.</summary>
public sealed record Fight(int Day, int Hour, Point At, double Facing, int Clan, int Place, IReadOnlyList<int> Trolls, IReadOnlyList<int> Defenders, IReadOnlyList<int> Fallen)
{
    /// <summary>Who had the better of it. A raid knows only when its hour is over.</summary>
    public bool TrollsWon { get; internal set; }
    /// <summary>Nobody struck a blow: those who went out turned back.</summary>
    public bool CalledOff { get; internal set; }
}

/// <summary>
/// The trolls of the wider land. They hunt and forage, and are no trouble as long as that feeds them. When there are too many
/// of them, or people have cut down and hunted out the land they live from, they take from whoever has something and cannot hold it.
/// </summary>
public sealed partial class Realm
{
    public readonly List<Clan> Clans = new(); public readonly List<Fight> Fights = new();
    /// <summary>How dangerous traders hold the road between two markets to be, by the settlements they sit in.</summary>
    readonly Dictionary<(int, int), double> _peril = new();
    /// <summary>How far trolls go to strike and be there by evening, in metres.</summary>
    const double Strikes = 10_000; const double Forages = 1500;
    /// <summary>How many of the other side a side's strength fells or hurts in one clash: trolls hit harder than they are hit.</summary>
    const double TrollBlows = 0.07, FolkBlows = 0.055;
    const double TrollStrength = 1.8, GuardStrength = 1.3, FolkStrength = 0.6, StaveStrength = 0.8;

    static bool Untilled(Terrain t) => t is Terrain.Forest or Terrain.Heath or Terrain.Rock or Terrain.Marsh;
    /// <summary>How many trolls the wild land about a spot would feed. Where people live near, there is less to be had.</summary>
    double Feeds(Point at, Clan? own)
    {
        double sum = 0; foreach (int c in Land.Round(at, Forages)) if (Untilled(Land.Kind[c])) sum += (Land.Kind[c] == Terrain.Forest ? 1 : 0.55) * Math.Min(1, 0.7 * (WildStock.Finds(Wild.Game, WildStock.Of(c)) + WildStock.Finds(Wild.Greens, WildStock.Of(c))));
        double less = 0; foreach (var s in Places) if (s.Living && Map.Distance(s.Centre, at) is < 3000 and var d) less += s.People / 260.0 * (1 - d / 3000);
        foreach (var o in Clans) if (o != own && o.Living && Map.Distance(o.Camp, at) is < 2 * Forages and var d) less += 0.6 * (1 - d / (2 * Forages));
        return Math.Max(0, sum / 260.0 * (1 - Math.Min(0.9, less)));
    }

    Clan? SettleClan(IReadOnlyList<int>? members, Point? from, int count)
    {
        Point? best = null; double most = 6;
        for (int i = 0; i < 90; i++)
        {
            Point at; if (from is { } f) { double a = 2 * Math.PI * _rng.Unit(), r = 1800 + 4500 * _rng.Unit(); at = new(f.X + r * Math.Cos(a), f.Y + r * Math.Sin(a)); } else at = new((_rng.Unit() - 0.5) * 15000, (_rng.Unit() - 0.5) * 15000);
            int c = Land.At(at); if (c < 0 || !Untilled(Land.Kind[c]) || Land.Wet(at) || Math.Abs(at.X) > 7700 || Math.Abs(at.Y) > 7700) continue;
            double near = Places.Where(s => s.Living).Min(s => Map.Distance(s.Centre, at)); if (near < 2200) continue;
            double good = Feeds(at, null) + (Land.Kind[c] == Terrain.Rock ? 6 : 0) + Math.Min(near, 5000) / 700; if (good <= most) continue;
            if (Over.Way(at, Places[0].Centre).Path == null) continue;
            most = good; best = at;
        }
        if (best is not { } camp) return null;
        var clan = new Clan { Id = Clans.Count, Camp = camp, MovedDay = Day, Name = TrollNames[Clans.Count * 7 % TrollNames.Length] + (Clans.Count >= TrollNames.Length ? " the Younger" : "") }; Clans.Add(clan);
        if (members != null) { clan.Members.AddRange(members); foreach (int i in members) if (Souls[i].Family >= 0) Souls[i].Gang = clan.Id; else Souls[i].Clan = clan.Id; }
        else for (int i = 0; i < count; i++) Whelp(clan, 12 + _rng.Next(35));
        clan.Food = clan.Members.Count * 20; clan.Room = Feeds(camp, clan); return clan;
    }
    static readonly string[] TrollNames = { "Grukh", "Morg", "Thrag", "Ulgar", "Skarn", "Bolvar", "Hrud", "Karg", "Drom", "Ygg" };
    static readonly string[] TrollFirst = { "Ugga", "Brak", "Mogh", "Skra", "Durg", "Hulda", "Grum", "Yorga", "Stig", "Torva", "Krell", "Ragna", "Olm", "Bruni" };
    void Whelp(Clan clan, int age)
    {
        var p = new Soul { Id = Souls.Count, Clan = clan.Id, Seed = (int)(_rng.NextU64() >> 33), Woman = _rng.Chance(0.5), BornDay = Day - age * World.DaysPerYear - _rng.Next(World.DaysPerYear), Name = $"{TrollFirst[_rng.Next(TrollFirst.Length)]} of {clan.Name}", Calling = Job.Forager };
        p.Nature = Nature.Of(p.Seed); Souls.Add(p); clan.Members.Add(p.Id);
    }
    /// <summary>
    /// Who goes without when the pot is so many meals short. Those who bring the food in eat first: the warriors, then the other grown,
    /// then the young from the eldest down. So a clan that has outgrown what it brings in loses its youngest, and those who could mend it stay on their feet.
    /// </summary>
    HashSet<int> GoShort(Clan clan, double meals)
    {
        int n = Math.Min(clan.Members.Count, (int)Math.Ceiling(meals - 1e-9)); var last = new HashSet<int>(); if (n <= 0) return last;
        foreach (int i in clan.Members.OrderBy(i => Souls[i].Years(Day) >= 14 ? Souls[i].Calling == Job.Warrior ? 1 : 2 : 3).ThenBy(i => Souls[i].BornDay).ThenBy(i => i).Skip(clan.Members.Count - n)) last.Add(i);
        return last;
    }
    bool Fit(int id) => Souls[id] is var p && p.Alive && p.Health > 0.6 && p.Years(Day) >= 14;

    // ---- a clan's day ----

    void Trolls()
    {
        if (!Options.Trolls) return;
        foreach (var clan in Clans.ToArray()) if (clan.Folk) { if (clan.Living) StepGang(clan); } else if (clan.Living) StepClan(clan);
        if (Coaches) WhoTurns();
        foreach (var key in _peril.Keys.ToArray()) if ((_peril[key] *= 0.985) < 0.02) _peril.Remove(key);
        // The land beyond the hills has more of them. Now and then some come down where nobody holds the wild.
        int all = Clans.Sum(c => c.Folk ? 0 : c.Members.Count); if (Day % 30 == 11 && _rng.Chance(0.16 * Math.Max(0.04, 1 - all / (15 + People * 0.16))) && SettleClan(null, null, 10 + _rng.Next(12) + People / 40) is { } come) Tell("trolls", $"Trolls have come down out of the hills. {come.Name} leads them.");
    }

    void StepClan(Clan clan)
    {
        CheckWarlord(clan);
        if (Day % 30 == clan.Id % 30) { clan.Room = Feeds(clan.Camp, clan); foreach (var k in clan.Fears.Keys.ToArray()) if ((clan.Fears[k] *= 0.85) < 0.05) clan.Fears.Remove(k); foreach (int k in clan.Wary.Keys.ToArray()) if ((clan.Wary[k] *= 0.88) < 0.05) clan.Wary.Remove(k); }
        int n = clan.Members.Count, grown = 0, warriors = 0; foreach (int i in clan.Members) if (Souls[i].Years(Day) >= 14) { grown++; if (Souls[i].Calling == Job.Warrior) warriors++; }
        // Each finds what is there to find, and the more of them look the less that is.
        int away = clan.Lurk?.Members.Count ?? 0, seek = Math.Max(0, grown - away - (int)(warriors * 0.6));
        clan.Food += Gleans(clan, seek) * (Season == 3 ? 0.65 : Season == 2 ? 1.25 : 1) - n * 0.92;
        clan.Food = Math.Min(clan.Food, n * 60.0); bool starving = clan.Food < 0; var unfed = starving ? GoShort(clan, -clan.Food / 0.92) : null; if (starving) clan.Food = 0;
        double days = clan.Food / n, hunger = Math.Clamp(1 - days / 18, 0, 1);
        // Once a month they take stock. A clan that is living its store down does not whelp, however much of the store is left.
        if (Day % 30 == clan.Id % 30) { clan.Thrives = days >= clan.Kept - 1e-9; clan.Kept = days; }
        foreach (int i in clan.Members.ToArray())
        {
            var p = Souls[i]; p.Health = Math.Clamp(p.Health + (unfed?.Contains(i) == true ? -0.02 : 0.015), 0, 1); p.Doing = Doing.Rest; p.At = default; p.AtHome = true;
            if (clan.Lurk?.Members.Contains(i) == true) { p.Doing = Doing.Travel; p.At = Near(clan.Lurk.At, 14, p.Seed); p.AtHome = false; }
            else if (p.Years(Day) >= 14 && Own(p.Seed, Day, 5) < 0.75) { p.Doing = Doing.Forage; p.AtHome = false; p.At = Near(clan.Camp, 700, p.Seed + Day); }
            if (p.Health <= 0 && _rng.Chance(0.1) || _rng.Chance((p.Years(Day) > 55 ? 0.15 : 0.012) / World.DaysPerYear)) { TrollDies(p); continue; }
        }
        if ((n = clan.Members.Count) == 0) return;
        if (!starving && days > 6 && clan.Thrives && _rng.Chance(n * 0.12 / World.DaysPerYear * (days > 25 ? 1.6 : 1))) Whelp(clan, 0);
        // Hungry or beset, more of them take up the club.
        if (Day % 6 == clan.Id % 6) TakeUpOrLayDown(clan, hunger);
        while (clan.Huts.Count < (n + 2) / 4 && Poles(clan) && PutUpHut(clan)) { }
        // Too many mouths for one valley, an empty store, a place that has hurt them: each weighs going.
        if (Day % 30 == (clan.Id + 15) % 30) { WhoWouldGo(clan, hunger); if (!clan.Living) return; }
        StepWarlord(clan);
        if (clan.Lurk is { } lair)
        {
            Watch(clan, lair, hunger);
            if (clan.Stronghold == null) return;
        }
        if (Day % 3 != clan.Id % 3) return;
        Council(clan, hunger);
    }
    bool PutUpHut(Clan clan)
    {
        for (int i = 0; i < 30; i++)
        {
            double a = 2 * Math.PI * _rng.Unit(), r = 7 + (9 + 6 * Math.Sqrt(clan.Huts.Count)) * _rng.Unit(); Point at = new(clan.Camp.X + r * Math.Cos(a), clan.Camp.Y + r * Math.Sin(a));
            if (Land.Wet(at) || clan.Huts.Exists(h => Map.Distance(h.At, at) < 7.5)) continue;
            clan.Huts.Add(new Plot(at, a + Math.PI + (_rng.Unit() - 0.5) * 2, r)); return true;
        }
        return false;
    }
    void TrollDies(Soul p)
    {
        if (p.Clan < 0 && p.Gang >= 0) { GangLoses(p); Die(p, "fighting"); return; }
        p.Alive = false; if (p.Clan < 0) return;
        var clan = Clans[p.Clan]; clan.Members.Remove(p.Id); clan.Lurk?.Members.Remove(p.Id);
        if (clan.WarlordPlusOne == p.Id + 1 || clan.Stronghold != null && (clan.Lurk == null || clan.Lurk.Members.Count == 0)) ClearStronghold(clan);
        if (clan.Members.Count == 0) { clan.Lurk = null; ClearStronghold(clan); clan.Huts.Clear(); Tell("trolls", $"Nothing moves any more at {clan.Name}'s camp."); }
    }

    public int WarlordOf(Clan clan) => !clan.Folk && clan.WarlordPlusOne > 0 && clan.WarlordPlusOne - 1 < Souls.Count && Souls[clan.WarlordPlusOne - 1] is { Alive: true } p && clan.Members.Contains(p.Id) ? p.Id : -1;

    public Clan? WarlordAtMine(Point at, double within = 35)
    {
        foreach (var c in Clans)
            if (!c.Folk && c.Living && c.Stronghold is { } sh && c.StrongholdKind == "mine" && WarlordOf(c) >= 0 && c.Lurk is { Members.Count: > 0 } && Map.Distance(sh, at) <= within)
                return c;
        return null;
    }

    void ClearStronghold(Clan clan)
    {
        bool had = clan.Stronghold != null;
        string kind = clan.StrongholdKind;
        Point? where = clan.Stronghold;
        clan.WarlordPlusOne = 0; clan.Stronghold = null; clan.StrongholdKind = "";
        if (had && clan.Lurk != null) clan.Lurk = null;
        if (had && where is { } at && Places.Any(s => s.Living))
            Tell("trolls", $"The troll warlord holding the {(kind == "" ? "stronghold" : kind)} near {Nearest(at).Name} has fallen.");
    }

    void CheckWarlord(Clan clan)
    {
        if (clan.Folk) return;
        if (clan.WarlordPlusOne > 0 && WarlordOf(clan) < 0) { ClearStronghold(clan); return; }
        if (clan.Stronghold != null && (clan.Lurk == null || clan.Lurk.Members.Count == 0)) ClearStronghold(clan);
    }

    bool UndefendedSite(Point at, Clan own)
    {
        foreach (var s in Places)
            if (s.Living && GuardsOf(s).Count > 0 && Map.Distance(s.Centre, at) <= 350 + s.Streets.Reach) return false;
        foreach (var o in Clans)
            if (o != own && o.Living && (o.Stronghold is { } sh && Map.Distance(sh, at) < 350 || o.Lurk is { } l && Map.Distance(l.At, at) < 350)) return false;
        return true;
    }

    void StepWarlord(Clan clan)
    {
        if (clan.Folk || !clan.Living) return;
        CheckWarlord(clan);
        int grown = 0, warriors = 0;
        foreach (int i in clan.Members) if (Souls[i].Years(Day) >= 14) { grown++; if (Souls[i].Calling == Job.Warrior) warriors++; }
        if (WarlordOf(clan) < 0 && warriors >= 3 && (grown >= 5 || clan.Thrives && clan.Members.Count >= 6))
        {
            var pick = clan.Members.Select(i => Souls[i]).Where(p => p.Alive && p.Years(Day) >= 14 && p.Calling == Job.Warrior)
                .OrderByDescending(Strength).ThenBy(p => p.BornDay).FirstOrDefault();
            if (pick != null) clan.WarlordPlusOne = pick.Id + 1;
        }
        int lord = WarlordOf(clan);
        if (lord < 0) return;
        if (clan.Stronghold is { } held)
        {
            if (clan.Lurk == null || clan.Lurk.Members.Count == 0) { ClearStronghold(clan); return; }
            if (!clan.Lurk.Members.Contains(lord)) clan.Lurk.Members.Insert(0, lord);
            if (clan.StrongholdKind == "bridge") RaiseBridgePeril(held);
            return;
        }
        if (Day < clan.StruckDay || clan.Lurk != null) return;
        var fighters = clan.Members.Where(i => Fit(i) && Souls[i].Calling == Job.Warrior).ToList();
        if (fighters.Count < 4) return;
        (Point At, string Kind, double Score)? best = null;
        void Try(Point site, string kind, double bonus)
        {
            double d = Map.Distance(clan.Camp, site);
            if (d > 4500 || Land.Wet(site) && kind != "bridge" || !UndefendedSite(site, clan)) return;
            double nearVillage = Places.Where(s => s.Living).Select(s => Map.Distance(s.Centre, site)).DefaultIfEmpty(9999).Min();
            if (nearVillage > 4200) return;
            double score = bonus - d / 500 - nearVillage / 1500;
            if (best == null || score > best.Value.Score) best = (site, kind, score);
        }
        foreach (var w in Works)
            if (w.Plan == "bridge" && w.Done) Try(w.Place.At, "bridge", 30);
        foreach (var seam in Land.Seams)
            if (seam.Ore && seam.Left > 1500) Try(seam.At, "mine", 22 + Math.Min(8, seam.Left / 10_000));
        foreach (var s in Places)
            if (!s.Living) Try(s.Centre, "ruin", 20);
        foreach (var h in Houses)
            if (h.Household < 0 || h.Household < Families.Count && Families[h.Household].Gone) Try(h.Pitch.Place.At, "ruin", 18);
        if (best is not { } got) return;
        clan.Stronghold = got.At; clan.StrongholdKind = got.Kind;
        var garrison = new List<int> { lord };
        int send = Math.Clamp(fighters.Count / 2, 3, 10);
        foreach (int i in fighters) if (i != lord && garrison.Count < send) garrison.Add(i);
        clan.Lurk = new Lair { At = got.At, Since = Day };
        clan.Lurk.Members.AddRange(garrison);
        if (got.Kind == "bridge") RaiseBridgePeril(got.At);
        string where = Places.Any(s => s.Living) ? $" near {Nearest(got.At).Name}" : "";
        Tell("trolls", $"{Souls[lord].Name}, warlord of {clan.Name}, has seized the {got.Kind}{where}.");
    }

    void RaiseBridgePeril(Point bridge)
    {
        var near = Places.Where(s => s.Living && Map.Distance(s.Centre, bridge) < 6500).OrderBy(s => Map.Distance(s.Centre, bridge)).Take(4).ToList();
        for (int i = 0; i < near.Count; i++)
            for (int j = i + 1; j < near.Count; j++)
            {
                var k = (Math.Min(near[i].Id, near[j].Id), Math.Max(near[i].Id, near[j].Id));
                _peril[k] = Math.Min(0.95, Math.Max(_peril.GetValueOrDefault(k), 0.35) + 0.04);
            }
    }

    /// <summary>What would do the clan most good, counted in days of food for one: to buy, to lie in wait, to raid, or to stay at home.</summary>
    void Council(Clan clan, double hunger)
    {
        Point origin = clan.Stronghold ?? clan.Camp;
        bool held = clan.Stronghold != null;
        var fighters = clan.Members.Where(i => Souls[i].Calling == Job.Warrior && Fit(i) && (!held || i != clan.WarlordPlusOne - 1)).ToList();
        if (held && fighters.Count < 4) fighters = clan.Members.Where(i => Souls[i].Calling == Job.Warrior && Fit(i)).ToList();
        int n = fighters.Count;
        double best = 25 * (1.4 - hunger); Action? act = null;
        void Weigh(double good, Action what) { if (good > best) { best = good; act = what; } }
        if (clan.Coins > 600 && hunger > 0.2)
            foreach (var s in Places)
                if (s.Living && Map.Distance(s.Centre, origin) < 6500 && s.Dread < 0.3 && s.Families.Select(i => Families[i]).FirstOrDefault(f => !f.Gone && f.Stock[0] > 150 && Head(f)!.Nature.Careful < 0.55) is { } f)
                { double price = s.Market.Price[0] * 1.35, q = Math.Min(f.Stock[0] - 90, clan.Coins / price); if (q > 20) Weigh(q * 0.85 * (0.5 + hunger), () => { long pay = (long)(q * price); clan.Coins -= pay; f.Coins += pay; f.Stock[0] -= (float)q; clan.Food += q * Callings.Feeds[0]; if (_rng.Chance(0.3)) Tell("trolls", $"Somebody at {s.Name} has been selling grain to trolls."); }); }
        if (n >= 4)
        {
            double mood = (0.35 + 0.9 * hunger) * Math.Clamp((Day - clan.StruckDay) / 25.0, 0, 1);
            foreach (var s in Places)
            {
                if (!s.Living || Map.Distance(s.Centre, origin) > Strikes * 0.85) continue;
                var (path, metres) = Over.Way(origin, s.Centre); if (path == null || metres > Strikes) continue;
                double guess = 0.75 + 0.5 * Own(clan.Id * 31 + s.Id, Day / 10, 7), holds = Holding(s) * guess + 0.3, ours = n * TrollStrength, wins = ours * ours / (ours * ours + holds * holds);
                double stores = 0; foreach (int i in s.Families) stores += Families[i].Stock[0] * 0.3 + (Families[i].Stock[(int)Ware.Beast] + Families[i].Herd) * 30; double loot = Math.Min(stores, n * 45);
                if (wins < 0.5) continue;        // they can count
                Weigh((wins * loot - (1 - wins) * n * 32 - metres / 500) * mood * (1 - Math.Min(0.9, clan.Wary.GetValueOrDefault(s.Id))), () => Raid(clan, s, fighters, path, metres));
            }
            if (!held)
                foreach (var f in Families)
                {
                    // They know the roads by the carts on them.
                    if (f.Trip is not { Path.Count: > 1 } t || t.Metres < 2500) continue;
                    Point near = default; double far = double.MaxValue; for (double at = 900; at < t.Metres - 900; at += 250) { var p = TownPlan.Along(t.Path, at); double d = Map.Distance(p, clan.Camp); if (d < far && !Places.Any(s => s.Living && Map.Distance(s.Centre, p) < 900)) { far = d; near = p; } }
                    if (far > 5500) continue;
                    // A bridge near by is best: nobody can go round.
                    var bridge = Works.Where(w => w.Plan == "bridge" && w.Done && Map.Distance(w.Place.At, near) < 1200).OrderBy(w => Map.Distance(w.Place.At, near)).FirstOrDefault(); if (bridge != null) near = bridge.Place.At;
                    Weigh((60 + 45 * Own(clan.Id, f.Id, Day / 10)) * mood * (bridge != null ? 1.3 : 1) - far / 400, () =>
                    {
                        clan.Lurk = new Lair { At = near, Since = Day }; clan.Lurk.Members.AddRange(fighters.Take(Math.Clamp(n * 2 / 3, 3, 14))); clan.StruckDay = Day;
                        Tell("trolls", bridge != null ? $"Trolls have taken the bridge near {Nearest(near).Name} and want tolls." : $"Trolls are lying in wait on the road near {Nearest(near).Name}.");
                    });
                }
        }
        act?.Invoke();
    }
    Settlement Nearest(Point at) => Places.Where(s => s.Living).OrderBy(s => Map.Distance(s.Centre, at)).First();

    void Watch(Clan clan, Lair lair, double hunger)
    {
        int days = Day - lair.Since; lair.Took *= 0.93;
        bool stronghold = clan.Stronghold is { } sh && WarlordOf(clan) >= 0 && Map.Distance(lair.At, sh) < 50;
        if (!stronghold && (lair.Members.Count < 3 || days > 6 && lair.Took < 8 && _rng.Chance(0.25) || days > 40 && _rng.Chance(0.1))) { clan.Lurk = null; clan.StruckDay = Day - 10; return; }
        // The market town nearest by calls for people to have it cleared. Whether anybody puts coin up, or comes, is for them to say.
        var s = Places[Nearest(lair.At).Market.Seat]; if (days >= 3 && s.Living && Map.Distance(s.Centre, lair.At) < 8000 && MusterFor(s.Id, clan.Id, true) == null) Call(s.Id, clan.Id, true, null);
    }

    /// <summary>What a trader meets on a stretch of road, if trolls are waiting on it: they pay, or are made to.</summary>
    void Waylaid(Family f, Journey t)
    {
        if (DarkThings && DarkRoad(f, t)) return;
        foreach (var clan in Clans)
        {
            if (clan.Lurk is not { } lair || lair.Members.Count == 0) continue;
            double hit = -1; for (double at = t.Before; at <= t.Gone; at += 120) if (Map.Distance(TownPlan.Along(t.Path, at), lair.At) < 260) { hit = at; break; }
            if (hit < 0) continue;
            if (clan.Folk) { if (CartStopped(clan, f, t, hit)) return; continue; }
            var p = Souls[t.Who]; bool pays = _rng.Chance(0.35 + 0.6 * p.Nature.Careful); double part = pays ? 0.3 : 0.75; double food = 0;
            for (int w = 0; w < Callings.Wares; w++) { float n = (float)(t.Cargo[w] * part); t.Cargo[w] -= n; if (Callings.Food((Ware)w)) food += n * Callings.Feeds[w]; }
            long toll = (long)(Math.Max(0, f.Coins) * (pays ? 0.08 : 0.2)); f.Coins -= toll; clan.Coins += toll; clan.Food += food; lair.Took += food + toll / 40.0 + 10;
            var (a, b) = (Math.Min(t.From, t.To), Math.Max(t.From, t.To)); _peril[(a, b)] = Math.Min(0.95, _peril.GetValueOrDefault((a, b)) + (pays ? 0.25 : 0.45)); Alarm(Places[t.From], pays ? 0.03 : 0.08); Alarm(Places[t.To], pays ? 0.02 : 0.05);
            Tell("robbery", $"{p.Name} of {Places[f.Place].Name} {(pays ? "pays trolls for leave to pass" : "is robbed by trolls on the road")}.");
            if (!pays && _rng.Chance(0.12)) { Die(p, "at the hands of trolls"); return; }
            if (!pays) p.Health = Math.Min(p.Health, 0.45);
            return;
        }
    }
    /// <summary>What it takes to get people to go and clear a road: a few days' pay each for a party that would win, against the chance of not coming home.</summary>
    double Bounty(Settlement s, Lair lair) => lair.Members.Sum(i => Strength(Souls[i])) / FolkStrength * 0.5 * s.Market.DaysPay;
    double Peril(int a, int b) => _peril.GetValueOrDefault((Math.Min(a, b), Math.Max(a, b)));

    void Raid(Clan clan, Settlement s, List<int> fighters, List<Point> path, double metres)
    {
        clan.StruckDay = Day; Tread.Walk(path, 0.06f); var band = fighters.Take(60).ToList();
        var defence = TurnOut(s, 1, 0.3 + 0.55 * s.Dread + (s.Has("watchtower") ? 0.15 : 0)); var out_ = defence.ToList(); if (Hopeless(band, defence, s)) defence.Clear(); int hour = (int)Math.Clamp(8 + metres / Map.WarbandMetresPerHour + 1, 15, 19);
        var from = TownPlan.Along(path, Math.Max(0, metres - s.Streets.Reach - 25)); var fallen = new List<int>(); var stand = defence.Select(p => p.Id).ToList();
        var fight = new Fight(Day, hour, from, Math.Atan2(from.Y - s.Centre.Y, from.X - s.Centre.X), clan.Id, s.Id, band.ToArray(), stand, fallen);
        Fights.Add(fight); _warpath[clan.Id] = (Day, path); _strikes.Add(new Strike(clan, s, fight, fallen) { TurnedOut = out_, Stand = stand }); StoodTogether(defence); StayedHome(defence, Able(s).ToList());
    }

    /// <summary>
    /// People can count as well as trolls can. A band runs when a third of it is down and those who stand give way when a third of them are
    /// (<see cref="Blows"/>). Those who have turned out reckon by that: how many clashes it would take them, with their wall, to bring a third
    /// of the band down, and how many clashes the band needs to do the same to them. If they would give way first there is no fight to be had,
    /// and nobody stands: they keep out of the way and let the trolls take what they came for. So a household alone does not die for its barn,
    /// and a village with enough people afraid enough to turn out, or guards, or a wall, does stand. There is no number of its own in it.
    /// </summary>
    bool Hopeless(List<int> band, List<Soul> defence, Settlement s, double beside = 0)
    {
        if (defence.Count == 0) return false;
        double theirs = band.Sum(i => Strength(Souls[i])), ours = (defence.Sum(Strength) + beside) * WallHelps(s);
        double toBreakThem = (band.Count - band.Count * 2 / 3) / (ours * FolkBlows), toBreakUs = (defence.Count - defence.Count * 2 / 3) / (theirs * TrollBlows);
        return toBreakUs < toBreakThem;
    }

    /// <summary>A raid under way. The band sets out in the morning, the sides meet at their hour, and what is carried off is settled when that hour is over, so whoever takes a hand in it changes how it ends.</summary>
    sealed record Strike(Clan Clan, Settlement Place, Fight Fight, List<int> Fallen)
    {
        public bool Met, Over, Won;
        /// <summary>The trolls still on their feet, and how few of them there can be before the rest run.</summary>
        public List<int> Standing = new(); public int Breaks;
        /// <summary>Who turned out that morning, whether or not they then reckoned they could stand, and who of them stands: the fight's own list of defenders.</summary>
        public List<Soul> TurnedOut = new(); public List<int> Stand = new();
        /// <summary>Whoever played has said they will stand with the place, who of them was there when it came to it, and how many were not.</summary>
        public readonly List<Settler> With = new(); public List<Settler> There = new(); public int Absent;
        /// <summary>Who is carrying the haul home, and whose it was.</summary>
        public List<int> Carriers = new(); public readonly List<(int Family, float Grain, float Beasts, long Coins)> Haul = new();
    }
    readonly List<Strike> _strikes = new();

    /// <summary>Settles what today's raids have come to by the start of an hour.</summary>
    public void StrikesBy(int hour)
    {
        MarchesBy(hour); FinishDark(hour);
        foreach (var x in _strikes)
        {
            if (!x.Met && x.Fight.Hour <= hour) Close(x);
            if (x.Met && !x.Over && x.Fight.Hour < hour) CarryOff(x);
        }
    }
    void EndStrikes() { StrikesBy(int.MaxValue); _strikes.Clear(); }

    void Close(Strike x)
    {
        x.Met = true; if (x.With.Count > 0) Counts(x); var trolls = x.Fight.Trolls.Select(i => Souls[i]).Where(p => p.Alive).ToList(); var town = x.Fight.Defenders.Select(i => Souls[i]).Where(p => p.Alive).ToList();
        double helps = WallHelps(x.Place); if (x.There.Count > 0) helps *= 1 + x.There.Sum(Might) / Math.Max(0.1, town.Sum(Strength));
        x.Breaks = x.Fight.Trolls.Count * 2 / 3; x.Won = Blows(trolls, town, helps, x.Fallen, x.Breaks); x.Standing = trolls.Select(p => p.Id).ToList(); Bury(x.Fallen, x.Fight.Day);
    }

    void CarryOff(Strike x)
    {
        x.Over = true; var (clan, s, fight) = (x.Clan, x.Place, x.Fight); bool won = fight.TrollsWon = x.Won && x.Standing.Count(i => Souls[i].Alive) > x.Breaks;
        int slain = fight.Trolls.Count(i => _downed.Contains(i) && !x.Fallen.Contains(i)), fell = x.Fallen.Count + slain; double carried = 0; int burnt = 0;
        if (won)
        {
            x.Carriers = fight.Trolls.Where(i => Souls[i].Alive).ToList(); double carry = x.Carriers.Count * 45;
            foreach (int i in s.Families.OrderBy(i => Own(i, fight.Day, 8)))
            {
                var f = Families[i]; if (f.Gone || carried >= carry) continue; float n = (float)Math.Min(f.Stock[0] * 0.5, (carry - carried) / Callings.Feeds[0]); f.Stock[0] -= n; carried += n * Callings.Feeds[0];
                float b = (float)Math.Clamp(Math.Min((f.Herd + f.Stock[(int)Ware.Beast]) * 0.5, (carry - carried) / 30), 0, 1e6); float shop = Math.Min(b, f.Stock[(int)Ware.Beast]); f.Stock[(int)Ware.Beast] -= shop; f.Herd -= b - shop; carried += b * 30; long c = Math.Max(0, f.Coins) / 6; f.Coins -= c; clan.Coins += c; x.Haul.Add((i, n, b, c)); if (f.Horses > 0 && f.Trip == null && carry - carried >= 45) { f.Horses--; HorsesDied++; carried += 45; }
            }
            // What a played person has lying in the open here is the easiest of all.
            foreach (var h in _holdings) if (h.Place == s.Id && carried < carry) { float n = (float)Math.Min(h.Books.Stock[0] * 0.5, (carry - carried) / Callings.Feeds[0]); h.Books.Stock[0] -= n; carried += n * Callings.Feeds[0]; if (h.Beasts > 0 && carry - carried >= 30) { h.Books.Herd--; carried += 30; } }
            if (_chests.Count > 0) Smashes(clan, s, fight.Day, ref carried, carry);
            clan.Food += carried; if (Season is 1 or 2) foreach (var y in Fields.Where(y => (y.Family >= 0 && Families[y.Family].Place == s.Id || y.Holder?.Place == s.Id) && y.Reaped < 1 && Own((int)y.At.X, fight.Day, 9) < 0.25)) { y.Tended = 0; y.Sown *= 0.4; burnt++; }
        }
        clan.Wary[s.Id] = Math.Min(1, clan.Wary.GetValueOrDefault(s.Id) + (won ? 0.15 : 0.7)); Alarm(s, won ? 0.6 : 0.4);
        foreach (var o in Places) if (o != s && o.Living && Map.Distance(o.Centre, s.Centre) < 7000) Alarm(o, 0.12);
        Tell("raid", $"{fight.Trolls.Count} trolls fall on {s.Name}. {(fight.Defenders.Count == 0 ? x.Absent > 0 ? $"{(x.Absent == 1 ? "One who said they would stand with them is" : $"{x.Absent} who said they would stand with them are")} not there, and nobody stands against so many: people keep out of their way." : "Nobody stands against so many: people keep out of their way." : $"{fight.Defenders.Count} stand against them{(x.There.Count == 0 ? "" : x.There.Count == 1 ? ", and a stranger with them" : $", and {x.There.Count} strangers with them")}.")} {(won ? $"The trolls carry off what they can{(burnt > 0 ? " and burn the fields" : "")}." : "They are driven off.")} {fell} lie dead.", fight.Hour + 1, fight.Day);
        if (won && s.People < 25 && s.Market.Seat != s.Id && _rng.Chance(0.5)) { var refuge = Places[s.Market.Seat]; if (refuge.Living) { foreach (int i in s.Families.ToArray()) if (Families[i] is { Gone: false, Trip: null } f) Move(f, s, refuge); Tell("leaving", $"The people of {s.Name} take what is left and flee to {refuge.Name}."); } }
    }

    // ---- somebody played who stands with them ----

    /// <summary>Trolls on their way to a place today, as its people have known since the morning: how many, the hour they will be there, how many of the place turned out, and how many of those stand.</summary>
    public sealed record Onset(int Place, int Clan, int Trolls, int Hour, int TurnedOut, int Stand);
    /// <summary>The raid a place is waiting for today, if there is one and it has not yet come to blows.</summary>
    public Onset? RaidOn(int place) => _strikes.FirstOrDefault(x => x.Place.Id == place && !x.Met) is { } x ? new(place, x.Clan.Id, x.Fight.Trolls.Count(i => Souls[i].Alive), x.Fight.Hour, x.TurnedOut.Count(p => p.Alive), x.Stand.Count) : null;
    /// <summary>Whether trolls are on their way to any place today.</summary>
    public bool RaidsAfoot => _strikes.Exists(x => !x.Met);
    /// <summary>About when in the day, as people say it.</summary>
    public static string ByWhen(int hour) => hour <= 16 ? "this afternoon" : "towards evening";
    /// <summary>Whether somebody played has said they will stand with a place against the trolls coming today.</summary>
    public bool StandsWith(Settler who, int place) => _strikes.Any(x => x.Place.Id == place && !x.Met && x.With.Contains(who));
    /// <summary>How many of the place would stand if somebody played stood with them, as the place counts on that one's word. Nought if even so they would be the first to give way.</summary>
    public int WouldStandWith(Settler who, int place)
    {
        if (_strikes.FirstOrDefault(x => x.Place.Id == place && !x.Met) is not { } x) return 0;
        var with = x.With.Contains(who) ? x.With : x.With.Append(who).ToList(); return Reckons(x, with, out var all) ? all.Count : 0;
    }
    /// <summary>
    /// Somebody played gives a place their word that they will stand with it against the trolls coming today, or takes it back. Those who
    /// turned out count again with that one beside them (<see cref="Hopeless"/>), by what the word of that one has been worth here before, and
    /// stand if they would no longer be the first to give way. Whoever gave their word has to be there at the hour: it is remembered either way.
    /// </summary>
    /// <returns>How many stand now.</returns>
    public int StandWith(Settler who, int place, bool stands = true)
    {
        if (!_settlers.Contains(who) || _strikes.FirstOrDefault(x => x.Place.Id == place && !x.Met) is not { } x) return 0;
        x.With.Remove(who); if (stands && !Shuns(x.Place, who)) x.With.Add(who); Rallies(x, x.With); who.Touch(); return x.Stand.Count;
    }
    /// <summary>
    /// Who of a place would be there with somebody played beside them: those who turned out in the morning, and whoever else would stand by
    /// that one as they would in any fight with trolls (<see cref="Heart"/>): for their door and their kin already in it, for what that one is
    /// to their household, and less for somebody whose word was not kept here before. Each who comes makes it easier for the next.
    /// </summary>
    List<Soul> Rallied(Strike x, IReadOnlyList<Settler> with)
    {
        var all = x.TurnedOut.Where(p => p.Alive).ToList(); if (with.Count == 0) return all;
        var ids = all.Select(p => p.Id).ToHashSet(); var rest = Able(x.Place).Where(p => !ids.Contains(p.Id)).ToList(); int trolls = x.Fight.Trolls.Count(i => Souls[i].Alive);
        for (bool more = true; more;)
        {
            more = false;
            foreach (var p in rest)
                if (!ids.Contains(p.Id) && with.Any(w => Heart(p.Id, 1, trolls, ids, rest.Count - (ids.Count - all.Count) - 1, w, Arm.Axe, x.Fight.At) - WordDoubted * (1 - WordCounts(x.Place, w)) > Helps)) { ids.Add(p.Id); more = true; }
        }
        all.AddRange(rest.Where(p => ids.Contains(p.Id))); return all;
    }
    /// <summary>How much less heart people have to come out for somebody whose word has counted for nothing here.</summary>
    const double WordDoubted = 0.4;
    bool Reckons(Strike x, IReadOnlyList<Settler> with, out List<Soul> all)
    {
        var band = x.Fight.Trolls.Where(i => Souls[i].Alive).ToList(); all = Rallied(x, with);
        return all.Count > 0 && band.Count > 0 && !Hopeless(band, all, x.Place, with.Sum(w => Might(w) * WordCounts(x.Place, w)));
    }
    void Rallies(Strike x, IReadOnlyList<Settler> with) { bool stand = Reckons(x, with, out var all); x.Stand.Clear(); if (stand) x.Stand.AddRange(all.Select(p => p.Id)); }
    /// <summary>The trolls are here. Those who stand see who has come of those who said they would, and remember it. If they counted on somebody who is not there they count again without.</summary>
    void Counts(Strike x)
    {
        var s = x.Place; bool Here(Point? at) => at is { } p && (Map.Distance(p, x.Fight.At) < 150 || Map.Distance(p, s.Centre) < s.Streets.Reach + 150);
        x.There = x.With.Where(w => w.Health > 0 && (Here(w.StoodAt) || w.StoodOn == Day && Here(w.Stood))).ToList(); x.Absent = x.With.Count - x.There.Count;
        foreach (var w in x.With) { var word = x.There.Contains(w) ? w.WordKept : w.WordBroken; word[s.Id] = word.GetValueOrDefault(s.Id) + 1; w.Touch(); }
        if (x.Absent > 0) Rallies(x, x.There);
    }

    /// <summary>A troll dies on its way home from a raid, and what it was carrying goes back to those it was taken from.</summary>
    void Drops(int troll)
    {
        foreach (var x in _strikes)
        {
            if (!x.Carriers.Contains(troll)) continue; double part = 1.0 / x.Carriers.Count; x.Carriers.Remove(troll);
            for (int i = 0; i < x.Haul.Count; i++)
            {
                var (id, grain, beasts, coins) = x.Haul[i]; float g = (float)(grain * part), b = (float)(beasts * part); long c = Math.Min((long)(coins * part), x.Clan.Coins); x.Haul[i] = (id, grain - g, beasts - b, coins - c);
                var f = Families[id]; x.Clan.Food = Math.Max(0, x.Clan.Food - g * Callings.Feeds[0] - b * 30); x.Clan.Coins -= c;
                if (f.Gone) { x.Place.Treasury += c; continue; } f.Stock[0] += g; f.Herd += b; f.Coins += c;
            }
        }
    }

    // ---- those who stand against them ----

    static void Alarm(Settlement s, double by) => s.Dread += (1 - s.Dread) * by;
    static void Soothe(Settlement s, double by) => s.Dread = Math.Max(0, s.Dread - by);
    double Strength(Soul p) => (p.Clan >= 0 ? TrollStrength * (Clans[p.Clan].WarlordPlusOne == p.Id + 1 ? 1.35 : 1) : p.Gang >= 0 ? RobberStrength : p.Calling == Job.Guard ? p.Armed ? GuardStrength : StaveStrength : FolkStrength) * (0.7 + 0.3 * p.Health);
    IEnumerable<Soul> Able(Settlement s) { foreach (int i in s.Families) foreach (int k in Families[i].Members) if (Souls[k] is var p && !p.Sick && p.Health > 0.55 && p.Years(Day) is >= 16 and <= 58 && Families[i].Trip?.Who != k && !Away(p) && !OnTheRoad(k)) yield return p; }
    List<Soul> TurnOut(Settlement s, double guards, double folk) => Able(s).Where(p => _rng.Chance(p.Calling == Job.Guard ? guards : folk * (0.55 + 0.9 * p.Nature.Restless))).ToList();
    /// <summary>What trolls would reckon with if they came.</summary>
    double Holding(Settlement s) => Able(s).Sum(p => p.Calling == Job.Guard ? GuardStrength : FolkStrength * (0.3 + 0.55 * s.Dread)) * WallHelps(s);
    static double WallHelps(Settlement s) => s.Wall is { Whole: true } ? 1.9 : 1;

    void Bury(List<int> fallen, int day) { foreach (int i in fallen) { var p = Souls[i]; p.FellDay = day; if (p.Clan >= 0) TrollDies(p); else if (p.Alive) { Killed++; if (p.Gang >= 0) { GangLoses(p); Die(p, "in a fight on the road"); } else Die(p, "in a fight"); } } }

    /// <summary>The blows themselves. Whoever is left in the two lists at the end is still on their feet.</summary>
    /// <param name="breaks">With no more trolls than this standing, the rest run.</param>
    bool Blows(List<Soul> trolls, List<Soul> town, double helps, List<int> fallen, int breaks)
    {
        double luck = 0.75 + 0.5 * _rng.Unit(); int yields = town.Count * 2 / 3;
        for (int round = 0; round < 40 && trolls.Count > breaks && town.Count > yields; round++)
        {
            double a = trolls.Sum(Strength) * luck * (0.8 + 0.4 * _rng.Unit()), d = town.Sum(Strength) * helps * (0.8 + 0.4 * _rng.Unit());
            Hits(town, a * TrollBlows); Hits(trolls, d * FolkBlows);
        }
        return trolls.Count > breaks;

        void Hits(List<Soul> side, double many)
        {
            for (int n = (int)many + (_rng.Chance(many % 1) ? 1 : 0); n > 0 && side.Count > 0; n--) { int i = _rng.Next(side.Count); var p = side[i]; side.RemoveAt(i); if (_rng.Chance(0.35)) fallen.Add(p.Id); else p.Health = 0.35; }
        }
    }
    public int Killed;
    /// <summary>The way a clan's band came on the day it last struck.</summary>
    internal readonly Dictionary<int, (int Day, List<Point>? Path)> _warpath = new();

    /// <summary>A town that has had enough calls for people to go and burn them out.</summary>
    void MarchOut(Settlement s)
    {
        if (s.Dread < 0.45 || s.Market.Seat != s.Id || _musters.Exists(m => m.Place == s.Id && !m.Road)) return;
        if (Threats(s.Id).Where(t => !t.Road).OrderBy(t => Map.Distance(t.At, s.Centre)).ToList() is { Count: > 0 } near) Call(s.Id, near[0].Clan, false, null);
    }
}
