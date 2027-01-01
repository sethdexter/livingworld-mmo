namespace LivingWorld.Sim;

/// <summary>What a settler has that wears. The first six are in the order of <see cref="Arm"/>, without its None; the bows and the dagger come after the clothes so that kept lands keep their slots.</summary>
public enum Gear { Spear, SwordAndShield, Maul, Axe, Pick, Hammer, Clothes, Bow, Longbow, Dagger }

/// <summary>The numbers behind wear and mending.</summary>
public static class Upkeep
{
    // ---- townsfolk ----

    /// <summary>Days of work in a new tool. Each mending gives back this share of what the last one did, and below so many days nobody bothers.</summary>
    public const int ToolLasts = 45, LeastWorthMending = 3;
    public const double MendKeeps = 0.5;
    public static int LastsAfter(int mends) => (int)(ToolLasts * Math.Pow(MendKeeps, mends));
    /// <summary>Tools a smith can mend in a day if they make nothing else.</summary>
    public const int MendsADay = 8;
    /// <summary>What a day takes from someone's clothes, out of a hundred, and what working outdoors adds. Winter is harder on them.</summary>
    public const float ClothesDay = 0.6f, ClothesOutdoors = 0.5f, ClothesWinter = 1.25f;
    /// <summary>Clothes this far gone want mending, and at this they are rags that keep no cold out.</summary>
    public const float WantsMending = 30, Rags = 15;
    /// <summary>How often clothes can be patched at home, and by someone who knows the work.</summary>
    public const int HomePatches = 2, SkilledPatches = 4;
    public static float PatchedAtHome(int patches) => 80 - 20 * patches;
    public static float PatchedWell(int patches) => 95 - 12 * patches;
    /// <summary>How much likelier rags make an illness, in winter and in spring or autumn.</summary>
    public const double RagsInWinter = 2, RagsInTheWet = 1.3;

    // ---- settlers ----

    public const int Kinds = 10;
    public static readonly string[] Names = { "spear", "sword and shield", "maul", "axe", "pick", "hammer", "clothes", "bow", "longbow", "dagger" };
    /// <summary>What one blow or stroke takes from each, out of a hundred. For clothes, what a day does.</summary>
    public static readonly float[] PerStroke = { 0.35f, 0.3f, 0.25f, 0.25f, 0.3f, 0.2f, 0.8f, 0.3f, 0.3f, 0.2f };
    /// <summary>Things work as well as new until they are this worn. From there they get worse, down to this share at nought. They never stop working.</summary>
    public const float Dull = 30, Worst = 0.6f;
    /// <summary>What someone can do for their own things with a stone and a strip of leather, anywhere.</summary>
    public const float ByHand = 45;
    /// <summary>Each proper mending leaves a thing this much short of what it was, unless it is done by someone of this level in Making.</summary>
    public const float MendingLoses = 0.85f;
    public const int MasterLevel = 3;
    public static Gear? Of(Arm arm) => arm switch { Arm.None => null, Arm.Bow => Gear.Bow, Arm.Longbow => Gear.Longbow, Arm.Dagger => Gear.Dagger, _ => (Gear)((int)arm - 1) };
    public static Arm ArmOf(Gear g) => g switch { Gear.Clothes => Arm.None, Gear.Bow => Arm.Bow, Gear.Longbow => Arm.Longbow, Gear.Dagger => Arm.Dagger, _ => (Arm)((int)g + 1) };
}

/// <summary>What a settler's things are like when it is written down.</summary>
public sealed record GearRecord(float[] Condition, int[] Mends);

public sealed partial class Settler
{
    float[] _condition = Enumerable.Repeat(100f, Upkeep.Kinds).ToArray();
    int[] _mends = new int[Upkeep.Kinds];

    internal void Widen()
    {
        int was = _condition.Length; if (was < Upkeep.Kinds) { Array.Resize(ref _condition, Upkeep.Kinds); Array.Fill(_condition, 100f, was, Upkeep.Kinds - was); }
        if (_mends.Length < Upkeep.Kinds) Array.Resize(ref _mends, Upkeep.Kinds);
        if (_marks != null && _marks.Length < Upkeep.Kinds) Array.Resize(ref _marks, Upkeep.Kinds);
    }

