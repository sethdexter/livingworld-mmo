namespace LivingWorld.Sim;

/// <summary>Modular issuable document kinds. None (0) preserves all legacy free-text papers, wills, slips, manuals, and charters.</summary>
public enum WritKind : byte
{
    None = 0,
    Release,
    Receipt,
    Contract,
    Deed,
    SafeConduct,
    Warrant,
    BountySlip,
}

public sealed partial class Paper
{
    /// <summary>Modular document kind, or None for plain notes and older papers.</summary>
    public WritKind WritKind;
    /// <summary>Jurisdiction settlement id + 1, or 0 if unbound.</summary>
    public int WritPlacePlusOne;
    /// <summary>Named settler index + 1, or 0 if payable/valid to any bearer.</summary>
    public int SubjectSettlerPlusOne;
    /// <summary>For Release/Deed: chest.Id + 1 (positive) or -(booth.Id + 1) (negative); for IsStub: true writ's Paper.Id + 1.</summary>
    public int WritTargetPlusOne;
    /// <summary>Ware index + 1, or 0 when denominated in coins.</summary>
    public int WritWarePlusOne;
    /// <summary>Coin sum, fine/bounty, or ware quantity.</summary>
    public long WritAmount;
    /// <summary>Days from <see cref="Day"/> until expiry, or 0 for permanent.</summary>
    public int ValidDays;
    /// <summary>Counterfoil stub serial number (> 0 when torn with a matching stub).</summary>
    public int StubNumber;
    /// <summary>True on the issuer's retained counterfoil stub half.</summary>
    public bool IsStub;
    /// <summary>True once fulfilled/redeemed so it cannot pay out twice.</summary>
    public bool Redeemed;
}

public sealed partial class Realm
{
    int _writStubIds;

    public static string WritTitle(WritKind k) => k switch
    {
        WritKind.Release => "chest release",
        WritKind.Receipt => "receipt",
        WritKind.Contract => "contract",
        WritKind.Deed => "title deed",
        WritKind.SafeConduct => "safe-conduct",
        WritKind.Warrant => "arrest warrant",
        WritKind.BountySlip => "bounty voucher",
        _ => "paper",
    };

    public bool IsWritExpired(Paper p) => p.ValidDays > 0 && Day - p.Day > p.ValidDays;

    public bool WritAppliesTo(Paper p, Settler bearer) =>
        p.WritKind == WritKind.Warrant
            ? p.SubjectSettlerPlusOne > 0 && p.SubjectSettlerPlusOne != _settlers.IndexOf(bearer) + 1
            : p.SubjectSettlerPlusOne == 0 || p.SubjectSettlerPlusOne == _settlers.IndexOf(bearer) + 1;

    /// <summary>Whether <paramref name="who"/> holds official authority (leader, clerk, or appointed guard) in <paramref name="s"/>.</summary>
    public bool HoldsAuthority(Settler who, Settlement s) =>
        LedBy(who) == s || ClerkOf(who, s) || who.GuardsAt == s.Id + 1;

    bool HasMismatchedIssuerStub(Paper p) =>
        p.StubNumber > 0 && p.Hand >= 0 && p.Hand < _settlers.Count &&
        _settlers[p.Hand].Papers.Any(s => s.IsStub && s.StubNumber == p.StubNumber && !MatchesStub(p, s));

    /// <summary>Whether <paramref name="who"/> carries an unexpired, genuine-or-unexposed safe-conduct for <paramref name="place"/>.</summary>
    public Paper? SafeConductFor(Settler who, int place) =>
        who.Papers.Where(p => p.WritKind == WritKind.SafeConduct && !p.IsStub && !p.Redeemed && p.WritPlacePlusOne == place + 1 && !IsWritExpired(p) && WritAppliesTo(p, who) && (!p.Forged || p.Seal == p.Hand && !HasMismatchedIssuerStub(p) && p.Skill > ClerkSees))
           .OrderByDescending(p => p.Day).FirstOrDefault();

