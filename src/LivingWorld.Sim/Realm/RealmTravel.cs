namespace LivingWorld.Sim;

/// <summary>Traders on the road between places, the nights they spend on it, and the paths all this walking makes.</summary>
public sealed partial class Realm
{
    /// <summary>What a cart does in a day on the road, in metres, and what it carries in kilograms.</summary>
    const double CartDay = 10_500, CartLoad = 600;
    readonly Dictionary<int, double> _waded = new();
    readonly List<(Point At, double Nights)> _camps = new();

    IEnumerable<(Market M, double Metres)> Known(Settlement s)
    {
        foreach (var m in Markets)
        {
            if (m == s.Market || !Places[m.Seat].Living) continue;
            double d = Over.Way(s.Centre, Places[m.Seat].Centre).Metres; if (d < 22_000) yield return (m, d);
        }
    }

    /// <summary>What a cartload could make between two markets: the best of what is cheap in one and dear in the other.</summary>
    double Load(Market from, Market to, long purse, float[]? into, double room = CartLoad)
    {
        double gain = 0; if (into != null) Array.Clear(into);
        Span<double> each = stackalloc double[Callings.Wares];
        foreach (int w in Callings.Goods) each[w] = (to.Price[w] * 0.93 - from.Price[w] * 1.04) / Callings.Weighs[w];
        for (int k = 0; k < 5 && room > 5; k++)
        {
            int best = -1; foreach (int w in Callings.Goods) if (each[w] > 0 && (best < 0 || each[w] > each[best])) best = w;
            if (best < 0) break;
            double n = Math.Min(Math.Min(room / Callings.Weighs[best], from.OnSale[best] * 0.5), Math.Min((to.Sold[best] + to.Unmet[best]) * 6 + 0.5, purse / from.Price[best]));
            if (n > 0.3) { gain += n * each[best] * Callings.Weighs[best]; room -= n * Callings.Weighs[best]; purse -= (long)(n * from.Price[best]); if (into != null) into[best] = (float)n; }
            each[best] = 0;
        }
        return gain;
    }

    /// <summary>What a round of trading from here would bring in a day, at its best.</summary>
    double Rounds(Settlement s, double day = CartDay)
    {
        if (s.Market.Seat != s.Id) return 0; double best = 0;
        foreach (var (m, d) in Known(s)) best = Math.Max(best, (Load(s.Market, m, 8000, null) + Load(m, s.Market, 8000, null)) / (3 + 2 * Math.Ceiling(d / day)));
        return best;
    }

    bool Peddle(Soul p, Family f, Settlement s)
    {
        if (f.Trip != null) return false;
        Market? to = null; double best = 60; double far = 0;
        foreach (var (m, d) in Known(s))
        {
            double gain = (1 - Peril(s.Id, m.Seat)) * (Load(s.Market, m, f.Coins, null, Room(f)) + Load(m, s.Market, f.Coins + 3000, null, Room(f))) / (3 + 2 * Math.Ceiling(d / RoadDay(f))) * (0.8 + 0.4 * Own(p.Seed, m.Id, Day / 20));
            if (gain > best) { best = gain; to = m; far = d; }
        }
        p.Doing = Doing.Work; p.Acting = Job.Merchant; p.At = HomeOf(f); Learn(p, Job.Merchant);
        if (to == null) return f.Stock.Where((q, w) => q * s.Market.Price[w] > 300 && w > (int)Ware.Cheese).Any();        // minding the shop
        var way = Road(s, Places[to.Seat]); if (way.Path == null) return true;
        var trip = f.Trip = new Journey { Who = p.Id, From = s.Id, To = to.Seat, Path = way.Path, Metres = way.Metres }; Load(s.Market, to, (long)(f.Coins * 0.8), trip.Means, Room(f));
        return true;
    }

