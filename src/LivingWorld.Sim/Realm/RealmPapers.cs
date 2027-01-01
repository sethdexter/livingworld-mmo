namespace LivingWorld.Sim;

/// <summary>
/// A paper: words somebody wrote, in a hand. It is a thing. It is carried, handed over, taken with a pack, falls with whoever carried
/// it and can be torn up. Whoever holds it can read it, and nobody else. A hand can be copied by one who has a true paper in it to copy
/// from; how well, depends on how much they have written.
/// A sheet uses hide or cloth. Handwriting is represented by the author and copying skill.
/// </summary>
public sealed partial class Paper
{
    public int Id, Day; public string Text = "";
    /// <summary>Who wrote it and whose hand it is in, as settlers' numbers. They differ on a forgery.</summary>
    public int Writer = -1, Hand = -1;
    /// <summary>Whose wax seal is pressed on it (settler number), or -1 if unsealed. Copying a hand does not copy the seal.</summary>
    public int Seal = -1;
    /// <summary>How well a copied hand was done, 0 to 1.</summary>
    public float Skill;
    /// <summary>If it is a will: whom it names, as a settler's number, and which of the testator's lives it was written in. Otherwise -1.</summary>
    public int Wills = -1, Life, HeirLife;
    /// <summary>If it is a slip on a stall: the ware it releases to its bearer (-1 if it is no slip), how many, and the stall's number.</summary>
    public int Releases = -1, Count, Stall;
    /// <summary>If it is a pass: the place it lets a stranger go about, plus one (0 if it is no pass). A guard's hand is minus two, less the guard's number.</summary>
    public int Pass;
    /// <summary>Whether that pass also lets its bearer keep a stall in the place.</summary>
    public bool Trades;
    /// <summary>If it is a letter to be carried: whom it is for, plus one (0 if it is none), and what goes with it for the carrier.</summary>
    public int For; public long Fee;
    public bool Forged => Writer != Hand;
}

public sealed partial class Settler
{
    List<Paper>? _papers;   // a land kept from before has none
    // Use hide first, then cloth.
    internal Ware SheetMaterial => Has(Ware.Hide) > 0 ? Ware.Hide : Ware.Cloth;
    public bool HasSheet => Has(SheetMaterial) > 0;
    internal bool UseSheet() => Spend(SheetMaterial, 1);
    /// <summary>The papers they carry.</summary>
    public IReadOnlyList<Paper> Papers => _papers ??= new();
    internal void TakePaper(Paper p) { (_papers ??= new()).Add(p); Version++; }
    internal bool DropPaper(Paper p) { bool had = (_papers ??= new()).Remove(p); if (had) Version++; return had; }
    /// <summary>How many papers they have written. A practised hand copies another's better, and sees a copy sooner.</summary>
    public int Penned { get; internal set; }
}

public sealed partial class Realm
{
    /// <summary>A played scribe: a writing desk of their own, and letters, wills and notes written for whoever they speak to.</summary>
    public bool HasDesk(Settler who) => _benches.Exists(x => x.Keeper == who && x.Job == Job.Scribe && x.Gear.Ready);
    public const int WritesAgain = 10, RecordsEvery = 10;
    readonly Dictionary<int, int> _wroteFor = new();   // household, and the day
    readonly Dictionary<int, int> _recorded = new();   // village, and the day

    /// <summary>A parent of theirs living in another village, who would be written to.</summary>
    public Soul? KinAway(int soul)
    {
        var p = Souls[soul]; if (p.Family < 0) return null;
        foreach (int k in new[] { p.Mother, p.Father }) if (k >= 0 && Souls[k] is { Alive: true } q && q.Family >= 0 && Families[q.Family] is { Gone: false } g && g.Place != Families[p.Family].Place) return q;
        return null;
    }
    /// <summary>Whether their household deals for a living, and so has books to be written up.</summary>
    public bool HasBooks(int soul) => Souls[soul].Family is >= 0 and var f && Families[f].Members.Exists(i => Souls[i] is { Alive: true, Calling: Job.Merchant or Job.Grocer or Job.Innkeeper });

    string? NoWriting(Settler who, Soul p) => !HasDesk(who) || !p.Alive || p.Family < 0 ? "You cannot." :
        _wroteFor.TryGetValue(p.Family, out int day) && Day - day < WritesAgain ? "Their house has nothing more to be written just now." :
        !who.HasSheet ? "You have nothing to write on. A hide or length of cloth makes a sheet." : null;
    /// <summary>A sheet used, the household's coins taken, and the hand a little more practised (which also makes a better forger).</summary>
    long Penwork(Settler who, Soul p, double days)
    {
        var f = Families[p.Family]; var m = Places[f.Place].Market; double skill = who.CraftSkill(Job.Scribe);
        long pay = Math.Min(f.Coins, (long)(m.DaysPay * days * (0.5 + skill) + m.Price[(int)who.SheetMaterial])); if (pay <= 0 || !who.UseSheet()) return 0;
        _wroteFor[p.Family] = Day; f.Coins -= pay; Know(who, p.Family); Practised(who); who.Penned++; return pay;
    }
    void Practised(Settler who) { double skill = who.CraftSkill(Job.Scribe); who.Crafts[Job.Scribe] = skill + 0.01 * Math.Max(0, 1.4 - skill); who.Touch(); }

