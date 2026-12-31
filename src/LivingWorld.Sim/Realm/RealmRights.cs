namespace LivingWorld.Sim;

public enum Right { Wood, Fish, Game, Stone, Ore }

public sealed partial class Settlement
{
    internal int[]? _rightAsks, _rightPosts;
    public int AsksFor(Right r) => _rightAsks?[(int)r] ?? 0;
}

public sealed partial class Family
{
    internal int[]? _rightTo;
    internal int _rightAt;
    public bool HoldsRight(Right r, int day) => _rightAt == Place + 1 && _rightTo?[(int)r] > day;
}

public sealed partial class Paper { public int Right, RightAt; }
public sealed partial class Settler { internal int[]? _poachedOn; }

public sealed partial class Realm
{
    public const int RightDays = 30, RightAtMost = 2000;
    static readonly Job[] TradesWithRights = { Job.Woodcutter, Job.Fisher, Job.Hunter, Job.Quarryman, Job.Miner };
    public static string RightName(Right r) => r switch { Right.Wood => "forestry", Right.Fish => "fishery", Right.Game => "hunting", Right.Stone => "quarrying", _ => "mining" };
    static Point? GroundOf(Settlement s, Right r) => r switch
    {
        Right.Wood or Right.Game when s.Lie.WoodCell >= 0 => s.Lie.At[(int)Haunt.Woods],
        Right.Fish when s.Lie.Far[(int)Haunt.Water] < double.MaxValue => s.Lie.At[(int)Haunt.Water],
        Right.Stone => s.Lie.Rock?.At, Right.Ore => s.Lie.Ore?.At, _ => null
    };
    public static bool HasGround(Settlement s, Right r) => GroundOf(s, r) != null;
    public static string RightPrice(Settlement s, Right r) => $"{RightName(r)} rights: {(s.AsksFor(r) == 0 ? "free to all" : $"{s.AsksFor(r):N0} for {RightDays} days")}";

    void SetsRights(Settlement s, double greed, double need)
    {
        int price = greed <= 0.6 && need == 0 ? 0 : (int)Math.Round(s.Market.DaysPay * (0.5 + 1.5 * greed + Math.Clamp(need, 0, 1)));
        foreach (var r in Enum.GetValues<Right>()) SetsRight(s, r, HasGround(s, r) && s.Families.Exists(i => Families[i].Members.Exists(m => Souls[m].Calling == TradesWithRights[(int)r] && !Away(Souls[m]))) ? price : 0);
        s.BuildAsk = price;
    }
    void SetsRight(Settlement s, Right r, int price)
    {
        (s._rightAsks ??= new int[5])[(int)r] = price;
        if (price > 0) PostsRight(s, r);
    }
    public string OrderRight(Settler who, int soul, Right r, int by)
    {
        if (!CanOrder(who, soul)) return "They do not take that from you."; var s = LedBy(who)!;
        if (!HasGround(s, r)) return "There is no such ground here.";
        SetsRight(s, r, (int)Math.Clamp((long)s.AsksFor(r) + by, 0, RightAtMost)); return $"You tell {Souls[soul].Name} what to ask for {RightPrice(s, r)}.";
    }

    bool MayWork(Soul p, Family f, Settlement s, Right r)
    {
        int price = s.AsksFor(r); if (price == 0 || f.Place != s.Id || Families[p.Family].Place != s.Id || s.Leader < 0 || f.Id == Souls[s.Leader].Family || f.HoldsRight(r, Day) || Keeping(s) is >= 0 and var k && Souls[k].Family == f.Id) return true;
        var head = Head(f) ?? p; bool bold = p.Nature.Restless > 0.65;
        long spare = Math.Max(0, f.Coins - (long)Math.Ceiling(Eats(f) * s.Market.Plain * 7));
        if (spare >= price && !(bold && FeelingAbout(head, s.Leader) < 0))
        {
            f.Coins -= price; s.Treasury += price; Moves(head, s.Leader, -0.02);
            f._rightAt = s.Id + 1; (f._rightTo ??= new int[5])[(int)r] = Day + RightDays; SeenBuying(s, p, Keeping(s) is >= 0 and var sells ? sells : s.Leader, RightName(r), price); return true;
        }
        if (!bold && f.Hunger <= 0.15) return false;
        if (Own(p.Seed, Day, 411 + (int)r) < (GuardOf(s.Id) >= 0 ? 0.25 : 0.08))
        {
            long fine = Math.Min(price, spare); f.Coins -= fine; s.Treasury += fine; Moves(head, s.Leader, -0.1);
            Tell("rule", $"{p.Name} was seen taking {r.ToString().ToLowerInvariant()} without leave of {s.Name} and fined {fine:N0}."); SeenCaught(s, p, RightName(r), fine);
        }
        return true;
    }

