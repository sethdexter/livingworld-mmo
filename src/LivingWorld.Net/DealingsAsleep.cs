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

    Settler? Sleeper(int id) => id >= 0 && id < _realm.Settlers.Count && _realm.Settlers[id] is { LiesAt: { } at } s && s != Me && Asleep.Contains(s) && Map.Distance(at, At) < PersonReach + 1 ? s : null;

    /// <summary>Players struck down by another within reach, where they lie, and whether they began it against this one. Told by the host.</summary>
    public List<(Settler Who, Point At, bool Fair)> Fallen = new();
    /// <summary>How much slower they go just now for an arrow that struck them. The host sets it and takes it off again.</summary>
    public double Slowed;
    /// <summary>The finishing blow is the host's to deal. Returns what to tell whoever gave it. And a word for somebody else who plays.</summary>
    public Func<Settler, string> Finishes = _ => "They are gone.", Binds = _ => "They are gone.";
    /// <summary>Whether they stand bound just now, as the host last said, and the host's cutting loose of somebody by their number.</summary>
    public bool Bound; public Func<int, string> Frees = _ => "They are not bound."; public Action<Settler, string> TellsThem = (_, _) => { };
    (Settler Who, Point At, bool Fair)? Felled(int id) => id >= 0 && id < _realm.Settlers.Count ? Fallen.Where(f => f.Who == _realm.Settlers[id] && f.Who != Me && Map.Distance(f.At, At) < PersonReach + 1).Select(f => ((Settler, Point, bool)?)f).FirstOrDefault() : null;

    Sheet DownPage(int id, Settler s) => new("Somebody struck down", "They lie at your feet and cannot fight. They can crawl, call out and plead. Left alone they come round in a minute or two.", new Line[]
    {
        new(s.Coins > 0 ? "A purse at their belt." : "No purse on them that you can find.", new Knob($"fleece:{id}:purse", "Take the purse", s.Coins > 0)),
        new("Their pack.", new Knob($"fleece:{id}:pack", "Take the best of the pack", true)),
        new(Faint("What you take is theft to whoever sees it, unless they began the fight.")),
        new("You can bind them with a length of cloth. It holds them a few minutes after they come round, and no longer.", new Knob($"tie:{id}", "Bind them", Me.Has(Ware.Cloth) > 0)),
        new("You can end it here.", new Knob($"finish:{id}", "Give the finishing blow", true)),
        new(Faint("That is a killing, and is answered for as one if anybody sees. Death is not for good yet: they come round, and it is counted."))
    });
    void StripDown(int id, bool purse)
    {
        if (Felled(id) is not { } f) { _word = "They are gone."; return; } if (_realm.Child(Me)) { _word = "You are too young for that."; return; } var saw = Saw();
        var (what, value) = _realm.Strip(Me, f.Who, purse, At, t => TellsThem(f.Who, t)); _word = what == "" ? "You find nothing you can carry." : $"You have {what} of theirs." + (f.Fair || value == 0 ? "" : " " + _realm.Wronged(CrimeKind.Theft, Me, f.Who, At, value, saw).Say);
    }

    Sheet? AsleepPage(int id)
    {
        if (Felled(id) is { } down) return DownPage(id, down.Who);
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
