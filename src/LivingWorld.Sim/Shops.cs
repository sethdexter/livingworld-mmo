namespace LivingWorld.Sim;

/// <summary>The numbers behind settlers' stalls and shops.</summary>
public static class Shopkeeping
{
    public const int Holds = 1500;                  // kilograms
    public const int Wage = 120;                    // a clerk's day
    /// <summary>The ground rent for a day: dear on the market square, next to nothing out by the wall.</summary>
    public static int RentAt(Point at) => 3 + (int)(60 * Math.Exp(-TownPlan.Radius(at) / 180));
    /// <summary>How far off their way, in metres, people still notice a shop they do not know.</summary>
    public const double Noticed = 45;
    /// <summary>How much more a regular will pay before going elsewhere.</summary>
    public const double Loyalty = 1.05;
    /// <summary>The share of their own price at which someone with too much on their hands sells it on to a shop.</summary>
    public const double SellsOnAt = 0.85;
    public static int ShopsAtOnce(int level) => Math.Clamp(1 + (level - 1) / 2, 1, 4);
}

/// <summary>
/// A stall or shop a settler keeps. It trades whether they are there or not, so long as the till pays its rent and a clerk.
/// </summary>
public sealed class Shop
{
    public required int Id { get; init; }
    public required Settler Keeper { get; init; }
    public required Point At { get; init; }
    public bool Stands { get; internal set; } = true;
    /// <summary>Whether it is trading today. It is not when the till could not pay for the day.</summary>
    public bool Open { get; internal set; }
    /// <summary>The coins in the till. Buying for the shop is paid from it, too.</summary>
    public long Till { get; internal set; }
    /// <summary>Who keeps it today, as a number in <see cref="World.People"/>, or -1.</summary>
    public int Clerk { get; internal set; } = -1;
    internal readonly int[] _stock = new int[Labour.Kinds], _asks = new int[Labour.Kinds], _bids = new int[Labour.Kinds], _upTo = new int[Labour.Kinds];
    public IReadOnlyList<int> Stock => _stock;
    /// <summary>What one sells for, or nothing for what is not for sale.</summary>
    public IReadOnlyList<int> Asks => _asks;
    /// <summary>What the shop pays for one, and how many it will hold of it.</summary>
    public IReadOnlyList<int> Bids => _bids;
    public IReadOnlyList<int> BuysUpTo => _upTo;
    public int Weight { get { int sum = 0; for (int i = 0; i < Labour.Kinds; i++) sum += _stock[i] * Labour.Weight[i]; return sum; } }
    /// <summary>Households that know the shop, and how often they have bought there.</summary>
    internal readonly Dictionary<int, int> _known = new();
    public int Regulars => _known.Count(k => k.Value >= 3);
    public int KnownTo => _known.Count;
    public int Customers { get; internal set; }     // today
    public long SoldFor { get; internal set; }      // today, before the town's sixteenth
}

/// <summary>
/// Trade with settlers' shops. Townsfolk choose as they always did: they look at the stalls they pass and take the
/// cheapest. A shop is one more to pass, if it is on their way or somebody told them of it. The stallholders it
/// undercuts lower their own prices, as they do when anyone undercuts them.
/// </summary>
public sealed partial class World
{
    readonly List<Shop> _shops = new();
    public IReadOnlyList<Shop> Shops => _shops;
    long TillCoins { get { long sum = 0; foreach (var s in _shops) sum += s.Till; return sum; } }

    /// <summary>Sets up shop somewhere. Null if they have as many as they can see to, or there is one there already.</summary>
    public Shop? OpenShop(Settler who, Point at)
    {
        if (!_settlers.Contains(who) || _shops.Count(s => s.Stands && s.Keeper == who) >= Shopkeeping.ShopsAtOnce(who.Career.WorksAt(Profession.Commerce, Day))) return null;
        foreach (var s in _shops) if (s.Stands && Map.Distance(s.At, at) < 3) return null;
        var shop = new Shop { Id = _shops.Count, Keeper = who, At = at };
        _shops.Add(shop);
        who.Touch();
        return shop;
    }

    bool Keeps(Settler who, Shop s) => s.Stands && s.Keeper == who && _shops.Contains(s);

