namespace LivingWorld.Sim;

public sealed partial class Settler
{
    internal int WorkedOn = -1; internal double Worked, Blunt;
    /// <summary>What part of today they still have the strength to work.</summary>
    public double DayLeft(int day) => WorkedOn == day ? Math.Max(0, 1 - Worked) : 1;
    /// <summary>A cart of their own, and whether an ox of theirs is before it. Then the cart carries what the back cannot.</summary>
    public bool HasCart { get; internal set; } public bool Hitched { get; internal set; }
    /// <summary>They have their cart by the shafts themselves: no beast before it, less on it, and slow going.</summary>
    public bool ByHand { get; internal set; }
    /// <summary>True if what is before the cart is their horse and not an ox.</summary>
    public bool ByHorse { get; internal set; }
    public const int OnTheCart = 600, OnTheRope = 4, ByHandOnTheCart = 250;
    /// <summary>What their cart takes as it is drawn now, in kilograms.</summary>
    public int CartHolds => ByHand ? ByHandOnTheCart : OnTheCart;
    /// <summary>How many kilograms they can take along.</summary>
    public int Limit => Labour.CarryLimit + (Hitched ? CartHolds : 0) + (HasHorse ? InTheBags : 0);
}

/// <summary>
/// The land and the beasts of somebody who is played, in one village: the strips they hold in its fields, the beasts they have on its grass, the oxen
/// they have broken in, and the heap at the side of their land where what is brought in lies until they fetch it.
/// </summary>
public sealed class Holding
{
    public required Settler Keeper { get; set; }
    internal readonly Family Books = new() { Id = -1 };
    public int Place => Books.Place;
    /// <summary>Where their things lie.</summary>
    public Point At { get; internal set; }
    public IReadOnlyList<Croft> Strips => Books.Fields;
    public int Beasts => (int)Books.Herd; public int Oxen => Books.Oxen;
    /// <summary>What is put by to pay whoever works for them.</summary>
    public long Purse => Books.Coins; public int Has(Ware w) => (int)(Books.Stock[(int)w] + 1e-3f);
    /// <summary>How many people they would have work for them tomorrow, the most they give one for the day, and how many came today.</summary>
    public int Hands { get; internal set; } public long Most { get; internal set; } public int Came { get; internal set; }
    /// <summary>What the village has asked for its hay since they last paid all of it.</summary>
    public double Owes { get; internal set; }
    /// <summary>The part of a day it takes to lead their oxen to water, where that is, and whether they did it themselves today.</summary>
    public double Watering { get; internal set; } public bool Led { get; internal set; }
    public Spring WaterFrom => Books.WaterFrom; public double WaterFar => Books.WaterFar; public int OxenDry => Books.OxenDry;
    /// <summary>What there is to tell about yesterday.</summary>
    public string Word { get; internal set; } = "";
    /// <summary>How many beasts they saw to themselves today, and the oxen they have the loan of today.</summary>
    internal double Minded, Lent; internal int LentOn = -1; internal readonly List<int> Lenders = new();
    internal bool Empty => Strips.Count == 0 && Beasts == 0 && Oxen == 0 && Purse == 0 && !Books.Stock.Any(n => n >= 1);
    /// <summary>How near they must be to put something on the heap or take it off.</summary>
    public const double Near = 25;
}

/// <summary>What the ground under somebody's feet is to them.</summary>
public enum Footing { None, Yours, Taken, Free, Beside, New }
/// <summary>A piece of ground: whose it is, and what taking it would cost. <paramref name="No"/> says why they cannot have it.</summary>
public readonly record struct Turf(Footing What, Croft? Strip, Common? In, bool High, long Price, int PaidTo, string? No)
{
    /// <summary>The corners of a strip that could be had, in order round it.</summary>
    public Point[]? Edge { get; init; }
}
/// <summary>The neighbours' oxen that somebody could have before their plough for a day, whose they are, and what those want for it.</summary>
public readonly record struct Loan(double Oxen, long Price, IReadOnlyList<(int Family, long Asks)> From);
/// <summary>What came of a spell of work.</summary>
public readonly record struct Spell(bool Done, string Say);