    /// <summary>From 100 for new down to nought.</summary>
    public float Condition(Gear g) => (int)g < _condition.Length ? _condition[(int)g] : 100;
    /// <summary>The best it can be brought back to now.</summary>
    public float Best(Gear g) => 100 * MathF.Pow(Upkeep.MendingLoses, (int)g < _mends.Length ? _mends[(int)g] : 0);
    /// <summary>How well it does its work: 1, or less once it is dull. The pace of a stroke and the weight of a blow both follow it.</summary>
    public float Keenness(Gear g) => Condition(g) >= Upkeep.Dull ? 1 : Upkeep.Worst + (1 - Upkeep.Worst) * Condition(g) / Upkeep.Dull;
    public bool InRags => Condition(Gear.Clothes) < Upkeep.Rags;

    /// <summary>Called for each stroke of a tool at work. Blows in a fight are counted by the fight.</summary>
    /// <returns>True when this stroke is the one that dulled it, so the person can be told.</returns>
    public bool Stroke(Gear g) => Wear(g, Upkeep.PerStroke[(int)g]);

    /// <summary>Under an unusually heavy blow or hard parry, a concealed internal weakness (Flaw >= 0.35) can suddenly chip or crack, whereas a visibly crooked (Bend) but well-tempered piece holds firm.</summary>
    public bool StressChip(Gear g)
    {
        Widen();
        if (g == Gear.Clothes || MarkOf(Upkeep.ArmOf(g)) is not { Flaw: >= 0.35f } mark || _condition[(int)g] <= 5f) return false;
        float drop = 16f + 24f * mark.Flaw;
        _condition[(int)g] = Math.Max(0, _condition[(int)g] - drop);
        Version++;
        return true;
    }

    internal bool Wear(Gear g, float by)
    {
        Widen(); float before = _condition[(int)g]; if (g != Gear.Clothes && MarkOf(Upkeep.ArmOf(g)) is { } mark) by *= 1 + Realm.FaultWears * mark.Flaw;
        _condition[(int)g] = Math.Max(0, before - Math.Max(0, by));
        return before >= Upkeep.Dull && _condition[(int)g] < Upkeep.Dull;
    }

    /// <summary>Makes do: an edge put on with a stone, a tear drawn together. It costs nothing and is never as good as mending. False if it is better than that already.</summary>
    public bool PatchUp(Gear g)
    {
        Widen(); float to = Math.Min(Upkeep.ByHand, Best(g));
        if (Condition(g) >= to) return false;
        _condition[(int)g] = to; Version++;
        return true;
    }

    /// <summary>Whether a proper mending would make it better than it is.</summary>
    internal bool WantsMending(Gear g, bool master) => Condition(g) < Best(g) * (master ? 1 : Upkeep.MendingLoses) - 1;

    internal void Mend(Gear g, bool master)
    {
        Widen(); if (!master) _mends[(int)g]++;
        _condition[(int)g] = Best(g); Version++;
    }

    /// <summary>Puts a new one in the place of an old one: a tool from the pack, or a bolt of cloth for clothes. False without one.</summary>
    public bool Renew(Gear g)
    {
        Widen(); if (!Spend(g == Gear.Clothes ? Stuff.Cloth : Stuff.Tool, 1)) return false;
        _condition[(int)g] = 100; _mends[(int)g] = 0;
        return true;
    }

    public GearRecord RecordGear() => new(_condition.ToArray(), _mends.ToArray());
    /// <summary>Reads things back. The record may be old or damaged, so nothing in it is taken on trust.</summary>
    public void Restore(GearRecord? kept)
    {
        if (kept == null) return; Widen();
        for (int i = 0; i < Upkeep.Kinds; i++)
        {
            _mends[i] = Math.Clamp(i < (kept.Mends?.Length ?? 0) ? kept.Mends![i] : 0, 0, 100);
            float c = i < (kept.Condition?.Length ?? 0) ? kept.Condition![i] : 100;
            _condition[i] = float.IsFinite(c) ? Math.Clamp(c, 0, Best((Gear)i)) : 100;
        }
        Version++;
    }
}

/// <summary>
/// Things wear out, and people decide for themselves whether to mend, replace or do without. A smith with ore on the
/// anvil charges for mending what the lost work was worth. One whose forge is cold asks only for the hour. So a town
/// that trolls press on, where ore is short and tools are dear, lives more by mending than one left in peace.
/// </summary>
public sealed partial class World
{
    /// <summary>Tools and clothes mended since the world began, and those replaced with new ones.</summary>
    public int ToolsMended { get; private set; }
    public int ToolsRenewed { get; private set; }
    public int ClothesMended { get; private set; }
    public int ClothesRenewed { get; private set; }

