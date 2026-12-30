namespace LivingWorld.Sim;

/// <summary>What goes before a cart: nothing, whoever holds the shafts, an ox or a horse.</summary>
public enum Team : byte { None, Hand, Ox, Horse }

public sealed partial class Family
{
    /// <summary>The day their cart was last out for work, and who had it, what was on it in kilograms, what drew it, and whether it went out laden and not home.</summary>
    internal int HaulDay = -1, HaulMissed = -99, CartUsed; public int HaulsWho { get; internal set; } = -1; public double HaulsKg { get; internal set; } public Team HaulsBy { get; internal set; } public bool HaulsOut { get; internal set; }
}

/// <summary>
/// The household's cart on an ordinary day. Whoever has more to bring home than a back carries takes it, if it saves them walking: by the shafts, or behind the
/// ox or horse if that is not at the plough or on the road. There is one cart and one of them has it for the day. It wears with every metre, and those
/// who have none and would have used one buy the boards for it as a trader does.
/// </summary>
public sealed partial class Realm
{
    /// <summary>Nearer than this nobody gets the cart out.</summary>
    const double WorthACart = 25;
    /// <summary>Days with the cart to work or to market since the beginning.</summary>
    public int CartDays { get; private set; }

    /// <summary>
    /// The part of a free walker's pace somebody keeps with a cart. It is what a player keeps: theirs is reckoned from a rider's walk (<see cref="Settler.Swifter"/>,
    /// RideWalk in godot/Player.cs), which is over twice a walker's, and whoever leads a beast goes no faster than they walk.
    /// </summary>
    public static double CartPace(Team by, double kg) => by == Team.None ? 1 : Math.Min(1, RidersWalk / Map.WalksASecond * (1 - by switch { Team.Ox => Settler.OxCartSlow, Team.Horse => Settler.HorseCartSlow, _ => Settler.ShaftsSlow + Settler.ShaftsLaden * Math.Clamp(kg / Settler.ByHandOnTheCart, 0, 1) }));
    const double RidersWalk = 4.2;
    /// <summary>Who has the household's cart out on a day, or -1.</summary>
    public static int HasTheCart(Family f, int day) => f.HaulDay == day ? f.HaulsWho : -1;

    /// <summary>Whether somebody takes the cart for what they have to carry today, and how many walks there and back, reckoned at a free walker's pace, it comes to.</summary>
    /// <param name="walks">The walks it is on foot, as the trade reckons them.</param>
    double Carted(Soul p, Family f, double far, double kg, double walks, bool laden = false, int? on = null)
    {
        int day = on ?? Day; if (far < WorthACart || kg <= PackLoad || p.Years(day) < 14 || f.Trip != null || f.HaulDay == day) return walks;
        bool fresh = Strong(f) - f.Drawn > 0.4; var by = fresh && f.Horses > 0 ? Team.Horse : fresh && f.Oxen > 0 ? Team.Ox : Team.Hand;
        double holds = by == Team.Hand ? Settler.ByHandOnTheCart : Settler.OnTheCart, trips = Math.Ceiling(kg / holds), with = trips * (1 / CartPace(by, 0) + 1 / CartPace(by, kg / trips)) / 2;
        if (with >= Math.Max(walks, kg / PackLoad)) return walks;
        if (!f.HasCart) { f.HaulMissed = day; return walks; }
        f.HaulDay = day; f.HaulsWho = p.Id; f.HaulsKg = Math.Min(kg, holds); f.HaulsBy = by; f.HaulsOut = laden; CartDays++;
        if ((f.CartWorn += 2 * far * trips / CartLasts) >= 1) { f.HasCart = false; f.CartWorn = 0; }
        return Math.Min(walks, with);
    }
    /// <summary>A cart nobody of the household has needed for this many days is only in the way.</summary>
    const int CartIdles = 20;
    /// <summary>Whoever has had no use for their cart for weeks, and does not trade by road, breaks it up and keeps the boards that are still sound. Should they need one again, they make one.</summary>
    void BreaksUpTheCart(Family f)
    {
        if (!f.HasCart || f.Trip != null || Day - Math.Max(Math.Max(f.HaulDay, f.CartUsed), Math.Max(f.HaulMissed, f.MovedDay)) < CartIdles || f.Members.Exists(i => Souls[i].Calling == Job.Merchant)) return;
        f.HasCart = false; f.Stock[(int)Ware.Plank] += (float)((CartPlanks - 1) * Math.Max(0, 1 - f.CartWorn)); f.CartWorn = 0; CartsBroken++;
    }
    /// <summary>Carts broken up for their boards since the beginning.</summary>
    public int CartsBroken { get; private set; }
    bool WantsACart(Family f) => !f.HasCart && f.HaulMissed > Day - 12 && f.Coins > 6 * Places[f.Place].Market.DaysPay;

    /// <summary>Whoever builds away from home brings what goes up that day on the cart. A piece of a house weighs some 25 kilograms.</summary>
    internal void ToTheSite(Family f, int who, double far, int pieces) => Carted(Souls[who], f, far, 25 * pieces, 25 * pieces / PackLoad, true, Day - 1);

    /// <summary>A household whose cart is at home that day fetches the day's water in a barrel on it, if that saves them walking with the yoke.</summary>
    internal void ToTheWater(Family f, int who, double far) => Carted(Souls[who], f, far, WaterAHead * f.Members.Count, WaterAHead * f.Members.Count / Pails, false, Day - 1);

    /// <summary>Whoever minds the household's stall brings what they have to sell there on the cart, if it is more than an armful and the cart is at home.</summary>
    internal void ToTheStall(Family f, int who, double far)
    {
        double kg = 0, eats = Eats(f); for (int w = 0; w < (int)Ware.Building; w++) if (w != (int)Ware.Beast) kg += Math.Max(0, f.Stock[w] - Keep(f, (Ware)w, eats, false)) * Callings.Weighs[w];
        Carted(Souls[who], f, far, kg, kg / PackLoad, true, Day - 1);       // the land has turned the day by now: it is still the day they are up on
    }
}
