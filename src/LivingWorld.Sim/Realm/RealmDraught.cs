namespace LivingWorld.Sim;

public sealed partial class Family
{
    /// <summary>Beasts broken to the yoke. They draw the plough and the cart, and give neither milk nor young.</summary>
    public int Oxen;
    /// <summary>How much of a day their oxen have been at work today, all of them counted together, and whose plough they went before last.</summary>
    internal double Drawn; internal int Drove = -1;
}

public sealed partial class Settlement
{
    /// <summary>What part of the beasts that go out to graze are sheep. The rest are cows.</summary>
    public double Sheep = 0.5;
}

/// <summary>
/// Beasts that work, and what sorts people keep. A plough goes as fast as the oxen before it, and those who plough one field put theirs together. A cart
/// goes nowhere without one. An ox is a beast somebody chose to break in instead of milking or selling it, because the days it saves are worth more to them.
/// </summary>
public sealed partial class Realm
{
    /// <summary>What goes under the plough in a day by spade alone, and what each ox adds, up to a full team.</summary>
    const double BySpade = 0.6, EachOx = 0.25, FullTeam = 4;
    /// <summary>Years an ox works, the wool and cheese of a herder's day with only sheep, and the cheese with only cows on the best grass.</summary>
    const double OxYears = 8, FleeceADay = 0.9, EweCheese = 2, CowCheese = 3.2;

    double Strong(Family f) => f.Trip != null ? 0 : f.Oxen * Math.Clamp(Places[f.Place].Fat * 1.25, 0.4, 1) + HorsePull(f);
    /// <summary>The oxen that those who plough a field have between them, with those of one more family if it is not among them yet.</summary>
    double Pulls(Common x, Family? with = null)
    {
        double all = 0; bool among = with == null;
        for (int i = 0; i < x.Strips.Count; i++) { int f = x.Strips[i].Family; if (f < 0) { if (x.Strips[i].Holder is { } h && x.Strips.Find(q => q.Holder == h) == x.Strips[i]) all += Strong(h.Books); continue; } bool seen = false; for (int k = 0; k < i && !seen; k++) seen = x.Strips[k].Family == f; if (seen) continue; all += Strong(Families[f]); among |= with?.Id == f; }
        return among ? all : all + Strong(with!);
    }
    /// <summary>
    /// The oxen one ploughman here can put before the plough for so much of the day. A family's own go before its own plough first. The rest are shared out
    /// among as many as have lately ploughed here in a day, and one that has been at work since dawn is not to be had at noon.
    /// </summary>
    double Yoked(Common x, Family f, double days, double lent = 0)
    {
        if (days <= 0) return 0; double own = Math.Max(0, Strong(f) - f.Drawn), all = own + lent, fair = (Pulls(x, f) + lent) / Math.Max(1, x.Ploughs); foreach (var g in Teams(x)) if (g != f && f.Id >= 0) all += Math.Max(0, Strong(g) - g.Drawn);
        return Math.Min(FullTeam, Math.Min(all / days, Math.Max(own / days, fair)));
    }
    /// <summary>They have been at the plough: a family's own first, and the others' for what those could not do.</summary>
    void Drew(Common x, Family f, int who, double oxDays)
    {
        x.Today.Add(who); foreach (var g in Teams(x).OrderBy(g => g != f)) { if (oxDays <= 1e-6 || f.Id < 0 && g != f) break; double n = Math.Min(oxDays, Math.Max(0, Strong(g) - g.Drawn)); if (n <= 0) continue; g.Drawn += n; g.Drove = who; oxDays -= n; }
    }
    /// <summary>Those who have strips in a field and oxen to plough it with.</summary>
    IEnumerable<Family> Teams(Common x)
    {
        for (int i = 0; i < x.Strips.Count; i++)
        {
            var q = x.Strips[i]; if (q.Free) continue; bool seen = false; for (int k = 0; k < i && !seen; k++) seen = !x.Strips[k].Free && x.Strips[k].Family == q.Family && x.Strips[k].Holder == q.Holder; if (seen) continue;
            var f = q.Holder?.Books ?? Families[q.Family]; if (f.Draws) yield return f;
        }
    }
    /// <summary>How many days' work a family's oxen have done at the plough today.</summary>
    public double OxDays(Family f) => f.Drawn;
    void Outspan()
    {
        foreach (var f in Families) { f.Drawn = 0; f.Drove = -1; } foreach (var c in Commons) if (c.Today.Count > 0) { c.Ploughs += 0.4 * (c.Today.Count - c.Ploughs); c.Today.Clear(); }
        // What was lent to a played person this morning, or went before their own plough, is not there for others.
        foreach (var h in _holdings) { h.Word = ""; h.Books.Drawn = h.Keeper.WorkedOn == Day ? Strong(h.Books) * Math.Min(1, h.Keeper.Worked + h.Keeper.EasedToday) : 0; h.Books.Drove = -1; if (h.LentOn == Day) foreach (int i in h.Lenders) Families[i].Drawn = Strong(Families[i]); }
    }
    static double PloughPace(double oxen) => BySpade + EachOx * Math.Min(FullTeam, oxen);

