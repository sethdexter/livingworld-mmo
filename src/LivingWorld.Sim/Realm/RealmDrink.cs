namespace LivingWorld.Sim;

public sealed partial class Soul
{
    /// <summary>How far they have come to need drink, 0 to 1. The same for the played as for anybody.</summary>
    public float Habit;
    /// <summary>The day they last had a mug, and how many mugs that day.</summary>
    public int DrankOn = -1, Mugs;
    /// <summary>Put out of doors over their drinking: they sleep rough until they have left it alone for a time.</summary>
    public bool Rough;
}

// Drink as a habit: it takes hold of some by their nature and their troubles, costs them coin, work and in the end their bed. All numbers are Claude's.
public sealed partial class Realm
{
    public const float Drunkard = 0.6f, Hooked = 0.3f;

    /// <summary>A mug of ale, by anybody grown. The easily led, and whoever has troubles, are the ones it takes hold of.</summary>
    internal void Swallows(Soul p, int mugs)
    {
        if (p.Years(Day) < World.OfAge) return; var f = Families[p.Family]; var n = p.Nature;
        if (p.DrankOn != Day) { p.DrankOn = Day; p.Mugs = 0; }
        p.Mugs += mugs;
        double weak = (1 - n.Careful + 1 - n.Steady + n.Sociable) / 3 + (f.Hunger > 0.05 || f.Cold > 0.2 || !Roofed(f) ? 0.15 : 0) + (p.Habit >= Hooked ? 0.1 : 0);
        p.Habit = (float)Math.Min(1, p.Habit + mugs * Math.Max(0, weak - 0.5) * 0.07);
    }
    /// <summary>Mugs enough today, or habit enough, that it shows in how they walk. After midnight it still counts.</summary>
    public bool Tipsy(Soul p, int hour) => (p.DrankOn == Day || p.DrankOn == Day - 1 && hour < 5) && (p.Mugs >= 3 || p.Habit >= Hooked && (hour >= 18 || hour < 5));

    /// <summary>Each night: who drank, who went dry. A household that paid for cheer drank it, the sociable and the hooked first.</summary>
    void Drinking()
    {
        foreach (var p in Souls)
        {
            if (!p.Alive || p.Clan >= 0 || p.Family < 0) continue; var f = Families[p.Family];
            if (_settlers.Exists(s => s.Soul == p.Id)) { if (p.DrankOn < Day - 3) p.Habit = Math.Max(0, p.Habit - 0.003f); continue; }
            if (!p.Rough && !Away(p) && f.CheeredOn > 0 && f.CheeredOn >= Day - 3 && p.Years(Day) >= World.OfAge && Own(p.Seed, Day, 161) < 0.3 + 0.5 * p.Nature.Sociable + p.Habit) Swallows(p, 1 + (int)(p.Habit * 4));
            else if (p.DrankOn < Day - 3) p.Habit = Math.Max(0, p.Habit - 0.003f);
        }
    }
    /// <summary>
    /// Monthly, for each: a drunkard whose household is going short is put out of doors, or, living alone with nothing, drinks the house away.
    /// Whoever has left the drink alone long enough is taken in again.
    /// </summary>
    void DrinkTells(Soul p, Family f, Settlement s)
    {
        if (p.Rough) { if (p.Habit < Hooked) { p.Rough = false; Tell("drink", $"{p.Name} of {s.Name} has left the drink alone, and has a bed again."); } return; }
        if (p.Habit < Drunkard || p.Years(Day) < World.OfAge || _settlers.Exists(x => x.Soul == p.Id)) return;
        if (f.Hunger < 0.05 && f.Coins >= 150 * f.Members.Count || !_rng.Chance(0.6)) return;
        p.Rough = true;
        if (f.Members.Count > 1) { Tell("drink", $"{p.Name} is put out of doors over their drinking, in {s.Name}."); return; }
        if (f.Home is { Complete: true } h) { long got = Math.Min(s.Treasury, 100); s.Treasury -= got; f.Coins += got; h.Worn = f.Worn; f.Worn = 0; h.Household = -1; s.Vacant.Add(h); f.Home = null; }
        Tell("drink", $"{p.Name} of {s.Name} has drunk the roof from over their head.");
    }
}