    bool OwesRight(Settler who, Settlement s, Right r) => s.Leader >= 0 && Enum.IsDefined(r) && s.AsksFor(r) > 0 && LedBy(who) != s
        // Whoever lives there and is not of the trade takes for their own hearth and table, as every household of the village does.
        && !(KinOf(who) is { } f && f.Place == s.Id && (f.HoldsRight(r, Day) || PersonOf(who)!.Calling != TradesWithRights[(int)r]))
        && !who.Papers.Any(x => x.Right == (int)r + 1 && x.RightAt == s.Id + 1 && Day - x.Day is >= 0 and < RightDays);
    public Right? NeedsRight(Settler who, Point at, Right r) => PlaceAt(at, 1500) is { } s && Map.Distance(at, s.Centre) <= 1500 && OwesRight(who, s, r) ? r : null;
    public string WarnRight(Settler who, Point at, Right r)
    {
        if (NeedsRight(who, at, r) == null) return ""; var s = Nearest(at); int by = Keeping(s);
        return $" This is {s.Name}'s ground. Buy {RightName(r)} rights from {Souls[by >= 0 ? by : s.Leader].Name} for {s.AsksFor(r):N0}.";
    }
    public string Poached(Settler who, Point at, Right r, List<int> saw)
    {
        if (saw.Count == 0 || NeedsRight(who, at, r) == null) return ""; var s = Nearest(at);
        Array.Resize(ref who._poachedOn, Places.Count); if (who._poachedOn[s.Id] == Day + 1) return "";
        var seers = saw.FindAll(i => i >= 0 && i < Souls.Count && Souls[i] is { Alive: true, Family: >= 0 } p && Families[p.Family].Place == s.Id && !IsPlayed(i));
        if (seers.Count == 0) return ""; who._poachedOn[s.Id] = Day + 1;
        int victim = seers.FirstOrDefault(i => Souls[i].Calling == Job.Guard, seers[0]);
        return " " + Wronged(CrimeKind.Rule, who, victim, s.AsksFor(r), 0, 0, seers).Say;
    }
    public Settlement? SellsRight(Settler who, int soul, Right r)
    {
        if (soul < 0 || soul >= Souls.Count || Souls[soul] is not { Alive: true, Family: >= 0 } p) return null;
        var s = Places[Families[p.Family].Place]; return (s.Leader == soul || Keeping(s) == soul) && OwesRight(who, s, r) ? s : null;
    }
    public Spell BuyRight(Settler who, int soul, Right r)
    {
        if (SellsRight(who, soul, r) is not { } s) return new(false, "They have no such right to sell you.");
        if (who.Papers.Count >= PapersAtMost) return new(false, "You carry as many papers as you can keep in order.");
        int price = s.AsksFor(r); if (who.Coins < price) return new(false, "You have not enough.");
        int hand = PlayerOf(soul) is { } by ? _settlers.IndexOf(by) : -2 - soul; who.Pay(-price); s.Treasury += price;
        who.TakePaper(new Paper { Id = ++_paperIds, Day = Day, Text = $"The bearer has {RightName(r)} rights in {s.Name} for {RightDays} days. {Souls[soul].Name}", Writer = hand, Hand = hand, Right = (int)r + 1, RightAt = s.Id + 1, Skill = 1 }); who.Touch();
        return new(true, $"You pay {price:N0} for {RightName(r)} rights in {s.Name} for {RightDays} days.");
    }
}
