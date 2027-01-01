namespace LivingWorld.Sim;

// Who leads a place, and what they ask of its households. Nobody is given a village: somebody leads it for as long as more than half of its
// households do as they say, and nothing else makes a leader of anybody, villager or player. A place whose households follow nobody sees to
// things together, as all of them do at first. Whoever leads sets the taxes; somebody who is willing goes from door to door for them; and
// each household pays, says it has less than it has, or refuses.

/// <summary>What a household does when the tax is asked for.</summary>
public enum TaxSaid : byte { Pays, Poor, Hides, Refuses }

/// <summary>One door the tax was asked at: whose, where they stood to ask and what they faced, and what came of it.</summary>
public sealed class TaxCall
{
    /// <summary>The household, or -1 for what a played person has built in the place.</summary>
    public int Family = -1; public Point At, Faces; public long Asked, Paid; public TaxSaid Said;
    /// <summary>They pay because a guard stands there.</summary>
    public bool Forced;
}

public sealed partial class Settlement
{
    int _clerk, _clerkTo;
    /// <summary>The played scribe the head has taken as clerk, and which head that was.</summary>
    internal int Clerk { get => _clerk - 1; set => _clerk = value + 1; } internal int ClerkTo { get => _clerkTo - 1; set => _clerkTo = value + 1; }
    // Kept one up, so that a land from before there were leaders reads as having none.
    int _leader, _ledLast, _collector, _dues;
    /// <summary>The person whom more than half of the households follow, or -1 while they see to things together.</summary>
    public int Leader { get => _leader - 1; internal set => _leader = value + 1; }
    /// <summary>Who led it before, and until when. Their children have the first claim, if anybody will have them.</summary>
    internal int LedLast { get => _ledLast - 1; set => _ledLast = value + 1; } internal int LedUntil;
    /// <summary>The part of what comes in that each household is asked for, and the part of every sale the leader wants, or -1 while that goes by what the place needs.</summary>
    public double HouseTax { get; internal set; } public double SaleTax { get => _dues == 0 ? -1 : (_dues - 1) / 100.0; internal set => _dues = value < 0 ? 0 : (int)Math.Round(value * 100) + 1; }
    /// <summary>The last day somebody went round for the tax, who, and the doors they went to in turn.</summary>
    public int TaxedOn { get; internal set; } public int Collector { get => _collector - 1; internal set => _collector = value + 1; }
    List<TaxCall>? _calls; public List<TaxCall> TaxCalls => _calls ??= new();
    Dictionary<int, int>? _follows;
    /// <summary>Whom each household does as it is told by. Those not in it follow nobody.</summary>
    internal Dictionary<int, int> Follows => _follows ??= new();
    internal HashSet<Settler>? _exiled;
    /// <summary>Settlers cast out of this settlement until they pay double restitution to its chest.</summary>
    public HashSet<Settler> Exiled => _exiled ??= new();
}

public sealed partial class Realm
{
    /// <summary>Above this part of what comes in, a tax is felt, and held against whoever set it.</summary>
    const double TaxFelt = 0.1;
    /// <summary>What a household follows a leader for: there are more of them than can settle everything at the well, or there is something to be afraid of.</summary>
    static double WantsALeader(Settlement s, double fear) => Math.Min(0.6, s.Families.Count / 40.0) + 0.5 * Math.Max(s.Dread, fear);

    /// <summary>How far a household would go along with somebody: above nothing they do as they are told, below it they do not.</summary>
    double WouldFollow(Settlement s, Family f, Soul who)
    {
        if (Head(f) is not { } head) return -1; var n = who.Nature; int with = 0; foreach (var x in s.Follows) if (x.Value == who.Id) with++;
        double would = WantsALeader(s, FearOfStrangers(s)) + 0.3 * with / Math.Max(1, s.Families.Count) + 0.15 * (n.Diligent + n.Steady - 1) - 0.35 - 0.25 * head.Nature.Restless;
        would += who.Family == f.Id ? 0.1 : 0.6 * FeelingAbout(head, who.Id);
        if (s.LedLast >= 0 && Day - s.LedUntil < World.DaysPerYear && (who.Father == s.LedLast || who.Mother == s.LedLast)) would += 0.15;
        if (who.Id == s.Leader) would -= 3 * (1 + f.Hunger + f.Short) * (Math.Max(0, s.HouseTax - TaxFelt) + Math.Max(0, s.SaleTax - TaxFelt));
        if (who.Id == s.Leader) would -= Missed(s); else if (who.Id == s.Steward && Turns(s)) would += 0.3;
        return would;
    }
    bool CanLead(Settlement s, Soul p) => p is { Alive: true, Clan: < 0, Family: >= 0 } && Families[p.Family].Place == s.Id && p.Years(Day) >= World.OfAge;
    bool IsPlayed(int soul) => soul >= 0 && _settlers.Exists(w => w.Soul == soul);

