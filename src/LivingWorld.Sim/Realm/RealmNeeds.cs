namespace LivingWorld.Sim;

/// <summary>
/// What things and people are worth here, and what a place does about what it fears or lacks. None of it is set down anywhere:
/// a day's pay is what a day has lately brought, a thing's worth is the days that went into it, a guard's wage is what it takes
/// to draw somebody from other work, and a wall is begun when what it would save is more than what it costs.
/// </summary>
public sealed partial class Realm
{
    // ---- what a day is worth, and a thing ----

    /// <summary>How many days' pay put by lets somebody sleep well.</summary>
    const double Comfort = 7;
    /// <summary>What a day's work has lately brought here, after what it used up, and from that what each thing costs to make.</summary>
    void Reckon(Market m)
    {
        double made = 0;
        for (int w = 0; w < Callings.Wares; w++) made += (Callings.Service((Ware)w) ? m.SoldToday[w] : m.MadeToday[w] - m.UsedToday[w]) * m.Price[w];
        // People go by what a day has been bringing, and by what they have put by: with a full purse nobody hurries out for little, with an empty one they will.
        double purses = 0; int hands = 0; foreach (var f in Families) if (!f.Gone && Places[f.Place].Market == m) { purses += Math.Max(0, f.Coins); hands += Adults(f); }
        if (hands > 0 && m.WorkedToday > 0) m.DaysPay = Math.Max(1, m.DaysPay + 0.01 * (Math.Max(0, made / m.WorkedToday) - m.DaysPay) + 0.02 * (purses / hands / Comfort - m.DaysPay));
        m.Turnover += 0.05 * (m.PaidToday.Sum() - m.Turnover); m.WorkedToday = 0; Array.Clear(m.UsedToday);
        if (Day % 5 == m.Id % 5) m.Appraise();
    }

    /// <summary>What it would take to have somebody leave what they do and work for you for a day.</summary>
    double Asks(Soul p)
    {
        var f = Families[p.Family]; double earns = p.Calling == Job.None ? 0 : f.Income / Math.Max(1, Adults(f)), lives = Eats(f) / Math.Max(1, Adults(f)) * Places[f.Place].Market.Plain;
        return Math.Max(lives * (1.1 - 0.3 * f.Short), earns * (1 + 0.2 * p.Nature.Steady)) * (0.95 + 0.1 * Own(p.Id, Day / 10, 71));
    }

    // ---- what a place is afraid of ----

    /// <summary>What people here expect to lose in a day to trolls, in coin, if they stood as strong as this and behind so much of a wall.</summary>
    double Fears(Settlement s, double holds, double walled)
    {
        if (s.Dread < 0.01) return 0;
        // What they have heard about those who live nearest. Of others they know nothing.
        double theirs = 0; foreach (var c in Clans) if (c.Living && !c.Folk && Map.Distance(c.Camp, s.Centre) < Strikes) theirs = Math.Max(theirs, c.Members.Count(i => Souls[i].Calling == Job.Warrior) * TrollStrength);
        theirs = Math.Max(theirs, 5 * TrollStrength); holds *= 1 + 0.9 * walled;
        double stores = 0, purses = 0; foreach (int i in s.Families) { stores += Families[i].Stock[0] * 0.4; purses += Math.Max(0, Families[i].Coins) / 6.0; }
        double band = theirs / TrollStrength, loses = theirs * theirs / (theirs * theirs + holds * holds), taken = Math.Min(stores, band * 50) * s.Market.Price[0] + Math.Min(s.Flock * 0.5, band * 1.5) * s.Market.Price[(int)Ware.Beast] + purses;
        // Those who fall are missed for years.
        double lives = Math.Min(s.People, band) * 0.12 * loses * World.DaysPerYear * s.Market.DaysPay;
        return s.Dread / 60 * (loses * taken + lives);
    }
    double Folk(Settlement s) => Able(s).Sum(p => p.Calling == Job.Guard ? GuardStrength : FolkStrength * (0.3 + 0.55 * s.Dread));
    static double Walled(Settlement s) => s.Wall is { Whole: true } w ? Math.Min(1, w.Inside / (double)Math.Max(1, s.Streets.Built.Count)) : 0;

