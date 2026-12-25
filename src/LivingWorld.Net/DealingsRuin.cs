using LivingWorld.Sim;
namespace LivingWorld.Net;

// A villager's house that has fallen in, and the old timber in it. The rules are in RealmStuff.cs.
sealed partial class Dealings
{
    /// <summary>Set when they have changed a house with their own hands, so that everybody is told of it now and not when the hour turns.</summary>
    public bool Rebuilt { get; set; }

    Sheet? RuinPage() { if (_realm.RuinBy(At) == null) return null; var rows = new List<Line>(); RuinRows(rows); return new("A ruin", $"{Me.Coins:N0} coins on you.", rows.ToArray()); }
    /// <summary>The ruin they stand at: how much of it is left, what its timber costs, and whether they can take some.</summary>
    void RuinRows(List<Line> rows)
    {
        if (_realm.RuinBy(At) is not { } ruin) return; int asks = _realm.OldTimberAsks(ruin), stand = ruin.Standing().Count; string? why = _realm.WhyNotTakeTimber(Me, At);
        rows.Add(new($"A ruin that nobody has made a home of. {(stand == 1 ? "One piece of it still stands" : $"{stand} pieces of it still stand")}, and about seven planks in ten are sound. Taking it apart from the top is a quarter of a day's work. {(asks > 0 ? $"The village asks {Coin(asks)} a plank." : "Nobody lives here to ask anything for it.")}{(why is { Length: > 0 } ? "\n" + Faint(why) : "")}", new Knob($"taketimber:{asks}", "Take timber from it", why == null)));
    }
    string TakeTimber(Point at, int asked)
    {
        if (_realm.RuinBy(at) is not { } ruin) return "It is gone."; if (_realm.OldTimberAsks(ruin) > asked) return "They ask more for it now."; string? why = _realm.WhyNotTakeTimber(Me, at);
        var (planks, paid, down) = _realm.TakeTimber(Me, at); if (down == 0) return why is { Length: > 0 } ? why : "Nothing came of it."; Rebuilt = true;
        return planks == 0 ? "You bring down what stood on top. There was no sound timber in it." : $"You take {(planks == 1 ? "one sound plank" : $"{planks} sound planks")} out of the ruin{(paid > 0 ? $" and pay the village {paid:N0}" : "")}.";
    }
}