    void Travel(Family f)
    {
        var t = f.Trip!; var p = Souls[t.Who]; t.Before = t.Gone;
        if (!t.Packed)
        {
            // The day before, they load what was bought, and anything of their own that will fetch more there.
            t.Packed = true; var m = Places[t.From].Market; var there = Places[t.To].Market;
            foreach (int w in Callings.Goods) { double own = f.Stock[w] - Keep(f, (Ware)w, Eats(f), false); if (own > 0.3 && there.Price[w] > m.Price[w] * 1.05) { float n = (float)Math.Min(own, Room(f) / 3 / Callings.Weighs[w]); f.Stock[w] -= n; t.Cargo[w] += n; } }
            HiresGuards(f, t); return;
        }
        PaysGuards(f, t);
        if (t.Stays > 0) { t.Stays--; return; }
        if (t.Stays == 0 && !t.Homeward)
        {
            t.Homeward = true; t.Stays = -1; t.Gone = t.Before = 0; var back = Road(Places[t.To], Places[t.From]); if (back.Path == null) back = (Enumerable.Reverse(t.Path).ToList(), t.Metres); t.Path = back.Path!; t.Metres = back.Metres;
        }
        double day = RoadDay(f) * (Season == 3 ? 0.75 : 1) * (0.85 + 0.3 * p.Nature.Brisk) * Tread.Quickens(t.Path); t.Gone = Math.Min(t.Metres, t.Gone + day); f.Went = (t.Who, t.Path, t.Before, t.Gone); if (f.HasCart && f.Draws) { f.CartWorn += (t.Gone - t.Before) / CartLasts; f.CartUsed = Day; }
        Passed(t.From, t.To, 0.45 * WorthOf(t.Cargo, Places[t.To].Market) + 0.12 * Math.Max(0, f.Coins)); Waylaid(f, t); if (f.Trip == null) return;
        if (t.Gone >= t.Metres)
        {
            Tread.Walk(t.Path, 0.12f); Wade(t.Path);
            if (t.Homeward) { for (int w = 0; w < Callings.Wares; w++) { if (t.Cargo[w] > 0) f.Ask[w] = Math.Max(1, (int)Places[f.Place].Market.Price[w]); f.Stock[w] += t.Cargo[w]; } WordWith(f, t.Who, t.To, t.From); f.Trip = null; if (f.CartWorn >= 1) { f.HasCart = false; f.CartWorn = 0; } }
            else { t.Stays = 2; WordWith(f, t.Who, t.From, t.To); var m = Places[t.To].Market; for (int w = 0; w < Callings.Wares; w++) if (t.Cargo[w] > 0) f.Ask[w] = Math.Max(1, (int)(m.Price[w] * 0.97)); }
        }
        else if (Benighted(f, TownPlan.Along(t.Path, t.Gone))) { t.BedDay = Day; t.Host = -1; }
    }

    /// <summary>The inn that takes in whoever the dark finds at a spot on the road: the first within a short walk, if somebody keeps it.</summary>
    public Structure? InnBy(Point at)
    {
        foreach (var w in Works) if (w.Plan == "waystation" && w.Done && Map.Distance(w.Place.At, at) < 2500) return w.Owner >= 0 && !Families[w.Owner].Gone ? w : null;
        return null;
    }

    /// <summary>
    /// Dark falls on the road. If there is an inn within a short walk they sleep there and pay for it. If not they sleep rough beside the road,
    /// under the cart if they have one, which is the poor sleep of whoever has no bed; and the place is remembered.
    /// </summary>
    /// <returns>Whether they have a bed for the night.</returns>
    bool Benighted(Family f, Point at)
    {
        if (InnBy(at) is { } inn)
        {
            var host = Families[inn.Owner]; var their = Places[host.Place].Market; long pay = Math.Min(f.Coins, (long)(their.Price[(int)Ware.Lodging] + their.Price[(int)Ware.Cheer]));
            f.Coins -= pay; host.Coins += pay; host.Took += pay; return true;
        }
        for (int i = 0; i < _camps.Count; i++) if (Map.Distance(_camps[i].At, at) < 1300) { var (o, n) = _camps[i]; _camps[i] = (Map.Between(o, at, 1 / (n + 1)), n + 1); return false; }
        _camps.Add((at, 1)); return false;
    }