/// <summary>
/// Land and beasts for whoever is played, by the rules everybody lives by. They plough in the same fields, with real seed and at the pace of the oxen before
/// the plough. Their beasts eat the same grass. Neighbours lend, sell and work for them when it is worth it to them, and not for somebody they shun.
/// </summary>
public sealed partial class Realm
{
    readonly List<Holding> _holdings = new(); public IReadOnlyList<Holding> Holdings => _holdings;
    public Holding? HoldingOf(Settler who) => _holdings.Find(h => h.Keeper == who);
    /// <summary>The part of a day that goes by before they stop and stretch.</summary>
    public const double ASpell = 0.25;

    Holding Hold(Settler who, Settlement s, Point at)
    {
        if (HoldingOf(who) is { } h) return h;
        h = new Holding { Keeper = who, At = at }; h.Books.Place = s.Id; _holdings.Add(h); return h;
    }
    Settlement? Village(Point at) => Places.Where(s => s.Living && Map.Distance(s.Centre, at) < 1600).OrderBy(s => Map.Distance(s.Centre, at)).FirstOrDefault();
    /// <summary>Whether somebody stands where they can get at what is theirs: by the heap or on their own ground.</summary>
    public bool AtHolding(Settler who, Point at) => HoldingOf(who) is { } h && (Map.Distance(h.At, at) < Sim.Holding.Near || h.Strips.Any(x => StripAt(at) == x));
    Croft? StripAt(Point at)
    {
        foreach (var c in Commons) if (c.Covers(at)) { int i = (int)Math.Floor(c.Local(at).Across / c.Broad) - c.Low; return c.Strips[Math.Clamp(i, 0, c.Strips.Count - 1)]; }
        return null;
    }

    // ---- land ----

