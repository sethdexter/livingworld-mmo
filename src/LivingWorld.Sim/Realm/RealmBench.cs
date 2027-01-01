namespace LivingWorld.Sim;

public sealed partial class Settler
{
    /// <summary>How good they are at each craft they have tried. Whoever begins knows what anybody has seen of it.</summary>
    internal readonly Dictionary<Job, double> Crafts = new();
    public double CraftSkill(Job job) => Crafts.TryGetValue(job, out double s) ? s : 0.6;
}

/// <summary>A player's workshop: the gear of one craft, where it stands, and what lies beside it.</summary>
public sealed partial class Bench
{
    public required Settler Keeper { get; set; } public required int Place { get; init; } public required Point At { get; init; } public required Job Job { get; init; }
    public Workshop Gear { get; internal set; } = null!;
    /// <summary>A market gardener's ground.</summary>
    public Garden? Plot { get; internal set; }
    /// <summary>The family whose bench it is, if it is only hired, and the day it was last paid for.</summary>
    public int Lent = -1, PaidOn = -1; [PerWare] internal readonly float[] Stock = new float[Callings.Wares];
    /// <summary>Whether this bench has shop status (enables hiring), and the booth id if bound to a stall.</summary>
    public bool Shop { get; internal set; }
    public int ShopBooth { get; internal set; } = -1;
    public int Has(Ware w) => (int)(Stock[(int)w] + 1e-3f);
}

/// <summary>
/// A craft of the player's own. They need the same gear as anybody, from the same stuff or from a family that has done with it, and a day at it
/// makes, uses up and wears what it would for somebody who lives there with the same skill.
/// </summary>
public sealed partial class Realm
{
    readonly List<Bench> _benches = new();
    public IReadOnlyList<Bench> Benches => _benches;
    /// <summary>How near somebody has to stand to work at it.</summary>
    public const double AtTheBench = 2.6;
    public Bench? ShopAt(Settler who, Point at) => _benches.Where(x => x.Keeper == who && Map.Distance(x.At, at) <= Math.Max(AtTheBench, Math.Sqrt(x.Plot?.Size ?? 0) / 2)).OrderBy(x => Map.Distance(x.At, at)).FirstOrDefault();
    /// <summary>Assigns or revokes shop status on an owned bench, unlocking hiring.</summary>
    public bool SetShop(Settler who, Point at, bool on, int booth = -1)
    {
        if (ShopAt(who, at) is not { Lent: < 0 } x) return false;
        if (on && booth >= 0 && (Booths.FirstOrDefault(b => b.Id == booth) is not { Stands: true } st || st.Keeper != who)) return false;
        x.Shop = on; x.ShopBooth = on ? booth : -1;
        if (!on) { x.Most = 0; if (x.Till > 0) { who.Pay(x.Till); x.Till = 0; } }
        who.Touch(); return true;
    }
    /// <summary>The crafts somebody can follow by themselves: those that make a thing, with gear.</summary>
    public static readonly IReadOnlyList<Livelihood> OwnCrafts = Callings.All.Where(c => c.Kit.Length > 0 && c.Makes.Length > 0 && !Callings.Service(c.Makes[0].W)).ToArray();

    /// <summary>Why no workshop can stand here, or null.</summary>
    public string? NoShop(Settler who, Point at)
    {
        if (PlaceAt(at) is not { } s) return "A workshop wants people about it. Look for a spot in a village.";
        if (Shuns(s, who)) return "They will not have you here.";
        if (Land.Wet(at) || StripAt(at) != null || Houses.Any(h => !h.Gone && h.Pitch.Covers(at)) || _benches.Exists(x => Map.Distance(x.At, at) < 4) || s.Works.Exists(w => Map.Distance(w.Place.At, at) < 5)) return "There is no room for it on this spot.";
        return null;
    }
    bool Shuns(Settlement s, Settler who) => FineOn(who, s.Id) > 0;

