namespace LivingWorld.Sim;

public static partial class Bags
{
    /// <summary>What of all somebody has with a cart they keep on their body, by ware: what goes in a bag, the small first, as far as there is room and strength for it. The rest is on the cart.</summary>
    /// <param name="room">How many kilograms their body can still take beside what never leaves it.</param>
    /// <param name="stowed">How many of each their owner has put on the cart themselves.</param>
    public static int[] OnTheBody(Func<Ware, int> all, Slings on, bool squares, double room, int[]? stowed = null)
    {
        int has(Ware w) => Math.Max(0, all(w) - (stowed != null && (int)w < stowed.Length ? stowed[(int)w] : 0));
        var keep = new int[Kinds]; keep[(int)Ware.Beast] = has(Ware.Beast); foreach (var g in AllGear) keep[(int)g] = all(g);      // weapons and armour in the bags stay there
        for (int k = BigFirst.Length - 1; k >= 0; k--)
        {
            var w = BigFirst[k]; if (IsGear(w)) continue; double each = Settler.Heft(w); int n = Math.Min(has(w), each <= 0 ? int.MaxValue : (int)Math.Max(0, room / each)), of = Shape(w).Of;
            for (; n > 0 && squares; n -= 1 + (n - 1) % of) { keep[(int)w] = n; Lay(x => keep[(int)x], on, out int over); if (over == 0) break; }
            keep[(int)w] = Math.Max(0, n); room -= keep[(int)w] * each;
        }
        return keep[..Callings.Wares];
    }
}

public sealed partial class Settler
{
    /// <summary>What they put on the cart that goes along with them with their own hands, by ware.</summary>
    internal int[]? Stowed;
    /// <summary>With a cart along: how many of each ware they have on their own body, the rest being on the cart.</summary>
    public int[] OnBody() => OnBody(Stowed);
    internal int[] OnBody(int[]? stowed) => Bags.OnTheBody(InBag, On, Measured, OnFoot + BySaddle - (Weight - Enum.GetValues<Ware>().Sum(w => Has(w) * Heft(w)) - Has(Stuff.Block) * Labour.Weight[(int)Stuff.Block]), stowed);
    /// <summary>About how many kilograms are on the cart they have along: all that goes in no bag, and what is more than a body carries.</summary>
    public int Hauls => !Hitched ? 0 : Math.Max(Weight - OnFoot, (int)Enum.GetValues<Ware>().Where(w => Bags.Shape(w).Of == 0).Sum(w => Has(w) * Heft(w)) + Has(Stuff.Block) * Labour.Weight[(int)Stuff.Block]);
}

public sealed partial class Chest
{
    /// <summary>For a cart: the way its shafts point, and the dressed blocks on it.</summary>
    public double Facing { get; init; } public int Blocks { get; internal set; }
    /// <summary>What is on it, in the kilograms of whoever has to move it.</summary>
    public int Load => (int)Math.Ceiling(Enum.GetValues<Ware>().Sum(w => Has(w) * Settler.Heft(w))) + Blocks * Labour.Weight[(int)Stuff.Block];
}

/// <summary>
/// A cart of somebody's own. By the shafts, or behind their ox or horse, it goes along and all that is on it is at hand. Set down, it is a thing on the
/// ground like a chest that does not shut: it stands where it was left, with its load, for its owner to come back to and for anybody else to go through.
/// </summary>
public sealed partial class Realm
{
    /// <summary>What a cart of one's own takes to make: planks, and half the life of a hammer.</summary>
    public const int PlanksForACart = (int)CartPlanks;
    public bool MakeCart(Settler who) { if (who.HasCart || !who.HasTool(Ware.Hammer) || !who.Spend(Ware.Plank, PlanksForACart)) return false; Blunts(who, 0.5, Ware.Hammer); who.HasCart = true; who.Touch(); return true; }
    /// <summary>Their cart, if it stands somewhere. A cart from before carts stood anywhere, or one just made, stands nowhere until it is set down.</summary>
    public Chest? CartOf(Settler who) => _chests.Find(c => c.Kind == Vessel.Cart && c.Keeper == who);

