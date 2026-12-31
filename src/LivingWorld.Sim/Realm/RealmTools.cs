namespace LivingWorld.Sim;

// The tools of the trades, each a thing of its own that somebody made, and what of iron a house wants: fittings and a lock.
public sealed partial class Settler
{
    /// <summary>Whether they have a tool with them. An axe, a pick or a hammer to fight with does for the work too.</summary>
    public bool HasTool(Ware tool) => Has(tool) >= 1 || ToolArm(tool) != Arm.None;
    internal Arm ToolArm(Ware tool) => tool switch { Ware.Axe when Owns(Arm.Axe) => Arm.Axe, Ware.Pick when Owns(Arm.Pick) => Arm.Pick, Ware.Hammer when Owns(Arm.Hammer) => Arm.Hammer, _ => Arm.None };
}

public sealed partial class House
{
    /// <summary>Planks held by each bar of iron that goes into nails, hinges and straps.</summary>
    public const double PlanksABar = 40;
    /// <summary>Iron that has gone into it, in bars, and whether there is a lock on its door.</summary>
    public double Iron; public bool Locked;
    /// <summary>Bars it still wants for what stands of it.</summary>
    public double LacksIron => Math.Max(0, Timber / PlanksABar * StandingShare - Iron);
}

public sealed partial class Realm
{
    /// <summary>What a field is worked with at this time of the year.</summary>
    public Ware LandTool => ToolsToday(Job.Farmer)[0];
    /// <summary>What work comes to by hand, for want of the tool. Working tools also wear with use.</summary>
    const double BareHands = 0.7, RunsLow = 0.4, WearsADay = 0.006;

    static readonly Ware[] Breakables = Enum.GetValues<Ware>().Where(w => w is Ware.Iron or Ware.Pot or Ware.Lock or Ware.Lantern || Callings.Tool(w)).ToArray();
    /// <summary>Count broken pieces, keeping the fraction until another breaks. Larger stocks lose more.</summary>
    static int Broken(Ware w, float count, ref float wear)
    {
        if (count <= 0) { wear = 0; return 0; }
        wear += count / (w == Ware.Pot ? 32 : 128);
        int gone = (int)wear; wear -= gone; return gone;
    }

    /// <summary>What a trade is worked with today: corn is hoed until it is ripe, and then mown.</summary>
    Ware[] ToolsToday(Job job) => job == Job.Farmer ? Season == 2 ? Scythes : Hoes : Callings.ToolsOf(job);
    static readonly Ware[] Hoes = { Ware.Hoe }, Scythes = { Ware.Scythe };
    /// <summary>How far a household has the tools for a trade: 1 with all of them, less for each that is missing.</summary>
    double Tooled(Family f, Job job)
    {
        var all = ToolsToday(job); if (all.Length == 0) return 1; int has = 0; foreach (var w in all) if (f.Stock[(int)w] >= 0.05) has++;
        return BareHands + (1 - BareHands) * has / all.Length;
    }
    /// <summary>The tools of their trade that somebody's household owns (none for those drawn who are of no household), for whoever sees them at work, and whether it has a pan to cook in.</summary>
    public Ware[] ToolsAtHand(int soul) => Home(soul) is { } f ? Array.FindAll(ToolsToday(Souls[soul].Calling), w => f.Stock[(int)w] >= 0.05) : Array.Empty<Ware>();
    public bool HasPan(int soul) => Home(soul) is { } f && f.Stock[(int)Ware.Pan] >= 0.05;
    Family? Home(int soul) => (uint)soul < (uint)Souls.Count && Souls[soul].Family is var f && (uint)f < (uint)Families.Count ? Families[f] : null;
    void WearTool(Family f, Job job) { foreach (var w in ToolsToday(job)) f.Stock[(int)w] = Math.Max(0, f.Stock[(int)w] - (float)WearsADay); }

    /// <summary>What a household wants to have by it: an axe, a hammer and a pan, and what its people's trades are worked with.</summary>
    bool NeedsTool(Family f, Ware w)
    {
        if (w is Ware.Axe or Ware.Hammer or Ware.Pan) return true;
        foreach (int i in f.Members) if (Souls[i].Grown(Day) && Array.IndexOf(Callings.ToolsOf(Souls[i].Calling), w) >= 0) return true;
        return false;
    }
    void BuysTools(Family f, Market m, double rich, bool pressed)
    {
        for (var w = Ware.Axe; w <= Ware.Pan; w++)
        {
            if (w == Ware.Lock || f.Stock[(int)w] >= RunsLow || !NeedsTool(f, w)) continue;
            // Nobody spends their last coins on a hammer they could borrow, but a trade is not worked without its tools.
            if (pressed && !f.Members.Exists(i => Array.IndexOf(Callings.ToolsOf(Souls[i].Calling), w) >= 0)) continue;
            double before = m.UnmetToday[(int)w]; Buy(f, null, m, w, 1, m.Worth[(int)w] * (1.5 + rich)); m.UnmetToday[(int)w] = Math.Min(m.UnmetToday[(int)w], before + 0.34);
        }
    }
    /// <summary>What the founding families carry with them: a pan, an axe, a hammer and what the trades they know are worked with.</summary>
    void StartingTools(Family f)
    {
        f.Stock[(int)Ware.Iron] = 1; f.Stock[(int)Ware.Pan] = 1; f.Stock[(int)Ware.Axe] = f.Stock[(int)Ware.Hammer] = 1;
        foreach (int i in f.Members) foreach (var job in Souls[i].Skills.Keys.Append(Souls[i].Calling)) foreach (var w in Callings.ToolsOf(job)) f.Stock[(int)w] = Math.Max(1, f.Stock[(int)w]);
    }
    /// <summary>A tool in words: a hammer, an awl, shears.</summary>
    public static string ToolNamed(Ware w) => w is Ware.Shears or Ware.Tongs ? Named(w) : A(Counted(1, w)[2..]);