    /// <summary>Somebody with some coin and no fear of quiet builds an inn where travellers are caught by the dark.</summary>
    void WaysideInns()
    {
        for (int i = _camps.Count - 1; i >= 0; i--)
        {
            var (at, nights) = _camps[i]; nights *= 0.93; _camps[i] = (at, nights); if (nights < 0.3) { _camps.RemoveAt(i); continue; }
            // Whoever thinks of it has slept there, or heard of it. What the carts would leave there, and a bit of land beside it,
            // has to come to more than they have now, and they must be able to build.
            if (SiteNear(at, Haunt.Round) is not { } site || Places.Any(o => o.Living && Map.Distance(o.Centre, site) < 900)) continue;
            Family? f = null; double most = 0;
            foreach (var x in Families)
            {
                if (x.Gone || x.Trip != null || Head(x)!.Calling == Job.Innkeeper || Map.Distance(Places[x.Place].Centre, at) > 9000) continue; var m = Places[x.Place].Market; double ahead = World.DaysPerYear * (2 + 3 * (1 - Head(x)!.Nature.Careful));
                double cost = CostOf("waystation", m); if (x.Coins < cost * 0.45) continue;
                double brings = nights * 0.07 / 30 * 3 * (m.Price[(int)Ware.Lodging] + 2 * m.Price[(int)Ware.Cheer]) + (0.35 + 0.4 * Head(x)!.Nature.Restless) * m.DaysPay * Adults(x), gain = (brings - x.Income) * ahead - cost * 0.5;
                if (gain > most) { most = gain; f = x; }
            }
            if (f == null) continue;
            OpenOnTheRoad(f, at, site, "where travellers have been sleeping under their carts"); _camps.RemoveAt(i);
        }
    }

    /// <summary>A household leaves its village to keep a house on the road: it takes on one that stands empty there, or builds.</summary>
    bool OpenOnTheRoad(Family f, Point at, Point site, string why, double oldPlace = 2000)
    {
        var from = Places[f.Place]; var s = Deserted(at, oldPlace) ?? Found(site, Places.Where(o => o.Living && o.Market.Seat == o.Id).OrderBy(o => Map.Distance(o.Centre, site)).First());
        Move(f, from, s); var stands = s.Works.Find(w => w.Plan == "waystation" && w.Landlord == null); if (stands != null) stands.Owner = f.Id;
        bool keeps = stands != null || Build(s, "waystation", f.Id, null); if (keeps) { var host = Head(f)!; from.Market.Hands[(int)host.Calling]--; s.Market.Hands[(int)Job.Innkeeper]++; host.Calling = host.Spare = Job.Innkeeper; host.SinceDay = Day; host.ThinkDay = Day + 400; }
        if (keeps) Tell("inn", $"{Head(f)!.Name} means to keep an inn on the road at {s.Name}, {why}."); return keeps;
    }

    /// <summary>How far a road inn stands from the middle of any village, and from any other inn. Claude's numbers.</summary>
    public const int OutOnTheRoad = 650, InnsApart = 2500;
    /// <summary>
    /// A road that people travel, long enough that its middle is out in open country with no inn: a household of one of its two ends,
    /// with the coin to build and no trade to give up, goes out to keep one there. The busiest such road first, and one a month.
    /// </summary>
    void RoadInns()
    {
        foreach (var (road, _) in _passes.OrderByDescending(k => k.Value).ThenBy(k => k.Key).ToList())
        {
            var (a, b) = (Places[road.Item1], Places[road.Item2]); if (!a.Living || !b.Living) continue;
            var way = Road(a, b); if (way.Path == null) continue;
            bool Open(Point p) => !Places.Any(o => o.Living && Map.Distance(o.Centre, p) < OutOnTheRoad) && !Works.Any(w => w.Plan is "inn" or "waystation" && Map.Distance(w.Place.At, p) < InnsApart && Places[w.Settlement].Living);
            // The stretch of it nearest the middle that is far enough from everywhere: a long road holds several in the end.
            Point? site = null;
            for (double off = 0; off < way.Metres / 2 && site == null; off += 500)
                foreach (double along in new[] { way.Metres / 2 - off, way.Metres / 2 + off })
                    if (TownPlan.Along(way.Path, along) is var spot && Open(spot) && SiteNear(spot, Haunt.Round) is { } found && Open(found)) { site = found; break; }
            if (site is not { } at) continue;
            var f = new[] { a, b }.SelectMany(v => v.Families).Select(i => Families[i])
                .Where(x => !x.Gone && Roofed(x) && x.Trip == null && Head(x)!.Calling != Job.Innkeeper && x.Coins >= CostOf("waystation", Places[x.Place].Market) * 0.45 && !Works.Any(w => w.Owner == x.Id && !Structure.IsByre(w.Plan)))
                .OrderByDescending(x => Head(x)!.Nature.Restless + Head(x)!.Nature.Sociable).FirstOrDefault();
            if (f != null && OpenOnTheRoad(f, at, at, "a long way from anywhere else to stop", 100)) return;
        }
    }