    public const int VoteDays = 3;

    void RuleDay(Settlement s)
    {
        if (s.Leader >= 0 && !CanLead(s, Souls[s.Leader])) { s.Follows.Clear(); Leads(s); }
        if ((Day + s.Id) % VoteDays == 0)
        {
            Follow(s); Leads(s); LeavesOverTax(s); Leads(s);
            if (s.Leader >= 0 && !IsPlayed(s.Leader) && !NotThere(s.Leader)) SetsTax(s);
        }
        StewardDay(s);
        if (Day % 7 == (MarketDay(s.Market) + 3) % 7) CollectsTax(s);
        if (s.Leader >= 0 && s.HouseTax > 0) SetsDownAChest(s); SeesToTheHall(s); HelpsThemselves(s);
        ExileDay(s);
    }

    /// <summary>Each household thinks again whom it goes along with. A few of them settle on somebody they like or think well of, and the more do the readier the rest are.</summary>
    void Follow(Settlement s)
    {
        // A played person is followed only by those they have asked: nobody is made a leader who did not mean to be.
        var heads = s.Families.Select(i => Head(Families[i])).OfType<Soul>().Where(p => CanLead(s, p) && !IsPlayed(p.Id)).ToList();
        if (Turns(s) && !heads.Exists(h => h.Id == s.Steward)) heads.Add(Souls[s.Steward]);
        foreach (int i in s.Families)
        {
            var f = Families[i]; if (f.Gone) continue; int now = s.Follows.GetValueOrDefault(i, -1); int whom = -1; double most = 0;
            foreach (var p in now >= 0 && CanLead(s, Souls[now]) && !heads.Exists(h => h.Id == now) ? heads.Append(Souls[now]) : heads) { double would = WouldFollow(s, f, p); if (would <= 0) continue; if (p.Id == now) would += 0.1; if (would > most) { most = would; whom = p.Id; } }
            if (whom < 0) s.Follows.Remove(i); else s.Follows[i] = whom;
        }
    }
    /// <summary>Who leads follows from whom the households follow: more than half of them to begin with, and no less than two in five to go on. One or two houses alone need no leader.</summary>
    void Leads(Settlement s)
    {
        foreach (int gone in s.Follows.Where(x => !s.Families.Contains(x.Key) || !CanLead(s, Souls[x.Value])).Select(x => x.Key).ToList()) s.Follows.Remove(gone);
        int homes = s.Families.Count; var (who, with) = s.Follows.GroupBy(x => x.Value).Select(g => (g.Key, g.Count())).OrderByDescending(x => x.Item2).ThenBy(x => x.Key).FirstOrDefault((-1, 0));
        int leads = homes < 3 ? -1 : with * 2 > homes ? who : s.Leader >= 0 && CanLead(s, Souls[s.Leader]) && s.Follows.Count(x => x.Value == s.Leader) * 5 >= homes * 2 ? s.Leader : -1; if (leads == s.Leader) return;
        if (s.Leader >= 0) { s.LedLast = s.Leader; s.LedUntil = Day; }
        var was = s.Leader >= 0 ? Souls[s.Leader] : null; s.Leader = leads; s.Steward = -1; s.HeldFrom = -1; if (was != null && PlayerOf(was.Id) is { } lost && PlayerAway(lost)) lost._whileAsleep.Add(leads >= 0 ? $"{s.Name} does as {Souls[leads].Name} says now, and not as you do." : $"{s.Name} no longer does as you say."); s._rightAsks = null; s.BuildAsk = 0; s.NoLeave.Clear(); s.HouseTax = 0; s.SaleTax = -1; s.GuardsWanted = -1; var watch = GuardsOf(s).Where(g => g.Id != leads).ToList();
        if (leads >= 0) { Tell("rule", $"The households of {s.Name} do as {Souls[leads].Name} says from now on{(was == null ? "" : $", and not as {was.Name} does")}.{(watch.Count == 0 ? "" : watch.Count == 1 ? $" {watch[0].Name}, who guards it, answers to them now." : " Its guards answer to them now.")}"); if (!IsPlayed(leads)) SetsTax(s); }
        else Tell("rule", was!.Alive ? $"The households of {s.Name} no longer do as {was.Name} says, and see to things together again." : $"{was.Name}, who led {s.Name}, is gone. Its households see to things together until they settle on somebody.");
    }
    /// <summary>A villager who leads asks for a share of what the place needs, and for more if they are grasping; one who sees people turning away asks for less.</summary>
    void SetsTax(Settlement s)
    {
        double comes = 0, needs = s.Keeps + Math.Max(0, s.Wish - s.Treasury) / 60; foreach (int i in s.Families) { var f = Families[i]; comes += f.Income; foreach (int m in f.Members) if (Souls[m].Calling == Job.Guard) needs += Souls[m].Pay; }
        var p = Souls[s.Leader]; double asks = 0.02 + Math.Clamp(0.5 * needs / Math.Max(1, comes), 0, 0.15) + 0.4 * Math.Max(0, Own(p.Seed, 0, 401) - 0.6);
        if (s.Follows.Count(x => x.Value == s.Leader) < s.Families.Count * 0.7 && p.Nature.Careful > 0.4) asks = Math.Min(asks, s.HouseTax * 0.6);
        s.HouseTax = Math.Round(asks, 2); SetsRights(s, Own(p.Seed, 0, 401), s.Treasury >= s.Wish ? 0 : needs / Math.Max(1, comes));
    }