    static bool UsesTool(Person p) => p.Job is Job.Farmer or Job.Woodcutter or Job.Miner or Job.Builder;

    int MendsToday(Person smith) => smith.MendDay == Day ? smith.Mends : 0;
    /// <summary>The share of the day a smith has left for the anvil after what they mended.</summary>
    double AnvilTime(Person p) => p.Job == Job.Smith ? 1 - Math.Min(1, MendsToday(p) / (double)Upkeep.MendsADay) : 1;

    bool TakesMending(Person p) => p.Alive && p.Side == Side.Town && p.Job == Job.Smith && !p.Sick && p.JailDays == 0 && MendsToday(p) < Upkeep.MendsADay;

    /// <summary>What a smith asks for mending one tool: an hour of their time, or the work it keeps them from, whichever is more.</summary>
    public int MendingFee(Person smith)
    {
        double hour = HourWorth(Households[smith.Household]);
        if (smith.Inputs > 0 && smith.Stock < StockLimit(Job.Smith))
            hour = Math.Max(hour, (smith.Price - AveragePrice[(int)Good.Ore]) * SmithYield / Upkeep.MendsADay);
        return Math.Max(5, (int)hour);
    }

    void Mended(Person smith, long fee)
    {
        if (smith.MendDay != Day) { smith.MendDay = Day; smith.Mends = 0; }
        smith.Mends++; ToolsMended++;
        PayWithTax(smith, fee);
    }

    /// <summary>In the morning, someone whose tool is worn out has it mended or buys another, whichever costs less for each day of use. The poor do whichever they can.</summary>
    void KeepTool(Person p, Household purse)
    {
        if (p.ToolDays > 0 || !UsesTool(p)) return;
        double fresh = AveragePrice[(int)Good.Tool];
        bool canBuy = purse.Coins > 2 * fresh;
        int back = Upkeep.LastsAfter(p.ToolMends + 1);
        var stalls = _stalls[(int)Good.Tool];
        if (back >= Upkeep.LeastWorthMending && stalls.Count > 0)
        {
            Person? smith = null; int fee = 0;
            for (int i = 0; i < 4; i++)
            {
                var s = stalls[_rng.Next(stalls.Count)];
                if (!TakesMending(s) || FeelingAbout(s, p.Id) <= -40) continue;
                int asks = MendingFee(s);
                if (smith == null || asks < fee) { smith = s; fee = asks; }
            }
            if (smith != null && purse.Coins > 2 * fee && (!canBuy || fee / (double)back < fresh / Upkeep.ToolLasts))
            {
                purse.Coins -= fee; Mended(smith, fee);
                p.ToolMends++; p.ToolDays = back;
                Note(p, $"has {smith.Name} mend their tool for {fee}");
                return;
            }
        }
        if (!canBuy || Buy(p, purse, Good.Tool, 1) != 1) return;
        NewTool(p);
        Note(p, "buys a new tool");
    }

    void NewTool(Person p) { ToolsRenewed++; p.ToolDays = Upkeep.ToolLasts; p.ToolMends = 0; }

    // ---- clothes ----

    /// <summary>Somebody at home with time to sew: a grown person whom the day left without work.</summary>
    bool HandsAtHome(Household h)
    {
        foreach (int id in h.Members) if (People[id] is { Sick: false, JailDays: 0, TripDays: 0, HoursWorked: 0 } p && p.IsAdult(Day)) return true;
        return false;
    }

    /// <summary>Whose clothes in a household need more than it can do for them itself.</summary>
    bool WantsSeamster(Person m, bool hands) => m.Clothes < Upkeep.WantsMending && m.Patches < Upkeep.SkilledPatches && (!hands || m.Patches >= Upkeep.HomePatches);

    int GarmentsToMend(Household h)
    {
        int n = 0; bool? hands = null;
        foreach (int id in h.Members) if (People[id].Clothes < Upkeep.WantsMending && WantsSeamster(People[id], hands ??= HandsAtHome(h))) n++;
        return n;
    }

