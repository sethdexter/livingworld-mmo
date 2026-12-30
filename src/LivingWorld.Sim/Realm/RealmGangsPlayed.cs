namespace LivingWorld.Sim;

public sealed partial class Settler
{
    List<int>? _hired; Dictionary<int, int>? _letBy;   // a land kept from before has none
    /// <summary>People of the land who walk with them for pay, by the day.</summary>
    public IReadOnlyList<int> Guards => Hired; internal List<int> Hired => _hired ??= new();
    /// <summary>Bands that have had what they asked of them, or were talked round, and until what day they let them go by.</summary>
    internal Dictionary<int, int> LetBy => _letBy ??= new();
}

public sealed partial class Clan
{
    /// <summary>What is kept at the camp for played people who are of the band, until they come for it.</summary>
    public readonly Dictionary<Settler, long> Shares = new();
}

public sealed partial class Journey
{
    /// <summary>Played people who have said they will walk beside the cart, for the same pay as anybody.</summary>
    public readonly List<Settler> Sworn = new();
}

/// <summary>Robbers and those who are played: what they ask of them, what they do when it is refused, and what it takes to be one of them.</summary>
public sealed partial class Realm
{
    /// <summary>The band somebody played belongs to, or null.</summary>
    public Clan? BandOf(Settler who) => Clans.Find(c => c.Folk && c.With.Contains(who));
    static double Armed(Settler who, Arm arm) => (arm == Arm.None ? 0.3 : 1.1) * (0.4 + 0.6 * who.Health / 100.0);
    double Odds(IReadOnlyList<int> here, Settler who, Arm arm, int with) { double ours = here.Sum(i => Strength(Souls[i])), theirs = Armed(who, arm) + 0.9 * with; return ours * ours / Math.Max(0.01, ours * ours + theirs * theirs); }
    /// <summary>What a band asks to let somebody go by: a quarter of their purse, and some of whatever they carry that is worth most.</summary>
    public (long Coins, Ware? What, int Count) Demanded(Clan g, Settler who)
    {
        var m = Nearest(g.Camp).Market; long coins = (long)Math.Ceiling(who.Coins * 0.25); Ware? what = null; double most = 1; int count = 0;
        for (int w = 0; w < (int)Ware.Building; w++) if (w != (int)Ware.Beast && who.Has((Ware)w) is > 0 and var n && n * m.Price[w] > most) { most = n * m.Price[w]; what = (Ware)w; count = (int)Math.Ceiling(n * Handed); } return (coins, what, count);
    }
    /// <summary>Whether robbers who see somebody step out in front of them: not one of their own, not whoever has paid, and not whoever they do not expect to beat.</summary>
    public bool StepsOut(Clan g, IReadOnlyList<int> here, Settler who, Arm arm, int with)
    {
        if (!g.Folk || here.Count == 0 || g.With.Contains(who) || Child(who) || who.LetBy.GetValueOrDefault(g.Id, -1) >= Day || PersonOf(who) is { } p && here.Any(i => Souls[i].Family == p.Family)) return false;
        var (coins, what, _) = Demanded(g, who); if (coins < 2 && what == null) return false; return Odds(here, who, arm, with) >= 0.62 - 0.3 * here.Average(i => Souls[i].Nature.Restless) + 0.3 * g.Fears.GetValueOrDefault(who);
    }
    long TakesOf(Clan g, IReadOnlyList<int> here, Settler who, long coins, Func<Ware, int> part)
    {
        coins = Math.Clamp(coins, 0, who.Coins); who.Pay(-coins); g.Coins += coins; double worth = coins; var s = Nearest(g.Camp);
        for (int w = 0; w < (int)Ware.Building; w++) if (w != (int)Ware.Beast && part((Ware)w) is > 0 and var n && who.Spend((Ware)w, n)) { worth += n * s.Market.Price[w]; if (Callings.Food((Ware)w)) g.Food += n * Callings.Feeds[w]; else g.Loot[w] += n; }
        g.Today += worth; if (g.Lurk != null) g.Lurk.Took += worth / 40.0 + 6; foreach (int i in here) Souls[i].Owes += (long)Math.Ceiling(worth / here.Count); who.LetBy[g.Id] = Day + 6; who.Touch(); Alarm(s, 0.02); return (long)worth;
    }
    /// <summary>They hand over what is asked, and are let go on.</summary>
    public string Yields(Clan g, IReadOnlyList<int> here, Settler who)
    {
        var (coins, what, count) = Demanded(g, who); TakesOf(g, here, who, coins, w => w == what ? count : 0); return $"You hand over {coins:N0} coins{(what is { } x ? $" and {count} {Named(x)}" : "")}, and they stand aside. They will know you again, and let you by for some days.";
    }
    /// <summary>Whether they are talked into letting somebody go: by what they are like, by how sure they are of winning, and by what somebody has been to their households.</summary>
    public bool TalkedRound(Clan g, IReadOnlyList<int> here, Settler who, Arm arm, int with)
    {
        double chance = 0.05 + 0.5 * here.Average(i => Souls[i].Nature.Careful) + 0.6 * (1 - Odds(here, who, arm, with)) + Math.Min(0.4, 0.08 * here.Max(i => who.DealingsWith(Souls[i].Family))); if (!_rng.Chance(Math.Clamp(chance, 0.03, 0.9))) return false; who.LetBy[g.Id] = Day + 2; return true;
    }
    /// <summary>They would not, and have been beaten down. The robbers take most of what they have, and somebody finds them.</summary>
    public (Settlement Where, long Coins) StrippedBy(Clan g, IReadOnlyList<int> here, Settler who, Point at)
    {
        if (!g.Living) { who.ComeRound(); return (Nearest(at), 0); }
        long coins = (long)(who.Coins * ByForce); TakesOf(g, here.Count > 0 ? here : g.Members, who, coins, w => (int)Math.Ceiling(who.Has(w) * ByForce)); g.Fears[who] = g.Fears.GetValueOrDefault(who) * 0.5; Tell("robbery", "A traveller is beaten and robbed on the road."); who.ComeRound(); return (Nearest(at), coins);
    }