    /// <summary>
    /// Somebody goes round for the tax, once a week. It is nobody's post: whoever follows the leader and is willing does it, the leader if
    /// nobody else will, and where nobody will it is not gathered at all. What they bring back goes into the chest of the place.
    /// shortcut: the round costs whoever makes it no day's work; take it off their day when village work is paid for.
    /// </summary>
    void CollectsTax(Settlement s)
    {
        if (s.Leader < 0 || s.HouseTax <= 0) return; var leads = Souls[s.Leader];
        double Willing(Soul p) => p.Nature.Diligent + (p.Id == Keeping(s) ? 0.5 : p.Id == s.Leader ? 0.1 : p.Family == leads.Family ? 0.2 : 0.5 * FeelingAbout(p, s.Leader)) + 0.1 * Own(p.Id, Day, 403);
        var goes = Able(s).Where(p => !p.Played && p.Years(Day) >= World.OfAge && p.Doing != Doing.Travel && Families[p.Family].Trip?.Who != p.Id && TrodToday(p.Id) == null && p.Calling != Job.Guard && s.Follows.GetValueOrDefault(p.Family, -1) == s.Leader).Select(p => (P: p, Will: Willing(p))).Where(x => x.Will > 0.5).OrderByDescending(x => x.Will).FirstOrDefault().P;
        if (goes == null) return;
        s.TaxedOn = Day; s.Collector = goes.Id; s.Escort = Able(s).FirstOrDefault(p => p is { Calling: Job.Guard, Played: false } && p.Id != goes.Id && p.Doing != Doing.Travel && p.Doing != Doing.Rest && !NightWatch(p, Day))?.Id ?? -1; s.TaxCalls.Clear(); double comes = 0; int grown = 0;
        foreach (int i in s.Families)
        {
            var f = Families[i]; if (f.Gone || Head(f) is not { } head) continue; comes += f.Income; grown += Adults(f);
            long asked = (long)Math.Round(s.HouseTax * 7 * Math.Max(0, f.Income)); if (asked < 1) continue; bool follows = s.Follows.GetValueOrDefault(i, -1) == s.Leader;
            // Nobody hands over what they are to eat on: a day's plain food for each of them stays in the house.
            long can = Math.Clamp(f.Coins - (long)(Eats(f) * s.Market.Plain), 0, asked); var said = follows ? can < asked ? TaxSaid.Poor : TaxSaid.Pays : head.Nature.Careful > 0.5 ? TaxSaid.Hides : TaxSaid.Refuses;
            // Few turn away somebody who has a guard beside them. They pay, and do not forget it.
            bool forced = said == TaxSaid.Refuses && s.Escort >= 0 && head.Nature.Restless < 0.7; if (forced) { said = can < asked ? TaxSaid.Poor : TaxSaid.Pays; Moves(head, s.Leader, -0.05); }
            long paid = said switch { TaxSaid.Refuses => 0, TaxSaid.Hides => can / 3, _ => can }; f.Coins -= paid; s.Treasury += paid; var (at, faces) = TaxDoor(f); s.TaxCalls.Add(new() { Family = i, At = at, Faces = faces, Asked = asked, Paid = paid, Said = said, Forced = forced });
            if (s.HouseTax > TaxFelt && f.Id != leads.Family) Moves(head, s.Leader, -0.5 * (s.HouseTax - TaxFelt));
        }
        // Whoever plays and has built in the place is asked for what one grown person there would be. It comes out of what they carry, and what they do not carry is not found.
        long each = (long)Math.Round(s.HouseTax * 7 * comes / Math.Max(1, grown));
        if (each > 0) foreach (var st in _steads) if (st.RentIn(s.Id) > 0 && st.Cells.Count > 0) { long paid = Math.Clamp(st.Keeper.Coins, 0, each); if (paid > 0) { st.Keeper.Pay(-paid); st.Keeper.Touch(); s.Treasury += paid; } st.Word = $"{st.Word} {Souls[s.Leader].Name} asked {each:N0} of you in tax for {s.Name}, and {paid:N0} was paid.".Trim(); var c = st.Cells.First(); s.TaxCalls.Add(new() { At = new(c.X + 2, c.Y + 2), Faces = c, Asked = each, Paid = paid, Said = paid < each ? TaxSaid.Poor : TaxSaid.Pays }); }
        // From door to door, always on to the nearest.
        var from = HomeOf(Families[goes.Family]); for (int k = 0; k < s.TaxCalls.Count; k++) { int near = k; for (int j = k + 1; j < s.TaxCalls.Count; j++) if (Map.Distance(s.TaxCalls[j].At, from) < Map.Distance(s.TaxCalls[near].At, from)) near = j; (s.TaxCalls[k], s.TaxCalls[near]) = (s.TaxCalls[near], s.TaxCalls[k]); from = s.TaxCalls[k].At; }
    }
    /// <summary>Where somebody stands who knocks at a household's door or calls at its tent, and what they look at.</summary>
    (Point At, Point Faces) TaxDoor(Family f)
    {
        for (int i = 0; i < 6 && !Roofed(f) && f.LodgesWith >= 0 && !Families[f.LodgesWith].Gone; i++) f = Families[f.LodgesWith];
        if (Roofed(f)) return (f.Home!.Pitch.Door, f.Home.Pitch.Place.At); var t = f.Tent; return (new(t.At.X + 2.2 * Math.Cos(t.Facing), t.At.Y + 2.2 * Math.Sin(t.Facing)), t.At);
    }
    /// <summary>A household that is asked for more than it can bear, by somebody it does not follow, may go and live where less is asked.</summary>
    void LeavesOverTax(Settlement s)
    {
        if (s.HouseTax <= 0.15) return;
        foreach (int i in s.Families.ToList())
        {
            var f = Families[i]; if (f.Gone || i == Souls[s.Leader].Family || s.Follows.GetValueOrDefault(i, -1) == s.Leader || f.Trip != null || Harnessed(f) || Day - f.MovedDay < 150 || Head(f) is not { } head || Own(i, Day, 402) > 0.5 * head.Nature.Restless * s.HouseTax) continue;
            if (Places.Where(o => o.Living && o != s && o.HouseTax < s.HouseTax && Map.Distance(o.Centre, s.Centre) < 9000).OrderByDescending(Draw).FirstOrDefault() is not { } to) return;
            Tell("leaving", $"The {NameOf(f)} family leave {s.Name} for {to.Name} rather than pay what {Souls[s.Leader].Name} asks."); s.Follows.Remove(i); Move(f, s, to);
        }
    }

