namespace LivingWorld.Sim;

/// <summary>A played healer: an herb rack of their own, and the sick and hurt seen to by hand.</summary>
public sealed partial class Realm
{
    /// <summary>What a played person's bench at this trade is. A healer's is an herb rack, which villagers keep among their house things and need not build.</summary>
    public static Livelihood BenchOf(Job job) => job == Job.Gardener ? Callings.Of(job)! with { Kit = new[] { (Ware.Spade, 1.0) }, KitDays = 0.3, KitName = "a garden plot" } : job == Job.Priest ? Callings.Of(job)! with { Kit = new[] { (Ware.Plank, 3.0) }, KitDays = 0.5, KitName = "a candle table" } : job == Job.Healer ? Callings.Of(job)! with { Kit = new[] { (Ware.Plank, 3.0) }, KitDays = 0.5, KitName = "an herb rack" } : Callings.Of(job)!;
    public static readonly string[] Remedies = { "A cooling draught", "A warm poultice", "A bitter tea" };
    static readonly string[] Signs = { "burns to the touch and throws off the blanket", "shivers and cannot get warm", "holds their belly and will not eat" };
    readonly HashSet<(int Day, int Soul)> _physicked = new();
    /// <summary>What ails them, as an index into the remedies. It holds for some days.</summary>
    int Ails(int soul) => (soul * 7 + Day / 10) % Remedies.Length;
    public bool HasRack(Settler who) => _benches.Exists(x => x.Keeper == who && x.Job == Job.Healer && x.Gear.Ready);
    /// <summary>What a healer sees in them, or null if there is nothing to treat.</summary>
    public string? Examine(Soul p) => p.Sick ? $"{p.Name} {Signs[Ails(p.Id)]}." : p.Health < 0.6 ? $"{p.Name} is hurt and wants it cleaned and bound." : null;

    /// <summary>A remedy given by hand: the right one and a practised hand cure, and the household pays.</summary>
    public string Physic(Settler who, int soul, int remedy)
    {
        var p = Souls[soul]; if (!HasRack(who) || Examine(p) == null) return "There is nothing you can do for them.";
        if (_physicked.Contains((Day, soul))) return "Give it a day to work.";
        if (!who.Spend(Ware.Herb, 1)) return "You need a bundle of herbs.";
        _physicked.Add((Day, soul)); double skill = who.CraftSkill(Job.Healer); bool right = !p.Sick || remedy == Ails(soul), ill = p.Sick;
        who.Crafts[Job.Healer] = skill + 0.01 * Math.Max(0, 1.4 - skill);
        if (_rng.Chance(Math.Min(0.95, 0.25 + 0.6 * skill) * (right ? 1 : 0.3))) p.Sick = false;
        if (right) p.Health = Math.Min(1, p.Health + 0.15);
        long pay = 0; if (p.Family >= 0) { var f = Families[p.Family]; var m = Places[f.Place].Market; pay = Math.Min(f.Coins, (long)(m.DaysPay * 0.5 + m.Price[(int)Ware.Herb])); f.Coins -= pay; who.Pay(pay); Know(who, p.Family); }
        who.Touch(); return (ill ? p.Sick ? right ? "They are easier, but still ill." : "It does little for them." : "The fever breaks." : "The hurt is clean and bound.") + $" They pay you {pay:N0}.";
    }

    /// <summary>Another player's wound dressed: better than they could bind it themselves, the more so for practice.</summary>
    public string Dress(Settler who, Settler hurt)
    {
        if (!HasRack(who) || hurt.Health <= 0 || hurt.Health >= 100 && !hurt.Bleeds && !hurt.Poisoned && WoundLeft(hurt) <= 0) return "There is nothing to dress.";
        if (!who.Spend(Ware.Herb, 1)) return "You need a bundle of herbs.";
        double skill = who.CraftSkill(Job.Healer); who.Crafts[Job.Healer] = skill + 0.01 * Math.Max(0, 1.4 - skill);
        hurt.Mends((int)(HerbMends + 20 * skill)); Tend(hurt); hurt.Touch(); who.Touch(); return "You dress their wounds.";
    }
}
