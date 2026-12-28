namespace LivingWorld.Sim;

public sealed partial class Settler
{
    /// <summary>How many papers they have written in a hand not their own, and how many deeds they have found the doer's trace of.</summary>
    public int Forgings { get; internal set; }
    public int Findings { get; internal set; }
    /// <summary>The day, plus one, they last looked into what was done in a place: one look a day.</summary>
    public int LookedInto { get; internal set; }
}

public sealed partial class Wrong
{
    /// <summary>Who has looked into it and found nothing, as settlers' numbers: they will not find it by looking again.</summary>
    public HashSet<int>? Sought;
}

public sealed partial class Realm
{
    /// <summary>How often somebody must have done a thing before it is their trade, and before they are practised and a master at it.</summary>
    public const int TradeFrom = 3, PractisedFrom = 10, MasterFrom = 25;
    /// <summary>
    /// The trade somebody has beside their honest one. Nobody gives it and nobody is taught it: it is what they have done most, once
    /// they have done it often enough. Only they know. The thief-taker's is the one honest trade got the same way.
    /// </summary>
    public string? Underhand(Settler who)
    {
        var (n, name) = new[] { (who.Liftings, "cutpurse"), (who.Pickings, "housebreaker"), (who.Forgings, "forger"), (who.Findings, "thief-taker") }.MaxBy(x => x.Item1);
        return n < TradeFrom ? null : $"{(n < PractisedFrom ? "a beginner of a" : n < MasterFrom ? "a practised" : "a master")} {name}";
    }

    /// <summary>What a thief-taker's look finds at first, what each find adds, what each of the doer's deeds takes off, and the share of the loss the household gives for it.</summary>
    public const int FindsAtFirst = 30, FindsMore = 5, FindsLess = 5, FindersShare = 10;
    Wrong? Unanswered(Settler who, int place) { int me = _settlers.IndexOf(who); return _wrongs.FirstOrDefault(c => c.Place == place && !c.Settled && c.By != who && c.Family >= 0 && c.Witnesses.Count == 0 && c.Told.Count == 0 && !c.Clue && !c.Quiet(place) && c.Sought?.Contains(me) != true); }
    /// <summary>Whether there is something done in that place that nobody has answered for and they have not yet looked into.</summary>
    public bool CouldLookInto(Settler who, int place) => _settlers.Contains(who) && place >= 0 && place < Places.Count && who.LookedInto != Day + 1 && Unanswered(who, place) != null;
    /// <summary>
    /// Anybody may go over the ground where something was done unseen. Whoever finds what the doer left gives the guards their
    /// description, as the guards' own morning look would, and the household that was wronged gives something for it.
    /// </summary>
    public Spell LookInto(Settler who, int place)
    {
        if (!CouldLookInto(who, place) || Unanswered(who, place) is not { } c) return new(false, "There is nothing here that nobody has answered for."); who.LookedInto = Day + 1; int me = _settlers.IndexOf(who); who.Touch();
        uint dice = unchecked((uint)(c.Day * 2246822519u) ^ (uint)((me + 3) * 3266489917u) ^ (uint)((c.Victim + 7) * 668265263)) % 100;
        if (dice >= Math.Clamp(FindsAtFirst + FindsMore * who.Findings - FindsLess * (c.By.Liftings + c.By.Pickings), 10, 90)) { (c.Sought ??= new()).Add(me); return new(false, "You go over the ground and find nothing anybody missed."); }
        c.Clue = true; c.Told.Add(place); CluesFound++; who.Findings++; c.By.Touch(); var f = Families[c.Family]; long thanks = Math.Min(Math.Max(0, f.Coins), Math.Max(5, c.Value / FindersShare)); f.Coins -= thanks; who.Pay(thanks);
        return new(true, $"You find what was left behind: the guards have a description now.{(thanks > 0 ? $" The {NameOf(f)} household gives you {thanks:N0} coins for it." : "")}");
    }
}
