namespace LivingWorld.Sim;

/// <summary>
/// Dealing between those who play. One buys and sells at another's stall while somebody minds it, at the stall's own prices,
/// and the market town takes its dues as from anybody. And one hands another goods or coins when they stand together:
/// that is nobody's business but theirs, so no dues are paid on it.
/// </summary>
public sealed partial class Realm
{
    /// <summary>How near two people have to stand to hand each other something.</summary>
    public const double HandsReach = 5;

    /// <summary>Whether whoever minds a stall would serve this person at all: it stands, somebody is behind it, it is not their own, and the one behind it does not shun them.</summary>
    public bool Serves(Booth stall, Settler who) =>
        _settlers.Contains(who) && _booths.Contains(stall) && stall.Manned && stall.Keeper != who && (stall.Clerk < 0 || Souls[stall.Clerk] is { Alive: true } clerk && !Shuns(Families[clerk.Family], who));

    /// <summary>What a stall of somebody else's sells and buys today: what is on it at its ask, and what it still wants at its bid, as far as the till goes once the helper's wage is put by.</summary>
    public List<Bargain> DealingAt(Settler who, Booth stall)
    {
        var all = new List<Bargain>(); if (!Serves(stall, who)) return all; long till = Math.Max(0, stall.Books.Coins - stall.Wage);
        foreach (int w in Callings.Goods)
        {
            if (stall.Has((Ware)w) >= 1) all.Add(new((Ware)w, true, stall.Has((Ware)w), Math.Max(1, stall.Books.Ask[w])));
            if (stall.Gives[w] <= 0) continue;
            double lacks = Math.Min(stall.Fill[w] - stall.Books.Stock[w], (Booth.Holds - stall.Weight) / Math.Max(0.1, Callings.Weighs[w])); int room = (int)Math.Min(Math.Floor(lacks), till / stall.Gives[w]);
            if (room >= 1) all.Add(new((Ware)w, false, room, stall.Gives[w]));
        }
        return all;
    }
    /// <summary>Buys at somebody else's stall at its ask. Returns how many and what they cost. The dues come off what the stall takes.</summary>
    public (int Count, long Cost) BuyAt(Settler who, Booth stall, Ware what, int count)
    {
        if (DealingAt(who, stall).FirstOrDefault(b => b.What == what && b.Sells) is not { Count: > 0 } b) return (0, 0);
        int n = (int)Math.Min(Math.Min(count, b.Count), Math.Min(who.Coins / b.Price, who.RoomFor(what))); if (n <= 0) return (0, 0); n = who.Take(what, n); if (n <= 0) return (0, 0);
        var s = Places[stall.Place]; long cost = (long)n * b.Price; who.Pay(-cost); long got = Levy(s, cost); stall.Books.Coins += got; stall.Books.Took += got; stall.Books.Stock[(int)what] -= n;
        s.Market.SoldToday[(int)what] += n; s.Market.PaidToday[(int)what] += cost; if (stall.Clerk >= 0) Know(who, Souls[stall.Clerk].Family); stall.Keeper.Touch(); return (n, cost);
    }
    /// <summary>Sells to somebody else's stall at its bid. Returns how many and what was paid, after the dues.</summary>
    public (int Count, long Paid) SellAt(Settler who, Booth stall, Ware what, int count)
    {
        if (DealingAt(who, stall).FirstOrDefault(b => b.What == what && !b.Sells) is not { Count: > 0 } b) return (0, 0);
        int n = Math.Min(Math.Min(count, b.Count), who.Has(what)); if (n <= 0 || !who.Spend(what, n)) return (0, 0);
        var s = Places[stall.Place]; long cost = (long)n * b.Price, paid = Levy(s, cost); stall.Books.Coins -= cost; stall.Books.Stock[(int)what] += n; who.Pay(paid);
        if (stall.Books.Ask[(int)what] == 0) stall.Books.Ask[(int)what] = Math.Max(1, (int)(s.Market.Price[(int)what] * 1.2));
        s.Market.SoldToday[(int)what] += n; s.Market.PaidToday[(int)what] += cost; if (stall.Clerk >= 0) Know(who, Souls[stall.Clerk].Family); stall.Keeper.Touch(); return (n, paid);
    }

    /// <summary>Whether two who play stand near enough to hand each other something. Where the land has not been told where one of them stands, it takes the caller's word.</summary>
    public bool Beside(Settler one, Settler other) =>
        one != other && _settlers.Contains(one) && _settlers.Contains(other) && !one.Lodges && !other.Lodges && (one.Stood is not { } a || other.Stood is not { } b || Map.Distance(a, b) <= HandsReach);
    /// <summary>One hands another goods out of their pack, as many as the other can carry. Returns how many changed hands.</summary>
    public int Give(Settler from, Settler to, Ware what, int count)
    {
        if (!Beside(from, to) || Callings.Service(what)) return 0; int n = Math.Min(Math.Min(count, from.Has(what)), to.RoomFor(what)); if (n <= 0) return 0;
        n = to.Take(what, n); if (n > 0 && !from.Spend(what, n)) { to.Spend(what, n); return 0; }
        return n;
    }
    /// <summary>One hands another coins. Returns how many changed hands.</summary>
    public long GiveCoins(Settler from, Settler to, long coins)
    {
        if (!Beside(from, to)) return 0; long n = Math.Clamp(coins, 0, from.Coins); if (n <= 0) return 0; from.Pay(-n); to.Pay(n); return n;
    }

    /// <summary>Whether one of the land's people would take a gift from somebody. Those who shun them will not.</summary>
    public bool TakesFrom(Settler from, int person) =>
        _settlers.Contains(from) && !from.Lodges && person >= 0 && person < Souls.Count && Souls[person] is { Alive: true, Clan: < 0, Family: >= 0 } p && Families[p.Family] is { Gone: false } f && !Shuns(f, from);
    /// <summary>Gives goods to one of the land's people, for their household to eat, wear, burn or sell as it does anything else it has. Returns how many they took.</summary>
    public int GiveTo(Settler from, int person, Ware what, int count)
    {
        if (!TakesFrom(from, person) || Callings.Service(what)) return 0; int n = Math.Min(count, from.Has(what)); if (n <= 0 || !from.Spend(what, n)) return 0;
        var f = Families[Souls[person].Family]; f.Stock[(int)what] += n; if (f.Due[(int)what] >= 1) { double used = Math.Min(n, f.Due[(int)what]); f.Due[(int)what] -= (float)used; f.Stock[(int)what] -= (float)used; }
        Thank(from, f, n * Places[f.Place].Market.Price[(int)what]); return n;
    }
    /// <summary>Gives coins to one of the land's people. Returns how many they took.</summary>
    public long GiveCoinsTo(Settler from, int person, long coins)
    {
        if (!TakesFrom(from, person)) return 0; long n = Math.Clamp(coins, 0, from.Coins); if (n <= 0) return 0; var f = Families[Souls[person].Family]; from.Pay(-n); f.Coins += n; Thank(from, f, n); return n;
    }
    // A household remembers whoever spared it a day's work as it does somebody it has dealt with. A crust is taken and forgotten.
    void Thank(Settler who, Family f, double worth) { if (worth >= Places[f.Place].Market.DaysPay) Know(who, f.Id); }
}