    /// <summary>How many households make a village that wants a house to drink in. Claude's number.</summary>
    public const int WantsAnInn = 7;
    /// <summary>A village of some size with nowhere to sit of an evening: somebody sociable of it who can pay for the house, and has no trade to give up for it, opens one.</summary>
    void VillageInns()
    {
        foreach (var s in Places)
        {
            if (!s.Living || s.Works.Exists(w => w.Plan is "inn" or "waystation")) continue; var homes = s.Families.Select(i => Families[i]).Where(f => !f.Gone && Roofed(f)).ToList(); if (homes.Count < WantsAnInn) continue;
            double cost = CostOf("waystation", s.Market);
            var f = homes.Where(x => x.Trip == null && x.Coins >= cost * 0.45 && Head(x) is { Calling: Job.None or Job.Farmer or Job.Merchant or Job.Brewer } && !Works.Any(w => w.Owner == x.Id && !Structure.IsByre(w.Plan))).OrderByDescending(x => Head(x)!.Nature.Sociable).FirstOrDefault();
            if (f == null || !Build(s, "waystation", f.Id, p => -0.6 * Map.Distance(p, s.Centre))) continue;
            var host = Head(f)!; s.Market.Hands[(int)host.Calling]--; s.Market.Hands[(int)Job.Innkeeper]++; host.Calling = host.Spare = Job.Innkeeper; host.SinceDay = Day; host.ThinkDay = Day + 400;
            Tell("inn", $"{host.Name} means to keep an inn in {s.Name}, where there was nowhere to sit of an evening.");
        }
    }

    /// <summary>A place near by that nobody lives in any more. Its walls and wells still stand.</summary>
    Settlement? Deserted(Point at, double near) => Places.Where(o => !o.Living && Map.Distance(o.Centre, at) < near).OrderBy(o => Map.Distance(o.Centre, at)).FirstOrDefault();

    /// <summary>Nights villagers away at a far market slept at an inn, in a household's spare bed, and under the cart.</summary>
    public int NightsAtAnInn, NightsWithAHousehold, NightsUnderTheCart;

    /// <summary>
    /// Where somebody away at a far market sleeps. The inn first. Where it has no bed for what they will give, a household in the market
    /// village with a bed to spare takes them in, the one that asks least first, for what it would ask of any stranger. Failing that they
    /// sleep under the cart, which rests nobody (the evening reckons it like a night on the floor).
    /// </summary>
    void Lodge(Family f, Journey t, Market m, double inn)
    {
        if (inn >= 0.5) { t.BedDay = Day; t.Host = -1; NightsAtAnInn++; return; }
        var s = Places[m.Seat]; long most = Math.Min(f.Coins, (long)(m.Worth[(int)Ware.Lodging] * 2)); int host = -1, asks = 0;
        foreach (int i in s.Families)
        {
            var h = Families[i]; if (h.Gone || i == f.Id || !Roofed(h) || h.Members.Exists(k => Souls[k].Calling == Job.Innkeeper)) continue;
            int a = SpareBed(h, m, _settlers.Count(o => o.Bed == i) + OffTheRoad(i), 0); if (a > 0 && a <= most && (host < 0 || a < asks)) { host = i; asks = a; }
        }
        if (host < 0) { NightsUnderTheCart++; return; }
        f.Coins -= asks; long got = Levy(s, asks); Families[host].Coins += got; Families[host].Took += got; t.BedDay = Day; t.Host = host; t.BedCost = asks; NightsWithAHousehold++; Gossip(f, Families[host]);     // a guest brings what is told at home and takes back what is told here
    }