    /// <summary>What the ground here is to somebody: theirs, a neighbour's, free to take, room for one more strip beside a field, or ground nobody has ploughed.</summary>
    public Turf GroundAt(Settler who, Point at)
    {
        if (StripAt(at) is { } on)
        {
            if (on.Holder != null) return new(on.Holder.Keeper == who ? Footing.Yours : Footing.Taken, on, on.In, false, 0, -1, on.Holder.Keeper == who ? null : "Somebody else has this strip.");
            if (on.Family >= 0) return new(Footing.Taken, on, on.In, false, 0, -1, $"The {NameOf(Families[on.Family])} family ploughs this.");
            if (on.Trodden) return new(Footing.Taken, on, on.In, false, 0, -1, "People walk here every day. Nothing would grow.");
            return Offer(Footing.Free, on, on.In, false, on.Size, on.Rough, YieldOfFull(on)) with { Edge = on.Edge };
        }
        foreach (var c in CommonsNear(at, 12))
        {
            var (along, across) = c.Local(at); double top = (c.Low + c.Lines.Count - 1) * c.Broad, low = c.Low * c.Broad; bool high = across > top; double off = high ? across - top : low - across; if (off < 0 || off > c.Broad) continue;
            var (a, b) = high ? c.Lines[^1] : c.Lines[0]; if (along < a || along > b) continue;
            var room = RoomBeside(c, high); if (room == null) return new(Footing.Beside, null, c, high, 0, -1, "The field can grow no further on this side.");
            double size = room.Size; return Offer(Footing.Beside, null, c, high, size, Thick(at) * size, Croft.Yields * size * (0.3 + Land.Soil[Land.At(at)] / 255.0)) with { Edge = room.Edge };
        }
        if (Village(at) is not { } s) return new(Footing.None, null, null, false, 0, -1, "This is too far from any village. Nobody here would plough with you, or buy what you grew.");
        if (Map.Distance(at, s.Centre) < s.Streets.Reach + 8) return new(Footing.None, null, null, false, 0, -1, "This is where people build.");
        if (!Ploughable(at, null, CommonsNear(at, 130).ToList(), Houses.Where(h => !h.Gone && Map.Distance(h.Pitch.Middle, at) < 150).ToList(), Places.Where(p => p.Living && p.Wall != null).ToList())) return new(Footing.None, null, null, false, 0, -1, "Nothing would grow here, or it is in the way.");
        if (RoomFor(at) is not { } fresh) return new(Footing.None, null, null, false, 0, -1, "There is not room enough here to turn a plough.");
        return Offer(Footing.New, null, null, false, fresh.Size, fresh.Size * Thick(at), 0) with { Edge = fresh.Edge };

        Turf Offer(Footing what, Croft? x, Common? c, bool high, double size, double rough, double yields)
        {
            string? no = Refuses(who, c, size, rough, Village(at)); long price = 0; int to = -1;
            // Somebody who ploughs here and wants more land would have had it. They let it go for a part of what it would have brought them.
            if (no == null && c != null) foreach (int i in Sharers(c)) { var f = Families[i]; var s = Places[f.Place]; if (!f.Members.Exists(k => Souls[k].Calling == Job.Farmer) || !MoreLand(f, s)) continue; long asks = (long)Math.Ceiling(yields * s.Market.Price[(int)Ware.Grain] * 0.12); if (asks > price) { price = asks; to = i; } }
            return new(what, x, c, high, price, to, no);
        }
        double Thick(Point p) => Land.At(p) is >= 0 and var k ? Land.Trees[k] * Croft.Acre / (Land.Cell * Land.Cell) / LogsADay * 0.5 : 0;
    }
    IEnumerable<int> Sharers(Common c) => c.Strips.Where(x => x.Family >= 0).Select(x => x.Family).Distinct();
    /// <summary>Those who plough a field will not have somebody they shun among them, nor somebody who lets good ground lie.</summary>
    string? Refuses(Settler who, Common? c, double size, double rough, Settlement? s)
    {
        if (!_settlers.Contains(who) || s == null) return "Nobody here knows you.";
        if (HoldingOf(who) is { } h)
        {
            if (h.Place != s.Id) return $"Your land is in {Places[h.Place].Name}. Nobody can plough in two villages at once.";
            double days = size * Croft.SowDays / BySpade + rough; foreach (var x in h.Strips) if (x.Sown <= 0 || Season >= 2) days += x.Size * Croft.SowDays / PloughPace(Pulls(x.In)) + x.Rough;
            if (days > 30 * (1 + h.Hands)) return "You have as much as you could plough in a spring. Nobody will let good ground lie for you.";
        }
        double all = 0, shun = 0; if (c != null) foreach (var x in c.Strips) if (x.Family >= 0) { all += x.Size; if (Shuns(Families[x.Family], who)) shun += x.Size; }
        return shun > all * 0.5 ? "Those who plough here will not have you among them." : null;
    }
    /// <summary>Takes the ground they stand on, or breaks it. What grows there still has to come down. Null if there is no room or they may not.</summary>
    public Croft? TakeGround(Settler who, Point at)
    {
        var g = GroundAt(who, at); if (g.No != null || g.What is Footing.None or Footing.Yours or Footing.Taken || who.Coins < g.Price || Village(at) is not { } s) return null;
        var x = g.What switch { Footing.Free => g.Strip, Footing.Beside => Append(g.In!, g.High), _ => Begin(at, AlongTheSlope(at, 0)) }; if (x == null) return null;
        if (g.Price > 0) { who.Pay(-g.Price); var f = Families[g.PaidTo]; f.Coins += g.Price; f.Took += g.Price; Know(who, f.Id); }
        var h = Hold(who, s, x.At); if (h.Strips.Count == 0) h.At = Map.Between(x.Edge[0], x.Edge[3], 0.5); x.Holder = h; x.Family = -1; x.Idle = 0; h.Books.Fields.Add(x); who.Touch(); return x;
    }
    /// <summary>Lets a strip go. It lies there for whoever wants it.</summary>
    public bool LeaveGround(Settler who, Croft x) { if (x.Holder?.Keeper != who) return false; GiveUp(x); who.Touch(); return true; }

    /// <summary>How quick somebody is at rough work today, with how they are and with or without a tool.</summary>
    static double Able(Settler who) => Math.Clamp(who.Health / 100.0, 0.2, 1) * (who.DaysHungry > 0 ? 0.8 : 1) * (who.DaysDry > 0 ? 0.7 : 1) * (who.Has(Ware.Tool) > 0 ? 1 : 0.6) * Heart(who);
    /// <summary>A spell of work goes out of the day. Nought when the day is done.</summary>
    double Strength(Settler who, double part = ASpell)
    {
        if (who.WorkedOn != Day) { who.WorkedOn = Day; who.Worked = 0; }
        part = Math.Min(part, 1 - who.Worked); if (part < 0.01) return 0; double hand = part * Able(who); who.Worked += part; Blunts(who, 0.011 * part); who.Touch(); return hand;
    }
    static void Blunts(Settler who, double by) { if (who.Has(Ware.Tool) == 0) return; who.Blunt += by; if (who.Blunt < 1) return; who.Blunt -= 1; who.Spend(Ware.Tool, 1); }