    /// <summary>What one more ox would be worth to a family in a year, in coins: the days it would save them at the plough, and the loads it would draw.</summary>
    double WorthOfAnOx(Family f, Market m)
    {
        double days = 0; foreach (var x in f.Fields) { double fair = Pulls(x.In) / Math.Max(1, x.In.Ploughs), own = Strong(f); days += Croft.SowDays * x.Size * (1 / PloughPace(Math.Max(own, fair)) - 1 / PloughPace(Math.Max(own + 1, fair + 1 / Math.Max(1, x.In.Ploughs)))); }
        double worth = days * m.DaysPay; if (!f.Draws && f.HasCart && f.Members.Exists(i => Souls[i].Calling == Job.Merchant)) worth += 20 * m.DaysPay; return worth;
    }
    /// <summary>They break in a beast of their own, or buy one for it, when it would save more than it would have brought. And they turn out one that has no work.</summary>
    void Yoke(Family f, Market m)
    {
        if ((Day + f.Id) % 6 != 0 || f.Trip != null || f.Oxen >= FullTeam) return;
        double worth = WorthOfAnOx(f, m), price = m.Price[(int)Ware.Beast], brings = World.DaysPerYear * CheeseAHead * m.Price[(int)Ware.Cheese] + YoungAYear * price;
        if (f.Oxen > 0 && f.Fields.Count == 0 && worth <= 0 && !f.Members.Exists(i => Souls[i].Calling == Job.Merchant)) { f.Oxen--; f.Herd++; return; }
        if (worth * (0.75 + 0.5 * Own(f.Id, 1, 99)) < brings) return;
        if (f.Herd >= 1) { f.Herd--; f.Oxen++; return; }
        if (f.Coins < price * 1.5) return; var got = new float[Callings.Wares]; double before = m.UnmetToday[(int)Ware.Beast]; Buy(f, null, m, Ware.Beast, 1, Math.Min(f.Coins * 0.6, Math.Max(price, worth)), into: got); m.UnmetToday[(int)Ware.Beast] = Math.Min(m.UnmetToday[(int)Ware.Beast], before + 0.15);
        f.Herd += got[(int)Ware.Beast]; if (f.Herd >= 1) { f.Herd--; f.Oxen++; }
    }
    /// <summary>An ox grows old, or dies of want like the rest, and is eaten when there is nothing else.</summary>
    void Ages(Family f, Market m, double dies, bool starving)
    {
        for (int n = f.Oxen; n > 0; n--) if (_rng.Chance(dies + 1 / (OxYears * World.DaysPerYear))) Slaughter();
        if (starving && f.Herd < 1 && f.Oxen > 0 && f.Trip == null) Slaughter();
        void Slaughter() { f.Oxen--; f.Stock[(int)Ware.Meat] += (float)MeatAHead; f.Stock[(int)Ware.Hide] += 1; m.MadeToday[(int)Ware.Meat] += MeatAHead; }
    }

    // ---- sheep or cows ----

    /// <summary>Cows want good grass, and sheep live on any.</summary>
    static double Milk(Settlement s) => EweCheese * s.Sheep + CowCheese * (0.5 + 0.5 * s.Lie.Grass) * (1 - s.Sheep);
    static double Fleece(Settlement s) => FleeceADay * s.Sheep;
    /// <summary>They breed from the sort that pays, so that a village turns from one to the other over years.</summary>
    void Breeds(Settlement s, Market m)
    {
        if (s.Lie.Grass <= 0) { double most = 1, sum = 0; foreach (var g in s.Lie.Grounds[(int)Wild.Grass]) sum += WildStock.Full(Wild.Grass, g.Stretch); for (int i = 0; i < WildStock.Side * WildStock.Side; i++) most = Math.Max(most, WildStock.Full(Wild.Grass, i)); s.Lie.Grass = Math.Clamp(sum / Math.Max(1, s.Lie.Grounds[(int)Wild.Grass].Count) / most, 0.05, 1); }
        if (s.Sheep <= 0) s.Sheep = 0.5;
        double ewe = FleeceADay * m.Price[(int)Ware.Wool] + EweCheese * m.Price[(int)Ware.Cheese], cow = CowCheese * (0.5 + 0.5 * s.Lie.Grass) * m.Price[(int)Ware.Cheese];
        s.Sheep = Math.Clamp(s.Sheep + 0.03 * s.Sheep * (1 - s.Sheep) * (ewe - cow) / Math.Max(1, Math.Max(ewe, cow)), 0.03, 0.97);
    }
}