    public string WriteFor(Settler who, int soul, bool books)
    {
        var p = Souls[soul]; if (NoWriting(who, p) is { } no) return no; if (books && !HasBooks(soul)) return "They have no books to write up.";
        long pay = Penwork(who, p, books ? 0.6 : 0.25); if (pay <= 0) return "They cannot pay you."; who.Pay(pay);
        return books ? $"You write up their books and bills. They pay you {pay:N0}." : $"You write what {p.Name} tells you. They pay you {pay:N0}.";
    }

    /// <summary>A letter to kin far off: paid for the writing now, and for the carrying by whoever brings it there.</summary>
    public string WriteLetter(Settler who, int soul)
    {
        var p = Souls[soul]; if (NoWriting(who, p) is { } no) return no; if (KinAway(soul) is not { } kin) return "They have nobody far off to write to."; if (who.Papers.Count >= PapersAtMost) return "You carry as many papers as you can keep in order.";
        long pay = Penwork(who, p, 0.25); if (pay <= 0) return "They cannot pay you."; who.Pay(pay);
        var from = Places[Families[p.Family].Place]; var to = Places[Families[kin.Family].Place]; var f = Families[p.Family];
        long carry = Math.Min(f.Coins, (long)(from.Market.DaysPay * (0.1 + 2 * Map.Distance(from.Centre, to.Centre) / (Walk * WorkHours)))); f.Coins -= carry; int me = _settlers.IndexOf(who);
        who.TakePaper(new Paper { Id = ++_paperIds, Day = Day, Text = $"To {kin.Name} in {to.Name}, from {p.Name} of {from.Name}.", Writer = me, Hand = me, Life = who.Lives, Skill = 1, For = kin.Id + 1, Fee = carry });
        return $"You write {p.Name}'s letter to {kin.Name}. They pay you {pay:N0}, and {carry:N0} goes with it to whoever takes it to {to.Name}.";
    }
    public Paper? LetterFor(Settler who, int soul) => who.Papers.FirstOrDefault(p => p.For == soul + 1);
    public string GiveLetter(Settler who, int soul)
    {
        if (LetterFor(who, soul) is not { } l || !Souls[soul].Alive || !who.DropPaper(l)) return "You have no letter for them.";
        who.Pay(l.Fee); Know(who, Souls[soul].Family); who.Touch(); return $"{Souls[soul].Name} takes the letter, and you have the {l.Fee:N0} that came with it.";
    }

    // The head's clerk: the post lasts while that head leads.
    public bool ClerkOf(Settler who, Settlement s) => s.Leader >= 0 && s.Clerk == _settlers.IndexOf(who) && s.ClerkTo == s.Leader;
    public string AskClerk(Settler who, int soul)
    {
        var p = Souls[soul]; if (!HasDesk(who) || p.Family < 0 || Places[Families[p.Family].Place] is var s && s.Leader != soul) return "You cannot.";
        if (IsPlayed(soul)) return "You cannot."; if (s.ClerkTo == soul && s.Clerk >= 0 && s.Clerk < _settlers.Count && s.Clerk != _settlers.IndexOf(who)) return "They have a clerk already.";
        if (who.CraftSkill(Job.Scribe) < 0.5 && who.Penned < 3) return "\"Write a few things for people first, and then ask me.\"";
        s.Clerk = _settlers.IndexOf(who); s.ClerkTo = soul; Know(who, p.Family); who.Touch(); return $"\"You are my clerk, then.\" You write up the records of {s.Name} and carry its writs.";
    }
    /// <summary>The tax this household kept back when last it was asked, if they did.</summary>
    TaxCall? Unpaid(Settler who, int soul) => Souls[soul].Family is >= 0 and var f && ClerkOf(who, Places[Families[f].Place]) ? Places[Families[f].Place].TaxCalls.Find(c => c.Family == f && c.Said is TaxSaid.Hides or TaxSaid.Refuses && c.Paid < c.Asked) : null;
    public bool OwesWrit(Settler who, int soul) => Unpaid(who, soul) != null;
    /// <summary>Few stand against the head's writ: they pay into the village chest, and the clerk has a tenth.</summary>
    public string ServeWrit(Settler who, int soul)
    {
        if (Unpaid(who, soul) is not { } c) return "There is no writ against them.";
        var f = Families[c.Family]; var s = Places[f.Place]; long got = Math.Min(f.Coins, c.Asked - c.Paid); if (got <= 0) return "They have nothing to pay with.";
        if (!who.UseSheet()) return "You have nothing to write the writ on. A hide or length of cloth makes a sheet.";
        f.Coins -= got; c.Paid += got; c.Said = TaxSaid.Pays; long cut = got / 10; s.Treasury += got - cut; who.Pay(cut); Practised(who); who.Penned++;
        return $"You read them the writ. They pay {got:N0} into the chest of {s.Name}, and {cut:N0} of it is yours.";
    }