    public long WritWorth(Paper p, Settlement? s)
    {
        if (p.WritWarePlusOne <= 0) return Math.Max(0, p.WritAmount);
        int w = p.WritWarePlusOne - 1;
        double price = s != null && w >= 0 && w < Callings.Wares ? s.Market.Price[w] : 10;
        return Math.Max(1, (long)Math.Ceiling(p.WritAmount * Math.Max(1, price)));
    }

    internal string WritLine(Paper p)
    {
        if (p.WritKind == WritKind.None) return "";
        if (p.IsStub) return $" [Counterfoil stub #{p.StubNumber} for {WritTitle(p.WritKind)}.]";
        string who = p.SubjectSettlerPlusOne <= 0 ? "to bearer" : $"to {Called(p.SubjectSettlerPlusOne - 1)}";
        string where = p.WritPlacePlusOne > 0 && p.WritPlacePlusOne <= Places.Count ? $" at {Places[p.WritPlacePlusOne - 1].Name}" : "";
        string what = p.WritAmount > 0
            ? (p.WritWarePlusOne > 0 ? $", {p.WritAmount:N0} {Named((Ware)(p.WritWarePlusOne - 1))}" : $", {p.WritAmount:N0} coins")
            : "";
        string term = p.ValidDays <= 0 ? "" : IsWritExpired(p) ? " (expired)" : $" (valid {Math.Max(0, p.ValidDays - (Day - p.Day))}d more)";
        string stub = p.StubNumber > 0 ? $" [Stub #{p.StubNumber}]" : "";
        string state = p.Redeemed ? " [Fulfilled]" : "";
        return $" [{char.ToUpperInvariant(WritTitle(p.WritKind)[0])}{WritTitle(p.WritKind)[1..]} {who}{where}{what}{term}]{stub}{state}";
    }

    /// <summary>Matches a modular paper against a retained counterfoil stub. Forged copies never match the torn stub.</summary>
    public bool MatchesStub(Paper writ, Paper stub) =>
        writ.WritKind != WritKind.None && !writ.IsStub && stub.IsStub &&
        writ.StubNumber > 0 && writ.StubNumber == stub.StubNumber &&
        stub.WritTargetPlusOne == writ.Id + 1 && !writ.Forged && writ.Hand == stub.Hand;

    public string CompareWithStub(Settler reader, Paper writ)
    {
        if (!reader.Papers.Contains(writ) || writ.StubNumber <= 0 || writ.IsStub) return "That paper carries no stub mark to check.";
        var stub = reader.Papers.FirstOrDefault(s => s.IsStub && s.StubNumber == writ.StubNumber);
        if (stub == null) return $"You do not hold counterfoil stub #{writ.StubNumber}.";
        return MatchesStub(writ, stub)
            ? $"The torn edge and mark fit stub #{writ.StubNumber} cleanly: this is the true paper."
            : $"[color=#d08770]The cut edge does not fit stub #{writ.StubNumber}! This paper is a forged copy.[/color]";
    }