    /// <summary>
    /// The oxen those who share a field would lend for a day. Each reckons the wear of the beast and the ploughing of their own it holds up, against what the
    /// borrower's oxen save them, and asks for the difference. So those who bring an ox to the field get the others' for little or nothing.
    /// </summary>
    public Loan Lends(Settler who, Croft x)
    {
        var from = new List<(int, long)>(); if (x.Holder is not { } h || h.Keeper != who) return new(0, 0, from); double mine = Strong(h.Books), has = mine, all = Pulls(x.In); long price = 0;
        var offers = new List<(double Each, int Family, double Oxen, double Asks)>();
        foreach (int i in Sharers(x.In))
        {
            var f = Families[i]; double oxen = Strong(f); if (oxen <= 0 || Shuns(f, who)) continue; var m = Places[f.Place].Market; double left = 0, share = 0; foreach (var y in f.Fields) { if (!y.Tired) left += (1 - y.Sown) * y.Size * Croft.SowDays; if (y.In == x.In) share += y.Size * Croft.SowDays; }
            int farmers = Math.Max(1, f.Members.Count(k => Souls[k].Calling == Job.Farmer)); double tight = Season != 0 ? 0 : Math.Clamp(left / PloughPace(all) / farmers / Math.Max(1, 30 - DayOfYear), 0, 1);
            double costs = oxen * m.Price[(int)Ware.Beast] / (OxYears * World.DaysPerYear) + m.DaysPay * tight * oxen / FullTeam * 0.6, saves = share * (1 / PloughPace(all - mine) - 1 / PloughPace(all)) / 30 * m.DaysPay;
            double asks = Math.Max(0, costs - saves) * (1.2 - 0.04 * Math.Min(5, who.DealingsWith(i))); offers.Add((asks / oxen, i, oxen, asks));
        }
        foreach (var o in offers.OrderBy(o => o.Each)) { if (has >= FullTeam) break; has += o.Oxen; long asks = (long)Math.Ceiling(o.Asks); price += asks; from.Add((o.Family, asks)); }
        return new(has - mine, price, from);
    }
    /// <summary>Has the neighbours' oxen for the rest of the day, for what they ask.</summary>
    public bool Borrow(Settler who, Croft x)
    {
        if (x.Holder is not { } h || h.Keeper != who || h.LentOn == Day) return false; var loan = Lends(who, x); if (loan.Oxen <= 0 || who.Coins < loan.Price) return false;
        foreach (var (i, asks) in loan.From) { who.Pay(-asks); Families[i].Coins += asks; Families[i].Took += asks; Know(who, i); }
        h.Lenders.Clear(); h.Lenders.AddRange(loan.From.Select(x => x.Family)); h.Lent = loan.Oxen; h.LentOn = Day; who.Touch(); return true;
    }
    public bool BorrowedToday(Holding h) => h.LentOn == Day;
    /// <summary>The oxen before their plough today.</summary>
    public double TeamOf(Holding h) => Strong(h.Books) + (h.LentOn == Day ? h.Lent : 0);
    /// <summary>How many days alone a strip still asks for in this season.</summary>
    public double DaysOn(Holding h, Croft x) => x.Rough + (Season == 0 ? (1 - x.Sown) * x.Size * Croft.SowDays / PloughPace(TeamOf(h)) : Season == 2 && x.Sown > 0 ? (1 - x.Reaped) * x.Size * Croft.ReapDays : 0);
    /// <summary>The grain it takes to sow what is still bare of a strip, and what it would bring in a fair year.</summary>
    public (int Seed, int Brings) Grows(Croft x) => ((int)Math.Ceiling((1 - x.Sown) * x.Size * SeedCorn - 0.01), (int)YieldOfFull(x));