    readonly HashSet<int> _deeded = new();   // houses that have a deed
    public bool WantsDeed(int soul) => Souls[soul].Family is >= 0 and var f && Families[f].Home is { Complete: true } h && !_deeded.Contains(Houses.IndexOf(h));
    public string WriteDeed(Settler who, int soul)
    {
        var p = Souls[soul]; if (NoWriting(who, p) is { } no) return no; if (!WantsDeed(soul)) return "They have no house that wants a deed.";
        long pay = Penwork(who, p, 1); if (pay <= 0) return "They cannot pay you."; who.Pay(pay); _deeded.Add(Houses.IndexOf(Families[p.Family].Home!));
        return $"You draw up a deed to their house. They pay you {pay:N0}.";
    }

    public string? WhyNoRecords(Settler who, Point at) =>
        !HasDesk(who) ? "You have no writing desk." : PlaceAt(at) is not { } s ? "There is no village here to keep records of." :
        _recorded.TryGetValue(Places.IndexOf(s), out int day) && Day - day < RecordsEvery ? $"The village's records are up to date for another {RecordsEvery - (Day - day)} days." :
        s.Leader >= 0 && !ClerkOf(who, s) ? $"{Souls[s.Leader].Name} leads here. Ask to be their clerk first." :
        !who.HasSheet ? "The village's records want a hide or length of cloth to be written on." : null;
    /// <summary>Who was born, who died and what is owed, set down for the village, which pays from its chest.</summary>
    public string KeepRecords(Settler who, Point at)
    {
        if (WhyNoRecords(who, at) is { } no) return no; var s = PlaceAt(at)!;
        long pay = Math.Min(Math.Max(0, s.Treasury), (long)(s.Market.DaysPay * (0.5 + who.CraftSkill(Job.Scribe)) * (ClerkOf(who, s) ? 2 : 1))); if (pay <= 0 || !who.UseSheet()) return "The village chest is empty.";
        _recorded[Places.IndexOf(s)] = Day; s.Treasury -= pay; who.Pay(pay); Practised(who); who.Penned++;
        return $"You write up the records of {s.Name}. {pay:N0} from the village chest is yours.";
    }

    int _paperIds;
    /// <summary>How many papers somebody can carry, and how long one can be.</summary>
    public const int PapersAtMost = 12, PaperHolds = 200;
    /// <summary>How well somebody copies a hand, and how sharp their eye for a copy is, by what they have written.</summary>
    public static double HandOf(int penned) => Math.Min(0.95, 0.2 + 0.05 * penned);
    string Called(int settler) => settler <= -2 && -2 - settler < Souls.Count ? Souls[-2 - settler].Name : settler >= 0 && settler < _settlers.Count && PersonOf(_settlers[settler]) is { } p ? p.Name : "somebody";

