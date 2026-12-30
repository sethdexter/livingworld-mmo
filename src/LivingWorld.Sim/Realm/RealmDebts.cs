namespace LivingWorld.Sim;

public sealed partial class Paper
{
    /// <summary>If it is a promise to pay: the household that made it, plus one (0 if it is none), what it still owes the bearer, and the day it falls due.</summary>
    public int Owes, DueOn; public long Sum;
}

/// <summary>What a player owes a household of the land, and what the household holds until it is paid.</summary>
public sealed class Debt { public Settler Who = null!; public int Family, Due; public long Sum; public Ware Pledge; public int Count; }

// Promises. Whoever lends has a pledge in the house, or the word of somebody they know; whoever keeps another's money gives a paper for it. The
// paper is the claim: whoever brings it is paid, and a keeper who has spent the money cannot pay everybody who comes at once.
// shortcut: hard men are not sent after a debtor; add it when villagers can be hired to threaten somebody.
public sealed partial class Realm
{
    /// <summary>Days a loan runs, what is asked on top of it, what a pledge must be worth beside the loan, and what a keeper keeps: one in so many.</summary>
    public const int LoanDays = 30, KeepersCut = 50; public const double LoanAsks = 0.1, PledgeOver = 1.3; const int KnownWell = 8; const long OnTheirWord = 100;
    readonly List<Debt> _loans = new(); public IReadOnlyList<Debt> Loans => _loans;
    public Debt? LoanWith(Settler who, int family) => _loans.Find(l => l.Who == who && l.Family == family);

    /// <summary>What a household would lend them against so much of a ware left with it, or on their word if they are known well. Nought if nothing.</summary>
    public long WouldLend(Settler who, int family, Ware? pledge)
    {
        var f = Families[family]; if (f.Gone || Shuns(f, who) || LoanWith(who, family) != null) return 0; var m = Places[f.Place].Market; long spare = (long)((f.Coins - 3 * m.DaysPay) / 4); if (spare < 20) return 0;
        if (pledge is { } w) return who.Has(w) == 0 || Callings.Service(w) || w == Ware.Beast ? 0 : Math.Min(spare, (long)(who.Has(w) * m.Price[(int)w] / PledgeOver)); return who.DealingsWith(family) >= KnownWell ? Math.Min(spare, OnTheirWord) : 0;
    }
    public string Borrow(Settler who, int family, Ware? pledge)
    {
        long n = WouldLend(who, family, pledge); if (n < 1) return "They will not lend you anything."; var f = Families[family]; int count = 0; if (pledge is { } w) { count = Math.Min(who.Has(w), (int)Math.Ceiling(n * PledgeOver / Math.Max(0.01, Places[f.Place].Market.Price[(int)w]))); if (!who.Spend(w, count)) return "You have not got it."; }
        long owes = n + (long)Math.Ceiling(n * LoanAsks); f.Coins -= n; who.Pay(n); _loans.Add(new() { Who = who, Family = family, Due = Day + LoanDays, Sum = owes, Pledge = pledge ?? default, Count = count }); who.Touch();
        return $"They count out {n:N0}. You owe them {owes:N0} within {LoanDays} days{(count > 0 ? $", and they keep {Counted(count, pledge!.Value)} until then" : ", on your word")}.";
    }
    public string Repay(Settler who, int family)
    {
        if (LoanWith(who, family) is not { } l) return "You owe them nothing."; if (who.Coins < l.Sum) return $"You owe {l.Sum:N0}, and have not got it."; var f = Families[family]; if (Bites(who, f, l.Sum) is { } no) return no; if (l.Count > 0 && who.RoomFor(l.Pledge) < l.Count) return "You could not carry what they hold for you.";
        who.Pay(-l.Sum); f.Coins += l.Sum; if (l.Count > 0) who.Take(l.Pledge, l.Count); _loans.Remove(l); Know(who, family); who.Touch(); return $"You pay them {l.Sum:N0}, and are quits.{(l.Count > 0 ? $" They give you back {Counted(l.Count, l.Pledge)}." : "")}";
    }