    /// <summary>A spell of whatever the season asks for on the strip they stand on: clearing, ploughing and sowing, weeding or reaping.</summary>
    public Spell TillHere(Settler who, Point at)
    {
        if (StripAt(at) is not { } x || x.Holder is not { } h || h.Keeper != who) return new(false, "This is not your land."); var f = h.Books;
        if (who.DayLeft(Day) < 0.01) return new(false, "You have done a day's work. Your back will have no more of it until you have slept.");
        if (x.Rough > 0) { Grub(x, Strength(who), f); return new(true, x.Rough > 0 ? $"Trees and stumps come out. {Days(x.Rough)} more." : "The last stump is out. The wood lies on your heap."); }
        if (Season == 0)
        {
            if (x.Sown >= 1) return new(false, "It is ploughed and sown. Now it has to grow."); var (seed, _) = Grows(x); int lacks = Math.Min(who.Has(Ware.Grain), seed - h.Has(Ware.Grain)); if (lacks > 0 && who.Spend(Ware.Grain, lacks)) f.Stock[(int)Ware.Grain] += lacks;
            if (f.Stock[(int)Ware.Grain] < 0.5) return new(false, $"You have no grain to sow. This strip takes {seed} more.");
            double pace = PloughPace(TeamOf(h)) / (Croft.SowDays * x.Size), part = Seeds(f, x, Math.Min(1 - x.Sown, Strength(who) * pace)); x.Sown = Math.Min(1, x.Sown + part + 1e-9);
            return new(true, x.Sown >= 1 ? "The strip is ploughed and sown." : $"Ploughed and sown: {x.Sown * 100:0} of a hundred. {Days(DaysOn(h, x))} more, {TeamSays(TeamOf(h))}.");
        }
        if (x.Sown <= 0) return new(false, Season == 3 ? "The ground is hard. It is ploughed and sown in spring." : "Nothing was sown here. Ploughing is for spring.");
        if (Season == 1)
        {
            if (x.Tended >= Math.Min(3, DayOfYear * 0.1 - 2.9)) return new(false, "There is nothing to weed yet. Come back in some days."); x.Tended += Strength(who) / x.Size; return new(true, "You pull weeds and see the crows off.");
        }
        if (Season == 2)
        {
            if (x.Reaped >= 1) return new(false, "It is all in."); double part = Math.Min(1 - x.Reaped, Strength(who) / (Croft.ReapDays * x.Size)), grain = part * YieldOf(x); x.Reaped = Math.Min(1, x.Reaped + part + 1e-9); f.Stock[(int)Ware.Grain] += (float)grain; Places[h.Place].Market.MadeToday[(int)Ware.Grain] += grain;
            return new(true, x.Reaped >= 1 ? $"The last sheaf is on your heap. {h.Has(Ware.Grain)} grain lie there." : $"{grain:0} grain cut and carried to your heap. {Days(DaysOn(h, x))} more.");
        }
        return new(false, "The land is asleep. Nothing to do here until spring.");
        static string Days(double n) => n < 0.3 ? "Less than half a day" : n < 1.25 ? "About a day" : $"About {n:0.#} days"; static string TeamSays(double n) => n < 0.3 ? "by spade" : n < 1.5 ? "with one ox" : $"with {n:0} oxen";
    }

    // ---- the heap ----

    public int PutDown(Settler who, Point at, Ware w, int count) { if (Callings.Service(w) || w == Ware.Beast || !AtHolding(who, at)) return 0; int n = Math.Min(count, who.Has(w)); if (n <= 0 || !who.Spend(w, n)) return 0; HoldingOf(who)!.Books.Stock[(int)w] += n; return n; }
    public int PickUp(Settler who, Point at, Ware w, int count) { if (w == Ware.Beast || !AtHolding(who, at)) return 0; var h = HoldingOf(who)!; int n = who.Take(w, Math.Min(count, h.Has(w))); h.Books.Stock[(int)w] = Math.Max(0, h.Books.Stock[(int)w] - n); return n; }

    // ---- beasts ----

