namespace LivingWorld.Sim;

/// <summary>Somebody played has just been seen at something: who, by whom, and what sort of wrong it is. Dip is a leader's hand in the village's own chest, which is no crime but is not liked.</summary>
public sealed class Caught { public Settler Who = null!; public List<int> Saw = new(); public CrimeKind Kind; public bool Dip; }

public sealed partial class Realm
{
    /// <summary>What was seen since whoever shows the land last looked. They take them out and have the onlookers do something about it.</summary>
    public List<Caught>? Caughts;
    void Catches(Settler who, IEnumerable<int> saw, CrimeKind kind, bool dip = false, int but = -1)
    {
        var all = saw.Where(i => i != but).ToList(); if (all.Count == 0) return; Caughts ??= new(); if (Caughts.Count >= 16) Caughts.RemoveAt(0);        // where nobody looks they do not heap up
        Caughts.Add(new() { Who = who, Saw = all, Kind = kind, Dip = dip });
    }
    /// <summary>One who saw a wrong has called a guard to it. The guard's place is told what they can tell: a name if they have one, and otherwise the clothes.</summary>
    public void TellsGuard(Settler who, int saw, int guard)
    {
        int place = Families[Souls[guard].Family].Place;
        foreach (var c in _wrongs) if (c.By == who && c.Day == Day && !c.Settled && !c.Quiet(place) && c.Witnesses.Contains(saw)) { c.Told.Add(place); if (c.Knew.Contains(saw)) c.Named.Add(place); }
        who.Touch();
    }
}
