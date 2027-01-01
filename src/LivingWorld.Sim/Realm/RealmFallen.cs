namespace LivingWorld.Sim;

/// <summary>What somebody who is played lets fall when they are killed. The whole rule is in <see cref="Realm.Fall"/>; what they keep at home is never touched.</summary>
public enum Falls { Everything, Goods, Nothing }

/// <summary>What was on somebody who was struck down, lying where they fell for whoever comes by.</summary>
public sealed class Spill
{
    public required Settler Of { get; init; } public required Point At { get; init; } public required int Day { get; init; }
    /// <summary>Nobody has a claim against whoever takes it: they fell to trolls, or began the fight themselves.</summary>
    public required bool Free { get; init; }
    /// <summary>Papers lying with it. A heap kept from before has none.</summary>
    internal List<Paper>? Papers;
    public long Coins { get; internal set; } List<Money>? _lots; internal List<Money> Lots => _lots ??= new(); [PerWare] internal readonly int[] Goods = new int[Callings.Wares]; internal int Blocks; internal readonly List<(Arm Arm, float Condition, int Mends)> Arms = new(); List<Mark>? _marks; internal List<Mark> Marks => _marks ??= new(); internal List<Mark?>? ArmMarks; List<int>? _keys; internal List<int> Keys => _keys ??= new();
    /// <summary>What state the clothes are in, or nought if there are none.</summary>
    public float Clothes { get; internal set; } internal int Mends;
    /// <summary>The armour stripped from them, and the blows it will still take.</summary>
    public Armour Armour; public int ArmourLeft, Arrows; public bool Pack;
    /// <summary>Nothing but timber lies there.</summary>
    public bool OnlyLogs => Has(Ware.Log) > 0 && !Pack && Blocks == 0 && Armour == Armour.None && Arrows == 0 && Coins == 0 && Clothes <= 0 && Arms.Count == 0 && Keys.Count == 0 && Papers is not { Count: > 0 } && Goods.Where((_, w) => w != (int)Ware.Log).All(n => n == 0);
    /// <summary>Which wares lie there, a bit for each, for whoever draws them: clothes with what was worn, and in the bits after the wares coins, papers and blocks.</summary>
    public int Wares { get { int all = (Coins > 0 ? 1 << 26 : 0) | (Papers is { Count: > 0 } ? 1 << 27 : 0) | (Blocks > 0 ? 1 << 28 : 0) | (Clothes > 0 ? 1 << (int)Ware.Clothes : 0); for (int i = 0; i < 26; i++) if (i != (int)Ware.Log && Goods[i] > 0) all |= 1 << i; return all; } }
    /// <summary>The same for what is not a ware: a bit for each arm, then keys, arrows and a pack, in two bits which armour, and in twice five bits which of the wares from the lantern on: a third of those is told of as a bundle. shortcut: so is any ware past the 62nd; send more bits when one needs drawing where it lies.</summary>
    public int Things { get { int all = (Keys.Count > 0 ? 1 << 16 : 0) | (Arrows > 0 ? 1 << 17 : 0) | (Pack ? 1 << 18 : 0) | ((int)Armour & 3) << 19; foreach (var a in Arms) all |= 1 << (int)a.Arm; int at = 21; for (int w = (int)Ware.Lantern; w < Goods.Length; w++) if (Goods[w] > 0) { if (at > 26 || w > 62) { all |= 1 << 18; break; } all |= w - 31 << at; at += 5; } return all; } }
    public bool Empty => !Pack && Armour == Armour.None && Arrows == 0 && Coins == 0 && Blocks == 0 && Clothes <= 0 && Arms.Count == 0 && Keys.Count == 0 && Papers is not { Count: > 0 } && Goods.All(n => n == 0);
    public (Arm, int)[] Weapons => Arms.Select(a => (a.Arm, (int)a.Condition)).ToArray();
    public int Has(Ware w) => Goods[(int)w]; public double Weight { get { double sum = Blocks * Labour.Weight[(int)Stuff.Block]; for (int w = 0; w < Goods.Length; w++) sum += Goods[w] * Callings.Weighs[w]; return sum; } }
}