    /// <summary>Why a village would not have somebody's beasts on its grass, or null.</summary>
    public string? NoGrass(Settler who, Settlement s)
    {
        if (HoldingOf(who) is { } h && h.Place != s.Id) return $"What you have is in {Places[h.Place].Name}.";
        double all = 0, shun = 0; foreach (int i in s.Families) { var f = Families[i]; double n = Mouths(f); all += n; if (n > 0 && Shuns(f, who)) shun += n; }
        return shun > all * 0.5 ? "They will not have your beasts among theirs." : s.Flock >= 1 && s.Fat < 0.6 ? "There is not grass enough for the beasts they have." : null;
    }
    /// <summary>Turns beasts off the rope onto the grass of the village they are at, among everybody's.</summary>
    public int TurnOut(Settler who, Point at, int count)
    {
        if (!_settlers.Contains(who) || Village(at) is not { } s || NoGrass(who, s) != null) return 0; int n = Math.Min(count, who.Has(Ware.Beast)); if (n <= 0 || !who.Spend(Ware.Beast, n)) return 0;
        Hold(who, s, at).Books.Herd += n; return n;
    }
    bool InVillage(Settler who, Point at, out Holding h) { h = HoldingOf(who)!; return h != null && Village(at)?.Id == h.Place; }
    /// <summary>Takes beasts of their own on the rope, to sell or to lead somewhere.</summary>
    public int Lead(Settler who, Point at, int count) { if (!InVillage(who, at, out var h)) return 0; int n = who.Take(Ware.Beast, Math.Min(count, h.Beasts)); h.Books.Herd -= n; return n; }
    /// <summary>Breaks one in to the yoke, which takes half a day, or turns an ox out again.</summary>
    public bool BreakIn(Settler who, Point at)
    {
        if (!InVillage(who, at, out var h) || h.Beasts < 1 || h.Oxen >= FullTeam || who.DayLeft(Day) < 0.5) return false; Strength(who, 0.5); h.Books.Herd--; h.Books.Oxen++; return true;
    }
    public bool Unyoke(Settler who, Point at) { if (!InVillage(who, at, out var h) || h.Oxen < 1) return false; h.Books.Oxen--; h.Books.Herd++; who.Touch(); return true; }
    public bool Butcher(Settler who, Point at) { if (!InVillage(who, at, out var h) || h.Beasts < 1) return false; h.Books.Herd--; Meat(h, Places[h.Place].Market); who.Touch(); return true; }
    static void Meat(Holding h, Market m) { h.Books.Stock[(int)Ware.Meat] += (float)MeatAHead; h.Books.Stock[(int)Ware.Hide] += 1; m.MadeToday[(int)Ware.Meat] += MeatAHead; }
    /// <summary>Where a village's beasts graze today.</summary>
    public Point? Pasture(int place) => place >= 0 && place < Places.Count && GroundFor(Places[place], Wild.Grass, place) is { } g ? g.At : null;
    /// <summary>A spell of minding their own beasts. The wool and the milk are theirs then and not the herder's, and nothing strays.</summary>
    public Spell Mind(Settler who, Point at)
    {
        if (HoldingOf(who) is not { } h || Pasture(h.Place) is not { } grass || Map.Distance(grass, at) > 150) return new(false, "Your beasts are not here."); if (h.Beasts - h.Minded < 1) return new(false, "They have all been seen to today.");
        double hand = Strength(who); if (hand <= 0) return new(false, "You have done a day's work."); var s = Places[h.Place]; double n = Math.Min(Minds * hand, h.Beasts - h.Minded); h.Minded += n;
        double wool = n * Fleece(s) / Minds, cheese = n * Milk(s) / Minds * s.Fat * (Season == 3 ? 0.4 : 1.2); h.Books.Stock[(int)Ware.Wool] += (float)wool; h.Books.Stock[(int)Ware.Cheese] += (float)cheese; s.Market.MadeToday[(int)Ware.Wool] += wool; s.Market.MadeToday[(int)Ware.Cheese] += cheese;
        return new(true, $"You keep {n:0} together, and milk and shear what is ready.");
    }
    /// <summary>A day of a played person's beasts among the rest. Each lives, calves and dies whole. <paramref name="young"/> and <paramref name="dies"/> are what every beast here has to expect.</summary>
    void Kept(Holding h, Settlement s, double young, double dies, double seen, bool herders, double lacks)
    {
        var f = h.Books; var who = h.Keeper; var m = s.Market; int herd = h.Beasts, oxen = f.Oxen, born = 0, lost = 0, dead = 0; double minded = herd > 0 ? Math.Min(1, h.Minded / herd) : 0; h.Minded = 0;
        for (int i = 0; i < herd; i++)
        {
            bool mine = i < minded * herd; if (!mine && _rng.Chance(0.004 * (1 - s.Minded))) { lost++; continue; }
            if (_rng.Chance(i < f.HousedHerd ? dies * (1 - StallSaves) : dies)) { dead++; Meat(h, m); continue; }
            if (_rng.Chance(young * (mine ? 1 : seen * (herders ? 1 - HerdersPart : 1)))) born++;
        }
        f.Herd = herd - lost - dead + born; Ages(f, m, dies * (f.Stalls >= f.Oxen && f.Oxen > 0 ? 1 - StallSaves : 1), false);
        // Hay for one more is hay that somebody else's went without, and that costs them a beast. They want it made good, in coin or in kind.
        h.Owes += (h.Beasts + f.Oxen) * lacks * m.Price[(int)Ware.Beast]; long pays = Math.Min(who.Coins, (long)h.Owes); if (pays > 0) { who.Pay(-pays); s.Treasury += pays; h.Owes -= pays; }
        int taken = 0; if (h.Owes > m.Price[(int)Ware.Beast] && h.Beasts > 0) { f.Herd--; taken = 1; h.Owes = Math.Max(0, h.Owes - m.Price[(int)Ware.Beast]); Families[s.Families.Where(i => !Families[i].Gone).OrderBy(i => Families[i].Coins).First()].Herd++; }
        var word = new List<string>(); void Say(int n, string one, string many) { if (n > 0) word.Add(n == 1 ? one : string.Format(many, n)); }
        Say(born, "One of your beasts has young.", "{0} young are born to your beasts."); Say(lost, "One of your beasts strayed in the night.", "{0} of your beasts strayed in the night."); Say(dead, "One of your beasts died.", "{0} of your beasts died."); Say(oxen - f.Oxen, "An ox of yours has died.", "{0} oxen of yours have died."); Say(taken, "The village took a beast of yours for the hay you owed.", "");
        h.Word = $"{h.Word} {string.Join(" ", word)}".Trim();
    }