    /// <summary>Why they cannot take their cart along with this before it, in words, or null if they can.</summary>
    string? WhyNoCart(Settler who, Point? at, int holds)
    {
        if (!who.HasCart) return "You have no cart."; if (who.Hitched) return "You have it with you."; if (who.Riding) return "Not from the saddle.";
        if (CartOf(who) is not { } c) return null; if ((at ?? who.Stood) is not { } here || Map.Distance(here, c.At) > Chest.Near) return "Your cart is not here. It stands where you left it.";
        return who.Weight + c.Load > who.Limit + holds ? $"There are {c.Load} kg on it, and that is too much to move like this. Take some off, or put a beast before it." : null;
    }
    /// <summary>Why they cannot take it by the shafts, put an ox to it, or their horse.</summary>
    public string? WhyNoShafts(Settler who, Point? at = null) => WhyNoCart(who, at, Settler.ByHandOnTheCart);
    public string? WhyNoOx(Settler who, Point at) => WhyNoCart(who, at, Settler.OnTheCart) ?? (!InVillage(who, at, out var h) || h.Oxen < 1 ? "You have no ox here." : null);
    public string? WhyNoHorse(Settler who, Point? at = null) => !who.HasHorse ? "You have no horse." : !who.HorseWith ? "Your horse is not with you." : WhyNoCart(who, at, Settler.OnTheCart) ?? (who.HorseFed < 0.15 || who.HorseDry > 2 ? "Your horse is too weak for that." : null);

    /// <summary>Puts an ox of theirs before the cart.</summary>
    public bool Hitch(Settler who, Point at) { if (WhyNoOx(who, at) != null || !InVillage(who, at, out var h)) return false; h.Books.Oxen--; who.Hitched = true; return Fetched(who); }
    /// <summary>Puts their horse before the cart. It is with them, so that can be done anywhere.</summary>
    public bool HitchHorse(Settler who, Point? at = null) { if (WhyNoHorse(who, at) != null) return false; who.Hitched = who.ByHorse = true; who.RodeOn = Day; return Fetched(who); }
    /// <summary>Takes their cart by the shafts themselves, anywhere: a quarter of a tonne on it and no more, and slowly, so not far.</summary>
    public bool TakeShafts(Settler who, Point? at = null) { if (WhyNoShafts(who, at) != null) return false; who.Hitched = who.ByHand = true; return Fetched(who); }
    /// <summary>A cart put together out of the builder's pieces is a cart like any other: theirs, and by the shafts at once.</summary>
    public bool CartBuilt(Settler who) { if (who.HasCart) return false; who.HasCart = true; return TakeShafts(who); }

    /// <summary>What stood on the ground goes along now, and its load with it.</summary>
    bool Fetched(Settler who)
    {
        who.Touch(); if (CartOf(who) is not { } c) return true; _chests.Remove(c);
        who.Stowed = Enum.GetValues<Ware>().Select(c.Has).ToArray(); foreach (var w in Enum.GetValues<Ware>()) if (c.Has(w) is > 0 and var n) Give(who, c.At, w, n);
        if (c.Blocks > 0 && who.Take(Stuff.Block, c.Blocks) is var took && took < c.Blocks) LeaveLying(who, c.At, 0, c.Blocks - took);
        if (c.Coins > 0) who.Pocket(LotsOf(c, c.Coins)); return true;
    }