    /// <summary>A tax as anybody would say it.</summary>
    public static string InAHundred(double part) => $"{Math.Round(part * 100):0} in every hundred";

    // ---- what a played person can do about it, face to face ----

    /// <summary>The place that does as they say: the one they lead, or keep just now for a leader who is away.</summary>
    public Settlement? LedBy(Settler who) => Leads(who) ?? (StewardOf(who.Soul) is { } kept && Keeping(kept) == who.Soul ? kept : null);
    /// <summary>Whether they could ask this person to do as they say from now on: the one who speaks for a household of their own village, that does not yet.</summary>
    public bool CanAskToFollow(Settler who, int soul) => PersonOf(who) is { Family: >= 0 } me && soul >= 0 && soul < Souls.Count && Souls[soul] is { Alive: true, Family: >= 0 } p && p.Family != me.Family && Places[Families[p.Family].Place] is var s && CanLead(s, me) && Head(Families[p.Family]) == p && s.Follows.GetValueOrDefault(p.Family, -1) != me.Id;
    /// <summary>Asks the head of a household to follow them. Says what they answer.</summary>
    public string AskToFollow(Settler who, int soul)
    {
        if (!CanAskToFollow(who, soul)) return "There is nothing to ask them."; var me = PersonOf(who)!; var p = Souls[soul]; var f = Families[p.Family]; var s = Places[f.Place]; int now = s.Follows.GetValueOrDefault(f.Id, -1); double would = WouldFollow(s, f, me);
        if (would > 0 && (now < 0 || would > WouldFollow(s, f, Souls[now]))) { s.Follows[f.Id] = me.Id; if (WouldFollow(s, Families[me.Family], me) > 0) s.Follows[me.Family] = me.Id; bool led = s.Leader == me.Id; Leads(s); return $"{p.Name}: \u201cAye. We will do as you say.\u201d{(!led && s.Leader == me.Id ? $" More than half of {s.Name} is with you now: you lead it." : "")}"; }
        return $"{p.Name}: \u201c{(FeelingAbout(p, me.Id) < -0.1 ? "You? Never." : now >= 0 && now != p.Id ? $"We do as {Souls[now].Name} says." : FeelingAbout(p, me.Id) < 0.1 ? "We hardly know you." : "We see to things well enough between us.")}\u201d";
    }
    /// <summary>Whether they lead the place this person lives in, and so can tell them what is to be paid. Word goes round from there.</summary>
    public bool CanOrder(Settler who, int soul) => LedBy(who) is { } s && soul >= 0 && soul < Souls.Count && soul != who.Soul && Souls[soul] is { Alive: true, Family: >= 0 } p && Families[p.Family].Place == s.Id && p.Years(Day) >= 16;
    /// <summary>Changes a tax of the place they lead by so many in the hundred: the one on households, or the one on what is sold.</summary>
    public string OrderTax(Settler who, int soul, bool sales, int by)
    {
        if (!CanOrder(who, soul)) return "They do not take that from you."; var s = LedBy(who)!; double To(double now) => Math.Clamp(Math.Round(now + by / 100.0, 2), 0, 1);
        if (sales) s.SaleTax = To(s.SaleTax < 0 ? s.Dues : s.SaleTax); else s.HouseTax = To(s.HouseTax); return $"You tell {Souls[soul].Name}, who will pass it on: {(sales ? $"{InAHundred(s.SaleTax)} of every sale" : $"{InAHundred(s.HouseTax)} of what each household has coming in")} goes to {s.Name}.";
    }
    /// <summary>For trying things out and for pictures: just over half of the households where they live do as they say from now on, whatever they think of it.</summary>
    public void Acclaim(Settler who)
    {
        if (PersonOf(who) is not { Family: >= 0 } me) return; var s = Places[Families[me.Family].Place]; for (int i = 0; i < s.Families.Count; i++) if (i <= s.Families.Count / 2 || s.Families[i] == me.Family) s.Follows[s.Families[i]] = me.Id; else s.Follows.Remove(s.Families[i]); Leads(s); SetsDownAChest(s, true);
    }
    /// <summary>Gives up leading. The households see to things together until they settle on somebody.</summary>
    public string StandDown(Settler who)
    {
        if (Leads(who) is not { } s) return "You lead nobody."; foreach (int f in s.Follows.Where(x => x.Value == who.Soul).Select(x => x.Key).ToList()) s.Follows.Remove(f); Leads(s); return $"You tell them that {s.Name} can see to itself.";
    }
    /// <summary>Who leads a place and what they ask, as anybody there could say it. Null where nobody does.</summary>
    public string? RuleOf(int place) => place < 0 || place >= Places.Count || Places[place] is not { Leader: >= 0 } s ? null :
        $"{s.Name} does as {Souls[s.Leader].Name} says. {(s.HouseTax > 0 ? $"{InAHundred(s.HouseTax)} of what each household has coming in is asked for at its door once a week" : "Nothing is asked of the households")}{(s.SaleTax >= 0 ? $", and {InAHundred(s.SaleTax)} of every sale" : "")}.{(Keeping(s) is >= 0 and var k ? $" While they are away {Souls[k].Name} keeps it." : "")}" + string.Concat(Enum.GetValues<Right>().Where(r => s.AsksFor(r) > 0).Select(r => $" {RightPrice(s, r)}."));

