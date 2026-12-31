namespace LivingWorld.Sim;

/// <summary>What a coach carries besides people: a letter to kin, something ordered from a market that has what one's own has not, or a maker's spare goods sent to where they fetch more.</summary>
public enum LoadKind : byte { Letter, Parcel, Goods }

/// <summary>Something sent by coach. It lies at a market until a coach goes its way, rides, and is handed over, sold or brought home.</summary>
public sealed class Load
{
    public LoadKind Kind;
    /// <summary>The household that sends or orders it, the market it is sent from, the one it goes to, and for a letter the household written to.</summary>
    public int Family, From, To, Kin = -1, Who = -1;
    /// <summary>What an order asks for, and what is in the bundle now.</summary>
    [PerWare] public float[]? Order; [PerWare] public readonly float[] Bag = new float[Callings.Wares];
    /// <summary>The most its sender would give to have it carried, and what was paid.</summary>
    public double Gives; public long Paid;
    /// <summary>The market it lies at while no coach has it, the coach that has it, and whether it is on its way back to its sender.</summary>
    public int At, Coach = -1, Since, Came = -1; public bool Homeward;
    public int BoundFor => Homeward ? From : To;
}

public sealed partial class Realm
{
    /// <summary>Kilograms a seat's room holds, and the days a letter or an order lies before its sender gives it up.</summary>
    public const double SeatKg = 80; const int LoadKeeps = 40;
    readonly List<Load> _loads = new(); readonly Dictionary<(int, int), double> _loadsSought = new(); readonly Dictionary<(int, LoadKind), int> _loadAsked = new();
    public IReadOnlyList<Load> Loads => _loads;
    /// <summary>Letters, orders and bundles of goods carried by coach so far, what was paid for the carrying, and bundles trolls took.</summary>
    public int LettersCarried, ParcelsCarried, GoodsCarried, LoadsLost; public long CarriagePaid;

    static double KgOf(float[] bag) { double kg = 0; for (int i = 0; i < bag.Length && i < Callings.Weighs.Length; i++) kg += bag[i] * Callings.Weighs[i]; return kg; }
    /// <summary>What a coach asks to carry so many kilograms so far, and for a letter.</summary>
    long Carriage(Coach c, double kg, double metres) => Math.Max(1, (long)Math.Round(c.Fare * metres / 1000 * kg / SeatKg));
    long Postage(Coach c, double metres) => Math.Max(1, (long)Math.Round(c.Fare * metres / 1000 / 40));
    bool Served(int a, int b) => _coaches.Exists(c => (c.Home == a || c.Home == b) && Day - Math.Max(c.Left, c.Begun) < 40);
    void LoadSought(int a, int b, double coins, int family, LoadKind kind)
    {
        // The same want is not counted every week it goes unmet.
        if (_loadAsked.TryGetValue((family, kind), out int day) && Day - day < 30) return; _loadAsked[(family, kind)] = Day;
        var key = (Math.Min(a, b), Math.Max(a, b)); _loadsSought[key] = _loadsSought.GetValueOrDefault(key) + coins;
    }

    /// <summary>The morning's sorting: what nobody fetched is given up, what has lain a day where it was sent may come home.</summary>
    void LoadsDay()
    {
        foreach (var k in _loadsSought.Keys.ToArray()) _loadsSought[k] *= AskedLately;
        for (int i = _loads.Count - 1; i >= 0; i--)
        {
            var l = _loads[i]; var f = Families[l.Family];
            if (l.Coach >= 0) { if (_coaches.Exists(c => c.Id == l.Coach)) continue; l.Coach = -1; }       // its coach was given up where it stood
            if (f.Gone || !Places[l.From].Living || !Places[l.To].Living) { if (!f.Gone) Unpack(l); _loads.RemoveAt(i); continue; }
            if (l.Kind == LoadKind.Goods && !l.Homeward && l.At == l.To && Day > l.Came) l.Homeward = true;
            if (l.Kind == LoadKind.Goods && l.At == l.To && KgOf(l.Bag) < 0.05) { _loads.RemoveAt(i); continue; }       // all sold
            if (l.Kind == LoadKind.Parcel && !l.Homeward && l.At == l.To && Day - l.Came >= 3) { _loads.RemoveAt(i); continue; }       // nothing of it was to be had after all
            if (l.Kind != LoadKind.Goods && !l.Homeward && l.At == l.From && Day - l.Since > LoadKeeps) _loads.RemoveAt(i);
        }
        if (!Coaches) return;
        for (int id = Day % 8; id < Families.Count; id += 8) Sends(Families[id]);
    }
    void Unpack(Load l) { var f = Families[l.Family]; for (int i = 0; i < Callings.Wares; i++) if (l.Bag[i] > 0) { f.Stock[i] += l.Bag[i]; l.Bag[i] = 0; } }

