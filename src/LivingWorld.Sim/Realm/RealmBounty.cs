namespace LivingWorld.Sim;

// A price on a wrongdoer's head. Few villages keep a guard, and where there is none somebody the village knows by face for a theft or a
// killing walks about as they please: people will not deal with them, and that is all. Nobody puts coin up for them either. What a village
// gives for somebody brought in is its own part of the fines it holds against them, paid out of the wrongdoer's purse once those harmed
// have had their loss back. Without whoever brought them in the village would have had none of it. So a rich robber is worth hunting and a
// beggar who stole a loaf is not, and nobody has to say so.
//
// All of it is in this file, but for one argument of Realm.Arrest (who gets the village's part). Take the file out and it is gone.
public sealed partial class Realm
{
    /// <summary>
    /// What bringing somebody in is worth at a place if they can pay in full: the fines the place holds against them by name, less what goes
    /// back to those they harmed. Nought where the place does not know them for anything.
    /// </summary>
    public long PriceOn(Settler who, int place)
    {
        long price = 0;
        foreach (var c in _wrongs) if (c.By == who && !c.Settled && c.Named.Contains(place)) price += c.Fine - (c.Forgiven || c.Harmed == null && Families[c.Family].Gone ? 0 : Math.Min(c.Fine, c.Value));
        return price;
    }
    /// <summary>Those a place knows by face for something not settled, with what each is worth there and what for, the dearest first. It is what anybody hears who asks at the well.</summary>
    public IReadOnlyList<(Settler Who, long Price, string For)> WantedIn(int place)
    {
        var all = new List<(Settler, long, string)>();
        foreach (var who in _settlers)
        {
            var mine = _wrongs.Where(c => c.By == who && !c.Settled && c.Named.Contains(place)).ToList();
            bool exiled = IsExiled(who, place);
            if (mine.Count == 0 && !exiled) continue;
            string crimes = string.Join(", ", mine.GroupBy(c => c.Kind).OrderByDescending(g => Justice.Weighs[(int)g.Key]).ThenBy(g => (int)g.Key).Select(g => g.Count() == 1 ? Justice.Names[(int)g.Key] : $"{Justice.Names[(int)g.Key]} {g.Count()} times"));
            string reason = exiled ? (crimes.Length > 0 ? $"Exiled ({crimes})" : "Exiled") : crimes;
            all.Add((who, PriceOn(who, place), reason));
        }
        return all.OrderByDescending(x => x.Item2).ToList();
    }
    /// <summary>Why one who plays cannot bring another in at a place, in words for them. Null if they can.</summary>
    public string? WhyNotBringIn(Settler by, Settler who, int place)
    {
        if (!_settlers.Contains(by) || !_settlers.Contains(who) || by == who || place < 0 || place >= Places.Count || !Places[place].Living) return "There is nobody here to bring them to.";
        var s = Places[place]; if (FineOn(who, place) <= 0 && !IsExiled(who, place)) return $"{s.Name} is not looking for them.";
        if (FineOn(by, place) > 0 || IsExiled(by, place)) return $"Nobody at {s.Name} will hear you while you are wanted here yourself.";
        if (who.Health > 0) return "They are on their feet. Nobody is brought in who can still walk away.";
        if (!Beside(by, who)) return "Stand by them to bring them in.";
        if (by.Stood is { } at && PlaceAt(at, 40) != s) return $"Bring them to {s.Name}. Out here there is nobody to take them.";
        return null;
    }
    /// <summary>
    /// One who plays has struck down somebody a place is looking for, there, and hands them over. They pay what the place holds against them
    /// as far as their purse goes, before anything of theirs falls to the ground; those they harmed have their loss back first, and what would
    /// have been the place's own goes to whoever brought them in. What they cannot pay they work off, as with a guard. The blows it took are
    /// no wrong at that place: its people would have done the same. Returns what was paid, what of it is the bringer's, and the days.
    /// </summary>
    public (long Paid, long Yours, int Days, string Say) BringIn(Settler by, Settler who, int place)
    {
        if (WhyNotBringIn(by, who, place) is { } no) return (0, 0, 0, no); var s = Places[place]; long before = by.Coins;
        var (paid, days) = Arrest(who, place, by); long yours = by.Coins - before;
        // Nothing held at the hearing: there was nobody to bring in, and the blows it took are the bringer's own to answer for.
        if (paid == 0 && days == 0) { who.Touch(); return (0, 0, 0, $"{s.Name} heard it and found nothing proven. Nothing is owed to you for bringing them."); }
        // What it took to bring them down is not held against the one who did, where it was done for the village: not there, and not where the news of it has gone.
        foreach (var c in _wrongs) if (c.By == by && c.Harmed == who && !c.Settled && Day - c.Day <= 1 && c.Kind is CrimeKind.Blows or CrimeKind.Killing) c.Settled = true;
        _wrongs.RemoveAll(c => c.Settled); BroughtIn++; by.Touch(); who.Touch();
        Tell("crime", $"Somebody {s.Name} was looking for has been brought in{(yours > 0 ? $", and {s.Name} gives {yours:N0} coins of the fine to whoever did it" : "")}.");
        return (paid, yours, days, yours > 0 ? $"{s.Name} takes them. Of the {paid:N0} coins they paid, {yours:N0} are yours{(days > 0 ? $", and they work off the rest in {days} {(days == 1 ? "day" : "days")}" : "")}." : $"{s.Name} takes them. They had {(paid > 0 ? "no more than those they harmed were owed" : "nothing on them")}{(days > 0 ? $", and work it off in {days} {(days == 1 ? "day" : "days")}" : "")}. There is nothing in it for you.");
    }
    /// <summary>How many have been brought in by somebody who plays, ever.</summary>
    public int BroughtIn { get; private set; }
}