    /// <summary>Writes a paper. In another's hand it needs a true paper of theirs to copy from, carried.</summary>
    public Spell Write(Settler who, string text, Paper? copying = null)
    {
        if (!_settlers.Contains(who)) return new(false, ""); text = text.Replace('[', '(').Replace(']', ')').Trim(); if (text.Length == 0) return new(false, "There is nothing to write."); if (text.Length > PaperHolds) text = text[..PaperHolds];
        if (who.Papers.Count >= PapersAtMost) return new(false, "You carry as many papers as you can keep in order."); int me = _settlers.IndexOf(who), hand = me;
        // A copy can be made from a copy, and is no better than it. A hand from a life that has ended is nobody's now.
        if (copying != null) { if (!who.Papers.Contains(copying) || copying.Hand == me || copying.Hand < 0 || copying.Hand >= _settlers.Count || copying.Life != _settlers[copying.Hand].Lives) return new(false, "You need a paper in their own hand to copy from."); hand = copying.Hand; }
        if (!who.UseSheet()) return new(false, "You have nothing to write on. A hide or length of cloth makes a sheet.");
        bool sealed_ = copying == null && (who.Has(Ware.Quill) > 0 || who.Stood is { } at && _benches.Exists(x => x.Keeper == who && x.Job == Job.Scribe && x.Gear.Ready && Map.Distance(x.At, at) <= AtTheBench));
        who.TakePaper(new Paper { Id = ++_paperIds, Day = Day, Text = text, Writer = me, Hand = hand, Seal = sealed_ ? me : -1, Life = _settlers[hand].Lives, Skill = (float)Math.Min(HandOf(who.Penned), copying is { Forged: true } ? copying.Skill : 1) }); who.Penned++; if (copying != null) who.Forgings++; who.Touch();
        return new(true, hand == me ? "You write it out. It is a paper now, and whoever holds it can read it." : $"You write it out in {Called(hand)}'s hand, as well as you can.");
    }
    public bool TearUp(Settler who, int id) { if (who.Papers.FirstOrDefault(p => p.Id == id) is not { } p || !who.DropPaper(p)) return false; who.Touch(); return true; }
    /// <summary>One hands a paper to another who stands by them.</summary>
    public bool HandPaper(Settler from, Settler to, int id)
    {
        if (!_settlers.Contains(from) || !_settlers.Contains(to) || from == to || to.Papers.Count >= PapersAtMost || from.Papers.FirstOrDefault(p => p.Id == id) is not { } p || !from.DropPaper(p)) return false;
        to.TakePaper(p); from.Touch(); to.Touch(); return true;
    }
    /// <summary>Lays a paper in a chest they may use, or takes one out.</summary>
    public bool LayPaper(Chest? c, Settler who, int id) { if (!Uses(who, c) || !c.Shuts && c.Kind != Vessel.Basket || who.Papers.FirstOrDefault(p => p.Id == id) is not { } p || !who.DropPaper(p)) return false; c.Papers.Add(p); who.Touch(); return true; }
    public bool LiftPaper(Chest? c, Settler who, int id) { if (!Uses(who, c) || who.Papers.Count >= PapersAtMost || c.Papers.FirstOrDefault(p => p.Id == id) is not { } p || !c.Papers.Remove(p)) return false; who.TakePaper(p); who.Touch(); return true; }
    /// <summary>Whether a reader sees that a paper is not in the hand it claims: the one whose hand it claims always does, others by their own practice against the copier's.</summary>
    public bool SeesThrough(Settler reader, Paper p) => p.Forged && (_settlers.IndexOf(reader) == p.Hand || HandOf(reader.Penned) > p.Skill);
    /// <summary>A paper as whoever holds it reads it.</summary>
    public string Reads(Settler reader, Paper p)
    {
        int me = _settlers.IndexOf(reader); bool seen = SeesThrough(reader, p);
        string seal = p.Seal >= 0 ? $" Sealed in wax by {Called(p.Seal)}." : "";
        return $"{(p.Hand == me && !p.Forged ? "In your own hand" : p.Writer == me ? $"In {Called(p.Hand)}'s hand, by you" : $"In {Called(p.Hand)}'s hand")}, {(Day - p.Day <= 0 ? "written today" : Day - p.Day == 1 ? "a day old" : $"{Day - p.Day} days old")}: \u201c{p.Text}\u201d" + ManualLine(p) + WritLine(p) + seal + (seen && p.Writer != me ? " The hand is not quite theirs: somebody copied it." : "");
    }

    /// <summary>
    /// A slip on a stall: its keeper writes that the bearer is to be given so many of a ware. The clerk who minds the stall reads it and
    /// counts them out to whoever brings it, and keeps the slip. So it can be given away, sold, lost or taken, and whoever holds it
    /// collects. One written in the keeper's hand by somebody else passes too if it is good enough; if not, the clerk keeps it and has seen
    /// who brought it.
    /// </summary>
    public Spell WriteSlip(Settler who, Booth b, Ware w, int n, Paper? copying = null) => WriteSlip(who, b, (int)w, n, copying);
    /// <summary>What a slip releases when it is drawn on the till and not on the shelf: coins.</summary>
    public const int CoinSlip = 255;
    public const double StallReach = 2.8;
    static string Released(int what) => what == CoinSlip ? "coins" : Named((Ware)what);
    public Spell WriteSlip(Settler who, Booth b, int what, int n, Paper? copying = null)
    {
        if (!_settlers.Contains(who) || !b.Stands || n <= 0 || n > 100_000 || what < 0 || what != CoinSlip && (what >= Callings.Wares || Callings.Service((Ware)what))) return new(false, ""); int keeper = _settlers.IndexOf(b.Keeper);
        if (copying == null ? b.Keeper != who : copying.Hand != keeper) return new(false, "Only the stall's keeper can write a slip on it, or somebody with their hand to copy.");
        var wrote = Write(who, $"Give the bearer {n} {Released(what)} from my stall at {Places[b.Place].Name}. {Called(keeper)}", copying); if (!wrote.Done) return wrote;
        var slip = who.Papers[^1]; slip.Releases = what; slip.Count = n; slip.Stall = b.Id; return new(true, copying == null ? "You write the slip. Whoever brings it to your clerk is given the goods." : wrote.Say);
    }
    /// <summary>The stall a slip is drawn on, if it still stands and somebody minds it who can read the slip.</summary>
    public Booth? Honours(Paper p) => p.Releases >= 0 && p.Count > 0 && _booths.FirstOrDefault(b => b.Id == p.Stall && b.Stands) is { Clerk: >= 0 } b && Souls[b.Clerk].Alive ? b : null;
    /// <summary>Brings a slip to the clerk. Returns what was said, and the wrong if the clerk saw it was false.</summary>
    public Spell Redeem(Settler bearer, int id, Point at)
    {
        if (!_settlers.Contains(bearer) || bearer.Papers.FirstOrDefault(p => p.Id == id) is not { Releases: >= 0, Count: > 0 } p) return new(false, "You have no such slip."); if (Honours(p) is not { } b) return new(false, "Nobody is minding that stall to read it."); if (b.Plot is not { } plot || Map.Distance(at, plot) > StallReach) return new(false, "Bring the slip to the stall.");
        int keeper = _settlers.IndexOf(b.Keeper); if (p.Hand != keeper || p.Life != b.Keeper.Lives) return new(false, "The clerk does not know the hand, and gives it back."); bearer.DropPaper(p);
        if (p.Forged && p.Skill <= ClerkSees) return new(false, "The clerk reads it twice, keeps it, and says it is false. " + Wronged(CrimeKind.Theft, bearer, b.Keeper, at, p.Releases == CoinSlip ? p.Count : (long)(p.Count * Places[b.Place].Market.Price[p.Releases]), new List<int> { b.Clerk }).Say);
        if (p.Releases == CoinSlip) { long paid = Math.Min(p.Count, b.Till); b.Books.Coins -= paid; bearer.Pay(paid); bearer.Touch(); b.Keeper.Touch(); return new(true, paid == 0 ? "The clerk reads it and keeps it, but the till is empty." : $"The clerk reads it, keeps it, and counts out {paid:N0} coins from the till."); }
        var w = (Ware)p.Releases;
        int n = bearer.Take(w, Math.Min(p.Count, b.Has(w))); b.Books.Stock[p.Releases] -= n; bearer.Touch(); b.Keeper.Touch();
        return new(true, n == 0 ? $"The clerk reads it and keeps it, but there is no {Named(w)} left to give." : $"The clerk reads it, keeps it, and counts out {n} {Named(w)}.");
    }