    // ---- village exile ----

    /// <summary>Unpaid fine threshold or unanswered named crime count at which a village casts a repeat wrongdoer out.</summary>
    public const long ExileFineThreshold = 5 * Permit;
    public const int ExileCrimeCount = 3;

    public bool IsExiled(Settler who, int place) => place >= 0 && place < Places.Count && Places[place]._exiled?.Contains(who) == true;

    /// <summary>What an exiled settler must pay into the settlement's chest (settling any named wrongs there) to have exile lifted: twice their unpaid fine, or twice a trade permit.</summary>
    public long ExileRestitution(Settler who, int place) => !IsExiled(who, place) ? 0 : Math.Max(2 * Permit, 2 * FineOn(who, place));

    /// <summary>Why exile bars <paramref name="who"/> from passes, permits, beds, or stalls in <paramref name="place"/>, or null if not exiled.</summary>
    public string? WhyExiled(Settler who, int place) => IsExiled(who, place) ? $"{Places[place].Name} has exiled you; neither pass, permit, bed, nor stall is granted to you here." : null;

    /// <summary>Exile-aware pass request: refuses exiled settlers before delegating to <see cref="BuyPass"/>.</summary>
    public Spell RequestPass(Settler who, int guard) => guard >= 0 && guard < Souls.Count && Souls[guard].Family is >= 0 and var f && WhyExiled(who, Families[f].Place) is { } no ? new(false, no) : BuyPass(who, guard);
    /// <summary>Exile-aware permit request: refuses exiled settlers before delegating to <see cref="BuyPermit"/>.</summary>
    public Spell RequestPermit(Settler who, int guard) => guard >= 0 && guard < Souls.Count && Souls[guard].Family is >= 0 and var f && WhyExiled(who, Families[f].Place) is { } no ? new(false, no) : BuyPermit(who, guard);
    /// <summary>Exile-aware bed rental: refuses exiled settlers before delegating to <see cref="TakeBed"/>.</summary>
    public bool RentBed(Settler who, int family) => family >= 0 && family < Families.Count && !IsExiled(who, Families[family].Place) && TakeBed(who, family);
    /// <summary>Exile-aware let-bed rental: refuses exiled settlers before delegating to <see cref="TakeLetBed"/>.</summary>
    public bool RentLetBed(Settler who, Point at, int price) => PlaceAt(at) is not { } s || !IsExiled(who, s.Id) ? TakeLetBed(who, at, price) : false;