    /// <summary>Puts goods from the pack on the shelves. Returns how many went.</summary>
    public int Shelve(Settler who, Shop s, Stuff what, int count)
    {
        if (!Keeps(who, s)) return 0;
        int n = Math.Clamp(count, 0, Math.Min(who.Has(what), Math.Max(0, Shopkeeping.Holds - s.Weight) / Labour.Weight[(int)what]));
        if (n > 0) { who.Spend(what, n); s._stock[(int)what] += n; }
        return n;
    }

    /// <summary>Takes goods back off the shelves, as many as fit in the pack.</summary>
    public int Unshelve(Settler who, Shop s, Stuff what, int count)
    {
        if (!Keeps(who, s)) return 0;
        int n = who.Take(what, Math.Min(count, s._stock[(int)what]));
        s._stock[(int)what] -= n;
        return n;
    }

    /// <summary>Sets what one of something sells for. Nought takes it off sale. Only what the townsfolk buy can be sold to them.</summary>
    public bool SetAsk(Settler who, Shop s, Stuff what, int price)
    {
        if (!Keeps(who, s) || GoodOf(what) is not { } g || StuffOf(g) != what || price < 0) return false;
        s._asks[(int)what] = price; who.Touch();
        return true;
    }

    /// <summary>Offers to buy something from whoever brings it, until the shop holds so many.</summary>
    public bool SetBid(Settler who, Shop s, Stuff what, int price, int upTo)
    {
        if (!Keeps(who, s) || GoodOf(what) is not { } g || StuffOf(g) != what || price < 0 || upTo < 0) return false;
        s._bids[(int)what] = price; s._upTo[(int)what] = upTo; who.Touch();
        return true;
    }

    /// <summary>Puts coins in the till, or with a number below nought takes them out. Returns what was moved.</summary>
    public long MoveCoins(Settler who, Shop s, long coins)
    {
        if (!Keeps(who, s)) return 0;
        coins = Math.Clamp(coins, -s.Till, Math.Max(0, who.Coins));
        s.Till += coins; who.Pay(-coins);
        return coins;
    }

    /// <summary>Shuts up shop for good, once the shelves are bare. The till goes to the keeper.</summary>
    public bool CloseShop(Settler who, Shop s)
    {
        if (!Keeps(who, s) || s._stock.Any(n => n > 0)) return false;
        MoveCoins(who, s, -s.Till);
        s.Stands = s.Open = false; s.Clerk = -1;
        return true;
    }

    /// <summary>
    /// Before dawn the till pays the rent and takes on a clerk for the day: of those who hear of it, whoever has been
    /// earning least, and not somebody whose own trade pays better.
    /// </summary>
    void ManShops()
    {
        foreach (var s in _shops)
        {
            s.Open = false; s.Clerk = -1; s.Customers = 0; s.SoldFor = 0;
            int rent = Shopkeeping.RentAt(s.At);
            if (!s.Stands || s.Till < rent + Shopkeeping.Wage) continue;
            Person? clerk = null;
            for (int i = 0; i < 40; i++)
            {
                var p = People[_rng.Next(People.Count)];
                if (p.Alive && p.Side == Side.Town && p.IsAdult(Day) && !p.Sick && p.JailDays == 0 && p.TripDays == 0 && p.Job != Job.Guard && p.ShopDay != Day
                    && p.Income < Shopkeeping.Wage * 3 && (clerk == null || p.Income < clerk.Income)) clerk = p;
            }
            if (clerk == null) continue;
            s.Till -= rent + Shopkeeping.Wage;
            Treasury += rent;
            PayWithTax(clerk, Shopkeeping.Wage);
            clerk.Shop = s.Id; clerk.ShopDay = Day;
            s.Clerk = clerk.Id; s.Open = true;
            Note(clerk, $"keeps a settler's shop for the day for {Shopkeeping.Wage}");
        }
    }

