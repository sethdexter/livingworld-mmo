namespace LivingWorld.Sim;

// Eating when one likes, and a meal shared. What is eaten comes out of a real pack or a real larder, for players and villagers alike.
public sealed partial class Settler
{
    /// <summary>How often they have eaten, and what it was the last time: whoever shows them watches it.</summary>
    public int Mouthfuls { get; private set; } public Ware Mouthful { get; private set; }
    /// <summary>The day a household last had them at its meal, counted from one.</summary>
    internal int GuestOn;
    internal void Eats(Ware w) { Fed = Math.Min(Realm.FullAt, Math.Max(0, Fed) + Callings.Feeds[(int)w]); if (Fed >= 0.99) DaysHungry = 0; Mouthful = w; Mouthfuls++; Touch(); }
}

public sealed partial class Soul { /// <summary>The day they last shared a meal with somebody not of their household, given or taken, counted from one.</summary>
    internal int SharedOn; }

public sealed partial class Realm
{
    /// <summary>Days of food a body holds. What is eaten past it does no good.</summary>
    public const double FullAt = 3;
    public static bool Eatable(Ware w) => Callings.Food(w) && w != Ware.Flour;

    /// <summary>They eat one of something they carry, hungry or not. Returns words for them.</summary>
    public string Eat(Settler who, Ware w)
    {
        if (!Eatable(w)) return "That is nothing to eat as it is."; bool full = who.Fed > FullAt - 0.05; if (!who.Spend(w, 1)) return "You have none left.";
        who.Eats(w); return full ? "You eat, though you are full. It does you no more good." : who.Fed > FullAt - 0.05 ? "You eat. You are full." : "You eat.";
    }

    /// <summary>One of something to everybody who sits round a fire, whoever has the food first, for as long as it goes round. A villager's share spares their household as much, and nobody of the land takes more than one a day.</summary>
    public (string Say, List<Settler> Players, List<int> Folk) ShareMeal(Settler host, Ware w, IEnumerable<Settler> players, IEnumerable<int> folk)
    {
        var ate = new List<Settler>(); var fed = new List<int>(); if (!Eatable(w)) return ("That is nothing to eat as it is.", ate, fed);
        var guests = players.Where(p => p != host).ToList(); var land = folk.Where(i => Souls[i] is { Alive: true, Clan: < 0, Family: >= 0 } p && p.SharedOn != Day + 1 && !Shuns(Families[p.Family], host)).ToList();
        if (guests.Count + land.Count == 0) return ("Nobody sits here who would share it with you.", ate, fed); if (host.Has(w) < 2) return ("There is not enough of it to go round.", ate, fed);
        host.Spend(w, 1); host.Eats(w); var me = PersonOf(host);
        foreach (var g in guests) { if (!host.Spend(w, 1)) break; g.Eats(w); ate.Add(g); if (me != null && PersonOf(g) is { } other) Together(me, other); }
        foreach (int i in land) { if (!host.Spend(w, 1)) break; var p = Souls[i]; p.SharedOn = Day + 1; Families[p.Family].Stock[(int)w]++; fed.Add(i); if (me != null) Together(p, me); }
        Cheers(host); foreach (var g in ate) Cheers(g); int n = ate.Count + fed.Count; return ($"You share your {Named(w)} with {(n == 1 ? "one other" : $"{n} others")}.", ate, fed);
    }
    /// <summary>A meal in company does the heart the good an evening by a fire does, and counts as the same one.</summary>
    void Cheers(Settler who) { if (who.SatByFireOn == Day) return; who.SatByFireOn = Day; who.CheerDue = Math.Max(0, who.CheerDue - 0.5); who.Touch(); }

    /// <summary>Why somebody of the land who is at their meal has nothing for a guest, or null: a household gives one meal a day to anybody, and none if it goes short or will not have them.</summary>
    public string? WhyNoPlace(Settler guest, int soul)
    {
        var f = Families[Souls[soul].Family]; return Shuns(f, guest) ? "They want nothing to do with you." : guest.GuestOn == Day + 1 ? "You have been a guest at a meal today." : Souls[soul].SharedOn == Day + 1 ? "They have shared a meal today already." : f.Hunger > 0.15 || Offers(f) is null ? "They have nothing to spare." : null;
    }
    static Ware? Offers(Family f) { foreach (int w in EatOrder) if (Eatable((Ware)w) && f.Stock[w] >= 1) return (Ware)w; return null; }
    /// <summary>They are given a share of a villager's meal, out of the household's own larder.</summary>
    public string EatWith(Settler guest, int soul)
    {
        if (WhyNoPlace(guest, soul) is { } no) return no; var p = Souls[soul]; var f = Families[p.Family]; var w = Offers(f)!.Value;
        f.Stock[(int)w]--; guest.GuestOn = p.SharedOn = Day + 1; guest.Eats(w); if (PersonOf(guest) is { } me) Together(p, me); Cheers(guest); return $"{p.Name} shares their {Named(w)} with you.";
    }
}