    /// <summary>How much a true paper to lay beside it sharpens a reader's eye.</summary>
    public const double SampleHelps = 0.4;
    /// <summary>
    /// Lays two papers that claim one hand side by side. Whether the reader sees that two people wrote them goes by the reader's practice,
    /// helped by having both to look at, against the worse of the copies. It does not say which of the two is the true one.
    /// </summary>
    public string Compare(Settler reader, Paper doubtful, Paper sample)
    {
        if (!reader.Papers.Contains(doubtful) || !reader.Papers.Contains(sample) || doubtful == sample || doubtful.Hand != sample.Hand) return "There is nothing to lay beside it.";
        if ((doubtful.Seal == doubtful.Hand) != (sample.Seal == sample.Hand)) return "One bears their wax seal and the other does not.";
        double copied = Math.Min(doubtful.Forged ? doubtful.Skill : 1, sample.Forged ? sample.Skill : 1);
        return doubtful.Writer != sample.Writer && (SeesThrough(reader, doubtful) || SeesThrough(reader, sample) || (float)(HandOf(reader.Penned) + SampleHelps) > (float)copied) ? "Side by side they are not the same hand. One of them was copied; which, the papers do not say." : "Side by side they are the same hand, as far as you can tell.";
    }

    // ---- a village's own rule: strangers pay a toll and carry a pass ----

    /// <summary>What a pass costs, how many days it is good for, and how afraid a place must be before its guards ask for one.</summary>
    public const long Toll = 20; public const int PassDays = 10; public const double AsksPassesAbove = 0.5;
    /// <summary>
    /// Nobody decrees it. Where a place has been robbed or fears what is outside it, its guards take to stopping whoever is not of the
    /// place, and stop again when the fear has gone. This is what that guard would ask of them just now, if anything.
    /// </summary>
    public long? TollAsked(Settler who, int guard)
    {
        if (!_settlers.Contains(who) || guard < 0 || guard >= Souls.Count || Souls[guard] is not { Alive: true, Calling: Job.Guard, Family: >= 0 } g) return null; int place = Families[g.Family].Place;
        return FearOfStrangers(Places[place]) > AsksPassesAbove && !OfThePlace(who, place) && !(who.PassSeen == Day + 1 && who.PassSeenAt == place + 1) ? TollFor(who) : null;
    }
    /// <summary>The toll falls on goods too: a coin more for every so many things carried in. Whoever would not pay it has to get past unseen.</summary>
    public const int GoodsACoin = 5;
    public long TollFor(Settler who) { long goods = who.Has(Stuff.Block); foreach (var w in Enum.GetValues<Ware>()) if (!Callings.Service(w)) goods += who.Has(w); return Math.Max(Toll + goods / GoodsACoin, who.TollQuotedOn == Day + 1 ? who.TollQuoted : 0); }
    /// <summary>A guard has seen what they carry and named the toll: for the rest of the day it is not less, whatever they set down.</summary>
    public void QuoteToll(Settler who) { who.TollQuoted = TollFor(who); who.TollQuotedOn = Day + 1; }
    bool OfThePlace(Settler who, int place) => PersonOf(who) is { Family: >= 0 } me && Families[me.Family].Place == place;
    /// <summary>How afraid a place must be before strangers are sent off its streets at night, and the hours that covers.</summary>
    public const double CurfewAbove = 0.7; public static bool AfterDark(double hour) => hour >= 22 || hour < 5;
    /// <summary>Whether that guard would send them indoors just now: a very frightened place, at night, somebody not of it, not already dealt with tonight.</summary>
    /// <summary>For trying things out and for pictures, and given by a host only when it is started with --outfit: a bow and a long bow, arrows, mail, cloth for paper and a dose of poison.</summary>
    /// <summary>For the pictures only: a fed horse for a newcomer, or, with nobody named, for a few households with a herder and none.</summary>
    public void OutfitHorse(Settler? who = null)
    {
        if (who != null) { who.HasHorse = true; who.HorseFed = 1; who.HorseDry = 0; who.HorseDrank = true; who.Touch(); return; }
        foreach (var f in Families.Where(f => f.Horses == 0 && f.Members.Exists(i => Souls[i] is { Alive: true } p && (p.Calling == Job.Herder || p.Acting == Job.Herder))).Take(6)) { f.Horses++; f.Fed = 1; }
    }
    public void Outfit(Settler who) { who.Take(Ware.Log, 3); who.Take(Ware.Lantern, 1); who.Take(Ware.Candle, 2); who.Gain(Arm.Bow); who.Gain(Arm.Dagger); who.Gain(Arm.Longbow); who.Arrows += 24; PutOn(who, Armour.Mail, 0); who.Take(Ware.Cloth, 3); who.Doses++; who.Touch(); }