public sealed partial class Settler
{
    internal (Arm, float, int) Lose(Arm arm) { if (Upkeep.Of(arm) is not { } gear) { _arms.Remove(arm); Version++; return (arm, 100, 0); } Widen(); int g = (int)gear; var was = (arm, _condition[g], _mends[g]); _arms.Remove(arm); _condition[g] = 100; _mends[g] = 0; Version++; return was; }
    internal void Gain(Arm arm, float condition, int mends) { Gain(arm); if (Upkeep.Of(arm) is not { } gear) return; Widen(); _condition[(int)gear] = condition; _mends[(int)gear] = mends; }
    internal (float Condition, int Mends) Wears(float condition, int mends) { int c = (int)Gear.Clothes; var was = (_condition[c], _mends[c]); _condition[c] = condition; _mends[c] = mends; Version++; return was; }
    internal void Mends(int by) { if (Health is > 0 and < 100) { Health = Math.Min(100, Health + by); Version++; } }
}

// Players who come to blows with one another. The blows themselves are the server's business; what they cost is settled here.
public sealed partial class Realm
{
    readonly List<Spill> _spills = new(); public IReadOnlyList<Spill> Spills => _spills;
    /// <summary>How many days what was dropped lies there before somebody of the land finds it, and what a bundle of herbs gives back of a wound.</summary>
    const int LiesFor = 2, HerbMends = 20;

    public void Hurt(Settler who, int harm) => who.Wound(harm);

    /// <summary>A settler has been killed, and what the rule says falls to the ground. Their land, beasts at pasture, workshop, stall and horse are not on them and stay theirs.</summary>
    public Spill? Fall(Settler who, Point at, Falls rule, bool free)
    {
        if (!_settlers.Contains(who) || rule == Falls.Nothing) return null; var s = new Spill { Of = who, At = at, Day = Day, Free = free };
        SortPurse(who, at); s.Coins = who.Coins; foreach (var l in who.Unpocket(s.Coins)) Pile(s.Lots, l); for (int w = 0; w < Callings.Wares; w++) if (who.Has((Ware)w) is > 0 and var n && who.Spend((Ware)w, n)) s.Goods[w] = n;
        int blocks = who.Has(Stuff.Block); if (blocks > 0 && who.Spend(Stuff.Block, blocks)) s.Blocks = blocks;
        if (rule == Falls.Everything)
        {
            foreach (int k in who.Keys.ToArray()) if (who.DropKey(k)) s.Keys.Add(k); foreach (var p in who.Papers.ToArray()) if (who.DropPaper(p)) (s.Papers ??= new()).Add(p);
            foreach (var arm in Enum.GetValues<Arm>()) if (arm != Arm.None && who.Owns(arm)) { var mark = who.Unmark(arm); AddArm(s.Arms, s.Marks, ref s.ArmMarks, who.Lose(arm), mark); }
            var pMarks = AlignMarks(who.Packed.Arms, who.Packed.Marks, ref who.Packed.ArmMarks); for (int i = 0; i < who.Packed.Arms.Count; i++) AddArm(s.Arms, s.Marks, ref s.ArmMarks, who.Packed.Arms[i], pMarks[i]);
            foreach (var (a, left) in who.Packed.Suits) _spills.Add(new Spill { Of = who, At = at, Day = Day, Free = free, Armour = a, ArmourLeft = left }); who.Packed.Arms.Clear(); who.Packed.Marks.Clear(); who.Packed.ArmMarks?.Clear(); who.Packed.Suits.Clear();
            (s.Clothes, s.Mends) = who.Wears(0, 0); (s.Armour, s.ArmourLeft) = (who.Armour, who.ArmourLeft); who.Armour = Armour.None; who.ArmourLeft = 0; s.Arrows = who.Arrows; who.Arrows = 0; s.Pack = who.HasPack; who.HasPack = false;
        }
        if (s.Empty) return null; _spills.Add(s); return s;
    }
    /// <summary>Planks and blocks that somebody owns lie on the ground, as when what they were built into has been pulled down.</summary>
    public Spill? LeaveLying(Settler of, Point at, int planks, int blocks, int many = 0, Ware ware = default)
    {
        if (!_settlers.Contains(of) || planks <= 0 && blocks <= 0 && many <= 0) return null; var s = new Spill { Of = of, At = at, Day = Day, Free = false, Blocks = Math.Max(0, blocks) }; s.Goods[(int)Ware.Plank] = Math.Max(0, planks); if (many > 0) s.Goods[(int)ware] += many; _spills.Add(s); return s;
    }
    /// <summary>What lies there, in words.</summary>
    public string WhatLies(Spill s)
    {
        var all = new List<string>(); if (s.Coins > 0) all.Add($"{s.Coins:N0} coins"); foreach (var a in s.Arms) all.Add(Combat.Of(a.Arm).Name); if (s.Clothes > 0) all.Add("clothes"); if (s.Pack) all.Add("a back pack");
        for (int w = 0; w < Callings.Wares; w++) if (s.Goods[w] > 0) all.Add($"{s.Goods[w]} {Named((Ware)w)}"); if (s.Blocks > 0) all.Add(Labour.Count(Stuff.Block, s.Blocks)); return string.Join(", ", all);
    }
    public Spill? SpillAt(Point at, double within) => _spills.Where(s => Map.Distance(s.At, at) < within).OrderBy(s => Map.Distance(s.At, at)).FirstOrDefault();

