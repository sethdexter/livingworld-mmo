namespace LivingWorld.Sim;

// Whose an inn is. The village's book decides (Structure.Owner keeps it, Structure.Landlord has bought it); the deed is a paper that says so.
// Called Title here because a Deed in Law.cs is what somebody did.
public sealed partial class Structure
{
    /// <summary>The played person who has bought it, while the household that keeps it goes on keeping it. Null if it is the keepers' own.</summary>
    public Settler? Landlord { get; internal set; }
    /// <summary>The day it was bought, and the landlord's share lying there for them to take.</summary>
    public int Bought; public long Rent;
    /// <summary>The household that kept it before its landlord took to running it, plus one, so that they can be asked back. 0 if none.</summary>
    public int KeptBy;
}
public sealed partial class Paper
{
    /// <summary>If it is a deed: the building's number plus one. 0 if it is none.</summary>
    public int Title;
}

public sealed partial class Realm
{
    /// <summary>The landlord's part of what the keepers take in a day. Claude's number.</summary>
    public const double LandlordsShare = 1.0 / 3;
    /// <summary>What its keepers would take for an inn: half as much again as it cost to put up there today.</summary>
    // shortcut: they sell to whoever pays this; let them weigh what the house brings them (RealmTravel.cs) when inns are fought over.
    public int InnAsks(Structure w) { var m = Places[w.Settlement].Market; return (int)Math.Ceiling(1.5 * (w.NeedPlanks * m.Price[(int)Ware.Plank] + w.NeedStone * m.Price[(int)Ware.Stone] + w.NeedDays * m.DaysPay)); }
    /// <summary>The inn somebody stands in or at, if any.</summary>
    public Structure? InnAt(Point at) => Works.Where(w => w.Done && w.Plan is "inn" or "waystation" && Map.Distance(w.Place.At, at) < 9).OrderBy(w => Map.Distance(w.Place.At, at)).FirstOrDefault();
    /// <summary>Why they cannot buy it, in words for them, or null if they can.</summary>
    public string? WhyNotBuy(Settler who, Structure w)
    {
        if (!_settlers.Contains(who) || !w.Done) return "";
        if (w.Landlord == who) return "It is yours already.";
        if (w.Landlord != null) return "It has been sold to somebody else.";
        if (w.Owner < 0 || Families[w.Owner].Gone) return "Nobody keeps it, so there is nobody to buy it of.";
        if (who.Coins < InnAsks(w)) return $"They would take {InnAsks(w):N0} coins for it.";
        return null;
    }
    /// <summary>Buys an inn of its keepers at the price shown. The coin goes to them, the book is changed, and they write out the deed. They go on keeping it.</summary>
    public bool BuyInn(Settler who, Structure w, int price)
    {
        if (WhyNotBuy(who, w) != null || price != InnAsks(w)) return false; var f = Families[w.Owner]; int hand = -2 - (Head(f)?.Id ?? 0);
        who.Pay(-price); f.Coins += price; w.Landlord = who; w.Bought = Day; w.Rent = 0;
        who.TakePaper(new Paper { Id = ++_paperIds, Day = Day, Writer = hand, Hand = hand, Skill = 1, Title = w.Id + 1, Text = $"Deed. {HouseName(w)} at {Places[w.Settlement].Name} is sold by the {NameOf(f)} family for {price} coins, and is the bearer's by the village's book." });
        who.Touch(); return true;
    }
    /// <summary>Takes the share that has come in.</summary>
    public long TakeRent(Settler who, Structure w) { if (w.Landlord != who) return 0; long n = w.Rent; w.Rent = 0; who.Pay(n); who.Touch(); return n; }
    /// <summary>What the keepers would give to have it back: four fifths of what they would ask, as far as their coin goes.</summary>
    public int InnBack(Structure w) => w.Owner >= 0 && !Families[w.Owner].Gone ? (int)Math.Min(Families[w.Owner].Coins, InnAsks(w) * 4 / 5) : 0;
    /// <summary>Sells it back to its keepers. The deed, if they still carry it, goes with it; what share lay there is paid out.</summary>
    public bool SellInn(Settler who, Structure w, int price)
    {
        if (w.Landlord != who || w.Owner < 0 || price != InnBack(w) || price <= 0) return false; var f = Families[w.Owner];
        f.Coins -= price; who.Pay(price + w.Rent); w.Rent = 0; w.Landlord = null; if (who.Papers.FirstOrDefault(p => p.Title == w.Id + 1) is { } deed) who.DropPaper(deed); who.Touch(); return true;
    }
    /// <summary>The landlord sends the keepers home and runs it: the bar behind the counter is theirs to serve over, with their own ale laid by in the house and whoever they hire.</summary>
    public bool RunInn(Settler who, Structure w)
    {
        if (w.Landlord != who || w.Owner < 0) return false; w.KeptBy = w.Owner + 1; w.Owner = -1;
        if (Rooms.OfPlan(w.Plan)?.Work is { } at) _bars.Add(new Bar { Id = _homeIds++, Keeper = who, At = Rooms.On(w.Place, at).At, Done = BarDays });
        who.Touch(); return true;
    }
    /// <summary>The household that kept it, if they can be asked back.</summary>
    public Family? KeptIt(Structure w) => w.KeptBy > 0 && w.KeptBy <= Families.Count && Families[w.KeptBy - 1] is { Gone: false } f ? f : null;
    /// <summary>Asks the old keepers back. The landlord's own bar there is given up.</summary>
    public bool KeepersBack(Settler who, Structure w)
    {
        if (w.Landlord != who || w.Owner >= 0 || KeptIt(w) is not { } f) return false; w.Owner = f.Id; w.KeptBy = 0;
        _bars.RemoveAll(b => { bool there = b.Keeper == who && Map.Distance(b.At, w.Place.At) < 9; if (there) b.Serves = false; return there; }); who.Touch(); return true;
    }
    /// <summary>Each evening the keepers lay the landlord's share of the day's takings aside, before the takings are counted afresh.</summary>
    void TitlesDay()
    {
        foreach (var w in Works)
        {
            if (w.Landlord == null || w.Owner < 0 || Families[w.Owner].Gone) continue; if (!_settlers.Contains(w.Landlord)) { w.Landlord = null; continue; }
            var f = Families[w.Owner]; long pay = Math.Min(f.Coins, (long)(f.Took * LandlordsShare)); if (pay > 0) { f.Coins -= pay; w.Rent += pay; }
        }
    }
}