    /// <summary>Whether this guard keeps the night watch these days and sleeps by day: two in five do, by turns of six days.</summary>
    public bool NightWatch(Soul p, int day) => p.Doing == Doing.Work && p.Acting == Job.Guard && Own(p.Seed, day / 6, 89) < 0.4 && Places[Families[p.Family].Place].Families.Sum(i => Families[i].Members.Count(k => Souls[k] is { Alive: true, Calling: Job.Guard })) > 1;

    /// <summary>Where a guard of a place afraid of strangers stands post: on the road to one of its two nearest neighbours, just past the last houses, looking out. Null where nobody fears strangers or no road leads anywhere.</summary>
    public (Point At, Point Looks)? PostOf(Settlement s, int guard)
    {
        if (FearOfStrangers(s) <= AsksPassesAbove) return null;
        // Behind a palisade the way in is a gate: just outside it and to one side, so that the gateway stays open.
        if (s.Wall is { Gates.Count: > 0 } wall) { var g = wall.Gates[guard % wall.Gates.Count]; var by = new Point(g.At.X + 1.2 * Math.Cos(g.Facing) + 1.8 * Math.Cos(g.Facing + Math.PI / 2), g.At.Y + 1.2 * Math.Sin(g.Facing) + 1.8 * Math.Sin(g.Facing + Math.PI / 2)); return (by, new(by.X + 12 * Math.Cos(g.Facing), by.Y + 12 * Math.Sin(g.Facing))); }
        var others = Places.Where(o => o != s && o.Living).OrderBy(o => Map.Distance(o.Centre, s.Centre)).Take(2).ToList(); if (others.Count == 0) return null;
        var path = Way(s.Centre, others[guard % others.Count].Centre, s); double out_ = Math.Min(TownPlan.Length(path), s.Streets.Reach + 8);
        return (TownPlan.Along(path, out_), TownPlan.Along(path, Math.Min(TownPlan.Length(path), out_ + 12)));
    }

