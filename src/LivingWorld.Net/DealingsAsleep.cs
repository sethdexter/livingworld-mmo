using LivingWorld.Sim;
namespace LivingWorld.Net;

// Somebody who plays and is away lies asleep where they lay down. Whoever stands over them can go through their purse or pack,
// quietly or not. The rules are Realm's (RealmAsleep.cs); the host says who lies within reach and what a woken sleeper does.
sealed partial class Dealings
{
    /// <summary>Those who lie asleep within reach, told by the host.</summary>
    public List<Settler> Asleep = new();
    /// <summary>A sleeper has woken under this player's hands: the host has them cry out, strike or move off. Returns what to tell the thief.</summary>
    public Func<Settler, string> Stirred = _ => "";

    Settler? Sleeper(int id) => id >= 0 && id < _realm.Settlers.Count && _realm.Settlers[id] is { LiesAt: { } at } s && s != Me && Asleep.Contains(s) && Map.Distance(at, At) < PersonReach ? s : null;

    Sheet? AsleepPage(int id)
    {
        if (Sleeper(id) is not { } s) return null; var (coins, kinds) = _realm.OnASleeper(s); int once = (int)Math.Round(Realm.StirsAtPurse * 100), twice = (int)Math.Round(Realm.StirsAtPack * 100);
        return new("Somebody asleep", "They do not stir. Whoever sees you go through them will call it theft, and they may wake.", new Line[]
        {
            new(coins > 0 ? "A purse at their belt." : "No purse on them that you can find.", new Knob($"rifle:{id}:purse", "Feel for the purse", coins > 0)),
            new(kinds > 0 ? "A pack under their head." : "Nothing in their pack.", new Knob($"rifle:{id}:pack", "Go through the pack", kinds > 0)),
            new(Faint($"About one time in four the purse wakes them, the pack oftener ({once} and {twice} in a hundred). Woken once, they sleep lightly for the day.")),
            new(Faint("A blow would wake them too, and to strike a sleeper is held worse than any fair fight."))
        });
    }

    void Rifle(int id, bool purse)
    {
        if (Sleeper(id) is not { } s) { _word = "They are gone."; return; } if (_realm.Child(Me) || _realm.Child(s)) { _word = _realm.Child(Me) ? "You are too young for that." : "That is a child. Nobody robs a child."; return; } var saw = Saw(); var (what, value, woke) = _realm.Rifle(Me, s, purse);
        if (woke) { _word = "They wake with a cry. " + _realm.Wronged(CrimeKind.Theft, Me, s, At, 0, saw, true).Say + " " + Stirred(s); Open(""); return; }
        _word = what == "" ? "You find nothing you can carry." : $"You have {what} of theirs, and they sleep on. " + _realm.Wronged(CrimeKind.Theft, Me, s, At, value, saw).Say;
    }
}
