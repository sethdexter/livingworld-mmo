namespace LivingWorld.Sim;

/// <summary>What a craft is done with, besides the tools in the hand: a hearth and an anvil, a loom, an oven. Somebody made it out of something.</summary>
public sealed partial class Workshop
{
    public Job Job;
    /// <summary>What has been got together for it so far, in the order the craft names it, and the days of work put into it.</summary>
    public readonly List<double> In = new(); public double Built;
    /// <summary>How far gone it is. From 1 on it still stands, and is not much use.</summary>
    public double Worn;
    public bool Ready;
}

public sealed partial class Family
{
    public readonly List<Workshop> Gear = new();
    public Workshop? GearFor(Job job) { Workshop? best = null; foreach (var g in Gear) if (g.Ready && g.Job == job && (best == null || g.Worn < best.Worn)) best = g; return best; }
}

public sealed partial class Market
{
    /// <summary>Gear that stands idle hereabouts, whose it is, and what they would let it go for.</summary>
    public readonly List<(int Family, Job Job, long Price)> GearForSale = new();
}

/// <summary>
/// Workshops. Whoever takes up a craft needs the gear for it: they buy a set that stands idle at somebody's, or get the stuff together and build one,
/// and until then they need to borrow one. It wears with use, and those who give a craft up sell what they did it with.
/// </summary>
public sealed partial class Realm
{
    /// <summary>How much of a day's work gets done without the gear, and with gear that is worn out; the days of work a set lasts; and the days over which somebody reckons its price against what it brings.</summary>
    const double MakesShift = 0, WornOut = 0.6, GearLasts = 500, GearAhead = 1.5 * World.DaysPerYear;
    public int GearMade { get; private set; } public int GearSold { get; private set; }

    /// <summary>What a set would cost to make: the stuff at today's prices, and the days.</summary>
    static double GearCosts(Livelihood c, Market m) { double all = c.KitDays * m.DaysPay; foreach (var (w, n) in c.Kit) all += n * m.Price[(int)w]; return all; }
    /// <summary>What a family would have to find to have the gear for a craft, new or from somebody who has done with it. Nought if they have it.</summary>
    static double GearFor(Family f, Livelihood c, Market m)
    {
        if (c.Kit.Length == 0 || f.GearFor(c.Job) != null) return 0; double least = GearCosts(c, m) - PutBy(f.Gear.Find(g => !g.Ready && g.Job == c.Job), c, m);
        foreach (var g in m.GearForSale) if (g.Job == c.Job && g.Family != f.Id && g.Price < least) least = g.Price; return least;
    }
    /// <summary>How well the work goes with what they have for it.</summary>
    static double Geared(Family f, Livelihood c) => c.Kit.Length == 0 ? 1 : f.GearFor(c.Job) is { } g ? g.Worn < 1 ? 1 : WornOut : MakesShift;

    bool Follows(Family f, Job job) => f.Members.Exists(i => Souls[i].Calling == job || Souls[i].Spare == job && Souls[i].Calling == Job.None);

    /// <summary>What stands idle in a market's villages is for sale. Whoever is short of coin or bread asks less.</summary>
    void GearFair(Market m)
    {
        m.GearForSale.Clear();
        foreach (var s in Places) if (s.Living && s.Market == m) IdleGear(s);
        foreach (var s in Places) if (s.Living && s.Market == m) foreach (int i in s.Families)
        {
            var f = Families[i]; if (f.Gone) continue;
            foreach (var g in f.Gear) if (g.Ready && g.Worn < 0.9 && (g != f.GearFor(g.Job) || !Follows(f, g.Job)))
                m.GearForSale.Add((i, g.Job, Math.Max(1, (long)(GearCosts(Callings.Of(g.Job)!, m) * (1 - g.Worn) * (f.Hunger > 0.1 || f.Coins < 3 * m.DaysPay ? 0.4 : 0.65)))));
        }
    }