    /// <summary>How long one household keeps the watch before it passes to the next, in days.</summary>
    public const int WatchTurn = 28;

    /// <summary>
    /// A place takes on a guard when what one more would save it is more than that one asks, and lets the last go when it no longer is.
    /// Where strangers are feared and nobody is paid to watch, the households keep the watch themselves by turns.
    /// </summary>
    void Guard(Settlement s)
    {
        s.Dread *= 0.996; s.Stolen *= 0.985; s.Keeps *= 0.99; var on = s.Families.SelectMany(i => Families[i].Members).Select(i => Souls[i]).Where(p => p.Calling == Job.Guard).ToList();
        foreach (var p in on.ToList()) if (s.Treasury >= p.Pay) { s.Treasury -= p.Pay; Families[p.Family].Coins += p.Pay; Families[p.Family].Took += p.Pay; } else { Dismiss(p); on.Remove(p); }
        if (Day % 7 != s.Id % 7) return;
        double holds = Folk(s), walled = Walled(s), now = Fears(s, holds, walled);
        // Half of what thieves take, one pair of eyes would stop, and the next pair half of what is left.
        double Saves(int n, double less) => less + s.Stolen * Math.Pow(0.5, n);
        // Who could be taken from what they do: for pay not the old nor a farmer with the fields to see to, for a turn at the watch anybody able.
        bool Spared(Soul p) => !(p.Played || p.Calling is Job.Guard or Job.Merchant || KeepsFor(p.Id)); bool Free(Soul p) => Spared(p) && !(p.Years(Day) > 45 || p.Calling == Job.Farmer && Season != 3);
        if (on.Count > 0 && on.MaxBy(p => p.Pay) is { Pay: > 0 } dear && Saves(on.Count, Fears(s, holds - GuardStrength, walled) - now) < dear.Pay * 0.8) { Dismiss(dear); on.Remove(dear); }
        else
        {
            Soul? who = null; double least = double.MaxValue;
            foreach (var p in Able(s))
            {
                if (!Free(p)) continue;
                double ask = Asks(p) * (0.8 + s.Dread * p.Nature.Careful + 0.4 * (1 - p.Nature.Restless)); if (ask < least) { least = ask; who = p; }
            }
            double saves = Saves(on.Count + 1, now - Fears(s, holds + GuardStrength, walled));
            if (who != null && saves > least)
            {
                s.Wish = Math.Max(s.Wish, least * 10);
                if (s.Treasury > least * 10) { s.Market.Hands[(int)who.Calling]--; who.Calling = who.Spare = Job.Guard; who.SinceDay = Day; who.Pay = (long)Math.Ceiling(least); if (on.Count == 0) Tell("guard", $"{who.Name} takes {s.Name}'s coin, {who.Pay} a day, and stands watch."); on.Add(who); }
            }
        }
        // The watch by turns: whoever of the next household can best be spared stands it for four weeks, for no pay but what strangers
        // pay at the gate, and then goes back to their trade. It ends when the fear has passed or the place pays somebody.
        bool afraid = FearOfStrangers(s) > AsksPassesAbove;
        if (on.Find(p => p.Pay == 0) is { } turn && (!afraid || on.Count > 1 || Day - turn.SinceDay >= WatchTurn))
        {
            s.WatchOf = afraid && on.Count == 1 ? turn.Family + 1 : 0; on.Remove(turn); Dismiss(turn); turn.Calling = turn.Before; turn.Before = Job.None;
        }
        if (afraid && on.Count == 0 && Able(s).Where(Spared).OrderBy(p => p.Family + 1 == s.WatchOf).ThenBy(Asks).FirstOrDefault() is { } next)
        {
            if (s.WatchOf == 0) Tell("watch", $"{s.Name} is afraid of strangers and pays nobody to watch, so its households keep the watch by turns. {next.Name} stands the first.");
            // The turn is stood beside their own trade, which goes on in the hours left: the fields of whoever watches are still sown and reaped.
            next.Before = next.Calling; next.Calling = Job.Guard; next.Spare = next.Before; next.SinceDay = Day; next.Pay = 0; on.Add(next);
        }
        // What the market pays towards all this is what all this needs, and no more.
        double needs = on.Sum(p => p.Pay) + s.Keeps + Math.Max(0, s.Wish + on.Sum(p => p.Pay) * 20 - s.Treasury) / 60;
        s.Dues += 0.25 * ((s.SaleTax >= 0 ? s.SaleTax : Math.Clamp(needs / Math.Max(1, s.Market.Turnover), 0, 0.25)) - s.Dues);
        void Dismiss(Soul p) { if (p.Armed) { p.Armed = false; s.Racked++; } p.Calling = p.Spare = Job.None; p.ThinkDay = 0; p.Pay = 0; }
    }