    /// <summary>
    /// A blow has met a robber. Nobody holds it against whoever struck it. Beaten to the edge they throw down what they have in hand, and the nearest village takes them;
    /// a blow after that kills them.
    /// </summary>
    public (bool Died, Settlement? Taken) Fells(Settler who, int robber, int harm)
    {
        var p = Souls[robber]; if (!p.Alive || GangOf(p) is not { } g) return (false, null); p.Health = Math.Max(0, p.Health - harm / 100.0); if (p.Health > BeatenDown) return (false, null);
        who.Slain[g.Id] = who.Slain.GetValueOrDefault(g.Id) + 1; g.Fears[who] = Math.Min(1, g.Fears.GetValueOrDefault(who) + 0.2); long had = g.Coins / Math.Max(1, g.Members.Count); g.Coins -= had; who.Pay(had); who.Touch(); g.LowUntil = Math.Max(g.LowUntil, Day + 3);
        if (harm >= 45 && _rng.Chance(0.35)) { p.Health = 0; p.FellDay = Day - 1; GangLoses(p); Killed++; Die(p, "robbing on the road"); return (true, null); }
        p.Health = 0.3; var s = Nearest(p.At == default ? g.Camp : p.At); Jails(p, s); return (false, Places[p.Jail]);
    }

    // ---- one of them ----

