using LivingWorld.Sim;
namespace LivingWorld.Net;

// What other players have done to this one, and telling a village of it. The rules are in RealmPlayer.cs and RealmFallen.cs.
sealed partial class Dealings
{
    /// <summary>The village they could tell: they are in it, with somebody there to hear them.</summary>
    Settlement? Hears() => _realm.PlaceAt(At) is { } s && Tells ? s : null;

    /// <summary>Whether there is anybody to speak to: one of the people of the land close by, or a household at whose door they stand. A well tells nobody anything.</summary>
    bool Tells => BySomebody() || ByADoor();
    /// <summary>What has been done to them and is neither settled nor forgotten, and whom they can tell.</summary>
    void WrongRows(List<Line> rows)
    {
        var all = _realm.WrongsDoneTo(Me).OrderByDescending(w => w.Day).ToList(); if (all.Count == 0) return; var here = Hears();
        string One(Wrong w)
        {
            int ago = _realm.Day - w.Day; string what = w.Kind switch { CrimeKind.Theft => "Something of yours was taken", CrimeKind.Robbery => "You were robbed", CrimeKind.Killing => "You were struck down", CrimeKind.Blows => "Somebody set about you", _ => "Something of yours was broken into" };
            return $"{what} near {_realm.Places[w.Place].Name} {(ago == 0 ? "today" : ago == 1 ? "yesterday" : $"{ago} days ago")}. {(w.HarmedSawFace ? "You saw their face." : w.HarmedSaw ? "They had a hood up, and you saw only their clothes." : "You did not see who did it.")}";
        }
        string? why = here == null ? "Tell people of it in a village, wherever somebody stands or at a door." : _realm.FineOn(Me, here.Id) > 0 ? $"Nobody at {here.Name} will hear you while you are wanted here yourself." : all.All(w => w.Complained.Contains(here.Id)) ? $"{here.Name} has heard it from you." : null;
        rows.Add(new($"{string.Join("\n", all.Take(5).Select(One))}{(all.Count > 5 ? $"\nAnd {all.Count - 5} more." : "")}{(why != null ? "\n" + Faint(why) : "")}", new Knob("tellof", here != null ? $"Tell {here.Name}" : "Tell people", why == null)));
    }

    /// <summary>How near its houses a village still takes somebody in.</summary>
    const double InTheVillage = 40;
    /// <summary>What the village somebody stands in holds against them by name, if their face shows and this one may bring them in there. Null if it holds nothing, or it is not to be seen.</summary>
    internal (Settlement Place, long Price, string For)? SoughtHere(Settler who, Point at)
    {
        if (who == Me || who.Hooded || _realm.PlaceAt(at, InTheVillage) is not { } s || _realm.FineOn(Me, s.Id) > 0 || _realm.IsExiled(Me, s.Id)) return null;
        foreach (var w in _realm.WantedIn(s.Id)) if (w.Who == who) return (s, w.Price, w.For);
        return null;
    }
    static string Worth(long price) => price > 0 ? $"{Coin(price)} coins of the fine to whoever brings them in, if they have it on them." : "There is nothing in it for whoever brings them in.";
    /// <summary>Whom the village is looking for, what for, and what it gives for them. The rules are in RealmBounty.cs.</summary>
    Sheet? WantedPage()
    {
        if (Hears() is not { } s) return null; var rows = new List<Line>(); var all = _realm.WantedIn(s.Id);
        foreach (var (who, price, what) in all)
        {
            if (who == Me)
            {
                bool exiled = _realm.IsExiled(Me, s.Id); long cost = _realm.ExileRestitution(Me, s.Id);
                string text = exiled
                    ? $"You, {what}. {s.Name} holds {Coin(_realm.FineOn(Me, s.Id))} coins against you, and asks {Coin(cost)} coins in restitution to lift your exile."
                    : $"You, for {what}. {s.Name} holds {Coin(_realm.FineOn(Me, s.Id))} coins against you.";
                rows.Add(exiled ? new(text, new Knob("liftexile", $"Pay {cost:N0} restitution", !Me.Hooded && Me.Coins >= cost)) : new(text));
                continue;
            }
            rows.Add(new($"A stranger, {(_realm.IsExiled(who, s.Id) ? what : $"for {what}")}. {Worth(price)}"));
        }
        TrialRows(rows, s);
        return new($"Looked for at {s.Name}", all.Count == 0 ? $"{s.Name} is looking for nobody." : $"Whoever strikes one of them down in {s.Name} has brought them in, and has done no wrong. The village gives its own part of what they pay. Those they harmed have their loss back first, so somebody with an empty purse is worth nothing. F beside somebody shows whether it is they, unless they hide their face.{(_realm.FineOn(Me, s.Id) > 0 || _realm.IsExiled(Me, s.Id) ? "\n" + Faint("While you are looked for here yourself you can bring nobody in.") : "")}", rows.ToArray());
    }