    /// <summary>Marks out a workshop where they stand. Nothing is there yet but what they bring to it.</summary>
    public Bench? BeginShop(Settler who, Point at, Job job)
    {
        if (NoShop(who, at) != null || BenchOf(job) is not { } c || job is not (Job.Healer or Job.Priest or Job.Scribe or Job.Gardener) && !OwnCrafts.Contains(Callings.Of(job)!)) return null;
        if (job == Job.Gardener && (SoilAt(at) < 0.49 || _gardens.Any(g => Map.Distance(g.At, at) < Garden.Apart))) return null;
        var gear = new Workshop { Job = job }; foreach (var _ in c.Kit) gear.In.Add(0); var shop = new Bench { Keeper = who, Place = PlaceAt(at)!.Id, At = at, Job = job, Gear = gear }; _benches.Add(shop); if (job == Job.Gardener) _gardens.Add(shop.Plot = new Garden { At = at, Worked = Day }); Bring(shop); who.Touch(); return shop;
    }
    /// <summary>Sets that stand idle in this village, whose they are, and what they want for one carried over.</summary>
    public IReadOnlyList<(int Family, Job Job, long Price)> GearHere(Settler who, Point at) => PlaceAt(at) is not { } s ? Array.Empty<(int, Job, long)>() : s.Market.GearForSale.Where(x => OwnCrafts.Any(c => c.Job == x.Job) && Families[x.Family] is { Gone: false } f && f.Place == s.Id && !Shuns(f, who) && f.GearFor(x.Job) != null).OrderBy(x => x.Price).ToList();
    /// <summary>Buys an idle set, which is set up where they stand.</summary>
    public Bench? BuyGear(Settler who, Point at, int family, Job job)
    {
        if (NoShop(who, at) != null || GearHere(who, at).Where(x => x.Family == family && x.Job == job).ToList() is not { Count: > 0 } all || who.Coins < all[0].Price) return null;
        var f = Families[family]; var gear = f.Gear.Where(g => g.Ready && g.Job == job).OrderBy(g => g.Worn).First(); f.Gear.Remove(gear); who.Pay(-all[0].Price); f.Coins += all[0].Price; f.Took += all[0].Price; Know(who, family); GearSold++;
        var s = PlaceAt(at)!; s.Market.GearForSale.Remove(all[0]); var shop = new Bench { Keeper = who, Place = s.Id, At = at, Job = job, Gear = gear }; _benches.Add(shop); who.Touch(); return shop;
    }
    /// <summary>What the gear still lacks before it can be put together.</summary>
    public static IReadOnlyList<(Ware W, int N)> Lacks(Bench x) { var kit = BenchOf(x.Job).Kit; return x.Gear.Ready ? Array.Empty<(Ware, int)>() : kit.Select((k, i) => (k.W, N: (int)Math.Ceiling(k.N - x.Gear.In[i] - 0.01))).Where(k => k.N > 0).ToArray(); }
    static void Bring(Bench x)
    {
        var kit = BenchOf(x.Job).Kit; for (int i = 0; i < kit.Length; i++) { int n = Math.Min((int)Math.Ceiling(kit[i].N - x.Gear.In[i] - 0.01), x.Keeper.Has(kit[i].W)); if (n > 0 && x.Keeper.Spend(kit[i].W, n)) { double over = Math.Max(0, x.Gear.In[i] + n - kit[i].N); x.Gear.In[i] += n - over; x.Stock[(int)kit[i].W] += (float)over; } }
    }

    /// <summary>A spell at the workshop: putting the gear together, or making what the craft makes out of what they brought.</summary>
    public Spell WorkShop(Settler who, Point at)
    {
        if (ShopAt(who, at) is not { } x) return new(false, "You have no workshop here."); var c = BenchOf(x.Job); var s = Places[x.Place]; var m = s.Market; double left = who.DayLeft(Day);
        if (x.Lent >= 0 && x.PaidOn != Day) return new(false, "You have not hired it for today.");
        if (left < 0.01) return new(false, "You are exhausted. Rest a while, or sleep.");
        if (!x.Gear.Ready)
        {
            Bring(x); if (Lacks(x) is { Count: > 0 } lacks) return new(false, $"For {c.KitName} you still need {string.Join(", ", lacks.Select(k => $"{k.N} {Named(k.W)}"))}.");
            x.Gear.Built += Strength(who, tool: Ware.Hammer) * 0.7; if (x.Gear.Built < c.KitDays) return new(true, $"It takes shape. About {Math.Max(0.3, (c.KitDays - x.Gear.Built) / 0.7):0.#} days more."); x.Gear.Ready = true; GearMade++; return new(true, $"You have {c.KitName}.");
        }
        if (x.Job == Job.Healer) return new(false, "Your rack stands ready. See to the sick where they lie.");
        if (x.Job == Job.Priest) return new(false, "Your table stands ready. Go to the people.");
        if (x.Job == Job.Scribe) return new(false, "Your desk stands ready. Go to whoever wants something written.");
        if (x.Job == Job.Gardener) return Gardens(who, x, left);
        // What goes in comes out of the pack, as far as a spell needs it.
        double hand = who.CraftSkill(x.Job) * (x.Gear.Worn < 1 ? 1 : WornOut) * (c.Job == Job.Miller ? 0.25 : 1), most = Math.Min(ASpell, left) * Able(who, Callings.ToolsOf(x.Job)[0]) * hand; Spot? ground = null;
        if (WildOf(c) is { } wild) { ground = GroundFor(s, wild, Day + _benches.IndexOf(x)); if (ground is not { } g) return new(false, "There is nothing to dig near here for it."); most *= WildStock.Finds(wild, g.Stretch) * Tired(g.Far, c.Loads); }
        double can = most; foreach (var (w, n) in c.Takes)
        {
            int want = (int)Math.Ceiling(n * most - x.Stock[(int)w] - 1e-4), brought = Math.Min(want, who.Has(w)); if (brought > 0 && who.Spend(w, brought)) x.Stock[(int)w] += brought; can = Math.Min(can, x.Stock[(int)w] / n);
        }
        if (can < most * 0.05) return new(false, $"You need {string.Join(" and ", c.Takes.Select(t => Named(t.W)))} for that.");
        double part = Math.Min(ASpell, left) * Math.Min(1, can / most), done = Math.Min(can, Strength(who, part, Callings.ToolsOf(x.Job)[0]) * (most / (Math.Min(ASpell, left) * Able(who, Callings.ToolsOf(x.Job)[0]))));
        if (ground is { } dug) done = WildStock.Take(WildOf(c)!.Value, dug.Stretch, done * Uses(c)) / Uses(c);
        foreach (var (w, n) in c.Takes) { x.Stock[(int)w] = (float)Math.Max(0, x.Stock[(int)w] - n * done); m.UsedToday[(int)w] += n * done; }
        x.Gear.Worn += part / GearLasts; x.Gear.UsedOn = Day; double skill = who.CraftSkill(x.Job); who.Crafts[x.Job] = skill + 0.0035 * (GuildOf(who) is { } guild && guild.Job == x.Job && skill < guild.Best ? 2 : 1) * ApprenticeBonus(who, x) * part * Math.Max(0, 1.4 - skill); var got = new List<string>();
        foreach (var (w, n) in c.Makes) { x.Stock[(int)w] += (float)(n * done); m.MadeToday[(int)w] += n * done; int took = who.Take(w, x.Has(w)); x.Stock[(int)w] = Math.Max(0, x.Stock[(int)w] - took); if (took > 0) got.Add($"{took} {Named(w)}"); }
        who.Touch(); return new(true, got.Count > 0 ? $"You have made {string.Join(", ", got)}." : c.Makes.Any(k => x.Has(k.W) > 0) ? "It lies by the bench. You cannot carry any more." : "It is coming on. Nothing is finished yet.");
    }