    /// <summary>Takes what they can carry and have a use for. The rest stays where it is.</summary>
    /// <returns>What it was, in words, and what it was worth.</returns>
    public (string What, long Value) PickUp(Settler who, Spill s)
    {
        if (!_settlers.Contains(who) || !_spills.Contains(s)) return ("", 0); var got = new List<string>(); long value = s.Coins; var price = Nearest(s.At).Market.Price;
        if (s.Coins > 0) { got.Add($"{s.Coins:N0} coins"); who.Pocket(Draw(s.Lots, s.Coins)); s.Coins = 0; }
        if (s.Keys.Count > 0) { got.Add(s.Keys.Count == 1 ? "a key" : $"{s.Keys.Count} keys"); foreach (int k in s.Keys) who.TakeKey(k); s.Keys.Clear(); }
        if (s.Papers is { Count: > 0 } lying && who.Papers.Count < PapersAtMost) { int fit = Math.Min(lying.Count, PapersAtMost - who.Papers.Count); got.Add(fit == 1 ? "a paper" : $"{fit} papers"); foreach (var p in lying.ToArray()) if (who.Papers.Count < PapersAtMost) { who.TakePaper(p); lying.Remove(p); } }
        for (int i = 0; i < s.Arms.Count; i++) { var a = s.Arms[i]; if (Gets(who, a, AlignMarks(s.Arms, s.Marks, ref s.ArmMarks)[i])) { TakeArmAt(s.Arms, s.Marks, ref s.ArmMarks, i--); got.Add(Combat.Of(a.Arm).Name); value += (long)price[(int)Ware.Iron]; } }
        if (s.Pack && !who.HasPack) { who.HasPack = true; s.Pack = false; got.Add("a back pack"); }
        if (s.Arrows > 0) { who.Arrows += s.Arrows; got.Add($"{s.Arrows} arrows"); s.Arrows = 0; }
        if (s.Armour != Armour.None && Gets(who, (s.Armour, s.ArmourLeft))) { got.Add(Named(s.Armour)); value += (long)(3 * price[(int)Ware.Iron]); s.Armour = Armour.None; }
        if (s.Clothes > who.Condition(Gear.Clothes)) { who.Wears(s.Clothes, s.Mends); s.Clothes = 0; got.Add("the clothes"); value += (long)price[(int)Ware.Cloth]; }
        for (int w = 0; w < Callings.Wares; w++) if (s.Goods[w] > 0 && who.Take((Ware)w, s.Goods[w]) is > 0 and var n) { s.Goods[w] -= n; got.Add($"{n} {Named((Ware)w)}"); value += (long)(n * price[w]); }
        if (s.Blocks > 0 && who.Take(Stuff.Block, s.Blocks) is > 0 and var b) { s.Blocks -= b; got.Add(Labour.Count(Stuff.Block, b)); value += (long)(b * price[(int)Ware.Stone]); }
        if (s.Empty) _spills.Remove(s); return (string.Join(", ", got), value);
    }

    /// <summary>Takes one thing from what lies there: some of a ware, a weapon, a suit of armour, or with none of those some of the coins.</summary>
    public (string What, long Value) PickOne(Settler who, Spill s, Ware? w, Arm arm, Armour suit, long count)
    {
        if (!_settlers.Contains(who) || !_spills.Contains(s)) return ("", 0); string got = ""; long value = 0; var price = Nearest(s.At).Market.Price;
        if (w is { } ware) { if (s.Has(ware) > 0 && count > 0 && who.Take(ware, (int)Math.Min(count, s.Has(ware))) is > 0 and var n) { s.Goods[(int)ware] -= n; got = $"{n} {Named(ware)}"; value = (long)(n * price[(int)ware]); } }
        else if (arm != Arm.None) { int i = s.Arms.FindIndex(a => a.Arm == arm); if (i >= 0 && Gets(who, s.Arms[i], AlignMarks(s.Arms, s.Marks, ref s.ArmMarks)[i])) { TakeArmAt(s.Arms, s.Marks, ref s.ArmMarks, i); got = Combat.Of(arm).Name; value = (long)price[(int)Ware.Iron]; } }
        else if (suit != Armour.None) { if (s.Armour == suit && Gets(who, (s.Armour, s.ArmourLeft))) { s.Armour = Armour.None; got = Named(suit); value = (long)(3 * price[(int)Ware.Iron]); } }
        else if (Math.Min(count, s.Coins) is > 0 and var coins) { who.Pocket(Draw(s.Lots, coins)); s.Coins -= coins; got = $"{coins:N0} coins"; value = coins; }
        if (s.Empty) _spills.Remove(s); return (got, value);
    }

