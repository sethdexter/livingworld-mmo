namespace LivingWorld.Sim;

/// <summary>
/// Putting a child out. A household that holds no ground, has a short pot and goes hungry as those do who think of leaving has one more way
/// out before it walks away: one of its children goes to live with a household of its village that farms, has grain beyond what it keeps
/// till harvest for itself and one more, and has a place to sleep free. Kin first, then whoever has most lying. The eldest goes first,
/// who is soonest a pair of hands. One an evening, for as long as the pot stays short: the need itself says how many go.
/// The child is of that household from then on, eats from its pot, and when grown works its ground.
/// While a neighbour would still take one of theirs in, a hungry household does not walk away from the village.
/// When there are no children left to send and it is no better, the grown go into service together where there is room for all of them,
/// and with them what they had; the house or tent they leave stands for whoever wants it. There is no number of its own in it.
/// </summary>
public sealed partial class Realm
{
    /// <summary>People who have gone to live with another household since the land began because their own could not feed them, and households that ended that way.</summary>
    public int PutOut, TakenIn;

    /// <summary>The household that would take so many more in today, who eat so much, or null.</summary>
    Family? WouldTakeIn(Family f, Settlement s, double eats, int n)
    {
        Family? to = null; double most = 0; bool near = false;
        foreach (int i in s.Families)
        {
            var g = Families[i]; if (g.Gone || g == f || g.Fields.Count == 0 || Adults(g) == 0 || !Roofed(g)) continue;
            if (g.Home!.Design.Beds * 2 - g.Members.Count - Families.Count(o => !o.Gone && o.LodgesWith == g.Id && !Roofed(o)) * 2 < n) continue;
            double spare = g.Stock[(int)Ware.Grain] - Keep(g, Ware.Grain, Eats(g) + eats, true); if (spare < 1) continue;
            bool kin = Kin(f, g); if (to == null || kin && !near || kin == near && spare > most) { to = g; most = spare; near = kin; }
        }
        return to;
    }

    /// <summary>Who of a household without ground would go next, the eldest child (or -1 when the grown would all go together), and the household that would take them in today, or null.</summary>
    Family? Place(Family f, Settlement s, out int child)
    {
        child = -1; if (f.Fields.Count > 0 || f.Trip != null || f.Members.Count == 0) return null;
        foreach (int i in f.Members) if (!Souls[i].Grown(Day) && (child < 0 || Souls[i].BornDay < Souls[child].BornDay)) child = i;
        return child >= 0 ? WouldTakeIn(f, s, Souls[child].Years(Day) < 3 ? 0.3 : 0.65, 1) : WouldTakeIn(f, s, Eats(f), f.Members.Count);
    }

    /// <summary>Nobody walks away into the unknown while a neighbour would still take one of theirs in.</summary>
    bool StaysForService(Family f, Settlement s) => Place(f, s, out _) != null;

    /// <summary>The pot is short this evening. True if the household is no more: its last have gone into service.</summary>
    bool IntoService(Family f, Settlement s)
    {
        if (!(f.Hunger + 0.3 * f.Short > 0.22) || Place(f, s, out int eldest) is not { } to) return false;
        if (eldest >= 0)
        {
            var child = Souls[eldest];
            f.Members.Remove(eldest); to.Members.Add(eldest); child.Family = to.Id; child.Service = to.Id; child.ServiceFrom = f.Id; child.ServiceDay = Day; PutOut++;
            Tell("service", $"The {NameOf(f)} family of {s.Name} cannot feed their own: {child.Name}, {child.Years(Day)}, goes to live with the {NameOf(to)} family.");
            return false;
        }
        string was = NameOf(f); int n = f.Members.Count;
        foreach (int i in f.Members) { var p = Souls[i]; p.Family = to.Id; p.Service = to.Id; p.ServiceFrom = f.Id; p.ServiceDay = Day; to.Members.Add(i); }
        f.Members.Clear(); Hand(f, to); PutOut += n; TakenIn++; Orphans(f);
        Tell("service", $"The {was} family of {s.Name}, with nothing left, go into service with the {NameOf(to)} family: {n} more at their table, and more hands on their ground.");
        return true;
    }
}