    /// <summary>Somebody hungry helps themselves in the night. Whether anybody saw, and says so to the one it belongs to, is another matter.</summary>
    void StealsFrom(Holding h, Family f, Soul p, Settlement s, double eats)
    {
        int w = 0; for (int k = 1; k <= (int)Ware.Cheese; k++) if (h.Books.Stock[k] * Callings.Feeds[k] > h.Books.Stock[w] * Callings.Feeds[w]) w = k; float n = (float)Math.Min(h.Books.Stock[w] * 0.3, eats * 3 / Callings.Feeds[w]);
        h.Books.Stock[w] -= n; f.Stock[w] += n; Thefts++; s.Stolen += 0.015 * n * s.Market.Price[w]; if (n < 0.5) return;
        bool told = _rng.Chance(Math.Min(0.8, 0.1 + 0.05 * s.Families.Count(i => h.Keeper.DealingsWith(i) > 0)));
        h.Word = $"{h.Word} {Math.Round(n):0} {Named((Ware)w)} went from your heap in the night.{(told ? $" A neighbour saw {p.Name} of the {NameOf(f)} family there. They are hungry." : "")}".Trim();
    }

    // ---- a cart ----

    /// <summary>What a cart of one's own takes to make: planks, and half the life of a tool.</summary>
    public const int PlanksForACart = (int)CartPlanks;
    public bool MakeCart(Settler who) { if (who.HasCart || who.Has(Ware.Tool) < 1 || !who.Spend(Ware.Plank, PlanksForACart)) return false; Blunts(who, 0.5); who.HasCart = true; who.Touch(); return true; }
    /// <summary>Puts an ox of theirs before the cart, or takes it out again. It must not be loaded with more than a back can carry then.</summary>
    public bool Hitch(Settler who, Point at) { if (!who.HasCart || who.Hitched || who.Riding || !InVillage(who, at, out var h) || h.Oxen < 1) return false; h.Books.Oxen--; who.Hitched = true; who.Touch(); return true; }
    /// <summary>Puts their horse before the cart. It is with them, so that can be done anywhere.</summary>
    public bool HitchHorse(Settler who) { if (!who.HasCart || who.Hitched || who.Riding || !who.HasHorse || who.HorseFed < 0.15 || who.HorseDry > 2) return false; who.Hitched = who.ByHorse = true; who.RodeOn = Day; who.Touch(); return true; }
    /// <summary>Takes their cart by the shafts themselves, anywhere: a quarter of a tonne on it and no more, and slowly, so not far.</summary>
    public bool TakeShafts(Settler who) { if (!who.HasCart || who.Hitched || who.Riding) return false; who.Hitched = who.ByHand = true; who.Touch(); return true; }
    /// <summary>A cart put together out of the builder's pieces is a cart like any other: theirs, and by the shafts at once.</summary>
    public bool CartBuilt(Settler who) { if (who.HasCart) return false; who.HasCart = true; return TakeShafts(who); }
    public bool Unhitch(Settler who, Point at) { if (who.ByHand) { if (who.Weight > who.Limit - Settler.ByHandOnTheCart) return false; who.Hitched = who.ByHand = false; who.Touch(); return true; } if (who.ByHorse) { if (who.Weight > who.Limit - Settler.OnTheCart) return false; who.Hitched = who.ByHorse = false; who.Touch(); return true; } if (!who.Hitched || who.Weight > Labour.CarryLimit || Village(at) is not { } s || HoldingOf(who) is { } h && h.Place != s.Id) return false; who.Hitched = false; Hold(who, s, at).Books.Oxen++; who.Touch(); return true; }

