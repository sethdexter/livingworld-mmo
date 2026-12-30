using LivingWorld.Sim;
namespace LivingWorld.Net;

// A notice board in the middle of a place: what the place asks of strangers, and whatever anybody has pinned up. The rules are in RealmBoards.cs.
sealed partial class Dealings
{
    Sheet? BoardPage(int id)
    {
        if (_realm.BoardBy(At) is not { } board || board.Id != id) return null;
        var place = _realm.Places[board.Settlement]; var rules = _realm.RulesPosted(place.Id); var rows = new List<Line>();
        rows.Add(new(_realm.RuleOf(place.Id) ?? $"Nobody leads {place.Name}. Its households see to things together."));
        rows.Add(new(rules.Count == 0 ? Faint("Nothing is asked of strangers here just now.") : "What is asked of strangers here:"));
        foreach (var rule in rules) rows.Add(new(rule));
        rows.Add(new(Faint(board.Pinned.Count == 0 ? "Nobody has pinned anything up." : "Pinned up, for anybody to read or take down:")));
        foreach (var p in board.Pinned) rows.Add(new(_realm.Reads(Me, p), new Knob($"unpin:{id}:{p.Id}", "Take it down", Me.Papers.Count < Realm.PapersAtMost)));
        if (Me.Papers.Count > 0) rows.Add(new(Faint("Papers you carry:")));
        foreach (var p in Me.Papers) rows.Add(new(_realm.Reads(Me, p), new Knob($"pin:{id}:{p.Id}", "Pin it up", board.Pinned.Count < Realm.BoardHolds)));
        return new($"The notice board of {place.Name}", "Anybody may read it, pin a paper up or take one down.", rows.ToArray());
    }
    /// <summary>The chest of a place: whoever leads sees what is in it and may take some. Anybody else sees that it is shut.</summary>
    Sheet? TaxChestPage(int id)
    {
        if (_realm.ChestBy(At) is not { } s || s.Id != id) return null; string title = $"The chest of {s.Name}", what = "What is gathered in tax lies here. It pays the guards and what the village builds.";
        if (_realm.LedBy(Me) != s) return new(title, what, new Line[] { new(_realm.RuleOf(id) ?? $"Nobody leads {s.Name}."), new(Faint("It is shut. Only whoever leads the village opens it.")) });
        bool some = s.Treasury > 0; return new(title, what, new Line[] { new($"There is {s.Treasury:N0}{(s.Market.InCoin ? "" : " worth of goods")} in it."), new("You lead here, and nobody will stop you. Whoever sees you take from it will tell the others.", new Knob($"taxtake:{id}:10", "Take a tenth", some), new Knob($"taxtake:{id}:50", "Take half", some), new Knob($"taxtake:{id}:100", "Take it all", some)) });
    }
    /// <summary>The board they stand at, if it is the one the page was opened on.</summary>
    Structure? BoardHere(int id) => _realm.BoardBy(At) is { } b && b.Id == id ? b : null;
}
