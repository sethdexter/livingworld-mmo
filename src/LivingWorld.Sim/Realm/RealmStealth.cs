namespace LivingWorld.Sim;

// What is done unseen. Nobody is invisible: whether a deed is noticed is RealmFrames.Notices, by real eyes and ears.
// A thief gets better only by thieving: there is no list to pick the trade from and nobody is told of it.
//
// shortcut: only another player's purse can be lifted this way; a villager's is their household's store, taken at its chest.
// Give villagers a purse of their own when coins are things.

public sealed partial class Settler
{
    /// <summary>Purses they have tried for. Nobody else can see it.</summary>
    public int Liftings { get; internal set; }
    /// <summary>The hour of their last try, counted from one so that nought means never.</summary>
    public int LiftedHour { get; internal set; }
    /// <summary>Locks they have tried to work open quietly.</summary>
    public int Pickings { get; internal set; }
}

public sealed partial class Realm
{
    /// <summary>The most a hand gets out of a purse at one go, and how often in a hundred a first try is felt. Each try after is felt a little less often, never less than the last number.</summary>
    public const double PurseReach = 1.8;
    public const int LiftsAtMost = 40, FumblesAtFirst = 60, FumblesLess = 5, FumblesAtLeast = 10;
    /// <summary>How often in a hundred a first try at a lock fails; each try after fails a little less often, never less than the last number.</summary>
    public const int SlipsAtFirst = 70, SlipsLess = 6, SlipsAtLeast = 10;
    /// <summary>One try at working a lock open. shortcut: every lock is as hard as every other; let a better smith's lock take longer when locks are made things.</summary>
    bool Picks(Settler who) { uint chance = unchecked((uint)(Day * 2654435761u) ^ (uint)(_settlers.IndexOf(who) * 40503) ^ (uint)(who.Pickings * 69069)) % 100; bool slips = chance < Math.Max(SlipsAtLeast, SlipsAtFirst - SlipsLess * who.Pickings); who.Pickings++; who.Touch(); return !slips; }
    /// <summary>A hand in somebody's purse from behind: a few coins, never all of it. A fumble gets nothing and is felt.</summary>
    public (long Coins, bool Fumbled) PickPocket(Settler by, Settler from, int hour = -1)
    {
        if (!_settlers.Contains(by) || !_settlers.Contains(from) || by == from || Child(by) || from.Coins <= 0) return (0, false);
        // Its own reckoning, never the land's dice, so that a theft changes nothing else that happens.
        uint chance = unchecked((uint)(Day * 73856093) ^ (uint)(_settlers.IndexOf(by) * 19349663) ^ (uint)(by.Liftings * 83492791)) % 100; bool fumbled = chance < Math.Max(FumblesAtLeast, FumblesAtFirst - FumblesLess * by.Liftings); by.Liftings++; if (hour >= 0) by.LiftedHour = hour + 1; by.Touch();
        if (fumbled || from.Coins <= 0) return (0, fumbled); long take = Math.Min(from.Coins, Math.Clamp(from.Coins / 10, 3, LiftsAtMost)); from.Pay(-take); by.Pay(take); return (take, false);
    }
}
