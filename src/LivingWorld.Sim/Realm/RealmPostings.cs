namespace LivingWorld.Sim;

public sealed partial class Family { [PerWare] internal int[]? _soldOn; }
public sealed partial class Settler
{
    int _across;
    /// <summary>Which of a household they are dealing with, or -1 for the household as one.</summary>
    public int Across { get => _across - 1; set => _across = value + 1; }
}

/// <summary>What a played person asks for in a place, and what of their own they lay down for it. The goods stay with the asking until it is met or called off.</summary>
public sealed class Posting
{
    public required Settler Who { get; init; } public required int Id { get; init; } public required int Place { get; init; }
    public Ware Want { get; init; } public Ware Wages { get; init; } public int Count { get; init; } public int Measure { get; init; }
    /// <summary>Somebody has brought it: it waits for whoever asked, and what they laid down has gone to whoever brought it.</summary>
    public bool Met { get; internal set; }
    /// <summary>Whoever asked has come by it some other way, so nobody is to bring it. What they laid down waits for them.</summary>
    public bool Off { get; internal set; } internal int Had;
}

/// <summary>
/// People ask for what they are low on and pay with what they have plenty of. A household's asking is a job on the <see cref="Board"/>; a played
/// person writes their own. Either is met by anybody who has it to spare, played or not.
/// </summary>
public sealed partial class Realm
{
    public const int PostingsAtOnce = 3;
    readonly List<Posting> _postings = new(); int _posted;
    public IReadOnlyList<Posting> Postings => _postings;

    int SpareOf(Family f, Ware w) => (int)(f.Stock[(int)w] - Keep(f, w, Eats(f), f.Fields.Count > 0));
    /// <summary>A household pays in the goods it has most over, if that covers it.</summary>
    RealmJob InGoods(RealmJob j)
    {
        if (j.Kind != TaskKind.Bring || j.Client < 0) return j; var f = Families[j.Client]; var m = Places[j.Place].Market; double best = 0;
        var paid = j;
        for (var w = Ware.Grain; w < Ware.Building; w++)
        {
            if (w == j.What || w == Ware.Beast || m.Price[(int)w] <= 0) continue; int over = SpareOf(f, w), n = (int)Math.Ceiling(j.Pay / m.Price[(int)w]);
            if (over >= n && n > 0 && over * m.Price[(int)w] > best) { best = over * m.Price[(int)w]; paid = j with { Wages = w, Measure = n }; }
        }
        return paid;
    }
    /// <summary>What a job pays, in words.</summary>
    public static string Wage(RealmJob j) => j.Measure > 0 ? Counted(j.Measure, j.Wages) : $"{j.Pay:N0} coins";

    public string Post(Settler who, Point at, Ware want, int count, Ware wages, int measure)
    {
        if (!_settlers.Contains(who) || PlaceAt(at) is not { } s) return "There is nobody here to ask.";
        if (want == wages || count is < 1 or > 100 || measure is < 1 or > 100 || Callings.Service(want) || Callings.Service(wages) || want == Ware.Beast || wages == Ware.Beast) return "That cannot be asked.";
        if (_postings.Count(p => p.Who == who) >= PostingsAtOnce) return "You are asking for as much as people will remember.";
        if (!who.Spend(wages, measure)) return $"You do not have {Counted(measure, wages)}.";
        _postings.Add(new() { Who = who, Id = ++_posted, Place = s.Id, Want = want, Count = count, Wages = wages, Measure = measure, Had = who.Has(want) }); who.Touch();
        return $"You let it be known in {s.Name}: {Counted(count, want)} for {Counted(measure, wages)}.";
    }
    /// <summary>Somebody else who has it with them hands it over and takes what was laid down.</summary>
    public string Supply(Settler who, Point at, int id)
    {
        if (_postings.Find(p => p.Id == id) is not { Met: false } p || Had(p) || p.Who == who || !_settlers.Contains(who)) return "That has been seen to.";
        if (PlaceAt(at)?.Id != p.Place) return "Not here.";
        if (!who.Spend(p.Want, p.Count)) return $"You do not have {Counted(p.Count, p.Want)}.";
        p.Met = true; Give(who, at, p.Wages, p.Measure); who.Touch(); p.Who.Touch(); return $"You hand it over, and take {Counted(p.Measure, p.Wages)}.";
    }
    /// <summary>Whoever asked takes what was brought, or calls it off and takes back what they laid down.</summary>
    public string Collect(Settler who, Point at, int id)
    {
        if (_postings.Find(p => p.Id == id) is not { } p || p.Who != who) return "That has been seen to.";
        if (PlaceAt(at)?.Id != p.Place) return "Not here.";
        var (w, n) = p.Met ? (p.Want, p.Count) : (p.Wages, p.Measure); _postings.Remove(p); Give(who, at, w, n); who.Touch(); return $"You take {Counted(n, w)}.";
    }