    /// <summary>Sets the cart down where they say, or takes the beast out from before it. What they do not carry themselves stays on it. An ox is only let go where it has its grass.</summary>
    public bool Unhitch(Settler who, Point at, double facing = 0)
    {
        if (!who.Hitched) return false; bool ox = !who.ByHand && !who.ByHorse; if (ox && (Village(at) is not { } s || HoldingOf(who) is { } h && h.Place != s.Id)) return false;
        if (ox) Hold(who, Village(at)!, at).Books.Oxen++; StandCart(who, at, facing); return true;
    }
    /// <summary>Their cart stands there from now on, with what their body does not carry.</summary>
    public void StandCart(Settler who, Point at, double facing)
    {
        if (!who.HasCart || CartOf(who) != null) return; who.Hitched = who.ByHand = who.ByHorse = false;
        var c = new Chest { Id = _chestIds++, Keeper = who, At = at, Kind = Vessel.Cart, Facing = facing }; _chests.Add(c); who.Touch(); var stowed = who.Stowed; who.Stowed = null; if (who.Weight <= who.Limit && who.Fits && stowed == null) return;
        c.Blocks = who.Has(Stuff.Block); if (c.Blocks > 0) who.Spend(Stuff.Block, c.Blocks); double goods = Enum.GetValues<Ware>().Sum(w => who.Has(w) * Settler.Heft(w));
        var keep = Bags.OnTheBody(who.InBag, who.On, who.Squares, who.Limit - (who.Weight - goods), stowed);
        foreach (var w in Enum.GetValues<Ware>()) if (who.Has(w) - keep[(int)w] is > 0 and var n && who.Spend(w, n)) c.Books.Stock[(int)w] += n;
    }
    /// <summary>Moves goods from their body to the cart they have along, or back if the number is below nought. Returns how many moved.</summary>
    public int Stow(Settler who, Ware w, int count)
    {
        if (!who.Hitched || w == Ware.Beast || count == 0) return 0; var keep = who.OnBody(); int each(int i) => who.Has((Ware)i) - keep[i]; var on = Enumerable.Range(0, Callings.Wares).Select(each).ToArray(); int k = (int)w, had = on[k];
        if (count > 0)
        {
            double load = on.Select((n, i) => n * Settler.Heft((Ware)i)).Sum() + who.Has(Stuff.Block) * Labour.Weight[(int)Stuff.Block], heft = Settler.Heft(w); int holds = who.ByHand ? Settler.ByHandOnTheCart : Settler.OnTheCart;
            on[k] += Math.Min(Math.Min(count, keep[k]), heft <= 0 ? int.MaxValue : (int)Math.Max(0, (holds - load) / heft)); if (on[k] == had) return 0; who.Stowed = on; who.Touch(); return on[k] - had;
        }
        for (int n = Math.Min(-count, had); n > 0; n--) { on[k] = had - n; if (who.OnBody(on)[k] < keep[k] + n) continue; who.Stowed = on; who.Touch(); return n; }
        return 0;
    }
    /// <summary>Lays goods down off the cart they have along and not out of their bags.</summary>
    public int LayDownOffTheCart(Settler who, Point at, Ware w, int count)
    {
        if (!who.Hitched || w == Ware.Beast) return 0; var keep = who.OnBody(); int on = who.Has(w) - keep[(int)w], n = LayDown(who, at, w, Math.Min(count, on)); if (n <= 0) return 0;
        var stowed = Enumerable.Range(0, Callings.Wares).Select(i => who.Has((Ware)i) - keep[i]).ToArray(); who.Stowed = stowed; return n;
    }
    /// <summary>Puts dressed blocks on a cart that stands by them, or takes them off if the number is below nought. Returns how many moved.</summary>
    public int MoveBlocks(Chest? c, Settler who, int count)
    {
        if (c is not { Kind: Vessel.Cart } || c.Keeper != who) return 0; int each = Labour.Weight[(int)Stuff.Block], n = count > 0 ? Math.Min(Math.Min(count, who.Has(Stuff.Block)), (int)((c.Room - c.Weight) / each)) : -Math.Min(-count, c.Blocks);
        if (n > 0) who.Spend(Stuff.Block, n); else if (n < 0) n = -who.Take(Stuff.Block, -n); c.Blocks += n; if (n != 0) who.Touch(); return n;
    }
}
