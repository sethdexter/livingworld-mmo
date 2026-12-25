using LivingWorld.Sim;
namespace LivingWorld.Net;

// What other players have done to this one, and telling a village of it. The rules are in RealmPlayer.cs and RealmFallen.cs.
sealed partial class Dealings
{
    /// <summary>The village they could tell: they are in it, by the well or with somebody there to hear them.</summary>
    Settlement? Hears() => _realm.PlaceAt(At) is { } s && (ByWell(Slack) || BySomebody()) ? s : null;

    /// <summary>What has been done to them and is neither settled nor forgotten, and whom they can tell.</summary>
    void WrongRows(List<Line> rows)
    {
        var all = _realm.WrongsDoneTo(Me).OrderByDescending(w => w.Day).ToList(); if (all.Count == 0) return; var here = Hears();
        string One(Wrong w)
        {
            int ago = _realm.Day - w.Day; string what = w.Kind switch { CrimeKind.Theft => "Something of yours was taken", CrimeKind.Robbery => "You were robbed", CrimeKind.Killing => "You were struck down", _ => "Something of yours was broken into" };
            return $"{what} near {_realm.Places[w.Place].Name} {(ago == 0 ? "today" : ago == 1 ? "yesterday" : $"{ago} days ago")}. {(w.HarmedSawFace ? "You saw their face." : w.HarmedSaw ? "They had a hood up, and you saw only their clothes." : "You did not see who did it.")}";
        }
        string? why = here == null ? "Tell people of it in a village, by the well or wherever somebody stands." : _realm.FineOn(Me, here.Id) > 0 ? $"Nobody at {here.Name} will hear you while you are wanted here yourself." : all.All(w => w.Complained.Contains(here.Id)) ? $"{here.Name} has heard it from you." : null;
        rows.Add(new($"{string.Join("\n", all.Take(5).Select(One))}{(all.Count > 5 ? $"\nAnd {all.Count - 5} more." : "")}{(why != null ? "\n" + Faint(why) : "")}", new Knob("tellof", here != null ? $"Tell {here.Name}" : "Tell people", why == null)));
    }

    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? LawDo(string what, Point at) => what == "tellof" ? Hears() == null ? "There is nobody here to tell." : _realm.TellOf(Me, at).Say : null;
}
