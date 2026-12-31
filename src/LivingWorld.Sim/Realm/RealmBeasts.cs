namespace LivingWorld.Sim;

// Every animal is one animal: born on a day, to a dam and a sire, with a coat of its own, and somebody's.
//
// shortcut: what a herd does in a day (grazing, calving, straying, selling) is still reckoned on its number, in RealmWild and RealmHolding. At the end of
// each day every herd's animals are made to agree with that number: one more is a calf of a cow there, or the beast somebody sold; one fewer is the oldest
// dying, or one sold off the stall. So each animal lasts, with its age, parents, owner and markings, but which one calves or dies is settled here and not
// where the number changed. Upgrade when the herd's day is reckoned beast by beast (as Kept already does for a played person's): then this only checks.
// shortcut: beasts a played person leads or rides, the ox before their cart and coach horses are not in it yet.

public enum AnimalKind : byte { Cattle, Sheep, Horse }

/// <summary>One animal.</summary>
public sealed class Animal
{
    public int Id, Born, Dam = -1, Sire = -1;
    /// <summary>The place it was born in; -1 for one that came from beyond the hills.</summary>
    public int Bred = -1;
    public AnimalKind Kind; public bool Male;
    /// <summary>Broken to the yoke: an ox.</summary>
    public bool Yoked;
    public float Health = 1;
    /// <summary>What its coat is drawn from, and what it is known by: it keeps it for life, so a stolen one can be known again.</summary>
    public uint Marks;
    /// <summary>The day it was sold off, while nobody has bought it yet.</summary>
    internal int Sold;
    public double Years(int day) => (day - Born) / (double)World.DaysPerYear;
}

public sealed partial class Family
{
    List<Animal>? _animals; internal int WasForSale;
    /// <summary>Every animal of theirs: the herd, what stands for sale, the oxen, the horses and their foals.</summary>
    public IReadOnlyList<Animal> Animals => _animals ??= new();
    internal List<Animal> Herded => _animals ??= new();
}

public sealed partial class Realm
{
    int _beastIds; List<Animal>? _pen;
    /// <summary>Animals sold that nobody has bought yet: at the market, or on the road with a dealer.</summary>
    List<Animal> Pen => _pen ??= new();
    /// <summary>How long a sold animal waits for a buyer before it goes to the butcher, in days.</summary>
    const int PenDays = 30;
    /// <summary>Every animal anybody of the land keeps.</summary>
    public int Animals => Families.Where(f => !f.Gone).Sum(f => f.Animals.Count) + _holdings.Sum(h => h.Books.Animals.Count);

    static readonly string[][] Coats = { new[] { "red", "black", "brindled", "dun", "roan", "white-faced" }, new[] { "white", "black-faced", "grey", "speckled" }, new[] { "bay", "chestnut", "grey", "black", "dun", "piebald" } };
    static readonly (float, float, float)[][] Tints =
    {
        new[] { (1f, 0.72f, 0.6f), (0.38f, 0.36f, 0.36f), (0.8f, 0.62f, 0.5f), (0.95f, 0.85f, 0.65f), (0.9f, 0.75f, 0.75f), (1f, 1f, 1f) },
        new[] { (1f, 1f, 1f), (0.9f, 0.9f, 0.88f), (0.7f, 0.7f, 0.72f), (0.92f, 0.88f, 0.8f) },
        new[] { (0.8f, 0.6f, 0.5f), (0.95f, 0.65f, 0.5f), (0.8f, 0.8f, 0.82f), (0.4f, 0.38f, 0.38f), (0.95f, 0.85f, 0.65f), (1f, 1f, 1f) },
    };
    static int CoatOf(Animal a) => (int)((a.Marks >> 4) % (uint)Coats[(int)a.Kind].Length);
    /// <summary>The coats of some of a household's animals, the oldest first, a letter each for whoever draws them: 'a' on for the coat, a capital for one not yet a year old.</summary>
    public string CoatsOf(Family f, Func<Animal, bool> which, int most, int after = 0)
    {
        var text = new System.Text.StringBuilder(); foreach (var a in f.Animals.Where(which).OrderBy(a => a.Born).Skip(after).Take(most)) text.Append((char)((a.Years(Day) < 1 ? 'A' : 'a') + CoatOf(a))); return text.ToString();
    }
    /// <summary>What a coat's letter is drawn as: the tint laid over the beast, and whether it is a young one.</summary>
    public static (float R, float G, float B, bool Young) CoatDrawn(Beast drawn, char coat)
    {
        bool young = coat is >= 'A' and <= 'Z'; int i = char.ToLowerInvariant(coat) - 'a'; var of = Tints[drawn == Beast.Sheep ? 1 : drawn == Beast.Horse ? 2 : 0]; if (i < 0) return (1, 1, 1, false);
        var (r, g, b) = of[i % of.Length]; return (r, g, b, young);
    }