    // ---- what a place does together ----

    /// <summary>Whatever would save or bring people here most for its cost, over the few years they can see ahead, once a good part of the cost is in the chest.</summary>
    void Together(Settlement s)
    {
        if (s.Project is { } on) { var (planks, stone, days) = (on.NeedPlanks - on.Planks, on.NeedStone - on.Stone, on.NeedDays - on.Days); s.Wish = 0.6 * (planks * s.Market.Price[(int)Ware.Plank] + stone * s.Market.Price[(int)Ware.Stone] + days * s.Market.Price[(int)Ware.Building]); return; }
        s.Wish = 0;
        const double Ahead = 3 * World.DaysPerYear;
        var m = s.Market; double most = 1, price = 0; Action? begin = null;
        void Think(double good, double cost, Action act) { if (good / cost > most) { most = good / cost; price = cost; begin = act; } }
        void Raise(string plan, double good) { if (!s.Works.Any(w => w.Plan == plan)) Think(good, CostOf(plan, m), () => Build(s, plan, -1, null)); }
        double holds = Folk(s), walled = Walled(s), now = Fears(s, holds, walled);
        if (now > 0)
        {
            Raise("watchtower", (now - Fears(s, holds * 1.2, walled)) * Ahead);
            // Logs and hands come free from those who will live behind it, so only a part has to be paid for.
            double round = 2 * Math.PI * (s.Streets.Reach + 12), wall = 0.4 * round * (1.4 * m.Price[(int)Ware.Plank] + 0.2 * m.Price[(int)Ware.Building]);
            if (s.Wall == null || s.Wall.Whole) Think((now - Fears(s, holds, 1)) * Ahead, wall, () => Enclose(s));
        }
        // A jail is worth to a place what it goes on losing to people it cannot hold.
        Raise("jail", (s.Robbed + 0.5 * s.Stolen) * 0.4 * Ahead);
        if (m.Seat == s.Id)
        {
            // A roof over the stalls saves what a wet day costs, one in six.
            Raise("market_hall", m.Turnover * 0.02 * Ahead); Raise("chapel", (m.Sold[(int)Ware.Blessing] + m.Unmet[(int)Ware.Blessing]) * m.Price[(int)Ware.Blessing] * 0.5 * Ahead);
            foreach (var (c, times) in _waded.OrderByDescending(x => x.Value).Take(1))
            {
                var at = Land.Middle(c); if (Map.Distance(at, s.Centre) > 6000) continue;
                if (Works.Any(w => w.Plan == "bridge" && Map.Distance(w.Place.At, at) < 500)) { _waded.Remove(c); continue; }
                // Count fades by a twentieth in ten days. Each crossing costs an hour or so, and wet goods.
                Think(times * 0.005 * m.DaysPay * 0.35 * Ahead, CostOf("bridge", m), () => { Start(s, "bridge", -1, new Plot(at, BridgeTurn(c), 0)); _waded.Remove(c); });
            }
        }
        if (begin == null) return;
        s.Wish = price * 0.5; if (s.Treasury >= price * 0.45) begin();
    }