    // ---- others' work ----

    /// <summary>Asks for so many people to come and work the land from tomorrow, for no more than so much a day each, out of the purse.</summary>
    public bool SeekHands(Settler who, int hands, long most) { if (HoldingOf(who) is not { } h || hands < 0 || hands > 12 || most < 0 || most > 1_000_000) return false; h.Hands = hands; h.Most = most; who.Touch(); return true; }
    public long FillPurse(Settler who, long coins) { if (HoldingOf(who) is not { } h) return 0; long n = coins > 0 ? Math.Min(coins, who.Coins) : -Math.Min(-coins, h.Purse); who.Pay(-n); h.Books.Coins += n; return n; }
    /// <summary>About what the readiest here would want for a day in the fields.</summary>
    public int HandsAsk(Settlement s) => (int)Math.Ceiling(Able(s).Where(p => p.Calling != Job.Guard).Select(Asks).DefaultIfEmpty(s.Market.DaysPay).Min());
    /// <summary>What a played person wants done in the fields tomorrow, among what everybody else wants.</summary>
    void Wants(Holding h, List<Need> into)
    {
        h.Came = 0; if (h.Hands == 0 || h.Purse <= 0) return; Croft? next = null; double left = 0, weeds = 0;
        // The first of them goes out with the beasts, if there are any that nobody has seen to.
        int herds = h.Beasts - h.Minded >= 1 ? 1 : 0; if (herds > 0) into.Add(new(h.Books, Chore.Herd, h.Most, null, null, Job.None, h));
        foreach (var x in h.Strips) { double part = Season == 0 ? x.Tired ? 0 : 1 - x.Sown : Season == 2 && x.Sown > 0 ? 1 - x.Reaped : 0; if (Season == 1 && x.Rough <= 0) { if (Overgrown(x) > 0) { weeds += Overgrown(x) * x.Size; next ??= x; } continue; } if (part * x.Size + x.Rough < 0.02 || Season == 0 && x.Rough <= 0 && h.Books.Stock[(int)Ware.Grain] < 0.5) continue; left += part * x.Size * 6 + x.Rough; next = x; }
        bool weed = left <= 0; if (weed) left = weeds;
        // There is no sense in more of them than there are days of work.
        for (int n = 0; next != null && n < Math.Min(h.Hands - herds, Math.Ceiling(left * 1.4)); n++) into.Add(new(h.Books, weed ? Chore.Weed : Season == 2 && next.Rough <= 0 ? Chore.Harvest : Chore.Plough, h.Most, next, null, Job.None, h));
    }

    // ---- a day of it ----

    void HoldingsDay()
    {
        foreach (var h in _holdings)
        {
            // What lies out in the open goes twice as fast as in a larder.
            for (int w = 0; w <= (int)Ware.Cheese; w++) h.Books.Stock[w] *= (float)(Callings.Lasts[w] * Callings.Lasts[w]);
            if (!Places[h.Place].Living && Places.Where(s => s.Living).OrderBy(s => Map.Distance(s.Centre, h.At)).FirstOrDefault() is { } next) { h.Word = $"Nobody lives by your land any more. What you had there is looked after in {next.Name}."; h.Books.Place = next.Id; if (h.Strips.Count == 0) h.At = Near(next.Centre, next.Streets.Reach + 20, h.Books.Place); }
        }
        foreach (var who in _settlers) if (who.Hitched && !who.ByHorse && !who.ByHand && _rng.Chance(1 / (OxYears * World.DaysPerYear))) { who.Hitched = false; who.Take(Ware.Meat, (int)MeatAHead); who.Touch(); }
        _holdings.RemoveAll(h => h.Empty);
    }
}