    /// <summary>A household thinks of what it would send for or write, about once a week. What it would give for the carrying is heard of whether a coach goes or not.</summary>
    void Sends(Family f)
    {
        if (f.Gone || f.Members.Count == 0) return; var s = Places[f.Place]; var m = s.Market; if (!Places[m.Seat].Living || f.Coins < 0.5 * m.DaysPay) return;
        // Something their own market has not and another has.
        if (!_loads.Exists(l => l.Family == f.Id && l.Kind == LoadKind.Parcel))
        {
            double best = 0; Market? from = null; float[]? order = null;
            foreach (var (o, d) in Known(Places[m.Seat]))
            {
                double g = 0; float[]? want = null;
                foreach (var w in Needful) if (Lacks(f, w) is > 0 and var n && o.OnSale[(int)w] >= n) { double each = Math.Max(m.Price[(int)w], m.OnSale[(int)w] < 0.5 ? m.Worth[(int)w] * 1.5 : 0) - o.Price[(int)w] * 1.05; if (each <= 0) continue; g += n * each; (want ??= new float[Callings.Wares])[(int)w] = (float)n; }
                if (g > best) { best = g; from = o; order = want; }
            }
            if (from != null && order != null)
            {
                double gives = Math.Min(best * 0.5, f.Coins * 0.2); LoadSought(m.Seat, from.Seat, gives, f.Id, LoadKind.Parcel);
                if (Served(m.Seat, from.Seat)) _loads.Add(new Load { Kind = LoadKind.Parcel, Family = f.Id, From = m.Seat, To = from.Seat, At = m.Seat, Order = order, Gives = gives, Since = Day });
            }
        }
        // What they make and could spare would fetch more somewhere else.
        if (!_loads.Exists(l => l.Family == f.Id && l.Kind == LoadKind.Goods))
        {
            double best = 0; Market? to = null; foreach (var (o, d) in Known(Places[m.Seat])) if (Spare(f, m, o, null) is var g && g > best) { best = g; to = o; }
            if (to != null) LoadSought(m.Seat, to.Seat, Math.Min(best * 0.5, f.Coins * 0.2), f.Id, LoadKind.Goods);
        }
        // A word to a mother, a father or a child who lives by another market, a few times a year.
        if (Own(f.Id, Day / 8, 71) < 0.25 && !_loads.Exists(l => l.Family == f.Id && l.Kind == LoadKind.Letter))
            foreach (int i in f.Members)
            {
                var p = Souls[i]; if (!p.Alive || !p.Grown(Day)) continue; int kin = -1;
                foreach (int k in new[] { p.Mother, p.Father }) if (k >= 0 && Souls[k] is { Alive: true, Family: >= 0 } q && q.Family != f.Id && Places[Families[q.Family].Place].Market != m) kin = q.Family;
                if (kin < 0 && _children.TryGetValue(i, out var own)) foreach (int k in own) if (Souls[k] is { Alive: true, Family: >= 0 } q && q.Family != f.Id && Places[Families[q.Family].Place].Market != m) kin = q.Family;
                if (kin < 0) continue; int there = Places[Families[kin].Place].Market.Seat; if (!Places[there].Living) continue; double gives = 0.04 * m.DaysPay * (0.5 + p.Nature.Sociable);
                LoadSought(m.Seat, there, gives, f.Id, LoadKind.Letter);
                if (Served(m.Seat, there)) _loads.Add(new Load { Kind = LoadKind.Letter, Family = f.Id, Who = i, Kin = kin, From = m.Seat, To = there, At = m.Seat, Gives = gives, Since = Day });
                break;
            }
    }