    /// <summary>At a market away from home: buys what will sell back there.</summary>
    void LoadUp(Family f, Journey t, Market m)
    {
        Lodge(f, t, m, Buy(f, null, m, Ware.Lodging, 1, m.Worth[(int)Ware.Lodging] * 2));
        if (t.Stays > 1) return;
        var home = Places[t.From].Market; Load(m, home, (long)(f.Coins * 0.8), t.Means, Room(f));
        foreach (int w in Callings.Goods) if (t.Means[w] > 0.3) Buy(f, null, m, (Ware)w, t.Means[w], home.Price[w] * 0.9, dealer: true, into: t.Cargo);
    }

    // ---- paths ----

    /// <summary>Somebody wades a river, wet to the waist, and would give something for a bridge.</summary>
    void Wade(List<Point> path)
    {
        if (Over.Iced) return;
        int last = -1;
        for (int i = 1; i < path.Count; i++)
        {
            double d = Map.Distance(path[i - 1], path[i]);
            for (double at = 0; at < d; at += 10) { int c = Land.At(Map.Between(path[i - 1], path[i], at / d)); if (c != last && Land.Kind[c] == Terrain.River && !Over.Bridged(c)) { _waded[c] = _waded.GetValueOrDefault(c) + 1; i++; if (i >= path.Count) return; } last = c; }
        }
    }
    double BridgeTurn(int c)
    {
        // Across the river: the way with the least water in it.
        var at = Land.Middle(c); double best = 0; int least = 99;
        for (int k = 0; k < 8; k++) { double a = Math.PI * k / 8; int wet = 0; for (int d = -60; d <= 60; d += 10) if (Land.KindAt(new(at.X + d * Math.Cos(a), at.Y + d * Math.Sin(a))) == Terrain.River) wet++; if (wet < least) { least = wet; best = a; } }
        return best;
    }

    /// <summary>A few of the day's walks, each standing for many, wear the ground they go over.</summary>
    void Wear()
    {
        foreach (var s in Places)
        {
            if (!s.Living) continue;
            int n = 1 + s.Families.Count / 10; float wears = 0.2f;
            for (int i = 0; i < n; i++)
            {
                var f = Families[s.Families[_rng.Next(s.Families.Count)]]; if (f.Gone) continue;
                var home = HomeOf(f); double what = _rng.Unit();
                if (what < 0.4) { Tread.Walk(s.Streets.WayToWell(home, _rng.Next(1 << 20)), wears); continue; }
                if (what < 0.55) { var o = Families[s.Families[_rng.Next(s.Families.Count)]]; Tread.Walk(s.Streets.Way(home, HomeOf(o)), wears); continue; }
                var out_ = f.Members.Select(q => Souls[q]).FirstOrDefault(q => q.Doing is Doing.Work or Doing.Forage or Doing.CutWood or Doing.Build or Doing.Boon && !q.AtHome);
                if (out_ != null) Tread.Walk(Way(home, out_.At, s), wears);
            }
            if (s.Market.Seat != s.Id) { var way = Over.Way(s.Centre, Places[s.Market.Seat].Centre); if (way.Path != null && _rng.Chance(Math.Min(1, 0.15 + s.Families.Count * 0.12))) { Tread.Walk(way.Path, 0.1f); if (s.Families.Exists(i => Families[i].Marketed == Day)) Wade(way.Path); } }
        }
        if (Day % 10 == 9)
        {
            Tread.Grow(10); Trample(); foreach (int c in _waded.Keys.ToArray()) if ((_waded[c] *= 0.95) < 0.2) _waded.Remove(c);
            foreach (var w in Works) if (w.Plan == "bridge" && w.Done && !Over.Bridged(Land.At(w.Place.At))) { Over.Bridge(Land.Round(w.Place.At, 45).Where(c => Land.Kind[c] is Terrain.River or Terrain.Brook && Math.Abs((Land.Middle(c).X - w.Place.At.X) * -Math.Sin(w.Place.Facing) + (Land.Middle(c).Y - w.Place.At.Y) * Math.Cos(w.Place.Facing)) < 16).ToList()); }
        }
        if (Day % 30 == 29) { Over.Weigh(); WaysideInns(); RoadInns(); VillageInns(); Enterprise(); Regrow(); WildStock.Carry(Fields); }
    }