    /// <summary>What has lain about for days is found by whoever near by is worst off, and it is theirs. Call it when the day turns.</summary>
    public void FindSpills()
    {
        foreach (var s in _spills.Where(s => Day - s.Day >= LiesFor).ToList())
        {
            var place = Nearest(s.At); var f = place.Families.Select(i => Families[i]).Where(f => !f.Gone).OrderBy(f => f.Coins).FirstOrDefault(); _spills.Remove(s);
            if (f == null) { place.Treasury += s.Coins; continue; }
            f.Coins += s.Coins; for (int w = 0; w < Callings.Wares; w++) f.Stock[w] += s.Goods[w]; f.Stock[(int)Ware.Stone] += s.Blocks; if (s.Pack) f.Stock[(int)Ware.Leather] += Bags.Leather(Slings.Pack); f.Stock[(int)Ware.Iron] += s.Arms.Count; if (s.Clothes > Upkeep.Rags) f.Stock[(int)Ware.Cloth]++;
        }
    }

    /// <summary>One player has robbed or killed another. Those who saw it know as much, and tell as readily, as if it had been one of their own.</summary>
    public Deed Wronged(CrimeKind kind, Settler who, Settler harmed, Point at, long value, List<int> saw, bool harmedWoke = false, bool unaware = false)
    {
        // Robbed or struck down they were there. Otherwise they saw it only if the land was told that day that they stood within sight of it, at the short reach of a night.
        bool there = !unaware && (harmedWoke || harmed.LiesAt == null && kind is CrimeKind.Robbery or CrimeKind.Killing or CrimeKind.Blows || !harmed.Lodges && harmed.Stood is { } stood && harmed.StoodOn == Day && Map.Distance(stood, at) <= Justice.SeesByNight);
        int place = Nearest(at).Id, guards = 0; var c = new Wrong { Kind = kind, By = who, Victim = -1, Family = -1, Harmed = harmed, HarmedSaw = there, HarmedSawFace = there && !who.Hooded, Day = Day, Place = place, Look = who.Look, Value = value, Witnesses = saw };
        var framed = TakenFor(who); bool anyFooled = false;
        foreach (int id in saw)
        {
            var p = Souls[id];
            if (framed != null && framed.Family != p.Family) anyFooled = true;
            else if (PutsANameTo(who, p)) c.Knew.Add(id);
            if (p.Calling == Job.Guard) { guards++; c.Told.Add(place); if (c.Knew.Contains(id)) c.Named.Add(place); }
        }
        if (framed != null && anyFooled)
        {
            c.FramedSoulPlusOne = framed.Id + 1;
            foreach (int id in saw) if (Souls[id].Family != framed.Family) Moves(Souls[id], framed.Id, -0.25);
        }
        // A killing takes the place of the blows it began with, for everybody who saw both. Whoever saw only the blows, or has heard of them, still knows of those.
        if (kind == CrimeKind.Killing) _wrongs.RemoveAll(o => o.Kind == CrimeKind.Blows && o.By == who && o.Harmed == harmed && Day - o.Day <= 1 && !o.Settled && !o.Forgiven && o.Complained.Count == 0 && (there && !who.Hooded || !o.HarmedSawFace) && o.Witnesses.All(saw.Contains));
        _wrongs.Add(c); HeldAgainst(c); Catches(who, saw, kind); who.Touch(); return new(true, saw.Count == 0 ? "Nobody of the land saw." : guards > 0 ? "A guard saw you." : saw.Count == 1 ? "Somebody saw you." : $"{saw.Count} people saw you.", kind == CrimeKind.BreakingIn ? 0 : value, 0, saw.Count, guards);
    }

    /// <summary>Binds a wound with a bundle of herbs. False if there is no wound or no herbs.</summary>
    public bool Bind(Settler who) { if (!_settlers.Contains(who) || who.Health <= 0 || who.Health >= 100 && !who.Bleeds && !who.Poisoned && WoundLeft(who) <= 0 || !who.Spend(Ware.Herb, 1)) return false; who.Mends(HerbMends); Tend(who); return true; }
}