    /// <summary>A place that has most of what its people buy at its own doors stops walking to the next one for it.</summary>
    void OwnMarket(Settlement s)
    {
        if (s.Market.Seat == s.Id || Day % 30 != s.Id % 30) return;
        var m = s.Market; double had = 0, all = 1; var here = s.Families.SelectMany(i => Families[i].Members).Select(i => Souls[i]).Where(p => p.Grown(Day)).Select(p => p.Calling).ToHashSet();
        for (int w = 0; w < Callings.Wares; w++) { double worth = (m.Sold[w] + m.Unmet[w]) * m.Price[w]; all += worth; if (Callings.Makers[w].Any(c => here.Contains(c.Job))) had += worth; }
        // Every fourth day somebody loses the time it takes to walk there and back with a load.
        double walk = 2 * (1 / Tired(Map.Distance(s.Centre, Places[m.Seat].Centre), 1) - 1); if (1 - had / all > walk * 0.6) return;
        var own = new Market { Id = Markets.Count, Seat = s.Id, DaysPay = m.DaysPay }; Markets.Add(own); Array.Copy(m.Price, own.Price, m.Price.Length); Array.Copy(m.Worth, own.Worth, m.Worth.Length); s.Market = own;
        Tell("market", $"{s.Name} holds a market of its own.");
    }

    // ---- those who take ----

    /// <summary>Somebody with nothing in the house, no coin to buy and the nerve for it helps themselves by night to what others have.</summary>
    void Pilfer(Family f)
    {
        if (f.Trip != null || Head(f) is not { } p || p.Calling == Job.Guard) return; var s = Places[f.Place]; double eats = Eats(f), larder = Larder(f) / eats;
        if (larder > 0.6 || f.Coins > eats * s.Market.Plain * 2) return;
        double need = Math.Max(f.Hunger, 0.5 * f.Short); if (!_rng.Chance(need * (1.1 - p.Nature.Careful))) return;
        Family? from = null; double most = 6;
        for (int i = 0; i < 4; i++) { var o = Families[s.Families[_rng.Next(s.Families.Count)]]; if (o == f || o.Gone) continue; double has = Larder(o) / Eats(o); if (has > most) { most = has; from = o; } }
        // A chest somebody keeps in the place is weighed like any larder: what is in it, what stands round it, who would see.
        if (_chests.Count > 0 && Rifles(f, p, s, eats, need)) return;
        // What lies out on somebody's land is nearer to hand than a larder with a door to it.
        if (_holdings.Count > 0 && _holdings.Find(h => h.Place == s.Id && Larder(h.Books) > eats * 3) is { } heap && (from == null || !_rng.Chance(0.4))) { StealsFrom(heap, f, p, s, eats); return; }
        if (from == null) return;
        int w = 0; for (int k = 1; k <= (int)Ware.Cheese; k++) if (from.Stock[k] * Callings.Feeds[k] > from.Stock[w] * Callings.Feeds[w]) w = k;
        float n = (float)Math.Min(from.Stock[w] * 0.3, eats * 3 / Callings.Feeds[w]); int guards = s.Market.Hands[(int)Job.Guard]; s.Stolen += 0.015 * n * s.Market.Price[w];
        bool seen = _rng.Chance(1 - 0.75 * Math.Pow(0.6, guards)); if (!seen) { from.Stock[w] -= n; f.Stock[w] += n; Thefts++; return; }
        // Caught, they pay if they can, and go home hungry.
        p.Thief++; Thefts++; Caught++; long fine = Math.Min(f.Coins, (long)(n * s.Market.Price[w])); f.Coins -= fine; from.Coins += fine;
        Tell("theft", $"{p.Name} of {s.Name} is caught at the {NameOf(from)} family's store.", 22);
    }
    public int Thefts, Caught;
}
