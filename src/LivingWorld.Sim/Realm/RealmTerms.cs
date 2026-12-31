namespace LivingWorld.Sim;

/// <summary>What people can be spoken to about, besides goods.</summary>
public enum Talk { All, Work, Beds, Horses, Oxen, Benches, Hands, Guilds, March, Crafts, Land, Debts, Lodging, Cheer }

/// <summary>Something people deal in that is neither goods nor coins: work they need done, a bed, a horse, an evening, their help, a promise.</summary>
/// <param name="Yours">Whether it is the player who gives it, as a job is their work.</param>
/// <param name="Price">What it costs the player at once, in coins; less than nothing is what they are given for it. What is paid later, by the night or when the work is done, is only in the words.</param>
/// <param name="Passes">What part of the price goes to others than the household spoken to, or comes from them.</param>
/// <param name="No">Why it cannot be had now, though it is spoken of.</param>
/// <param name="Said">What is said once it is agreed.</param>
public sealed record Term(string Id, Talk About, string Name, string Worth, bool Yours, long Price, string Said, long Passes = 0, string? No = null, RealmJob? Job = null, Arm Arm = Arm.None)
{
    public int Worker { get; init; } = -1;
    internal Func<bool> Do { get; init; } = () => false;
}

/// <summary>
/// Everything somebody can come to terms about with a household, or with a village through whoever is there to ask, besides goods. Each ends in the rule that has
/// always been there for it. This only says what there is, at what price, and which side of the box it lies on.
/// </summary>
public sealed partial class Realm
{
    /// <summary>What else a household has to offer somebody, or wants of them, today.</summary>
    /// <param name="at">Where the player stands: an evening is had there, and a horse or a kit is handed over there.</param>
    public List<Term> Terms(Settler who, int family, Point? at = null, Point? site = null)
        => family < 0 || family >= Families.Count || Families[family] is not { Gone: false } f || Shuns(f, who) ? new() : Terms(who, f.Place, Talk.All, at ?? who.Stood ?? Places[f.Place].Centre, family, site);

    /// <summary>How many jobs are spoken of at once, the best paid first.</summary>
    const int Jobs = 20;
    Term JobTerm(Settler who, RealmJob j) => new($"job.{(int)j.Kind}.{j.Client}.{(int)j.What}.{j.Target}.{j.Count}.{j.Pay}", Talk.Work, j.Text, $"{Wage(j)} when it is done, within {j.Days} days", true, 0, "The work is yours. The arrow shows the way.", 0, WhyNot(who, j, listed: true), j) { Do = () => TakeJob(who, j) != null };

    /// <summary>
    /// What a village has to say on a matter to whoever asks about in it, of anybody there. Work that one household wants done is that household's to
    /// agree, at its own door, where <see cref="Terms(Settler, int, Point?, Point?)"/> has it: of that the others only tell (<see cref="Hearsay"/>).
    /// </summary>
    public List<Term> Said(Settler who, int place, Talk about, Point at)
    {
        var all = Terms(who, place, about, at); if (about != Talk.Work) return all; bool cut = all.Count(t => t.Job != null) >= Jobs; all.RemoveAll(t => t.Job is { Client: >= 0 });
        // Where households want much, the village's own work may not have been among the best paid.
        if (cut) foreach (var j in Board(place).Where(j => j.Client < 0).OrderByDescending(j => j.Pay).Take(Jobs)) if (JobTerm(who, j) is var t && !all.Exists(x => x.Id == t.Id)) all.Add(t);
        return all;
    }
    /// <summary>What the households of a place are known to want done, one thing of each household before a second of any, the best paid first: the work, where to call on whoever wants it, and why this one could not have it, if they could not.</summary>
    public List<(RealmJob Job, Point Door, string? No)> Hearsay(Settler who, int place, int most = Jobs)
        => Board(place).Where(j => j.Client >= 0 && !Families[j.Client].Gone).GroupBy(j => j.Client).SelectMany(g => g.OrderByDescending(j => j.Pay).Select((j, nth) => (j, nth))).OrderBy(x => x.nth).ThenByDescending(x => x.j.Pay).Select(x => x.j).Take(most).Select(j => (j, CalledAt(Families[j.Client]), WhyNot(who, j, listed: true))).ToList();
    /// <summary>Where a household is called on: at the door of its own house once that has a roof; until then at the door of whoever it lodges with, or at its tent.</summary>
    public Point CalledAt(Family f)
    {
        for (int i = 0; i < 6; i++) { if (Roofed(f)) return f.Home!.Pitch.Door; if (f.LodgesWith < 0 || Families[f.LodgesWith].Gone) break; f = Families[f.LodgesWith]; }
        return f.Tent.At;
    }