    void ApplyExileRestrictions(Settler who, Settlement s)
    {
        if (who.Bed >= 0 && Families[who.Bed].Place == s.Id) LeaveBed(who);
        foreach (var b in _berths) if (b.Guest == who && PlaceAt(b.At)?.Id == s.Id) b.Guest = null;
        foreach (var b in _booths) if (b.Keeper == who && b.Place == s.Id && (b.Stands || b.Reserved)) CloseBooth(b);
        foreach (var p in who.Papers.Where(p => p.Pass == s.Id + 1).ToList()) who.DropPaper(p);
        if (FineOn(who, s.Id) <= 0)
        {
            int witness = s.Leader >= 0 && Souls[s.Leader].Alive ? s.Leader : GuardOf(s.Id) is >= 0 and var gd ? gd : s.Families.SelectMany(f => Families[f].Members).FirstOrDefault(m => Souls[m].Alive, -1);
            if (witness >= 0)
            {
                var c = new Wrong { Kind = CrimeKind.Rule, By = who, Victim = witness, Family = Souls[witness].Family, Day = Day, Place = s.Id, Look = who.Look, Value = (Permit - Justice.Fine[(int)CrimeKind.Rule]) / 2, Witnesses = new[] { witness } };
                c.Knew.Add(witness); c.Told.Add(s.Id); c.Named.Add(s.Id); _wrongs.Add(c);
            }
        }
        who.Touch();
    }