    /// <summary>Issues a modular paper composed from standard clauses, optionally tearing a retained counterfoil stub from the same sheet.</summary>
    public Spell IssueWrit(Settler issuer, WritKind kind, Point at, Settler? subject = null, int wareOrCoins = -1, long amount = 0, int validDays = 0, bool tearStub = false, int targetId = -1)
    {
        if (!_settlers.Contains(issuer) || kind == WritKind.None) return new(false, "Choose a kind of paper to issue.");
        int needSlots = tearStub ? 2 : 1;
        if (issuer.Papers.Count + needSlots > PapersAtMost) return new(false, "You carry too many papers to keep another in order.");
        if (issuer.Has(Ware.Hide) < 1 && issuer.Has(Ware.Cloth) < 1) return new(false, "Issuing a paper takes a hide or length of cloth for the sheet.");

        var here = PlaceAt(at, 400);
        int placePlusOne = here != null ? here.Id + 1 : 0;
        int targetPlusOne = 0;

        switch (kind)
        {
            case WritKind.Release:
            {
                if (amount <= 0) return new(false, "Name how much the release is good for.");
                var chest = _chests.Where(c => c.Keeper == issuer && (targetId < 0 || c.Id == targetId)).OrderBy(c => Map.Distance(c.At, at)).FirstOrDefault();
                if (chest == null) return new(false, "You own no chest or storehouse to draw a release on.");
                targetPlusOne = chest.Id + 1;
                if (here == null && PlaceAt(chest.At, 400) is { } cp) placePlusOne = cp.Id + 1;
                break;
            }
            case WritKind.Deed:
            {
                var chest = _chests.Where(c => c.Keeper == issuer && Map.Distance(c.At, at) <= Chest.Near * 2).OrderBy(c => Map.Distance(c.At, at)).FirstOrDefault();
                var booth = _booths.Where(b => b.Keeper == issuer && b.Stands && (b.Plot == null || Map.Distance(b.Plot.Value, at) <= 12)).FirstOrDefault();
                if (booth != null && chest == null) { targetPlusOne = -(booth.Id + 1); placePlusOne = booth.Place + 1; }
                else if (chest != null) { targetPlusOne = chest.Id + 1; if (here == null && PlaceAt(chest.At, 400) is { } cp) placePlusOne = cp.Id + 1; }
                else return new(false, "Stand by your chest or market stall to draw up its deed.");
                break;
            }
            case WritKind.Receipt:
            case WritKind.Contract:
                if (amount <= 0) return new(false, "Set an amount on the paper.");
                if (kind == WritKind.Contract && validDays <= 0) validDays = 7;
                break;
            case WritKind.SafeConduct:
                if (here == null || !HoldsAuthority(issuer, here)) return new(false, "Only a village leader, clerk or guard can issue a safe-conduct here.");
                if (validDays <= 0) validDays = PassDays;
                break;
            case WritKind.Warrant:
                if (here == null || !HoldsAuthority(issuer, here)) return new(false, "Only a village leader, clerk or guard can issue a warrant here.");
                if (subject == null || subject == issuer || !_settlers.Contains(subject)) return new(false, "A warrant must name an offender.");
                if (amount <= 0) amount = Permit;
                break;
            case WritKind.BountySlip:
                if (here == null || !HoldsAuthority(issuer, here)) return new(false, "Only a village leader, clerk or guard can issue a bounty voucher here.");
                if (amount <= 0) return new(false, "Set the bounty sum on the voucher.");
                break;
        }

        if (!issuer.Spend(Ware.Hide, 1) && !issuer.Spend(Ware.Cloth, 1))
            return new(false, "You have nothing to write on.");

        int me = _settlers.IndexOf(issuer);
        int subjPlusOne = subject != null && _settlers.Contains(subject) ? _settlers.IndexOf(subject) + 1 : 0;
        int warePlusOne = wareOrCoins >= 0 && wareOrCoins < Callings.Wares ? wareOrCoins + 1 : 0;
        bool sealed_ = issuer.Has(Ware.Quill) > 0 || HasDesk(issuer) || (here != null && HoldsAuthority(issuer, here));
        int stub = tearStub ? ++_writStubIds : 0;

        string toWords = subjPlusOne == 0 ? "the bearer" : Called(subjPlusOne - 1);
        string sumWords = amount <= 0 ? "" : warePlusOne > 0 ? $"{amount:N0} {Named((Ware)(warePlusOne - 1))}" : $"{amount:N0} coins";
        string placeWords = placePlusOne > 0 ? Places[placePlusOne - 1].Name : "this land";
        string prose = kind switch
        {
            WritKind.Release => $"Release {sumWords} from my store to {toWords}. — {Called(me)}",
            WritKind.Receipt => $"Received {sumWords} from {toWords}, set down at {placeWords}. — {Called(me)}",
            WritKind.Contract => $"I bind myself to deliver {sumWords} to {toWords} within {validDays} days. — {Called(me)}",
            WritKind.Deed => $"Know all that I make over my {(targetPlusOne < 0 ? "stall" : "store")} at {placeWords} to {toWords}. — {Called(me)}",
            WritKind.SafeConduct => $"Let {toWords} pass unmolested through {placeWords} for {validDays} days. — {Called(me)}",
            WritKind.Warrant => $"Apprehend {Called(subjPlusOne - 1)} on behalf of {placeWords}; {sumWords} answered for. — {Called(me)}",
            WritKind.BountySlip => $"Pay {toWords} {sumWords} from the chest of {placeWords} for service rendered. — {Called(me)}",
            _ => WritTitle(kind),
        };

        var writ = new Paper
        {
            Id = ++_paperIds, Day = Day, Text = prose,
            Writer = me, Hand = me, Seal = sealed_ ? me : -1, Life = issuer.Lives, Skill = 1f,
            WritKind = kind, WritPlacePlusOne = placePlusOne, SubjectSettlerPlusOne = subjPlusOne,
            WritTargetPlusOne = targetPlusOne, WritWarePlusOne = warePlusOne, WritAmount = Math.Max(0, amount),
            ValidDays = Math.Max(0, validDays), StubNumber = stub,
        };
        issuer.TakePaper(writ);

        if (tearStub)
        {
            issuer.TakePaper(new Paper
            {
                Id = ++_paperIds, Day = Day,
                Text = $"Stub #{stub}: {WritTitle(kind)} ({(sumWords.Length > 0 ? sumWords : toWords)})",
                Writer = me, Hand = me, Seal = sealed_ ? me : -1, Life = issuer.Lives, Skill = 1f,
                WritKind = kind, WritPlacePlusOne = placePlusOne, SubjectSettlerPlusOne = subjPlusOne,
                WritTargetPlusOne = writ.Id + 1, WritWarePlusOne = warePlusOne, WritAmount = Math.Max(0, amount),
                ValidDays = Math.Max(0, validDays), StubNumber = stub, IsStub = true,
            });
        }

        issuer.Penned++;
        if (HasDesk(issuer)) Practised(issuer);
        else issuer.Touch();

        return new(true, tearStub
            ? $"You issue the {WritTitle(kind)} and tear off counterfoil stub #{stub} to keep."
            : $"You issue the {WritTitle(kind)}.");
    }