    /// <summary>What lies beside the bench, for whoever has room for it.</summary>
    public int ClearBench(Bench x) { int all = 0; foreach (int w in Callings.Goods) if (x.Has((Ware)w) is > 0 and var n) { int took = x.Keeper.Take((Ware)w, n); x.Stock[w] = Math.Max(0, x.Stock[w] - took); all += took; } return all; }
    void SpillBench(Bench x)
    {
        ClearBench(x);
        var left = new Spill { Of = x.Keeper, At = x.At, Day = Day, Free = false }; bool any = false;
        foreach (int w in Callings.Goods) if (x.Has((Ware)w) is > 0 and var n) { left.Goods[w] = n; x.Stock[w] = 0; any = true; }
        if (any) _spills.Add(left);
    }
    /// <summary>A family here that would take the gear off them, and what it would give. Null if nobody needs it.</summary>
    public (int Family, long Price)? GearFetches(Bench x)
    {
        if (x.Lent >= 0 || x.Plot != null || !x.Gear.Ready || x.Gear.Worn >= 0.9) return null; var s = Places[x.Place]; var c = Callings.Of(x.Job)!; double worth = GearCosts(c, s.Market) * (1 - x.Gear.Worn) * 0.65; (int, long)? best = null;
        foreach (int i in s.Families) if (Families[i] is { Gone: false } f && !Shuns(f, x.Keeper) && f.Members.Exists(k => Souls[k].Calling == x.Job) && f.GearFor(x.Job) is not { Worn: < 0.9 } && (long)Math.Min(worth, f.Coins * 0.8) is > 0 and var gives && gives > (best?.Item2 ?? 0)) best = (i, gives);
        return best;
    }
    public bool SellShop(Bench x) { if (GearFetches(x) is not { } to || !_benches.Remove(x)) return false; x.Keeper.Pay(x.Till); x.Till = 0; var f = Families[to.Family]; f.Coins -= to.Price; x.Keeper.Pay(to.Price); f.Gear.Add(x.Gear); Know(x.Keeper, to.Family); GearSold++; SpillBench(x); x.Keeper.Touch(); return true; }
    /// <summary>Walks away from it. Somebody in the village has the gear then.</summary>
    public void LeaveShop(Bench x)
    {
        if (!_benches.Remove(x)) return; if (x.Plot != null) _gardens.Remove(x.Plot); SpillBench(x); x.Keeper.Pay(x.Till); x.Till = 0; if (x.Lent < 0 && x.Gear.Ready && x.Job is not (Job.Healer or Job.Priest or Job.Gardener) && Places[x.Place].Families.Select(i => Families[i]).Where(f => !f.Gone && f.Members.Count > 0).OrderByDescending(f => Follows(f, x.Job)).FirstOrDefault() is { } to) to.Gear.Add(x.Gear); x.Keeper.Touch();
    }
}