    /// <summary>A day's wear, and what a household does about the worst of it in the evening. New cloth goes to whoever has been patched enough; the rest is needlework.</summary>
    void KeepClothes(Household h)
    {
        Person? worst = null;
        foreach (int id in h.Members)
        {
            var p = People[id];
            p.Clothes = Math.Max(0, p.Clothes - (Upkeep.ClothesDay + (UsesTool(p) && p.HoursWorked > 0 || p.Job == Job.Guard || p.TripDays > 0 ? Upkeep.ClothesOutdoors : 0)) * (Season == 3 ? Upkeep.ClothesWinter : 1));
            if (worst == null || p.Clothes < worst.Clothes) worst = p;
        }
        if (worst == null || worst.Clothes >= Upkeep.WantsMending) return;
        bool sews = worst.Patches < Upkeep.HomePatches && HandsAtHome(h);
        // Those with cloth to spare for everyone do not go about in patches.
        if (h.Cloth > 0 && (!sews || h.Cloth > h.Members.Count))
        {
            h.Cloth--; worst.Clothes = 100; worst.Patches = 0; ClothesRenewed++;
        }
        else if (sews)
        {
            worst.Clothes = Upkeep.PatchedAtHome(++worst.Patches); ClothesMended++;
        }
    }

    /// <summary>Somebody who knows the work goes through a household's clothes.</summary>
    void Sew(Household h, int garments)
    {
        bool hands = HandsAtHome(h);
        foreach (int id in h.Members)
        {
            if (garments <= 0) return;
            var m = People[id];
            if (!WantsSeamster(m, hands)) continue;
            m.Clothes = Upkeep.PatchedWell(++m.Patches); garments--; ClothesMended++;
        }
    }

    /// <summary>How much likelier someone is to fall ill for want of whole clothes.</summary>
    double ColdInRags(Person p) => p.Clothes >= Upkeep.Rags || Season == 1 ? 1 : Season == 3 ? Upkeep.RagsInWinter : Upkeep.RagsInTheWet;

    /// <summary>Whether anybody in a household goes in rags, with no cloth put by.</summary>
    bool NeedsCloth(Household h)
    {
        if (h.Cloth > 0) return false;
        foreach (int id in h.Members) if (People[id].Clothes < Upkeep.Rags) return true;
        return false;
    }

    // ---- settlers ----

    bool Masters(Settler who) => who.Career.WorksAt(Profession.Making, Day) >= Upkeep.MasterLevel;

    /// <summary>A settler's clothes wear with the days like anyone's.</summary>
    void WearSettlers() { foreach (var s in _settlers) s.Stroke(Gear.Clothes); }

    /// <summary>Has one of the town's smiths mend a tool or weapon, at the smith's house or wherever they are.</summary>
    /// <returns>Whether it was done, the coins paid, and what they say.</returns>
    public (bool Done, int Paid, string Say) HaveMended(Settler who, int smith, Gear g, Point at, double hourPart = 1)
    {
        if (!_settlers.Contains(who) || smith < 0 || smith >= People.Count || g == Gear.Clothes || People[smith] is not { Job: Job.Smith, Alive: true } s) return (false, 0, "They do not do that work.");
        if (Map.Distance(at, PositionOf(s, hourPart)) > HireBoard.Near && Map.Distance(at, HomeOf(s)) > HireBoard.Near) return (false, 0, "They are too far away.");
        if (Shuns(smith, who)) return (false, 0, "They will have nothing to do with you.");
        if (!TakesMending(s)) return (false, 0, "They can take no more mending today.");
        if (!who.WantsMending(g, false)) return (false, 0, $"Your {Upkeep.Names[(int)g]} would be no better for it.");
        int fee = MendingFee(s);
        if (who.Coins < fee) return (false, 0, $"They want {fee} coins for it.");
        who.Pay(-fee); Mended(s, fee); who.Mend(g, false); Dealt(who, s.Household);
        return (true, fee, $"Your {Upkeep.Names[(int)g]} is mended.");
    }

    /// <summary>Mends a tool or weapon at a forge the settler owns or has paid for, with a lump of ore.</summary>
    public (bool Done, string Say) MendAtForge(Settler who, Gear g, Point at)
    {
        if (!_settlers.Contains(who) || g == Gear.Clothes) return (false, "That is not work for a forge.");
        if (!_premises.Any(r => r.Fitting == Fitting.Forge && Map.Distance(r.At, at) <= HireBoard.Near && MayUse(who, r))) return (false, "That takes a smithy.");
        bool master = Masters(who);
        if (!who.WantsMending(g, master)) return (false, $"Your {Upkeep.Names[(int)g]} would be no better for it.");
        if (!who.Spend(Stuff.Ore, 1)) return (false, "You need a lump of ore.");
        who.Mend(g, master); ToolsMended++;
        return (true, master ? $"Your {Upkeep.Names[(int)g]} is as good as it was." : $"Your {Upkeep.Names[(int)g]} is mended.");
    }
}