    /// <summary>What stands in the way of somebody joining a band, or null.</summary>
    public string? WhyNotJoin(Clan g, Settler who, Arm arm) => BandOf(who) != null ? "You are with a band already." : Child(who) ? "They laugh at you." : g.Fears.GetValueOrDefault(who) > 0.1 ? "You have hurt their own. They want nothing to do with you." : !who.Owns(Arm.Axe) && arm == Arm.None ? "They want nobody who has nothing to fight with." : g.Members.Count + g.With.Count > 2 && !Takes(g, g.Takes / (g.Members.Count + g.With.Count + 1)) ? "There is not enough on this road for one more, they say." : null;
    public string JoinsBand(Clan g, Settler who, Arm arm)
    {
        if (WhyNotJoin(g, who, arm) is { } no) return no; g.With.Add(who); who.Touch(); return $"You are one of {g.Name}'s now. Wait with them by the road and you have a share of what comes. It is kept for you at the camp, and whoever they rob will know your face as well as theirs.";
    }
    public string LeavesBand(Settler who)
    {
        if (BandOf(who) is not { } g) return "You are with nobody."; long due = CollectShare(g, who); g.With.Remove(who); if (g.Leader == who) g.Leader = null; who.LetBy[g.Id] = Day + 20; who.Touch(); return "You go your own way." + (due > 0 ? $" They give you the {due:N0} coins that were yours." : "");
    }
    public long CollectShare(Clan g, Settler who) { long due = g.Shares.GetValueOrDefault(who); g.Shares.Remove(who); who.Pay(due); return due; }
    /// <summary>A band follows whoever it has most to hope from: the best with a weapon among them, or anybody at all while they are only two or three.</summary>
    public string? WhyNotLead(Clan g, Settler who, Arm arm) => g.Leader == who ? "They follow you already." : g.Leader != null ? "They have somebody to follow." : g.Members.Count > 2 && Mastery.Level(who.ArmSkill(arm)) < 2 + g.Members.Count / 4 ? "They would want to see you handle a weapon better than that first." : null;
    public string LeadsBand(Clan g, Settler who, Arm arm) { if (!g.With.Contains(who)) return "You are not one of them."; if (WhyNotLead(g, who, arm) is { } no) return no; g.Leader = who; who.Touch(); return "They will do as you say. You choose the road, and when to keep off it."; }
    /// <summary>The roads a band could watch from about here, the best first, and what passes on each in a day.</summary>
    public List<(int A, int B, double Worth)> Roads(Point near) => _passes.Where(k => Map.Distance(Places[k.Key.Item1].Centre, near) < 2 * KnowsWoods || Map.Distance(Places[k.Key.Item2].Centre, near) < 2 * KnowsWoods).OrderByDescending(k => k.Value).Take(4).Select(k => (k.Key.Item1, k.Key.Item2, k.Value)).ToList();
    public string SendsTo(Clan g, Settler who, int a, int b)
    {
        if (g.Leader != who) return "They do not follow you."; if (Lurking((a, b), g.Camp, g) is not { } spot) return "There is nowhere on that road to lie unseen."; Settles(g, (a, b), spot); g.LowUntil = Day; return $"They break camp by night, and will watch the road between {Places[a].Name} and {Places[b].Name} from tomorrow.";
    }
    public string LiesLow(Clan g, Settler who, int days) { if (g.Leader != who) return "They do not follow you."; g.LowUntil = days > 0 ? Day + days : Day - 1; return days > 0 ? $"They will keep to the camp for {days} days." : "They will be by the road from tomorrow."; }
    /// <summary>
    /// Somebody asks one of a village to take to the road with them. They weigh it as they would by themselves: what the road brings against what they
    /// have to lose. Whoever is well off or careful will not hear of it, and says so to others.
    /// </summary>
    public string AsksToTheRoad(Settler who, int id, Point at)
    {
        var p = Souls[id]; if (!CouldGo(p, true)) return "They will not hear of it."; var f = Families[p.Family]; var home = Places[f.Place]; var g = BandOf(who); if (g != null && g.Leader != who) return "That is not for you to ask.";
        var road = g != null ? RoadOf(g.RoadA, g.RoadB) : _passes.Where(k => Map.Distance(Places[k.Key.Item1].Centre, home.Centre) < KnowsWoods || Map.Distance(Places[k.Key.Item2].Centre, home.Centre) < KnowsWoods).OrderByDescending(k => k.Value).Select(k => k.Key).FirstOrDefault();
        double brings = _passes.GetValueOrDefault(road) * 0.35 / ((g?.Members.Count ?? 0) + 2) * 1.5;      // with somebody to follow it looks a better thing than alone
        if (road == default || brings * (0.5 + p.Nature.Restless) <= HoldsBack(p, f)) { if (p.Nature.Careful > 0.4) { Alarm(home, 0.02); return $"{p.Name} will have none of it, and will not keep quiet about being asked."; } return $"{p.Name} shakes their head. They are not so badly off as that."; }
        if (g == null) { g = Takes(p, road); if (g == null) return $"{p.Name} would, but knows of nowhere to live unseen by that road."; g.With.Add(who); g.Leader = who; who.Touch(); return $"{p.Name} looks about, and nods. They will be gone from home tonight, to the woods by the road between {Places[road.Item1].Name} and {Places[road.Item2].Name}. They will do as you say."; }
        Joins(p, g, true); return $"{p.Name} nods. They will be at the camp by tomorrow.";
    }

    // ---- guards for hire ----