    public bool Curfew(Settler who, int guard, double hour) => AfterDark(hour) && _settlers.Contains(who) && guard >= 0 && guard < Souls.Count && Souls[guard] is { Alive: true, Calling: Job.Guard, Family: >= 0 } g && Families[g.Family].Place is var place && FearOfStrangers(Places[place]) > CurfewAbove && !OfThePlace(who, place) && SafeConductFor(who, place) == null && !(who.CurfewSeen == NightOf(hour) && who.CurfewSeenAt == place + 1);
    /// <summary>One night is one night across midnight: the small hours belong to the evening before.</summary>
    int NightOf(double hour) => Day + (hour < 5 ? 1 : 2);
    /// <summary>They were told, and are still out. It is held against them, once a night.</summary>
    public Spell OutAfterDark(Settler who, int guard, double hour)
    {
        if (!Curfew(who, guard, hour)) return new(true, ""); who.CurfewSeen = NightOf(hour); who.CurfewSeenAt = Families[Souls[guard].Family].Place + 1;
        Wronged(CrimeKind.Rule, who, guard, 0, 0, 0, new List<int> { guard }); return new(false, "You were told. That will be held against you.");
    }
    /// <summary>Whether that guard would have them put their weapon up: a wary place, somebody not of it with a weapon in hand, not already dealt with today.</summary>
    public bool BansArms(Settler who, int guard) => who.ArmInHand && _settlers.Contains(who) && guard >= 0 && guard < Souls.Count && Souls[guard] is { Alive: true, Calling: Job.Guard, Family: >= 0 } g && Families[g.Family].Place is var place && FearOfStrangers(Places[place]) > AsksPassesAbove && !OfThePlace(who, place) && SafeConductFor(who, place) == null && !(who.ArmsSeen == Day + 1 && who.ArmsSeenAt == place + 1);
    /// <summary>They were told, and still have it out. It is held against them, once a day.</summary>
    public Spell ArmedStill(Settler who, int guard)
    {
        if (!BansArms(who, guard)) return new(true, ""); who.ArmsSeen = Day + 1; who.ArmsSeenAt = Families[Souls[guard].Family].Place + 1;
        Wronged(CrimeKind.Rule, who, guard, 0, 0, 0, new List<int> { guard }); return new(false, "You were told. That will be held against you.");
    }
    /// <summary>
    /// The same toll, of one of the land's own who is away from home: their household pays the guard's. Whether it was owed and paid.
    /// </summary>
    public bool TollOn(int traveller, int guard)
    {
        if (traveller < 0 || traveller >= Souls.Count || guard < 0 || guard >= Souls.Count || Souls[traveller] is not { Alive: true, Clan: < 0, Family: >= 0, Played: false } t || Souls[guard] is not { Alive: true, Calling: Job.Guard, Family: >= 0 } g || t.Calling == Job.Guard) return false;
        var from = Families[t.Family]; var to = Families[g.Family]; if (from.Place == to.Place || FearOfStrangers(Places[to.Place]) <= AsksPassesAbove || t.Years(Day) < 16) return false;
        long pays = Math.Min(Toll, Math.Max(0, from.Coins)); from.Coins -= pays; to.Coins += pays; return true;
    }
    /// <summary>The newest pass they carry for a place that has not run out.</summary>
    public Paper? PassFor(Settler who, int place) => SafeConductFor(who, place) ?? who.Papers.Where(p => p.Pass == place + 1 && Day - p.Day <= PassDays).OrderByDescending(p => p.Day).FirstOrDefault();
    /// <summary>Pays a guard the toll. The guard writes the pass, and the coins go to the guard's household.</summary>
    public Spell BuyPass(Settler who, int guard)
    {
        if (guard >= 0 && guard < Souls.Count && Souls[guard].Family is >= 0 and var gf && WhyExiled(who, Families[gf].Place) is { } exiled) return new(false, exiled);
        if (TollAsked(who, guard) is not { } toll) return new(false, "Nobody asks a toll of you here."); if (who.Papers.Count >= PapersAtMost) return new(false, "You carry as many papers as you can keep in order."); if (who.Coins < toll) return new(false, $"The toll is {toll:N0} coins. You have not got it.");
        var g = Souls[guard]; int place = Families[g.Family].Place; who.Pay(-toll); Families[g.Family].Coins += toll;
        who.TakePaper(new Paper { Id = ++_paperIds, Day = Day, Text = $"Let the bearer go about {Places[place].Name} for {PassDays} days. {g.Name}", Writer = -2 - guard, Hand = -2 - guard, Pass = place + 1, Skill = 1 }); who.Touch();
        return new(true, $"You pay {toll:N0} coins. {g.Name} writes you a pass, good for {PassDays} days.");
    }
    /// <summary>
    /// What a place asks just now of somebody who is not of it, in words, as anybody there would tell them: nothing if it has no guard
    /// to hold anybody to it, or is not afraid, or they belong there.
    /// </summary>
    public List<string> RulesFor(Settler who, int place)
    {
        var rules = new List<string>(); if (place < 0 || place >= Places.Count || OfThePlace(who, place)) return rules; double fear = FearOfStrangers(Places[place]); if (fear <= AsksPassesAbove || GuardOf(place) is not (>= 0 and var guard)) return rules;
        if (PassFor(who, place) != null) rules.Add("you carry its pass"); else if (TollAsked(who, guard) is { } toll) rules.Add($"its guards ask a toll of {toll:N0} coins for a pass, by what you carry in"); rules.Add("no stranger goes with a weapon in hand"); rules.Add(who.Papers.Any(p => p.Trades && p.Pass == place + 1 && Day - p.Day <= PassDays) ? "you carry its permit to trade" : $"a stall needs a permit, {Permit:N0} coins from a guard");
        if (fear > CurfewAbove) rules.Add("strangers are to be indoors from ten at night till five"); return rules;
    }
    /// <summary>What a permit to trade costs a stranger.</summary>
    public const long Permit = 100;
    int GuardOf(int place) { for (int i = 0; i < Souls.Count; i++) if (Souls[i] is { Alive: true, Calling: Job.Guard, Family: >= 0 } g && Families[g.Family].Place == place) return i; return -1; }
    /// <summary>What that guard would ask for a permit to keep a stall in their place, if strangers need one there just now.</summary>
    public long? PermitAsked(Settler who, int guard) => _settlers.Contains(who) && guard >= 0 && guard < Souls.Count && Souls[guard] is { Alive: true, Calling: Job.Guard, Family: >= 0 } g && Families[g.Family].Place is var place && FearOfStrangers(Places[place]) > AsksPassesAbove && !OfThePlace(who, place) && !who.Papers.Any(p => p.Trades && p.Pass == place + 1 && Day - p.Day <= PassDays) ? Permit : null;
    /// <summary>Pays a guard for a permit: a pass that also lets its bearer trade.</summary>
    public Spell BuyPermit(Settler who, int guard)
    {
        if (guard >= 0 && guard < Souls.Count && Souls[guard].Family is >= 0 and var gf && WhyExiled(who, Families[gf].Place) is { } exiled) return new(false, exiled);
        if (PermitAsked(who, guard) is not { } asks) return new(false, "Nobody asks a permit of you here."); if (who.Papers.Count >= PapersAtMost) return new(false, "You carry as many papers as you can keep in order."); if (who.Coins < asks) return new(false, $"A permit is {asks:N0} coins. You have not got it.");
        var g = Souls[guard]; int place = Families[g.Family].Place; who.Pay(-asks); Families[g.Family].Coins += asks;
        who.TakePaper(new Paper { Id = ++_paperIds, Day = Day, Text = $"Let the bearer go about {Places[place].Name} and keep a stall there for {PassDays} days. {g.Name}", Writer = -2 - guard, Hand = -2 - guard, Pass = place + 1, Trades = true, Skill = 1 }); who.Touch();
        return new(true, $"You pay {asks:N0} coins. {g.Name} writes you a permit, good for {PassDays} days.");
    }
    /// <summary>
    /// Why they may not put up a stall in a place, if its own rule stands in the way: a wary place with a guard lets no stranger trade
    /// without a permit. A poor copy shown is kept and held against them.
    /// </summary>
    public string? WhyNoStall(Settler who, int place)
    {
        if (WhyExiled(who, place) is { } exiled) return exiled;
        if (place < 0 || place >= Places.Count || OfThePlace(who, place) || FearOfStrangers(Places[place]) <= AsksPassesAbove || GuardOf(place) is not (>= 0 and var guard)) return null;
        if (who.Papers.Where(p => p.Trades && p.Pass == place + 1 && Day - p.Day <= PassDays).OrderByDescending(p => p.Day).FirstOrDefault() is not { } permit) return "This place is wary of strangers just now: you need a permit to trade here. A guard sells one.";
        if (!permit.Forged || permit.Skill > ClerkSees) return null;
        who.DropPaper(permit); Wronged(CrimeKind.Rule, who, guard, Permit, 0, 0, new List<int> { guard }); return $"{Souls[guard].Name} reads your permit, keeps it, and says it is no guard's hand.";
    }
    /// <summary>Writes another pass like one carried, dated today, in the guard's hand as well as the writer can.</summary>
    public Spell ForgePass(Settler who, int id)
    {
        if (!_settlers.Contains(who) || who.Papers.FirstOrDefault(p => p.Id == id) is not { Pass: > 0 } like) return new(false, "You have no such pass."); if (who.Papers.Count >= PapersAtMost) return new(false, "You carry as many papers as you can keep in order.");
        if (!who.UseSheet()) return new(false, "You have nothing to write on. A hide or length of cloth makes a sheet.");
        who.TakePaper(new Paper { Id = ++_paperIds, Day = Day, Text = like.Text, Writer = _settlers.IndexOf(who), Hand = like.Hand, Pass = like.Pass, Trades = like.Trades, Skill = (float)Math.Min(HandOf(who.Penned), like.Forged ? like.Skill : 1) }); who.Penned++; who.Forgings++; who.Touch();
        return new(true, $"You write out another in {Called(like.Hand)}'s hand, as well as you can.");
    }
    /// <summary>
    /// A guard who asked has waited long enough. A good pass, true or well copied, and they are left alone for the day. A poor copy is
    /// kept and held against them; so is having none.
    /// </summary>
    public Spell ShowPass(Settler who, int guard)
    {
        if (TollAsked(who, guard) is not { } toll) return new(true, ""); var g = Souls[guard]; int place = Families[g.Family].Place; who.PassSeen = Day + 1; who.PassSeenAt = place + 1; who.Touch();
        if (PassFor(who, place) is not { } pass) { Wronged(CrimeKind.Rule, who, guard, toll, 0, 0, new List<int> { guard }); return new(false, "No pass and no toll paid. That will be held against you."); }
        if (!pass.Forged || pass.Skill > ClerkSees) return new(true, "That is in order. Go on.");
        who.DropPaper(pass); Wronged(CrimeKind.Rule, who, guard, toll, 0, 0, new List<int> { guard }); return new(false, "This is no guard's hand. I will keep it, and remember you.");
    }
}
public sealed partial class Settler
{
    /// <summary>The day, plus one, a guard last looked at their pass or found them without one: they are not stopped twice in a day.</summary>
    public int PassSeen { get; internal set; }
    /// <summary>The place, plus one, where that was.</summary>
    public int PassSeenAt { get; internal set; }
    /// <summary>The toll a guard last named to them, and the day, plus one, it was named.</summary>
    public long TollQuoted { get; internal set; }
    public int TollQuotedOn { get; internal set; }
    /// <summary>The same for being found out after dark.</summary>
    public int CurfewSeen { get; internal set; }
    public int CurfewSeenAt { get; internal set; }
    /// <summary>The same for going about a wary place with a weapon out.</summary>
    public int ArmsSeen { get; internal set; }
    public int ArmsSeenAt { get; internal set; }
}