    /// <summary>What a bundle of a household's own making would fetch in another market beyond what it does at home, without touching it; with a plan, what would go into it.</summary>
    double Spare(Family f, Market m, Market o, float[]? plan, double room = Bundle * 3)
    {
        double gain = 0, eats = Eats(f);
        foreach (int i in f.Members)
        {
            if (Callings.Of(Souls[i].Calling) is not { Raises: false, Makes.Length: > 0 } c) continue; var w = c.Makes[0].W; if (Callings.Service(w) || Callings.Weighs[(int)w] > 6) continue;
            double n = Math.Min(Math.Min(f.Stock[(int)w] - Keep(f, w, eats, false) - (plan?[(int)w] ?? 0), room / Callings.Weighs[(int)w]), (o.Sold[(int)w] + o.Unmet[(int)w]) * 3), each = o.Price[(int)w] * 0.9 - m.Price[(int)w]; if (n < 0.5 || each <= 0) continue;
            gain += n * each; room -= n * Callings.Weighs[(int)w]; if (plan != null) plan[(int)w] += (float)n;
        }
        return gain;
    }

    /// <summary>What there is for a coach to carry from where it stands to another market, best paid for its weight first, as far as there is room: what lies waiting, and what makers there would send with it.</summary>
    List<(Load? Lies, Family Sends, float[]? Plan, double Kg, long Pays)> Freight(Coach c, int to, double metres, double room)
    {
        var all = new List<(Load?, Family, float[]?, double, long)>(); var here = Places[c.At].Market; var there = Places[to].Market;
        foreach (var l in _loads)
        {
            if (l.Coach >= 0 || l.At != c.At || l.BoundFor != to) continue; var f = Families[l.Family];
            if (l.Kind == LoadKind.Letter) { long post = Postage(c, metres); if (post <= l.Gives && f.Coins >= post) all.Add((l, f, null, 0.1, post)); }
            else if (l.Kind == LoadKind.Parcel && !l.Homeward) { long post = Postage(c, metres); if (f.Coins >= post) all.Add((l, f, null, 0.1, post)); }
            else if (l.Kind == LoadKind.Parcel) { double kg = KgOf(l.Bag); long pays = Carriage(c, kg, metres); all.Add((l, f, null, kg, Math.Min(pays, (long)Math.Max(1, l.Gives)))); }
            else all.Add((l, f, null, KgOf(l.Bag), 0));        // what did not sell comes home with whoever goes
        }
        foreach (var s in Places) if (s.Living && s.Market == here) foreach (int i in s.Families)
        {
            var f = Families[i]; if (f.Gone || f.Coins <= 0 || _loads.Exists(l => l.Family == i && l.Kind == LoadKind.Goods)) continue; var plan = new float[Callings.Wares];
            double gain = Spare(f, here, there, plan); if (gain <= 0) continue; double kg = KgOf(plan); long pays = Carriage(c, kg, metres); if (pays > gain * 0.5 || pays > f.Coins) continue;
            all.Add((null, f, plan, kg, pays));
        }
        var takes = new List<(Load?, Family, float[]?, double, long)>();
        foreach (var x in all.OrderByDescending(x => x.Item5 / Math.Max(0.1, x.Item4)).ThenBy(x => x.Item2.Id)) { if (x.Item4 > room) continue; room -= x.Item4; takes.Add(x); }
        return takes;
    }

    /// <summary>It is loaded as the coach sets out. Letters and goods are paid for now, an order when it comes home.</summary>
    void Loaded(Coach c, Family keeper, int to, List<(Load? Lies, Family Sends, float[]? Plan, double Kg, long Pays)> takes)
    {
        foreach (var (lies, f, plan, kg, pays) in takes)
        {
            var l = lies;
            if (l == null)
            {
                l = new Load { Kind = LoadKind.Goods, Family = f.Id, From = c.At, To = to, At = c.At, Since = Day };
                for (int i = 0; i < Callings.Wares; i++) if (plan![i] > 0) { float n = Math.Min(plan[i], f.Stock[i]); f.Stock[i] -= n; l.Bag[i] = n; }
                _loads.Add(l); GoodsCarried++;
            }
            l.Coach = c.Id;
            if (l.Kind == LoadKind.Parcel && l.Homeward) continue;       // paid for when it is handed over
            long gives = Math.Min(pays, Math.Max(0, f.Coins)); f.Coins -= gives; l.Paid += gives; Takes(c, keeper, gives); CarriagePaid += gives;
        }
    }

