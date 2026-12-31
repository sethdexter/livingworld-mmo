namespace LivingWorld.Sim;

/// <summary>A played market gardener: a plot of their own, dug, planted, watered, weeded and picked by hand. It grows as any household's garden does.</summary>
public sealed partial class Realm
{
    /// <summary>The next thing the plot wants, for one spell of their day.</summary>
    Spell Gardens(Settler who, Bench x, double left)
    {
        var g = x.Plot!; var m = Places[x.Place].Market; double skill = who.CraftSkill(Job.Gardener), part = Math.Min(ASpell, left), hand = part * skill * Able(who, Ware.Spade);
        string say; bool picks = g.Ripe >= 1 && who.RoomFor(Ware.Greens) > 0, unplanted = Season <= 1 && g.Sown < g.Size - 1;
        if (picks) { int n = who.Take(Ware.Greens, (int)Math.Min(g.Ripe, Math.Max(1, hand * PicksADay))); g.Ripe -= n; m.MadeToday[(int)Ware.Greens] += n; say = $"You pick {n} greens."; }
        else if (unplanted && g.Size >= 1 && who.Has(Ware.Greens) > 0)
        {
            double sets = Math.Min(Math.Min(g.Size - g.Sown, hand * SetsADay), EachPlants); if (!who.Spend(Ware.Greens, 1)) return new(false, "You have no greens to plant.");
            g.Grown *= g.Sown / (g.Sown + sets); g.Sown += sets; say = $"You plant. {g.Sown:0} of {g.Size:0} square metres are set.";
        }
        else if (g.Sown >= 1 && Season != 3 && (g.Watered < Day || Day - g.Worked > 6)) { g.Watered = Day; say = "You water the beds and pull the weeds."; }
        else if (g.Size < Garden.Most && Season != 3)
        {
            double dug = Math.Min(Garden.Most - g.Size, hand * DigsADay); g.Heart = (g.Heart * g.Size + 0.8 * dug) / (g.Size + dug); g.Size += dug;
            say = $"You dig. The plot is {g.Size:0} square metres.{(unplanted ? " Bring greens to plant it with, saved or bought." : "")}";
        }
        else return new(false, "There is nothing to do on it just now.");
        g.Worked = Day; x.Gear.Worn += part / GearLasts; x.Gear.UsedOn = Day; who.Crafts[Job.Gardener] = skill + 0.0035 * part * Math.Max(0, 1.4 - skill); who.Touch(); return new(true, say);
    }
}