    /// <summary>The shop a buyer would sooner go to than the best stall they have found, or null.</summary>
    Shop? BetterShop(Person buyer, Good g, int most, Person? stall)
    {
        if (StuffOf(g) is not { } what) return null;
        Shop? best = null;
        foreach (var s in _shops)
        {
            int ask = s._asks[(int)what];
            if (!s.Open || Shuns(buyer.Id, s.Keeper) || ask <= 0 || s._stock[(int)what] <= 0 || ask > most || best != null && ask >= best._asks[(int)what]) continue;
            int visits = s._known.GetValueOrDefault(buyer.Household);
            if (stall != null && ask > stall.Price * (visits >= 3 ? Shopkeeping.Loyalty : 1)) continue;
            if (visits > 0 || _rng.Chance(Math.Exp(-OffTheWay(HomeOf(buyer), s.At) / Shopkeeping.Noticed))) best = s;
        }
        return best;
    }

    /// <summary>How far a place lies from the straight way between someone's home and the market.</summary>
    static double OffTheWay(Point home, Point at)
    {
        double dx = Map.Market.X - home.X, dy = Map.Market.Y - home.Y, length = dx * dx + dy * dy;
        double t = length < 1 ? 0 : Math.Clamp(((at.X - home.X) * dx + (at.Y - home.Y) * dy) / length, 0, 1);
        return Map.Distance(at, Map.Between(home, Map.Market, t));
    }

    /// <summary>A sale over a settler's counter. Returns how many were bought.</summary>
    int BuyAt(Shop s, Person buyer, Household purse, Good g, int want)
    {
        int what = (int)StuffOf(g)!.Value, price = s._asks[what];
        int n = (int)Math.Min(Math.Min(want, s._stock[what]), purse.Coins / price);
        if (n <= 0) return 0;
        long cost = (long)n * price, tax = cost / 16;
        purse.Coins -= cost; Treasury += tax; s.Till += cost - tax;
        s._stock[what] -= n; s.Customers++; s.SoldFor += cost;
        _sales[(int)g] += cost; _units[(int)g] += n;
        Today.Trades++;
        int visits = s._known[buyer.Household] = s._known.GetValueOrDefault(buyer.Household) + 1;
        // Someone pleased with a shop mentions it to a friend.
        if (visits <= 3)
            foreach (var m in buyer.Memories)
                if (m.Kind == MemoryKind.Friend && m.Who >= 0 && People[m.Who] is { Alive: true, Household: >= 0 } friend && s._known.TryAdd(friend.Household, 1)) break;
        var career = s.Keeper.Career;
        if (career.Practises(Profession.Commerce, Day)) career.Gain(Profession.Commerce, 1);        // each customer served is a service done
        s.Keeper.Touch();
        Note(buyer, $"buys {n} {g.ToString().ToLower()} at a settler's shop");
        return n;
    }

    /// <summary>At the end of the working day, makers with goods left over sell them on to a shop that is buying.</summary>
    void SellOn()
    {
        if (!_shops.Any(s => s.Open && s._bids.Any(b => b > 0))) return;
        foreach (var p in People)
        {
            if (!p.Alive || p.Side != Side.Town || p.Stock <= 0 || p.JailDays > 0 || p.TripDays > 0 || !Makes.ContainsKey(p.Job) || StuffOf(p.Sells) is not { } what) continue;
            if (p.Stock * 2 < StockLimit(p.Job)) continue;          // they would sooner sell it themselves
            int k = (int)what;
            Shop? best = null;
            foreach (var s in _shops)
                if (s.Open && s._bids[k] * 15 / 16 >= p.Price * Shopkeeping.SellsOnAt && s._stock[k] < s._upTo[k] && s.Till >= s._bids[k] && (best == null || s._bids[k] > best._bids[k])
                    && (s._known.ContainsKey(p.Household) || _rng.Chance(Math.Exp(-OffTheWay(HomeOf(p), s.At) / Shopkeeping.Noticed)))) best = s;
            if (best == null) continue;
            long n = Math.Min(Math.Min(p.Stock / 2, best._upTo[k] - best._stock[k]), Math.Min(best.Till / best._bids[k], (Shopkeeping.Holds - best.Weight) / Labour.Weight[k]));
            if (n <= 0) continue;
            long cost = n * best._bids[k];
            best.Till -= cost; best._stock[k] += (int)n; p.Stock -= (int)n; p.SoldToday += (int)n;
            PayWithTax(p, cost);
            best._known.TryAdd(p.Household, 1);
            Today.Trades++;
            Note(p, $"sells {n} {p.Sells.ToString().ToLower()} on to a settler's shop");
        }
    }
}