    /// <summary>The coach is there, and what it brought is handed over, laid out or kept for the way back.</summary>
    void Unloaded(Coach c, Family keeper, int from)
    {
        for (int i = _loads.Count - 1; i >= 0; i--)
        {
            var l = _loads[i]; if (l.Coach != c.Id) continue; l.Coach = -1; l.At = c.At; l.Came = Day; var f = Families[l.Family];
            if (l.Kind == LoadKind.Letter) { LettersCarried++; if (l.Who >= 0 && Souls[l.Who].Alive) { WordWith(f, l.Who, l.From, l.To); Souls[l.Who].Called = Math.Max(Souls[l.Who].Called, Day - (int)(0.3 * World.DaysPerYear)); } _loads.RemoveAt(i); continue; }
            if (l.At != l.From) continue;       // an order to be bought here, or goods to be sold
            if (l.Kind == LoadKind.Parcel) { double kg = KgOf(l.Bag); long pays = Math.Min(Math.Min(Carriage(c, kg, Between(l.To, l.From)), (long)Math.Max(1, l.Gives)), Math.Max(0, f.Coins)); f.Coins -= pays; l.Paid += pays; Takes(c, keeper, pays); CarriagePaid += pays; ParcelsCarried++; }
            if (!f.Gone) Unpack(l); _loads.RemoveAt(i);
        }
    }

    /// <summary>Goods that were sent to a market lie on offer there with the rest, in their maker's name.</summary>
    void LoadsOnOffer(Market m, Action<Family, float[], int, double, bool> put)
    {
        foreach (var l in _loads) if (l.Kind == LoadKind.Goods && l.Coach < 0 && l.At == m.Seat && l.At == l.To) foreach (int i in Callings.Goods) if (l.Bag[i] > 0.1) put(Families[l.Family], l.Bag, i, l.Bag[i], false);
    }
    /// <summary>What was ordered is bought where it is to be had, with the coins of whoever ordered it, and waits for a coach home.</summary>
    void OrdersBought(Market m)
    {
        foreach (var l in _loads)
        {
            if (l.Kind != LoadKind.Parcel || l.Homeward || l.Coach >= 0 || l.At != m.Seat || l.At != l.To || l.Order == null) continue; var f = Families[l.Family]; var home = Places[l.From].Market;
            for (int w = 0; w < l.Order.Length; w++) if (l.Order[w] - l.Bag[w] is > 0.05f and var n) { double before = m.UnmetToday[w]; Buy(f, null, m, (Ware)w, n, Math.Max(home.Price[w], home.Worth[w] * 1.5), into: l.Bag); m.UnmetToday[w] = Math.Min(m.UnmetToday[w], before + n * 0.1); }
            if (KgOf(l.Bag) > 0.05) l.Homeward = true;
        }
    }

    /// <summary>Trolls who stop a coach go through what it carries as well.</summary>
    long LoadsRobbed(Coach c, Clan clan, double part)
    {
        long worth = 0; var m = Places[c.At].Market;
        foreach (var l in _loads) if (l.Coach == c.Id && l.Kind != LoadKind.Letter) { bool took = false; for (int i = 0; i < Callings.Wares; i++) if (l.Bag[i] > 0) { float n = (float)(l.Bag[i] * part); if (n <= 0) continue; l.Bag[i] -= n; if (clan.Folk) { if (Callings.Food((Ware)i)) clan.Food += n * Callings.Feeds[i]; else clan.Loot[i] += n; } worth += (long)(n * m.Price[i]); took = true; } if (took) LoadsLost++; }
        return worth;
    }

    /// <summary>What there is to be had by carrying things between two markets, in coins a day, as far as anybody has heard.</summary>
    double CarryingADay(int a, int b) => _loadsSought.GetValueOrDefault((Math.Min(a, b), Math.Max(a, b))) * (1 - AskedLately);
}