    void ExileDay(Settlement s)
    {
        if (!s.Living) return;
        foreach (var who in _settlers)
        {
            if (IsExiled(who, s.Id)) { ApplyExileRestrictions(who, s); continue; }
            if (s.Leader == who.Soul) continue;
            var mine = _wrongs.Where(c => c.By == who && !c.Settled && c.Named.Contains(s.Id)).ToList();
            if (mine.Count == 0) continue;
            long fine = mine.Sum(c => c.Fine);
            if (fine >= ExileFineThreshold || mine.Count >= ExileCrimeCount || mine.Exists(c => c.Kind == CrimeKind.Killing))
            {
                s.Exiled.Add(who); ApplyExileRestrictions(who, s);
                Tell("rule", $"{s.Name} casts an offender out in exile until restitution is made.");
            }
        }
    }

    /// <summary>A played village leader pronounces exile against a settler in the settlement they lead.</summary>
    public Spell PronounceExile(Settler leader, Settler offender, int place)
    {
        if (!_settlers.Contains(leader) || !_settlers.Contains(offender) || place < 0 || place >= Places.Count || Places[place] is not { Living: true } s)
            return new(false, "There is no village here.");
        if (LedBy(leader) != s) return new(false, $"You do not lead {s.Name}.");
        if (offender == leader) return new(false, "Stand down first if you mean to leave.");
        if (!s.Exiled.Add(offender)) return new(false, $"{s.Name} has cast them out already.");
        ApplyExileRestrictions(offender, s); leader.Touch();
        Tell("rule", $"{(PersonOf(leader)?.Name ?? "The leader")} pronounces exile from {s.Name} against an offender.");
        return new(true, $"You pronounce exile from {s.Name}. They are wanted on sight here until restitution is paid.");
    }

    /// <summary>Pays double fine / restitution into the settlement's chest (settling any named wrongs there) to lift exile.</summary>
    public Spell LiftExile(Settler who, int place)
    {
        if (!_settlers.Contains(who) || place < 0 || place >= Places.Count || Places[place] is not { Living: true } s) return new(false, "There is no village here.");
        if (!IsExiled(who, place)) return new(false, $"You are not exiled from {s.Name}.");
        long cost = ExileRestitution(who, place);
        if (who.Coins < cost) return new(false, $"Lifting exile from {s.Name} asks {cost:N0} coins in restitution.");
        var mine = _wrongs.Where(c => c.By == who && !c.Settled && c.Named.Contains(place)).ToList();
        who.Pay(-cost); s.Treasury += Settle(mine, cost); _wrongs.RemoveAll(c => c.Settled);
        s.Exiled.Remove(who); who.Touch();
        Tell("rule", $"An exile pays {cost:N0} coins in restitution to {s.Name}, and is suffered back within it.");
        return new(true, $"You pay {cost:N0} coins in restitution into the chest of {s.Name}. Your exile is lifted.");
    }
}