    /// <summary>A family sees to the gear for what its people do: a set from somebody who has done with it, or the stuff to make one.</summary>
    void Outfits(Family f, Market m)
    {
        Unpack(f);
        foreach (int i in f.Members)
        {
            var job = Souls[i].Calling; if (Callings.Of(job) is not { Kit.Length: > 0 } c || f.GearFor(job) is { Worn: < 0.9 }) continue;
            int at = -1; for (int k = 0; k < m.GearForSale.Count; k++) if (m.GearForSale[k] is var x && x.Job == job && x.Family != f.Id && (at < 0 || x.Price < m.GearForSale[at].Price)) at = k;
            if (at >= 0 && m.GearForSale[at] is var sale && f.Coins > sale.Price * 1.1 && Families[sale.Family] is { Gone: false } from && from.Gear.Where(g => g.Ready && g.Job == job).OrderBy(g => g.Worn).FirstOrDefault() is { } old)
            {
                m.GearForSale.RemoveAt(at); f.Coins -= sale.Price; from.Coins += sale.Price; from.Gear.Remove(old); f.Gear.RemoveAll(g => g.Job == job && g.Worn >= 0.9); f.Gear.Add(old); GearSold++;
                Tell("trade", $"The {NameOf(f)} family buy {c.KitName} from the {NameOf(from)} family for {sale.Price}."); continue;
            }
            var made = f.Gear.Find(g => !g.Ready && g.Job == job); if (made == null) { made = new Workshop { Job = job }; foreach (var _ in c.Kit) made.In.Add(0); f.Gear.Add(made); }
            for (int k = 0; k < c.Kit.Length; k++)
            {
                var (w, n) = c.Kit[k]; double lack = n - made.In[k]; if (lack < 0.01) continue;
                double spare = Math.Min(lack, f.Stock[(int)w] - (w == Ware.Log ? 3 : 0)); if (spare > 0.01) { f.Stock[(int)w] -= (float)spare; made.In[k] += spare; lack -= spare; }
                if (lack < 0.01 || f.Coins < 3 * m.DaysPay) continue;
                var got = new float[Callings.Wares]; double before = m.UnmetToday[(int)w]; Buy(f, null, m, w, lack, m.Worth[(int)w] * 1.6, into: got); m.UnmetToday[(int)w] = Math.Min(m.UnmetToday[(int)w], before + n * 0.1); made.In[k] += got[(int)w];
            }
        }
    }

    /// <summary>A day spent putting the gear together, once everything for it is there.</summary>
    bool Fits(Soul p, Family f, Livelihood c)
    {
        if (p.Calling != c.Job || f.Gear.Find(g => !g.Ready && g.Job == c.Job) is not { } made) return false;
        for (int k = 0; k < c.Kit.Length; k++) if (made.In[k] < c.Kit[k].N - 0.05) return false;
        made.Built += Math.Max(0.5, p.SkillAt(Job.Builder)) * Math.Clamp(p.Health, 0.3, 1); WearTool(f, Job.Builder); Learn(p, Job.Builder); p.Doing = Doing.Build; p.Acting = Job.Builder; p.At = HomeOf(f); p.AtHome = true;
        if (made.Built >= c.KitDays) { made.Ready = true; f.Gear.RemoveAll(g => g.Job == c.Job && g.Worn >= 0.9); GearMade++; Tell("trade", $"{p.Name} of {Places[f.Place].Name} has built {c.KitName}."); }
        return true;
    }

    /// <summary>Nobody carts an anvil over the hills. When a house dies out or gives up, the gear goes to whoever there has a use for it, or somebody who will sell it.</summary>
    void LeavesGear(Family f)
    {
        if (f.Gear.Count == 0) return; var near = Places[f.Place].Families.Select(i => Families[i]).Where(o => o != f && !o.Gone && o.Members.Count > 0).ToList();
        if (near.Count > 0) foreach (var g in f.Gear) if (g.Ready) (near.Find(o => Follows(o, g.Job) && o.GearFor(g.Job) == null) ?? near[(int)g.Job % near.Count]).Gear.Add(g);
        f.Gear.Clear();
    }
    static void HandGear(Family from, Family to) { to.Gear.AddRange(from.Gear.Where(g => g.Ready || !to.Gear.Exists(o => o.Job == g.Job))); from.Gear.Clear(); }
}