    /// <summary>Forges a copy of a modular writ in the original issuer's hand (without their wax seal or true stub cut).</summary>
    public Spell ForgeWrit(Settler forger, int paperId)
    {
        if (!_settlers.Contains(forger) || forger.Papers.FirstOrDefault(p => p.Id == paperId) is not { WritKind: not WritKind.None, IsStub: false } like)
            return new(false, "You hold no such writ to copy.");
        if (forger.Papers.Count >= PapersAtMost) return new(false, "You carry as many papers as you can keep in order.");
        int me = _settlers.IndexOf(forger);
        if (like.Hand == me) return new(false, "That paper is in your own hand already.");
        if (!forger.Spend(Ware.Hide, 1) && !forger.Spend(Ware.Cloth, 1))
            return new(false, "You have nothing to write on. A hide or length of cloth makes a sheet.");

        var fake = new Paper
        {
            Id = ++_paperIds, Day = Day, Text = like.Text,
            Writer = me, Hand = like.Hand, Seal = -1, Life = like.Life,
            Skill = (float)Math.Min(HandOf(forger.Penned), like.Forged ? like.Skill : 1f),
            WritKind = like.WritKind, WritPlacePlusOne = like.WritPlacePlusOne,
            SubjectSettlerPlusOne = like.SubjectSettlerPlusOne, WritTargetPlusOne = like.WritTargetPlusOne,
            WritWarePlusOne = like.WritWarePlusOne, WritAmount = like.WritAmount,
            ValidDays = like.ValidDays, StubNumber = like.StubNumber,
        };
        forger.TakePaper(fake);
        forger.Penned++; forger.Forgings++; forger.Touch();
        return new(true, $"You copy out the {WritTitle(like.WritKind)} in {Called(like.Hand)}'s hand, without their seal.");
    }