    /// <summary>The way a cart takes from the square of one place to the square of another: out by the lanes, over the land, and in by the lanes.</summary>
    (List<Point>? Path, double Metres) Road(Settlement a, Settlement b)
    {
        var (over, metres) = Over.Way(a.Centre, b.Centre); if (over == null) return (null, 0);
        var mid = TownPlan.Along(over, metres / 2); var path = Way(a.Centre, mid, a); path.RemoveAt(path.Count - 1); path.AddRange(Way(mid, b.Centre, b)); return (path, TownPlan.Length(path));
    }

    /// <summary>The way from one spot to another, by the lanes of whatever settlement is nearest to the start, or to the end if the start is in open country.</summary>
    public List<Point> Way(Point from, Point to)
    {
        Settlement? near = null; double least = double.MaxValue;
        foreach (var s in Places) { double a = Map.Distance(s.Centre, from), b = Map.Distance(s.Centre, to); double d = s.Streets.Knows(from) ? a : s.Streets.Knows(to) ? 5000 + b : 50_000 + a; if (d < least) { least = d; near = s; } }
        return near == null ? new() { from, to } : Way(from, to, near);
    }

    /// <summary>The way from one spot to another, whoever's ground they are on.</summary>
    public List<Point> Way(Point from, Point to, Settlement near)
    {
        var st = near.Streets; bool a = st.Knows(from), b = st.Knows(to);
        if (a && b) return st.Way(from, to);
        if (!a && !b) return Over.Way(from, to).Path ?? new() { from, to };
        // Through the lanes to the edge of the settlement, and over the land from there.
        var inside = a ? from : to; var outside = a ? to : from; var far = Over.Way(st.Door(inside), outside).Path; if (far == null) return new() { from, to };
        int last = 0; for (int i = 0; i < far.Count - 1; i++) if (st.Knows(far[i]) && st.Open(far[i])) last = i; else if (!st.Knows(far[i])) break;
        var edge = far[last]; if (last < far.Count - 1 && !st.Knows(far[last + 1])) for (double t = 1; t > 0; t -= 0.05) { var q = Map.Between(far[last], far[last + 1], t); if (st.Knows(q) && st.Open(q)) { edge = q; break; } }
        var path = st.Way(inside, edge); for (int i = last + 1; i < far.Count; i++) path.Add(far[i]);
        if (!a) path.Reverse(); return path;
    }