    /// <summary>Whether a household keeps money for others: those who deal with everybody and have a stout door.</summary>
    public bool KeepsMoney(int family) => Families[family] is { Gone: false } f && Roofed(f) && f.Members.Exists(i => Souls[i] is { Alive: true, Calling: Job.Innkeeper or Job.Smith or Job.Merchant or Job.Priest });
    Paper Promise(Family f, long sum, int due, string text) { int head = Head(f)!.Id; return new() { Id = ++_paperIds, Day = Day, Text = text, Writer = -2 - head, Hand = -2 - head, Skill = 1, Owes = f.Id + 1, Sum = sum, DueOn = due }; }
    public string Deposit(Settler who, int family, long n)
    {
        if (!KeepsMoney(family) || Shuns(Families[family], who)) return "They will not keep anything for you."; n = Math.Min(n, who.Coins); if (n < KeepersCut) return "It is too little for them to be troubled with."; if (who.Papers.Count >= PapersAtMost) return "You carry as many papers as you can keep in order."; var f = Families[family]; if (Bites(who, f, n) is { } no) return no;
        long owed = n - n / KeepersCut; who.Pay(-n); f.Coins += n; who.TakePaper(Promise(f, owed, Day, $"We hold {owed:N0} for the bearer of this. The {NameOf(f)} family, {Places[f.Place].Name}")); Know(who, family); who.Touch(); return $"They take {n:N0} into their house, keep {n / KeepersCut:N0} for their trouble, and write you a paper for {owed:N0}. Whoever brings it is paid.";
    }
    /// <summary>What a household that has run short would borrow of a player, on a paper. Nought if nothing.</summary>
    public long WouldBorrow(Settler who, int family) { var f = Families[family]; double day = Places[f.Place].Market.DaysPay; return f.Gone || Shuns(f, who) || f.Coins > 2 * day || Head(f) == null || who.Papers.Any(p => p.Owes == family + 1) ? 0 : Math.Min(who.Coins, (long)Math.Min(400, day)); }
    public string Lend(Settler who, int family)
    {
        long n = WouldBorrow(who, family); if (n < 20) return "They do not want to borrow."; if (who.Papers.Count >= PapersAtMost) return "You carry as many papers as you can keep in order."; var f = Families[family]; if (Bites(who, f, n) is { } no) return no; long owes = n + (long)Math.Ceiling(n * 1.5 * LoanAsks);
        who.Pay(-n); f.Coins += n; who.TakePaper(Promise(f, owes, Day + LoanDays, $"We owe the bearer {owes:N0}, to be paid within {LoanDays} days. The {NameOf(f)} family, {Places[f.Place].Name}")); Know(who, family); who.Touch(); return $"You lend them {n:N0}. Their paper says they owe its bearer {owes:N0} in {LoanDays} days.";
    }
    /// <summary>Brings a promise to the household that made it.</summary>
    public string Present(Settler who, int id)
    {
        if (who.Papers.FirstOrDefault(p => p.Id == id) is not { Owes: > 0, Sum: > 0 } p) return "You have no such paper."; var f = Families[p.Owes - 1]; if (f.Gone || Head(f) is not { } head) return "There is nobody left to pay it.";
        if (p.Forged && p.Skill <= ClerkSees) { who.DropPaper(p); return "They read it twice and keep it. It is not in their hand. " + Wronged(CrimeKind.Theft, who, head.Id, p.Sum, 0, 0, new List<int> { head.Id }).Say; }
        if (Day < p.DueOn) return $"It is not due for another {p.DueOn - Day} days."; long pays = Math.Min(p.Sum, Math.Max(0, f.Coins)); if (pays <= 0) return "They have nothing to pay you with. A guard could be asked to judge it."; f.Coins -= pays; who.Pay(pays); p.Sum -= pays; who.Touch(); if (p.Sum > 0) return $"They have only {pays:N0} in the house and give you that. They still owe {p.Sum:N0}."; who.DropPaper(p); return $"They read it, take it back, and count out {pays:N0}.";
    }
    /// <summary>A guard of the place judges a promise that was not kept: goods out of the house make up what is owed.</summary>
    public string Judged(Settler who, int id, int guard)
    {
        if (who.Papers.FirstOrDefault(p => p.Id == id) is not { Owes: > 0, Sum: > 0 } p || Families[p.Owes - 1] is not { Gone: false } f) return "There is nothing to judge."; if (Souls[guard] is not { Alive: true, Calling: Job.Guard } g || Families[g.Family].Place != f.Place) return "It is for a guard of their own village to judge."; if (Day < p.DueOn) return "It is not due yet.";
        if (p.Forged && p.Skill <= ClerkSees) { who.DropPaper(p); Wronged(CrimeKind.Rule, who, guard, 0, 0, 0, new List<int> { guard }); return "The guard says it is no paper of theirs, and keeps it."; }
        long coins = Math.Min(p.Sum, Math.Max(0, f.Coins)); f.Coins -= coins; who.Pay(coins); p.Sum -= coins; var got = new List<string>(); if (coins > 0) got.Add($"{coins:N0} in money"); var m = Places[f.Place].Market;
        foreach (var w in Enum.GetValues<Ware>().Where(w => !Callings.Service(w) && !Callings.Food(w) && w != Ware.Beast).OrderByDescending(w => m.Price[(int)w])) { if (p.Sum <= 0) break; double price = Math.Max(1, m.Price[(int)w]); int n = who.Take(w, (int)Math.Min(Math.Floor(f.Stock[(int)w]), Math.Floor(p.Sum / price))); if (n <= 0) continue; f.Stock[(int)w] -= n; p.Sum -= (long)(n * price); got.Add(Counted(n, w)); }
        who.Touch(); if (got.Count == 0) return "The guard goes in with you. There is nothing in the house worth taking."; if (p.Sum < 5) who.DropPaper(p); return $"The guard goes in with you and has them hand over {string.Join(", ", got)}." + (p.Sum >= 5 ? $" They still owe {p.Sum:N0}." : " That settles it.");
    }
    /// <summary>Writes another promise like one they carry, in the same hand as well as they can.</summary>
    public string ForgePromise(Settler who, int id)
    {
        if (who.Papers.FirstOrDefault(p => p.Id == id) is not { Owes: > 0 } like) return "You have no such paper."; if (who.Papers.Count >= PapersAtMost) return "You carry as many papers as you can keep in order."; if (!who.Spend(Ware.Cloth, 1)) return "You have nothing to write on. A length of cloth makes a sheet.";
        who.TakePaper(new Paper { Id = ++_paperIds, Day = Day, Text = like.Text, Writer = _settlers.IndexOf(who), Hand = like.Hand, Owes = like.Owes, Sum = like.Sum, DueOn = like.DueOn, Skill = (float)Math.Min(HandOf(who.Penned), like.Forged ? like.Skill : 1) }); who.Penned++; who.Forgings++; who.Touch(); return "You write out another like it, as well as you can.";
    }
    void DebtsDay()
    {
        foreach (var l in _loans.ToList())
        {
            var f = Families[l.Family]; if (f.Gone || !_settlers.Contains(l.Who)) { _loans.Remove(l); continue; } if (Day <= l.Due) continue; _loans.Remove(l);
            // What was pledged is theirs now, and that is the end of it. Whoever gave only their word is told of, and the village holds it against them.
            if (l.Count > 0) f.Stock[(int)l.Pledge] += l.Count; else if (Head(f) is { } head) { var by = new List<int> { head.Id }; if (GuardOf(f.Place) is >= 0 and var guard) by.Add(guard); Wronged(CrimeKind.Theft, l.Who, head.Id, l.Sum, 0, 0, by); }
            l.Who.Touch();
        }
    }
}