    bool Had(Posting p) { if (!p.Off && !p.Met && p.Who.Has(p.Want) >= p.Had + p.Count) { p.Off = true; p.Who.Touch(); } return p.Off; }

    /// <summary>What a household has of a thing, less what of it they are still going without.</summary>
    static double Have(Family f, Ware w) => f.Stock[(int)w] - f.Due[(int)w];
    /// <summary>Whether a job for goods has been overtaken: they have come by all of it some other way.</summary>
    bool Overtaken(Undertaking t) => t.Job is { Kind: TaskKind.Bring, Target: < 0, Client: >= 0 } j && Have(Families[j.Client], j.What) >= t.Had + j.Count;

    /// <summary>Whether a household is low on a thing. What they are low on they do not sell, at any price below what they would pay for it.</summary>
    bool Short(Family f, Ware w)
    {
        if (w == Ware.Log && (Season >= 2 ? 8 : 4) - f.Stock[(int)w] >= 3 || Callings.Food(w) && Larder(f) < Eats(f) * 1.5 || f.Due[(int)w] - f.Stock[(int)w] >= 1) return true;
        if (w == Ware.Plank && f.Home is { Complete: false } h && h.PlanksWanted(6) - f.Stock[(int)w] >= 2) return true;
        foreach (int k in f.Members) { var p = Souls[k]; if (w == Ware.Herb && p.Sick) return true; if (Callings.Of(p.Calling) is { } c) foreach (var (t, n) in c.Takes) if (t == w && f.Stock[(int)w] < n) return true; }
        return false;
    }
    /// <summary>How long after selling a thing a household asks for no more of it, so that nobody buys it off them to sell it back dearer.</summary>
    public const int SoldDays = 10;
    void Sold(Family f, Ware w) => (f._soldOn ??= new int[Callings.Wares])[(int)w] = Day + 1;
    bool JustSold(Family f, Ware w) => f._soldOn is { } on && on[(int)w] > 0 && Day + 1 - on[(int)w] < SoldDays;

    /// <summary>Only whoever heads a household, or is married to them, parts with all it has over. Anybody else of it parts with their own share.</summary>
    public bool SpeaksForAll(Family f, int soul) => soul < 0 || Head(f) is not { } head || head.Id == soul || head.Spouse == soul;
    int Share(Settler who, Family f, int over) => SpeaksForAll(f, who.Across) ? over : (over + Math.Max(1, Adults(f)) - 1) / Math.Max(1, Adults(f));

    /// <summary>
    /// Each morning a household with plenty of what a player asks for brings it, for what is offered.
    /// shortcut: households do not take up each other's goods jobs, they trade at market; adding it shifts how every land grows.
    /// </summary>
    void Barters()
    {
        foreach (var s in Places)
        {
            if (!s.Living) continue; var m = s.Market;
            Family? Has(Ware w, int n, int not) => s.Families.Where(i => i != not).Select(i => Families[i]).Where(f => !f.Gone && f.Members.Count > 0 && SpareOf(f, w) >= n).MaxBy(f => SpareOf(f, w));
            // A player's asking is met where what they laid down is worth no less than what they ask for.
            foreach (var p in _postings)
                if (!p.Met && !Had(p) && p.Place == s.Id && p.Measure * m.Price[(int)p.Wages] >= p.Count * m.Price[(int)p.Want] && Has(p.Want, p.Count, -1) is { } b && !Shuns(b, p.Who))
                { b.Stock[(int)p.Want] -= p.Count; b.Stock[(int)p.Wages] += p.Measure; p.Met = true; p.Who.Touch(); }
        }
    }
}