    /// <summary>Whether a modular paper can currently be presented/redeemed where <paramref name="bearer"/> stands.</summary>
    public bool CanPresentWrit(Settler bearer, Paper p, Point at)
    {
        if (p.WritKind == WritKind.None || p.IsStub || p.Redeemed || IsWritExpired(p) || !WritAppliesTo(p, bearer)) return false;
        return p.WritKind switch
        {
            WritKind.Release => p.WritTargetPlusOne > 0 && _chests.FirstOrDefault(c => c.Id == p.WritTargetPlusOne - 1) is { } c && Map.Distance(c.At, at) <= Chest.Near * 2,
            WritKind.Deed => p.WritTargetPlusOne > 0
                ? _chests.FirstOrDefault(c => c.Id == p.WritTargetPlusOne - 1) is { } c && Map.Distance(c.At, at) <= Chest.Near * 2
                : p.WritTargetPlusOne < 0 && _booths.FirstOrDefault(b => b.Id == -p.WritTargetPlusOne - 1 && b.Stands) is { } b && PlaceAt(at, 400)?.Id == b.Place,
            WritKind.BountySlip or WritKind.Warrant or WritKind.SafeConduct =>
                p.WritPlacePlusOne > 0 && PlaceAt(at, 400)?.Id == p.WritPlacePlusOne - 1,
            _ => false,
        };
    }