    readonly Dictionary<int, Settler> _follows = new();
    /// <summary>Whether somebody is hired out for the day, beside a cart or with somebody played.</summary>
    public bool OnHire(int soul) => _escorts.ContainsKey(soul) || _follows.ContainsKey(soul);
    /// <summary>Whom somebody walks with for pay, or null.</summary>
    public Settler? Follows(int soul) => _follows.GetValueOrDefault(soul);
    /// <summary>What somebody asks to walk with a stranger for a day, or why they will not.</summary>
    public (long Asks, string? No) GuardAsks(Settler who, int id)
    {
        var p = Souls[id]; if (Follows(id) == who) return (0, "They walk with you."); if (who.Hired.Count >= 4) return (0, "You have as many with you as would follow one person."); if (!CouldGo(p, true) || p.Nature.Careful > 0.7) return (0, "It is not work for them."); if (Shuns(Families[p.Family], who)) return (0, "They want nothing to do with you.");
        return ((long)Math.Ceiling(Asks(p) * (0.9 + 0.5 * p.Nature.Careful)), null);
    }
    public string HiresGuard(Settler who, int id)
    {
        var (asks, no) = GuardAsks(who, id); if (no != null) return no; if (who.Coins < asks) return $"They ask {asks:N0} coins for the day, before they start."; PaysGuard(who, id, asks); who.Hired.Add(id); _follows[id] = who; GuardsHired++; who.Touch(); return $"{Souls[id].Name} takes {asks:N0} coins for today, and comes with you. They want the same every morning.";
    }
    void PaysGuard(Settler who, int id, long asks) { var f = Families[Souls[id].Family]; who.Pay(-asks); f.Coins += asks; f.Took += asks; Learn(Souls[id], Job.Guard); }
    public string SendsHome(Settler who, int id) { if (!who.Hired.Remove(id)) return "They are not with you."; _follows.Remove(id); Souls[id].ThinkDay = Day; who.Touch(); return $"{Souls[id].Name} goes home."; }
    void FollowsDay()
    {
        _follows.Clear();
        foreach (var who in _settlers) foreach (int id in who.Hired.ToArray())
        {
            var p = Souls[id]; var f = p.Family >= 0 ? Families[p.Family] : null; long asks = f == null ? 0 : (long)Math.Ceiling(Asks(p) * (0.9 + 0.5 * p.Nature.Careful));
            if (!p.Alive || f == null || Away(p) || p.Sick || p.Health < 0.4 || who.Lodges || who.StoodOn < Day - 2 || who.Coins < asks) { who.Hired.Remove(id); continue; }
            PaysGuard(who, id, asks); _follows[id] = who; p.Taken = Day; p.ThinkDay = Math.Max(p.ThinkDay, Day + 1); p.Doing = Doing.Travel; p.Acting = Job.Guard; p.AtHome = false; p.For = -1; if (who.Stood is { } at) p.At = at;
        }
    }
    /// <summary>What a carter would give somebody played to walk beside the cart until it is home, by the day; or null if they are not setting out, or think nothing of the road.</summary>
    public long? CartPays(Settler who, int carter)
    {
        var f = Families[Souls[carter].Family]; if (f.Trip is not { } t || t.Who != carter || t.Sworn.Contains(who) || t.Guards.Count + t.Sworn.Count >= 6 || BandOf(who) != null || Child(who) || Shuns(f, who)) return null;
        double peril = Peril(t.From, t.To); if (peril < 0.05) return null; double carries = WorthOf(t.Cargo, Places[t.To].Market) + WorthOf(t.Means, Places[t.To].Market); long pay = (long)Math.Min(Places[f.Place].Market.DaysPay * (0.8 + 0.6 * peril), Math.Min(0.3 * peril * (carries + 0.2 * f.Coins), f.Coins / 3.0)); return pay > 0 ? pay : null;
    }
    public string WalksWith(Settler who, int carter)
    {
        if (CartPays(who, carter) is not { } pay) return "They have no need of you."; var t = Families[Souls[carter].Family].Trip!; t.Sworn.Add(who); t.GuardPay = Math.Max(t.GuardPay, pay); who.Touch(); return $"Keep by the cart, and there are {pay:N0} coins in it for every day of the road, paid at its end. Whoever would rob it will have to reckon with you.";
    }
    /// <summary>Whether somebody was near a cart where it went today.</summary>
    /// <summary>Whether a player has given their word to walk with somebody's cart.</summary>
    public bool Sworn(Settler who) => Families.Exists(f => f.Trip?.Sworn.Contains(who) == true);
    bool ByTheCart(Settler w, Journey t) => w.Stood is { } p && w.StoodOn >= Day - 1 && w.Health > 20 && Map.Distance(p, TownPlan.Along(t.Path, Math.Min(t.Gone, t.Metres))) < 400;
    void PaysSworn(Family f, Journey t)
    {
        foreach (var w in t.Sworn.ToArray()) { if (!_settlers.Contains(w)) { t.Sworn.Remove(w); continue; } if (!ByTheCart(w, t)) continue; if (f.Coins < t.GuardPay) { t.Sworn.Remove(w); continue; } f.Coins -= t.GuardPay; w.Pay(t.GuardPay); w.Verdict = $"{Souls[t.Who].Name} pays you {t.GuardPay:N0} coins for the day beside the cart."; }
    }
}