    /// <summary>What there is to come to terms about in a place: with one household, or with all of it on one matter.</summary>
    public List<Term> Terms(Settler who, int place, Talk about, Point at, int family = -1, Point? site = null)
    {
        var all = new List<Term>(); if (place < 0 || place >= Places.Count || Places[place] is not { Living: true } s) return all; bool On(Talk t) => about == t || about == Talk.All; bool Theirs(int f) => family < 0 || f == family;
        long Dues(long price) => (long)(price * Places[s.Market.Seat].Dues); string From(int f) => family >= 0 ? "" : $" from the {NameOf(Families[f])} family"; string By(int f) => family >= 0 ? "They" : $"The {NameOf(Families[f])} family";
        if (On(Talk.Work))
        {
            foreach (var j in Board(place).Where(j => family < 0 || j.Client == family).OrderByDescending(j => j.Pay).Take(Jobs)) all.Add(JobTerm(who, j));
        }
        if (On(Talk.Beds))
            foreach (var b in Beds(who, place).Where(b => Theirs(b.Family) && who.Bed != b.Family).Take(12)) all.Add(new($"bed.{b.Family}", Talk.Beds, family >= 0 ? "A bed from tonight" : b.Inn ? $"A bed at the inn of the {NameOf(Families[b.Family])} family" : $"A corner with the {NameOf(Families[b.Family])} family", $"{b.Price:N0} a night, until you leave it", false, 0, "The bed is yours from tonight. Go to their door of an evening to sleep till morning.", 0, who.Coins < b.Price ? "You could not pay for one night." : null) { Do = () => TakeBed(who, b.Family) });
        if (family >= 0)
        {
            foreach (var x in Commissions(who, family))
            {
                string maker = x.Recipe?.Craft.ToString().ToLowerInvariant() ?? "smith";
                if (x.Arm != Arm.None)
                    all.Add(new($"arm.{(int)x.Arm}", Talk.All, Large(x.Recipe?.Name ?? Combat.Of(x.Arm).Name), $"made by their {maker} for {x.Price:N0}. It brings {Combat.Of(x.Arm).Brings}", false, x.Price, $"{Large(x.Recipe?.Name ?? Combat.Of(x.Arm).Name)} is yours. G takes it in hand.", Dues(x.Price), null, null, x.Arm) { Worker = x.Maker.Id, Do = () => Forge(who, family, x.Arm) });
                else if (x.Recipe is { } made)
                    all.Add(new(made.Arrows > 0 ? "arrows" : $"armour.{(int)made.Wears}", Talk.All, Large(made.Name), $"made by their {maker} for {x.Price:N0}", false, x.Price, made.Arrows > 0 ? $"You have {made.Arrows} more arrows." : $"You put on the {made.Name}.", Dues(x.Price)) { Worker = x.Maker.Id, Do = () => Commission(who, family, Arm.None, made) });
            }
            foreach (var x in Outfitting(who, family))
                all.Add(new(x.Id, Talk.All, x.Name, $"made by them for {x.Price:N0}", false, x.Price, $"{x.Name}: it is yours.", Dues(x.Price)) { Worker = x.Worker, Do = x.Do });
            if (CheerAt(who, at) is { Bar: null } inn && inn.Family == family) all.Add(new("evening", Talk.All, "An evening among people", $"{inn.Price:N0} coins", false, inn.Price, "You sit down among people for the evening. It does you good.", Dues(inn.Price), inn.Price > who.Coins ? null : inn.Why) { Do = () => TakeCheer(who, at, inn.Price) });
        }
        if (On(Talk.Horses))
        {
            foreach (var (f, price) in HorsesFor(who, at).Where(x => Theirs(x.Family)).Take(8)) all.Add(new($"horse.{f}", Talk.Horses, $"A horse{From(f)}", $"{price:N0} coins. It carries you twice as fast, and 60 kg more", false, price, "The horse is yours. X gets you in the saddle.") { Do = () => BuyHorse(who, at, f) });
            if (HorseFetches(who, at) is { } bid && Theirs(bid.Family)) all.Add(new($"sellhorse.{bid.Family}", Talk.Horses, "Your horse", $"{By(bid.Family)} would give {bid.Price:N0} for it", true, -bid.Price, "It has a new master.", 0, who.ByHorse ? "It stands before your cart." : who.Weight > who.Limit - Settler.InTheBags ? "Not with so much on you." : null) { Do = () => SellHorse(who, at) });
        }
        if (On(Talk.Oxen) && Season == 0 && HoldingOf(who) is { } h && h.Place == place && !BorrowedToday(h) && h.Strips.Where(x => x.Rough <= 0 && x.Sown < 1).OrderBy(x => Map.Distance(x.At, at)).FirstOrDefault() is { } strip && Lends(who, strip) is { Oxen: > 0 } loan && (family < 0 || loan.From.Any(x => x.Family == family)))
        {
            long theirs = family < 0 ? 0 : loan.From.Where(x => x.Family == family).Sum(x => x.Asks);
            all.Add(new("oxen", Talk.Oxen, $"{loan.Oxen:0.#} oxen before your plough today", loan.Price > 0 ? $"{loan.Price:N0} coins to those who share your field" : "for the help of yours", false, loan.Price, "They are before your plough today.", loan.Price - theirs) { Do = () => Borrow(who, strip) });
        }
        if (On(Talk.Benches))
        {
            foreach (var (f, job, price) in BenchesToHire(who, at).Where(x => Theirs(x.Family)).Take(8)) all.Add(new($"bench.{f}.{(int)job}", Talk.Benches, $"A day at {Callings.Of(job)!.KitName}{(family < 0 ? $" of the {NameOf(Families[f])} family" : "")}", $"{price:N0} coins. It stands at their door", false, price, "The bench is yours for today. It stands at their door.") { Do = () => HireBench(who, at, f, job) != null });
            string? no = NoShop(who, at);
            foreach (var (f, job, price) in GearHere(who, at).Where(x => Theirs(x.Family)).GroupBy(x => (x.Family, x.Job)).Select(g => g.First()).Take(8)) all.Add(new($"kit.{f}.{(int)job}", Talk.Benches, $"{Large(Callings.Of(job)!.KitName)}{From(f)}, for good", $"{price:N0} coins, carried over to where you stand", false, price, "They help you carry it over. It is yours.", 0, no) { Do = () => BuyGear(who, at, f, job) != null });
            foreach (var x in _benches.Where(x => x.Keeper == who && x.Place == place).ToList())
                if (GearFetches(x) is { } to && Theirs(to.Family)) all.Add(new($"shop.{(int)x.Job}.{(int)x.At.X}.{(int)x.At.Y}", Talk.Benches, $"Your workshop, with {Callings.Of(x.Job)!.KitName}", $"{By(to.Family)} would give {to.Price:N0} for it{(x.Till > 0 ? $", and you take the {x.Till:N0} out of its till" : "")}", true, -to.Price - x.Till, "It has gone to somebody who needs it.", -x.Till, Callings.Goods.Any(w => x.Has((Ware)w) > 0) ? "Something of yours still lies by the bench." : null) { Do = () => SellShop(x) });
        }
        if (On(Talk.Hands))
        {
            var stalls = _booths.Where(b => b.Stands && b.Keeper == who && b.Place == place && b.Clerk < 0).ToList(); var houses = _hostels.Where(x => x.Keeper == who && x.Place == place && x.Host < 0).ToList();
            if (stalls.Count + houses.Count > 0) foreach (var p in WouldMind(s, who).Where(p => Theirs(p.Family)).Take(family < 0 ? 8 : 1))
            {
                int wage = (int)Math.Ceiling(Asks(p)); foreach (var b in stalls) all.Add(new($"clerk.{b.Id}.{p.Id}", Talk.Hands, $"{p.Name} to mind your stall", $"{wage:N0} a day out of the till", false, 0, $"{p.Name} will mind your stall from tomorrow.", 0, b.Till < wage ? "There is not a day's pay in the till." : null) { Worker = p.Id, Do = () => HireClerk(b, p.Id) });
                foreach (var x in houses) all.Add(new($"host.{x.Id}.{p.Id}", Talk.Hands, $"{p.Name} to see to your guests", $"{wage:N0} a day out of the box", false, 0, $"{p.Name} opens the door to your guests from now on.", 0, x.Till < wage ? "There is not a day's pay in the box." : null) { Worker = p.Id, Do = () => HireHost(x, p.Id) });
            }
        }
        if (On(Talk.Guilds))
            foreach (var g in _guilds.Where(g => g.Market == s.Market.Id && (family < 0 || Families[family].Guild == g)))
            {
                var c = Callings.Of(g.Job)!; if (GuildOf(who) == g) { if (GuildGives(who) is > 0 and var gives) all.Add(new($"guildhelp.{g.Id}", Talk.Guilds, "Help towards new gear", $"{gives:N0} coins out of the {c.Name}s' chest", false, -gives, "They help you out of the chest.", -gives) { Do = () => AskGuild(who) > 0 }); continue; }
                all.Add(new($"guild.{g.Id}", Talk.Guilds, $"A place in the {c.Name}s' guild", $"{g.Due:N0} coins into the chest now, and every thirty days", false, g.Due, "They shake your hand. You are one of them.", g.Due, NotInGuild(who, g)) { Do = () => JoinGuild(who, g) });
            }
        // What somebody puts their own work down for today, to do it where the player stands.
        if (On(Talk.Crafts))
        {
            Point target = site ?? at;
            void Lock(string id, string on, (int Who, long Price)? offer, Func<bool> fit)
            {
                if (offer is { } o && Theirs(Souls[o.Who].Family)) all.Add(new($"{id}.{o.Who}.{o.Price}", Talk.Crafts, $"A lock on {on}", $"{Souls[o.Who].Name} the smith would fit it for {o.Price:N0}, out of their own iron", false, o.Price, "The smith fits a hasp and a lock.", Dues(o.Price)) { Worker = o.Who, Do = fit });
            }
            if (KeyOffer(who, target) is { } key && Theirs(Souls[key.Who].Family)) all.Add(new($"key.{key.Who}.{key.Price}", Talk.Crafts, "A second key", $"{key.Price:N0} coins", false, key.Price, "The smith cuts a second key from yours.", Dues(key.Price)) { Worker = key.Who, Do = () => KeyOffer(who, target) == key && CutKey(who, target) });
            Lock("chestlock", "your chest", LockOffer(who, target), () => FitLock(who, target)); Lock("doorlock", "your door", DoorLockOffer(who, target), () => FitDoorLock(who, target));
            if (PatchOffer(who, target) is { } p && Theirs(Souls[p.Who].Family)) all.Add(new($"patch.{p.Who}.{p.Planks}.{p.Price}", Talk.Crafts, $"{(p.Planks == 1 ? "One plank" : $"{p.Planks} planks")} set in what you have built", $"{Souls[p.Who].Name} would do it today for {p.Price:N0}, with planks of yours", false, p.Price, $"{Souls[p.Who].Name} comes over with their tools and sets {(p.Planks == 1 ? "one plank" : $"{p.Planks} planks")}.") { Worker = p.Who, Do = () => PatchOffer(who, target) == p && HavePatched(who, target) > 0 });
            if (DressingOffer(who, at) is { } d && Theirs(Souls[d.Who].Family)) all.Add(new($"dress.{d.Who}.{d.Blocks}.{d.Price}", Talk.Crafts, $"{d.Blocks} of your stones dressed into blocks", $"{Souls[d.Who].Name} would do it today for {d.Price:N0}", false, d.Price, $"{Souls[d.Who].Name} sits down to it. You have {(d.Blocks == 1 ? "a block" : $"{d.Blocks} blocks")} more.") { Worker = d.Who, Do = () => DressingOffer(who, at) == d && HaveDressed(who, at) > 0 });
        }
        if (On(Talk.Land) && GroundAt(who, at) is { No: null, Price: > 0 } turf && Theirs(turf.PaidTo))
            all.Add(new($"ground.{turf.Price}", Talk.Land, "The strip you stand on", $"{By(turf.PaidTo)} had an eye on it, and would let it go for {turf.Price:N0}", false, turf.Price, "It is yours to work.") { Do = () => GroundAt(who, at).Price == turf.Price && TakeGround(who, at) != null });
        if (On(Talk.Debts) && SteadOf(who) is { } stead)
            foreach (var x in stead.Hinders.Where(x => x.Place == place && Theirs(x.Family) && x.Owed > 0).ToList())
                if (Math.Min((long)Math.Ceiling(x.Owed), Math.Max(1, who.Coins)) is var pays) all.Add(new($"good.{x.Family}.{pays}", Talk.Debts, $"What you owe {(family >= 0 ? "them" : $"the {NameOf(Families[x.Family])} family")} for being in their way", $"{pays:N0} coins{(pays < x.Owed ? $" of {Math.Ceiling(x.Owed):N0}" : "")}", true, pays, pays < x.Owed ? "They take it, and wait for the rest." : "They have nothing more to ask of you for it.") { Do = () => MakeGood(who, x.Family) == pays });
        // These are one place's matter as a whole, or another player's, and nothing to lay among a household's goods.
        if (about == Talk.Debts && FineOn(who, place) is > 0 and var fine)
            all.Add(new($"fine.{fine}", Talk.Debts, $"What {s.Name} holds against you", $"{fine:N0} coins. Those you harmed have their loss back out of it", true, fine, "It is settled. No guard comes after you for it any more.", fine, who.Hooded ? "They would have to see your face." : null) { Do = () => FineOn(who, place) == fine && PayFine(who, place) });
        if (about == Talk.Lodging && LetBedAt(who, at) is { } let)
            all.Add(new($"guestbed.{let.Price}", about, "This bed for tonight", $"{let.Price:N0} coins", false, let.Price, "It is yours for tonight. Be near it when night comes.", 0, let.Why) { Do = () => TakeLetBed(who, at, let.Price) });
        if (about == Talk.Cheer && CheerAt(who, at) is { Bar: not null } bar)
            all.Add(new($"cheer.{bar.Price}", about, "An evening among people", $"{bar.Price:N0} coins", false, bar.Price, "You sit down among people for the evening. It does you good.", 0, bar.Why) { Do = () => TakeCheer(who, at, bar.Price) });
        if (about == Talk.Hands)
        {
            // Whoever comes for a day in the field or at a bench is whoever wants it that morning. What is agreed is what the day is worth, and that it is put by.
            if (HoldingOf(who) is { Hands: < 12, Strips.Count: > 0 } own && own.Place == place && (own.Most > 0 ? own.Most : (long)(HandsAsk(s) * 1.3)) is > 0 and var day)
                all.Add(new($"fieldhand.{own.Hands}.{day}", about, own.Hands == 0 ? "Somebody to work your land" : "One more to work your land", $"up to {day:N0} for each day there is work. The first day's pay is put by now", false, day, "Word goes round. Whoever wants the work comes in the morning.", day) { Do = () => SeekHands(who, own.Hands + 1, day) && FillPurse(who, day) == day });
            foreach (var x in _benches.Where(x => x.Keeper == who && x.Place == place && x.Lent < 0 && x.Gear.Ready && x.Most == 0).ToList())
                if (HandAsks(x) is var asks && asks + Math.Max(1, asks / 5) is var most) all.Add(new($"benchhand.{(int)x.Job}.{most}", about, $"Somebody to work at your {Callings.Of(x.Job)!.Name}'s bench", $"up to {most:N0} a day. The first day's pay is put in the till now", false, most, "Word goes round. Whoever wants the work comes in the morning.", most) { Do = () => SeekHand(who, x.At, most) && FillTill(who, x.At, most) == most });
        }
        // Trolls on their way here today. Those who turned out have counted themselves; whoever says they will stand with them is counted too, and they count again.
        if (about == Talk.March && RaidOn(place) is { } on)
        {
            if (StandsWith(who, place)) all.Add(new($"standback.{place}", Talk.March, "Your word back, that you would stand with them", "They will count again without you", false, 0, "They count again without you.") { Do = () => { StandWith(who, place, false); return !StandsWith(who, place); } });
            else
            {
                int would = WouldStandWith(who, place); bool less = WordCounts(s, who) < 0.99;
                string? no = Shuns(s, who) ? "They want nothing of you here until you have made good what is held against you." : on.TurnedOut == 0 ? "Nobody here has turned out against them." : would == 0 ? $"Even with you beside them they would be the first to give way.{(less ? " And they have not forgotten that you stayed away before." : "")}" : null;
                string said = on.Stand > 0 ? "They are glad of it. Be there when the trolls come: it is remembered either way." : $"With you beside them they stand: {would} of them. Be there when the trolls come: it is remembered either way.";
                all.Add(new($"stand.{place}", Talk.March, $"Your word that you will stand with them against the {on.Trolls} trolls coming {ByWhen(on.Hour)}", "They count on it, and will remember", true, 0, said, 0, no) { Do = () => { StandWith(who, place); return StandsWith(who, place); } });
            }
        }
        // Whom a village sends against trolls is the village's to say, not one household's.
        if (about == Talk.March)
            foreach (var (clan, road, _, there) in Threats(place))
            {
                var m = MusterFor(place, clan, road); string key = $"{clan}.{(road ? 1 : 0)}", whom = road ? $"the {They(Clans[clan])} of {Clans[clan].Name} on the road" : $"the camp of {Clans[clan].Name}";
                void Purse(string id, string name, string worth, long coins, string said) => all.Add(new($"{id}.{key}", Talk.March, name, worth, true, coins, said, coins) { Do = () => CallOut(who, at, clan, road, coins) != null });
                if (m == null) Purse("call", $"Ask who would go against {whom}", "costs nothing", 0, "The word goes round.");
                if (m is not { Out: >= 0 })
                {
                    long lacks = m == null ? 0 : Math.Max(0, m.Asks - m.Purse); if (lacks > 0) Purse($"lacks.{lacks}", $"What is wanting for a march on {whom}", $"{lacks:N0} coins, paid out only if they go", lacks, $"{lacks:N0} coins are put up. People will sleep on it.");
                    Purse("purse", $"A purse for whoever goes against {whom}", "500 coins, paid out only if they go", 500, "500 coins are put up. People will sleep on it.");
                    if (m != null && m.Gifts.Where(g => g.Who == who).Sum(g => g.Coins) is > 0 and var mine) all.Add(new($"back.{mine}.{key}", Talk.March, "Your own purse back", $"{mine:N0} coins", false, -mine, "You have your coins back.", -mine) { Do = () => TakeBack(who, m) });
                }
                if (m != null && !m.With.Contains(who)) all.Add(new($"go.{key}", Talk.March, $"Your word that you will go against {whom}", "They count on it, and will remember", true, 0, WordCounts(s, who) < 0.99 ? "They have not forgotten, and count on you for less than on another. The arrow shows the way on the day." : "They count on you. The arrow shows the way on the day.") { Do = () => { GoAlong(who, m, true); return m.With.Contains(who); } });
            }
        return all;
        static string Large(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
    }

    /// <summary>What was picked, and why it cannot all be had.</summary>
    List<Term> Wanted(List<Term> terms, Swap swap, Settler who, out string? no)
    {
        var all = terms.Where(t => swap.Terms.Contains(t.Id)).ToList(); no = all.Count < swap.Terms.Count ? "Something you asked for is no longer to be had." : all.Find(t => t.No != null)?.No;
        int jobs = all.Count(t => t.Job != null); if (jobs > 1 && _tasks.Count(t => t.Who == who && t.State == JobState.Open) + jobs > who.Career.JobsAtOnce(Day)) no ??= "That is more work than you can see to at once.";
        if (all.Count(t => t.About == Talk.Beds) > 1) no ??= "You can sleep in only one bed."; if (all.Count(t => t.Id.StartsWith("horse")) > 1) no ??= "You can look after only one horse."; if (all.Count(t => t.Id.StartsWith("guild.")) > 1) no ??= "You can be in only one guild.";
        if (all.Where(t => t.Id.StartsWith("patch.") || t.Id.StartsWith("dress.")).GroupBy(t => t.Id.Split('.')[1]).Any(g => g.Count() > 1)) no ??= "They can do only one of the two today.";
        if (all.Where(t => t.Id.StartsWith("clerk") || t.Id.StartsWith("host")).GroupBy(t => string.Join('.', t.Id.Split('.')[..2])).Any(g => g.Count() > 1)) no ??= "One of them is enough."; return all;
    }
    /// <summary>What a village makes of what was picked: coins only, and all at the price that was named.</summary>
    public Weighed Weigh(Settler who, List<Term> terms, Swap swap)
    {
        var all = Wanted(terms, swap, who, out string? no); long asked = all.Sum(t => Math.Max(0, t.Price)), given = all.Sum(t => Math.Max(0, -t.Price)); swap.Coins = asked - given; if (swap.Coins > who.Coins) no ??= "You do not have so many coins."; return new(asked, given + swap.Coins, no);
    }
    /// <summary>Comes to terms with a village on what was picked. What brings coins is done first. Returns why not, or null once it is done.</summary>
    public string? Trade(Settler who, List<Term> terms, Swap swap)
    {
        if (swap.Terms.Count == 0) return "Nothing has been agreed."; if (Weigh(who, terms, swap).No is { } no) return no; bool all = true;
        foreach (var t in terms.Where(t => swap.Terms.Contains(t.Id)).OrderBy(t => t.Price)) all &= t.Do(); return all ? null : "Not all of it could be done after all.";
    }
}