    /// <summary>Presents or redeems a modular paper at the relevant storehouse, stall, or settlement authority.</summary>
    public Spell PresentWrit(Settler bearer, int paperId, Point at)
    {
        if (!_settlers.Contains(bearer) || bearer.Papers.FirstOrDefault(p => p.Id == paperId) is not { WritKind: not WritKind.None } p)
            return new(false, "You carry no such paper.");
        if (p.IsStub) return new(false, "That is only a torn counterfoil stub, not the writ itself.");
        if (p.Redeemed) return new(false, "This paper has been fulfilled already.");
        if (IsWritExpired(p)) return new(false, $"This {WritTitle(p.WritKind)} has expired.");
        if (!WritAppliesTo(p, bearer)) return new(false, $"This {WritTitle(p.WritKind)} is made out to {Called(p.SubjectSettlerPlusOne - 1)}, not to you.");

        var issuer = p.Hand >= 0 && p.Hand < _settlers.Count ? _settlers[p.Hand] : null;
        bool issuerHoldsStub = HasMismatchedIssuerStub(p);
        bool officialNeedsSeal = p.WritKind is WritKind.SafeConduct or WritKind.Warrant or WritKind.BountySlip or WritKind.Deed;

        switch (p.WritKind)
        {
            case WritKind.Release:
            {
                if (p.WritTargetPlusOne <= 0 || _chests.FirstOrDefault(c => c.Id == p.WritTargetPlusOne - 1) is not { } chest)
                    return new(false, "The store named on this release no longer stands.");
                if (Map.Distance(chest.At, at) > Chest.Near * 2)
                    return new(false, "Stand at the store named on the release to claim it.");
                if (issuer == null || chest.Keeper != issuer || p.Life != issuer.Lives)
                    return new(false, "That store is no longer kept by the hand on this release.");

                var place = PlaceAt(chest.At, 400);
                if (p.Forged && (issuerHoldsStub || p.Skill <= ClerkSees))
                {
                    bearer.DropPaper(p);
                    int guard = place != null ? GuardOf(place.Id) : -1;
                    var saw = guard >= 0 ? new List<int> { guard } : new List<int>();
                    string law = Wronged(CrimeKind.Theft, bearer, issuer, at, WritWorth(p, place), saw).Say;
                    return new(false, (issuerHoldsStub ? "The release fails the torn counterfoil stub check! " : "The hand on the release is seen to be false! ") + law);
                }

                bearer.DropPaper(p);
                p.Redeemed = true;
                chest.Papers.Add(p);
                if (p.WritWarePlusOne <= 0)
                {
                    long paid = Math.Min(p.WritAmount, chest.Coins);
                    if (paid > 0) { bearer.Pocket(LotsOf(chest, paid)); chest.Books.Coins -= paid; }
                    bearer.Touch(); issuer.Touch();
                    return new(true, paid == 0 ? "The release is honoured and filed, though no coin remains in the chest." : $"The release is honoured: you take {paid:N0} coins from the chest.");
                }
                else
                {
                    var w = (Ware)(p.WritWarePlusOne - 1);
                    int avail = chest.Has(w);
                    int got = bearer.Take(w, (int)Math.Min(p.WritAmount, avail));
                    chest.Books.Stock[(int)w] -= got;
                    bearer.Touch(); issuer.Touch();
                    return new(true, got == 0 ? $"The release is honoured, though no {Named(w)} is left (or fits in your pack)." : $"The release is honoured: you draw {got} {Named(w)} from the store.");
                }
            }

            case WritKind.Deed:
            {
                var place = p.WritPlacePlusOne > 0 && p.WritPlacePlusOne <= Places.Count ? Places[p.WritPlacePlusOne - 1] : PlaceAt(at, 400);
                if (issuer == null || p.Life != issuer.Lives) return new(false, "The grantor on this deed is gone.");
                if (p.Forged && (p.Seal != p.Hand || issuerHoldsStub || p.Skill <= ClerkSees))
                {
                    bearer.DropPaper(p);
                    int guard = place != null ? GuardOf(place.Id) : -1;
                    string law = Wronged(CrimeKind.Theft, bearer, issuer, at, Permit * 2, guard >= 0 ? new List<int> { guard } : new()).Say;
                    return new(false, "The deed lacks a true seal and hand, and is seized as a forgery. " + law);
                }
                if (p.WritTargetPlusOne > 0)
                {
                    if (_chests.FirstOrDefault(c => c.Id == p.WritTargetPlusOne - 1) is not { } chest || chest.Keeper != issuer)
                        return new(false, "That chest is no longer theirs to convey.");
                    if (Map.Distance(chest.At, at) > Chest.Near * 2) return new(false, "Stand by the store to take title under the deed.");
                    chest.Keeper = bearer;
                    if (chest.Locked && chest.Key > 0 && issuer.DropKey(chest.Key)) bearer.TakeKey(chest.Key);
                    p.Redeemed = true; bearer.Touch(); issuer.Touch();
                    return new(true, "Title passes under the deed: the store is yours.");
                }
                if (p.WritTargetPlusOne < 0)
                {
                    if (_booths.FirstOrDefault(b => b.Id == -p.WritTargetPlusOne - 1 && b.Stands) is not { } booth || booth.Keeper != issuer)
                        return new(false, "That market stall is no longer theirs to convey.");
                    if (PlaceAt(at, 400)?.Id != booth.Place) return new(false, "Stand in the stall's village to claim title.");
                    booth.Keeper = bearer;
                    p.Redeemed = true; bearer.Touch(); issuer.Touch();
                    return new(true, $"Title passes under the deed: the market stall at {Places[booth.Place].Name} is yours.");
                }
                return new(false, "Nothing stands under that deed.");
            }

            case WritKind.BountySlip:
            {
                if (p.WritPlacePlusOne <= 0 || PlaceAt(at, 400) is not { } s || s.Id != p.WritPlacePlusOne - 1)
                    return new(false, "Bring this voucher to the village whose chest it is drawn upon.");
                double eye = s.Clerk >= 0 && s.Clerk < _settlers.Count ? Math.Max(ClerkSees, HandOf(_settlers[s.Clerk].Penned)) : ClerkSees;
                if (p.Forged && (officialNeedsSeal && p.Seal != p.Hand || issuerHoldsStub || p.Skill <= eye))
                {
                    bearer.DropPaper(p);
                    int witness = GuardOf(s.Id) is >= 0 and var g ? g : s.Leader;
                    if (witness >= 0) Wronged(CrimeKind.Rule, bearer, witness, p.WritAmount, 0, 0, new List<int> { witness });
                    return new(false, $"The voucher is rejected and seized at {s.Name} as false.");
                }
                long paid = Math.Min(p.WritAmount, Math.Max(0, s.Treasury));
                s.Treasury -= paid;
                bearer.Pay(paid);
                p.Redeemed = true;
                bearer.DropPaper(p);
                bearer.Touch();
                return new(true, paid == 0 ? $"{s.Name} takes up the voucher, though its chest is empty." : $"{s.Name} honours the bounty voucher and pays out {paid:N0} coins.");
            }

            case WritKind.Warrant:
            {
                if (p.WritPlacePlusOne <= 0 || PlaceAt(at, 400) is not { } s || s.Id != p.WritPlacePlusOne - 1)
                    return new(false, "Present this warrant in the village where it was issued.");
                if (p.SubjectSettlerPlusOne <= 0 || p.SubjectSettlerPlusOne > _settlers.Count)
                    return new(false, "Nobody is named on this warrant.");
                if (p.Forged && (p.Seal != p.Hand || issuerHoldsStub || p.Skill <= ClerkSees))
                {
                    bearer.DropPaper(p);
                    int witness = GuardOf(s.Id) is >= 0 and var g ? g : s.Leader;
                    if (witness >= 0) Wronged(CrimeKind.Rule, bearer, witness, Permit, 0, 0, new List<int> { witness });
                    return new(false, $"The warrant lacks {s.Name}'s true seal and hand, and is seized.");
                }
                var target = _settlers[p.SubjectSettlerPlusOne - 1];
                int wit = s.Leader >= 0 && Souls[s.Leader].Alive ? s.Leader : GuardOf(s.Id) is >= 0 and var gd ? gd : s.Families.SelectMany(f => Families[f].Members).FirstOrDefault(m => Souls[m].Alive, -1);
                if (wit >= 0)
                {
                    var w = new Wrong
                    {
                        Kind = CrimeKind.Rule, By = target, Victim = wit, Family = Souls[wit].Family,
                        Day = Day, Place = s.Id, Look = target.Look, Value = Math.Max(0, (p.WritAmount - Justice.Fine[(int)CrimeKind.Rule]) / 2),
                        Witnesses = new[] { wit },
                    };
                    w.Knew.Add(wit); w.Told.Add(s.Id); w.Named.Add(s.Id); _wrongs.Add(w);
                }
                p.Redeemed = true; bearer.Touch();
                return new(true, $"{s.Name} posts the warrant: the named offender is now sought by its watch.");
            }

            case WritKind.SafeConduct:
            {
                if (p.WritPlacePlusOne <= 0 || PlaceAt(at, 400) is not { } s || s.Id != p.WritPlacePlusOne - 1)
                    return new(false, "Show this safe-conduct in the village that granted it.");
                if (p.Forged && (p.Seal != p.Hand || issuerHoldsStub || p.Skill <= ClerkSees))
                {
                    bearer.DropPaper(p);
                    if (GuardOf(s.Id) is >= 0 and var g) Wronged(CrimeKind.Rule, bearer, g, Permit, 0, 0, new List<int> { g });
                    return new(false, $"The guard sees through the forged safe-conduct and keeps it.");
                }
                bearer.PassSeen = Day + 1; bearer.PassSeenAt = s.Id + 1; bearer.Touch();
                return new(true, $"Your safe-conduct at {s.Name} is in order: toll, curfew and arms rules pass you by while you carry it.");
            }
        }

        return new(false, "Nothing here answers to that paper.");
    }
}