    /// <summary>One animal in words: its coat, what it is, its age, where it was born, and its dam if she stands in the same herd.</summary>
    public string Tells(Animal a, IReadOnlyList<Animal>? herd = null)
    {
        string Coat(Animal b) => Coats[(int)b.Kind][CoatOf(b)];
        string What(Animal b) { bool young = b.Years(Day) < 1; return b.Kind switch { AnimalKind.Cattle => young ? "calf" : b.Yoked ? "ox" : b.Male ? "bull" : "cow", AnimalKind.Sheep => young ? "lamb" : b.Male ? "ram" : "ewe", _ => Day - b.Born < FoalDays ? "foal" : b.Male ? "stallion" : "mare" }; }
        int years = (int)a.Years(Day); Animal? dam = null; if (a.Dam >= 0 && herd != null) foreach (var b in herd) if (b.Id == a.Dam) dam = b;
        return $"A {Coat(a)} {What(a)}, {(years < 1 ? "born this year" : years == 1 ? "a year old" : $"{years} years old")}, {(a.Bred >= 0 && a.Bred < Places.Count ? $"born in {Places[a.Bred].Name}" : "from beyond the hills")}{(dam != null ? $", out of the {Coat(dam)} {What(dam)}" : "")}.";
    }
    /// <summary>A herd, animal by animal, the oldest first; beyond <paramref name="most"/> only how many more.</summary>
    public string TellsHerd(IReadOnlyList<Animal> all, int most = 10) { var lines = all.OrderBy(a => a.Born).Take(most).Select(a => Tells(a, all)).ToList(); if (all.Count > most) lines.Add($"And {all.Count - most} more."); return string.Join("\n", lines); }
    /// <summary>How many of each kind, in a few words.</summary>
    public static string HerdInWords(IReadOnlyList<Animal> all)
    {
        int c = all.Count(a => a.Kind == AnimalKind.Cattle), s = all.Count(a => a.Kind == AnimalKind.Sheep), h = all.Count - c - s; var parts = new List<string>();
        if (c > 0) parts.Add($"{c} cattle"); if (s > 0) parts.Add($"{s} sheep"); if (h > 0) parts.Add(h == 1 ? "a horse" : $"{h} horses"); return parts.Count < 2 ? string.Concat(parts) : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1];
    }

    /// <summary>A played person's animals at their holding, as they stand this moment: what they turned out or butchered today is already told.</summary>
    public IReadOnlyList<Animal> AnimalsOf(Holding h) { Goes(h.Keeper); Leave(h.Books); Come(h.Books, h.Place); return h.Books.Animals; }
    /// <summary>The animals a played person has with them: the horse, the ox before the cart, the beasts they lead.</summary>
    public IReadOnlyList<Animal> AnimalsWith(Settler who) { Goes(who); if (who.LedOrNull is not { } led) return Array.Empty<Animal>(); Leave(led); Come(led, -1, false); return led.Animals; }
    static (int, int, int) Counted(Family f) => ((int)f.Herd + (int)f.Stock[(int)Ware.Beast], f.Oxen, f.Horses + f.Foals.Count);
    /// <summary>What a played person has with them is counted, and the very animals go between them and their land: the ox put before the cart is the ox that stood there.</summary>
    void Goes(Settler who)
    {
        int stock = who.Has(Ware.Beast), ox = who.Hitched && !who.ByHand && !who.ByHorse ? 1 : 0, horse = who.HorseWith ? 1 : 0; if (stock + ox + horse == 0 && who.LedOrNull is not { Animals.Count: > 0 }) return;
        var led = who.Led; led.Herd = stock; led.Oxen = ox; led.Horses = horse; if (HoldingOf(who) is not { } h) return;
        Passes(led, h.Books); Passes(h.Books, led);
    }
    void Passes(Family from, Family to)
    {
        var (ws, wo, wh) = Counted(from); var (ts, to_, th) = Counted(to);
        for (int k = 0; k < 3; k++)
        {
            Func<Animal, bool> which = k == 0 ? b => b.Kind != AnimalKind.Horse && !b.Yoked : k == 1 ? b => b.Yoked : b => b.Kind == AnimalKind.Horse;
            int over = from.Herded.Count(which) - (k == 0 ? ws : k == 1 ? wo : wh), short_ = (k == 0 ? ts : k == 1 ? to_ : th) - to.Herded.Count(which);
            for (; over > 0 && short_ > 0; over--, short_--) { int i = PickAnimal(from.Herded, which, young: false); to.Herded.Add(from.Herded[i]); from.Herded.RemoveAt(i); }
        }
    }

    static uint Mix(uint x) { x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; x ^= x >> 16; return x; }

    /// <summary>Makes every herd's animals agree with what the day left it: first whatever left a herd, then whatever came to one, so that a beast sold today is the beast bought today.</summary>
    void BeastsTally()
    {
        foreach (var w in _settlers) Goes(w);
        foreach (var f in Families) Leave(f); foreach (var h in _holdings) Leave(h.Books); foreach (var w in _settlers) if (w.LedOrNull is { } led) Leave(led);
        foreach (var f in Families) if (!f.Gone) Come(f); foreach (var h in _holdings) Come(h.Books, h.Place); foreach (var w in _settlers) if (w.LedOrNull is { } led) Come(led, -1, false);
        if (_pen is { Count: > 0 } pen) pen.RemoveAll(b => Day - b.Sold > PenDays);
    }
    static (int Stock, int Oxen, int Horses) Has(List<Animal> all) { int s = 0, o = 0, h = 0; foreach (var b in all) { if (b.Kind == AnimalKind.Horse) h++; else if (b.Yoked) o++; else s++; } return (s, o, h); }
    void ToPen(Animal b) { b.Sold = Day; b.Yoked = false; Pen.Add(b); }

    void Leave(Family f)
    {
        
        var all = f.Herded; if (all.Count == 0) { f.WasForSale = (int)f.Stock[(int)Ware.Beast]; return; }
        if (f.Gone && f.Id >= 0) { foreach (var b in all) ToPen(b); all.Clear(); return; }      // a played person's books have no members and are never gone       // whoever took the herd over finds the same beasts
        int forSale = (int)f.Stock[(int)Ware.Beast], stock = (int)f.Herd + forSale, sold = Math.Max(0, f.WasForSale - forSale); f.WasForSale = forSale; var (s, o, h) = Has(all);
        // Broken in, or turned out again: the same beast.
        for (; o > f.Oxen && s < stock; o--, s++) all.First(b => b.Yoked).Yoked = false;
        for (; s > stock; s--) { int i = sold-- > 0 ? PickAnimal(all, b => b.Kind != AnimalKind.Horse && !b.Yoked, young: true) : PickAnimal(all, b => b.Kind != AnimalKind.Horse && !b.Yoked, young: false); if (sold >= 0) ToPen(all[i]); all.RemoveAt(i); }
        for (; o > f.Oxen; o--) all.RemoveAt(PickAnimal(all, b => b.Yoked, young: false));
        for (; h > f.Horses + f.Foals.Count; h--) { int i = PickAnimal(all, b => b.Kind == AnimalKind.Horse, young: false); ToPen(all[i]); all.RemoveAt(i); }       // a horse that is gone was mostly sold; if it died, nobody buys it
    }
    /// <summary>Which of them goes: the oldest, or the youngest grown one when it is sold.</summary>
    int PickAnimal(List<Animal> all, Func<Animal, bool> which, bool young)
    {
        int best = -1; for (int i = 0; i < all.Count; i++) if (which(all[i]) && (best < 0 || (young ? all[i].Born > all[best].Born && all[i].Years(Day) >= 1 || all[best].Years(Day) < 1 : all[i].Born < all[best].Born))) best = i;
        return best;
    }

    /// <param name="here">False for what somebody has with them on the road: nothing is born into it, and whatever comes was bought.</param>
    void Come(Family f, int place = -1, bool here = true)
    {
        if (place < 0 && here) place = f.Place; int stock = (int)f.Herd + (int)f.Stock[(int)Ware.Beast], horses = f.Horses + f.Foals.Count; if (stock + f.Oxen + horses == 0) return;
        var all = f.Herded; var (s, o, h) = Has(all); if (s == stock && o == f.Oxen && h == horses) return; double sheep = place >= 0 && place < Places.Count ? Places[place].Sheep : 0.5;
        for (; o < f.Oxen && s > stock; o++, s--) { var ox = all[PickAnimal(all, b => b.Kind == AnimalKind.Cattle && !b.Yoked, young: true) is >= 0 and var i ? i : all.FindIndex(b => b.Kind != AnimalKind.Horse && !b.Yoked)]; ox.Yoked = true; ox.Kind = AnimalKind.Cattle; }
        for (; s < stock; s++)
        {
            // Bought today, if somebody here sold one today; else the young of a dam of theirs, in the months they come; else one that stood for sale; else from beyond the hills.
            if (FromPen(b => b.Kind != AnimalKind.Horse && b.Sold == Day && (!here || b.Bred == place)) is { } bought) { all.Add(bought); continue; }
            var dams = here && Season <= 1 ? all.Where(b => b.Kind != AnimalKind.Horse && !b.Male && !b.Yoked && b.Years(Day) >= 2).ToList() : null;
            if (dams is { Count: > 0 }) { var dam = dams[(int)(Mix((uint)(_beastIds * 31 + Day)) % (uint)dams.Count)]; all.Add(New(dam.Kind, place, 0, dam.Id, all.FirstOrDefault(b => b.Kind == dam.Kind && b.Male && !b.Yoked && b.Years(Day) >= 2)?.Id ?? -1)); continue; }
            all.Add(FromPen(b => b.Kind != AnimalKind.Horse) ?? New(Mix((uint)_beastIds * 7 + 3) % 1000 < sheep * 1000 ? AnimalKind.Sheep : AnimalKind.Cattle, -1, -1));
        }
        for (; o < f.Oxen; o++) { var ox = FromPen(b => b.Kind == AnimalKind.Cattle) ?? New(AnimalKind.Cattle, -1, -1); ox.Yoked = true; all.Add(ox); }
        for (; h < horses; h++)
        {
            int foals = 0; foreach (var b in all) if (b.Kind == AnimalKind.Horse && Day - b.Born < FoalDays) foals++;
            if (foals < f.Foals.Count) all.Add(New(AnimalKind.Horse, place, 0, all.FirstOrDefault(b => b.Kind == AnimalKind.Horse && !b.Male && Day - b.Born >= FoalDays)?.Id ?? -1, -1, f.Foals[^1]));
            else all.Add(FromPen(b => b.Kind == AnimalKind.Horse) ?? New(AnimalKind.Horse, -1, -1));
        }
    }
    Animal? FromPen(Func<Animal, bool> which) { if (_pen is not { Count: > 0 } pen) return null; int i = pen.FindIndex(b => which(b)); if (i < 0) return null; var got = pen[i]; pen.RemoveAt(i); return got; }
    /// <summary>A new animal: born here today (<paramref name="age"/> 0), or a grown one from beyond the hills (-1), whose parents nobody here knows.</summary>
    Animal New(AnimalKind kind, int bred, int age, int dam = -1, int sire = -1, int born = int.MinValue)
    {
        uint seed = Mix((uint)(++_beastIds) * 2654435761u + (uint)Options.Seed);
        return new Animal { Id = _beastIds, Kind = kind, Bred = bred, Dam = dam, Sire = sire, Male = (seed & 1) != 0, Marks = seed, Born = born != int.MinValue ? born : age == 0 ? Day : Day - (int)((2 + seed % 5) * World.DaysPerYear) - (int)(seed >> 8) % World.DaysPerYear };
    }
}