    /// <summary>The same way, clear of the walls of whatever stands along it. <paramref name="shut"/> if some of it is walled in on all sides, and then it is as it was there.</summary>
    public List<Point> Skirt(List<Point> way) => Skirt(way, out _);
    public List<Point> Skirt(List<Point> way, out bool shut) { shut = false; if (way.Count > 1) foreach (var s in Places) if (Passes(way, s)) way = s.Streets.Skirt(way, ref shut); return way; }
    /// <summary>How far to one side of a way there is room to walk, among whatever stands along it.</summary>
    public double Room(List<Point> way, double across) { foreach (var s in Places) if (Passes(way, s)) across = s.Streets.Room(way, across); return across; }
    /// <summary>A spot out of doors for one that fell within somebody's walls.</summary>
    public Point Outside(Point p, double within) { foreach (var s in Places) if (Map.Distance(p, s.Centre) < s.Streets.Reach + 60) p = s.Streets.Outside(p, within); return p; }
    static bool Passes(List<Point> way, Settlement s)
    {
        double near = s.Streets.Reach + 60; for (int i = 1; i < way.Count; i++) { Point a = way[i - 1], b = way[i]; double l = Math.Pow(Map.Distance(a, b), 2), k = l < 1e-9 ? 0 : Math.Clamp(((s.Centre.X - a.X) * (b.X - a.X) + (s.Centre.Y - a.Y) * (b.Y - a.Y)) / l, 0, 1); if (Map.Distance(Map.Between(a, b, k), s.Centre) < near) return true; }
        return false;
    }
    /// <summary>The way a family comes in from beyond the hills: by the nearest edge, and by a road if there is one.</summary>
    List<Point>? RoadIn(Settlement s)
    {
        double edge = -Land.Corner - 60; List<Point>? best = null; double least = double.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            double at = (_rng.Unit() * 2 - 1) * edge * 0.9; int side = _rng.Next(4); Point p = side switch { 0 => new(at, -edge), 1 => new(edge, at), 2 => new(at, edge), _ => new(-edge, at) };
            if (Land.KindAt(p) == Terrain.Sea) continue; var way = Over.Way(p, s.Centre); if (way.Path != null && way.Metres < least) { least = way.Metres; best = way.Path; }
        }
        return best;
    }

    /// <summary>Those who have done well put it into something that will do better.</summary>
    void Enterprise()
    {
        foreach (var f in Families)
        {
            if (f.Gone || !Roofed(f) || f.Trip != null || Works.Any(w => w.Owner == f.Id && !Structure.IsByre(w.Plan))) continue;
            var s = Places[f.Place]; var m = s.Market; bool Has(Job j) => f.Members.Exists(i => Souls[i].Calling == j && Day - Souls[i].SinceDay > 40);
            double Price(Ware w) => m.Price[(int)w]; double Asked(Ware w, Job j) => m.Want[(int)w] / Math.Max(1, m.Hands[(int)j]);
            // What it would bring them in a day that they do not have now, as far as anybody asks for more of what they make.
            if (Has(Job.Miller)) Venture("windmill", Math.Min(45, Math.Max(0, Asked(Ware.Flour, Job.Miller) - 15)) * Math.Max(1, Price(Ware.Flour) - Price(Ware.Grain)), p => -0.6 * Map.Distance(p, s.Centre));
            else if (Has(Job.Innkeeper)) Venture("inn", Asked(Ware.Cheer, Job.Innkeeper) * 0.4 * Price(Ware.Cheer) + Asked(Ware.Lodging, Job.Innkeeper) * 0.8 * Price(Ware.Lodging), null);
            else if (Has(Job.Sawyer)) Venture("sawmill", Math.Min(8, Math.Max(0, Asked(Ware.Plank, Job.Sawyer) - 10)) * Math.Max(1, Price(Ware.Plank) - 0.5 * Price(Ware.Log)), p => 0.4 * Map.Distance(p, s.Lie.At[(int)Haunt.Woods]));
            else if (f.Fields.Count > 0) Venture("barn", f.Stock[0] * 0.5 * 0.001 * Price(Ware.Grain), p => 0.5 * Map.Distance(p, f.Fields[0].At));

            void Venture(string plan, double brings, Func<Point, double>? cares)
            {
                // The careful want it back in two years, the bold wait five.
                double cost = CostOf(plan, m), ahead = World.DaysPerYear * (2 + 3 * (1 - Head(f)!.Nature.Careful));
                if (s.Works.FirstOrDefault(w => w.Plan == plan && w.Owner < 0 && w.Landlord == null) is { } old)
                {
                    // One that stands idle, or half built, is cheaper than a new one.
                    long pay = (long)Math.Min(f.Coins * 0.3, cost * old.Share * 0.3); if (brings * ahead < pay) return; f.Coins -= pay; s.Treasury += pay; old.Owner = f.Id; return;
                }
                if (brings * ahead > cost && f.Coins > cost * 0.6) Build(s, plan, f.Id, cares);
            }
        }
    }

    /// <summary>Woods close over again where nobody fells or ploughs, first beside what still stands.</summary>
    void Regrow()
    {
        var t = Land.Trees; bool any = false;
        for (int c = Day / 30 % 4; c < t.Length; c += 4)
        {
            if (Land.Kind[c] <= Terrain.Brook || t[c] > 200 || Land.Soil[c] < 60) continue;
            int seeds = 0; foreach (int n in Land.Beside(c)) seeds += t[n]; if (seeds < 160 || t[c] == 0 && seeds < 420) continue;
            var p = Land.Middle(c); if (OnField(p, 10) || Places.Any(s => s.Living && Map.Distance(s.Centre, p) < s.Streets.Reach + 40)) continue;
            t[c] = (byte)Math.Min(255, t[c] + 3); any = true; if (t[c] > 110 && Land.Kind[c] != Terrain.Rock) Land.Kind[c] = Terrain.Forest;
        }
        if (any) Land.TreesVersion++;
    }
}