    // ---- made by the piece ----

    /// <summary>What a day's custom for things made one at a time takes of a stuff, at the hands of one trade.</summary>
    static double ForCrafts(Market m, Job by, Ware stuff) { double all = 0; foreach (var x in Callings.Crafted) if (x.By == by) foreach (var (w, n) in x.Of) if (w == stuff) all += n * (m.Sold[(int)x.What] + m.Unmet[(int)x.What]); return all; }

    /// <summary>Days of custom a craftsman makes ahead, and how many of a thing have to be wanting before one is begun.</summary>
    const double MadeAhead = 8, WorthBeginning = 0.3;
    /// <summary>
    /// Makes what is most asked for and least to be had of the things their trade makes by the piece, one after another. Returns the share of the day it took.
    /// </summary>
    double Crafts(Soul p, Family f, Settlement s, Livelihood c)
    {
        if (!Array.Exists(Callings.Crafted, x => x.By == c.Job) || c.Kit.Length > 0 && (f.GearFor(c.Job) is not { } bench || bench.UsedOn == Day)) return 0;
        var m = s.Market; double hand = Hand(p, f, c.Job) * Geared(f, c), left = hand; if (hand < 0.1) return 0;
        while (left > 0.02)
        {
            Craftwork? next = null; double most = WorthBeginning;
            foreach (var x in Callings.Crafted)
            {
                if (x.By != c.Job || !Array.TrueForAll(x.Of, o => f.Stock[(int)o.W] >= o.N)) continue; int w = (int)x.What;
                double own = f.Stock[w] < RunsLow && NeedsTool(f, x.What) ? 1 : 0, lack = own + (m.Sold[w] + m.Unmet[w]) * MadeAhead - Math.Max(m.OnSale[w] + m.MadeToday[w], f.Stock[w]);
                if (lack > most) { most = lack; next = x; }
            }
            if (next == null) break;
            // What the evening breaks off is finished at once the next day, and counts for as much of one until then.
            double part = Math.Min(1, left / next.Days); left -= part * next.Days;
            foreach (var (w, n) in next.Of) { f.Stock[(int)w] -= (float)(n * part); f.Uses[(int)w] += (float)(n * part); m.UsedToday[(int)w] += n * part; }
            f.Stock[(int)next.What] += (float)part; m.MadeToday[(int)next.What] += part;
        }
        double spent = 1 - left / hand; if (spent <= 0) return 0;
        m.WorkedToday += spent; WearTool(f, c.Job); if (f.GearFor(c.Job) is { } gear) { gear.Worn += spent / GearLasts; if (spent >= 0.9) gear.UsedOn = Day; }
        p.Doing = Doing.Work; p.Acting = c.Job; p.AtHome = true; p.At = HomeOf(f); Learn(p, c.Job); return spent;
    }

    // ---- iron in a house ----

    /// <summary>What pegs and rope do for a builder where the nails have run out.</summary>
    const double Pegged = 0.85;
    static double Nailed(House h) => h.LacksIron < 1.5 ? 1 : Pegged;
    /// <summary>Buys iron for the house as it goes up, and a lock for its door once it stands.</summary>
    void FitsOut(Family f, Market m)
    {
        if (f.Home is not { } h) return;
        if (h.LacksIron is >= 1 and var lack) { Have(Ware.Iron, Math.Min(3, Math.Ceiling(lack))); double put = Math.Min(lack, f.Stock[(int)Ware.Iron]); f.Stock[(int)Ware.Iron] -= (float)put; h.Iron += put; }
        if (h is { Complete: true, Locked: false }) { Have(Ware.Lock, 1); if (f.Stock[(int)Ware.Lock] >= 0.99) { f.Stock[(int)Ware.Lock] = Math.Max(0, f.Stock[(int)Ware.Lock] - 1); h.Locked = true; h.Touch(); } }
        void Have(Ware w, double n)
        {
            n -= f.Stock[(int)w]; if (n <= 0.01) return; double before = m.UnmetToday[(int)w]; Buy(f, null, m, w, n, m.Worth[(int)w] * 1.6); m.UnmetToday[(int)w] = Math.Min(m.UnmetToday[(int)w], before + n * 0.1);
        }
    }
    /// <summary>A smith's lock out of the drawer, or made while they wait.</summary>
    static void SpendsALock(Family f) { var w = f.Stock[(int)Ware.Lock] >= 1 ? Ware.Lock : Ware.Iron; f.Stock[(int)w] -= 1; }

    /// <summary>A land kept from when there was only one kind of tool: everybody finds the tools of their trade in the chest.</summary>
    void SortTools()
    {
        foreach (var f in Families) if (!f.Gone) { float iron = f.Stock[(int)Ware.Iron]; StartingTools(f); f.Stock[(int)Ware.Iron] = iron; }
        foreach (var x in _settlers) if (x.Has(Ware.Iron) > 0 && x.Spend(Ware.Iron, 1)) x.Take(Ware.Hammer, 1);
    }
}
