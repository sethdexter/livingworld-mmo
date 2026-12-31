namespace LivingWorld.Sim;

/// <summary>
/// Planks without a saw pit. With an axe and wedges anybody can split boards out of a log. Half of it goes to waste, so a sawyer gets twice as many,
/// and it takes strength out of the day like other work. It is for whoever has more time than coin, or lives where nobody saws.
/// </summary>
public sealed partial class Realm
{
    /// <summary>How many logs somebody can split in a whole day.</summary>
    public const int CleavesADay = 12;

    /// <summary>Why they cannot split a log now, or null.</summary>
    public string? WhyNotCleave(Settler who) => who.Has(Ware.Log) < 1 ? "You have no log to split." : who.DayLeft(Day) < 0.9 / CleavesADay ? "You have done a day's work. Your back will have no more of it until you have slept." : null;

    /// <summary>Splits one log into one plank.</summary>
    public Spell Cleave(Settler who)
    {
        if (!_settlers.Contains(who)) return new(false, ""); if (WhyNotCleave(who) is { } no) return new(false, no);
        if (!who.Spend(Ware.Log, 1)) return new(false, "You have no log to split."); Strength(who, 1.0 / CleavesADay, Ware.Axe); who.Take(Ware.Plank, 1); return new(true, "");
    }
}