    /// <summary>Those who have owned up to this one, to their face. It stands for as long as this one is in the land.</summary>
    readonly HashSet<Settler> _ownedUp = new();
    /// <summary>What another has done to this one that this one can hold against whoever stands before them: they saw the face and see it now, or the other has owned up.</summary>
    List<Wrong> Knows(Settler by) => _realm.WrongsDoneTo(Me).Where(w => w.By == by && (_ownedUp.Contains(by) || w.HarmedSawFace && !by.Hooded)).ToList();
    /// <summary>
    /// On the page of whoever stands before them: what lies between the two. The one it was done to is told of nothing they do not know,
    /// so that nobody finds out who was under a hood by speaking to people. The one who did it always knows, and may own up.
    /// </summary>
    void PeaceRows(List<Line> rows, int id, Dealings them)
    {
        string Worth(IEnumerable<Wrong> all) => all.Sum(w => w.Value) is > 0 and var sum ? $" What was taken or broken comes to about {Coin(sum)}." : "";
        if (Knows(them.Me) is { Count: > 0 } theirs) rows.Add(new($"[color=#d08770]They have done you wrong{(theirs.Count > 1 ? $", {theirs.Count} times" : "")}.[/color]{Worth(theirs)} What would make it good is between the two of you. Once you call it settled, nobody looks for them on your word any more.", new Knob("forgive:" + id, "Call it settled", true)));
        var mine = _realm.WrongsDoneTo(them.Me).Where(w => w.By == Me).ToList(); if (mine.Count == 0) return; bool known = them.Knows(Me).Count == mine.Count;
        rows.Add(new($"You have done them wrong{(mine.Count > 1 ? $", {mine.Count} times" : "")}.{Worth(mine)} {(known ? "They know that it was you. Hand them what they will take for it: only they can call it settled." : "They do not know all of it. Only once they do can they call it settled.")}", known ? Array.Empty<Knob>() : new[] { new Knob("ownup:" + id, "Own up to it", true) }));
    }
    string Peace(string what, int id)
    {
        if (Near.FirstOrDefault(n => n.Id == id).Deals is not { } them || !_realm.Beside(Me, them.Me)) return "They are too far away.";
        if (what == "ownup") { if (!_realm.WrongsDoneTo(them.Me).Any(w => w.By == Me)) return "There is nothing to own up to."; them._ownedUp.Add(Me); them.Say("Whoever stands before you owns up to having done you wrong. F shows what it was."); return "You own up to it. What comes of it is theirs to say."; }
        if (Knows(them.Me).Count == 0) return "That has changed."; string say = _realm.Forgive(Me, them.Me).Say; _ownedUp.Remove(them.Me); them.Say("They call it settled between you."); return say;
    }

    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? LawDo(string what, Point at)
    {
        if (what == "tellof") return Hears() == null ? "There is nobody here to tell." : _realm.TellOf(Me, at).Say;
        if (what == "liftexile")
        {
            if (Hears() is not { } s) return "There is nobody here to hear you.";
            var res = _realm.LiftExile(Me, s.Id);
            if (res.Done) { Hold(Palm.Coins); Bend(Does.Serve); }
            return res.Say;
        }
        return null;
    }
}
