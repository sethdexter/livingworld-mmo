using LivingWorld.Sim;

namespace LivingWorld.Net;

/// <summary>Asking for what you are low on, and paying with what you have plenty of.</summary>
sealed partial class Dealings
{
    Ware _want = Ware.Grain, _wages = Ware.Log; int _wantN = 1, _wagesN = 1;
    static readonly Ware[] Asked_ = Enum.GetValues<Ware>().Where(w => w < Ware.Building && w != Ware.Beast).ToArray();

    void SpeaksWith(Family f, int soul, List<Line> lines)
    {
        Me.Across = soul;
        if (!_realm.SpeaksForAll(f, soul) && _realm.Head(f) is { } head) lines.Add(new(Faint($"{_realm.Souls[soul].Name} can part with their own share only. For the rest, speak with {head.Name}.")));
    }
    void Askings(List<Line> lines, Settlement s)
    {
        foreach (var p in _realm.Postings.Where(p => p.Place == s.Id))
        {
            string what = $"{Realm.Counted(p.Count, p.Want)} for {Realm.Counted(p.Measure, p.Wages)}";
            if (p.Who == Me) lines.Add(new(p.Met ? $"Your asking, {what}, has been brought." : p.Off ? $"You came by {Realm.Counted(p.Count, p.Want)} yourself, so nobody is bringing it." : $"You are asking {what}.", new Knob($"collect:{p.Id}", p.Met ? "Take it" : p.Off ? "Take back what you laid down" : "Call it off", true)));
            else if (!p.Met && !p.Off) lines.Add(new($"{_realm.PersonOf(p.Who)?.Name ?? "Somebody"} asks {what}.", new Knob($"supply:{p.Id}", "Hand it over", Me.Has(p.Want) >= p.Count)));
        }
        lines.Add(new("", new Knob("asking", "Ask for something yourself", true)));
    }
    Sheet? AskPage()
    {
        if (_realm.PlaceAt(At) is not { } s || !Tells) return null;
        var have = Asked_.Where(w => w != _want && Me.Has(w) > 0).ToArray(); if (have.Length > 0 && !have.Contains(_wages)) _wages = have[0];
        _wagesN = Math.Clamp(_wagesN, 1, Math.Max(1, Math.Min(100, Me.Has(_wages))));
        var lines = new List<Line>
        {
            new($"You want {Realm.Counted(_wantN, _want)}.", new Knob("askwant:1", "Something else", true), new Knob("askn:-1", "Fewer", _wantN > 1), new Knob("askn:1", "More", _wantN < 100)),
            have.Length == 0 ? new("You carry nothing to give for it.") : new($"You give {Realm.Counted(_wagesN, _wages)}.", new Knob("askpay:1", "Something else", have.Length > 1), new Knob("askm:-1", "Less", _wagesN > 1), new Knob("askm:1", "More", _wagesN < Math.Min(100, Me.Has(_wages)))),
            new("", new Knob("askpost", "Let it be known", have.Length > 0), new Knob("jobs", "Never mind", true))
        };
        return new($"Ask in {s.Name}", "What you give is set aside until somebody brings what you ask. Come back here to take it. People bring it where what you give is worth no less.", lines.ToArray());
    }
    void Compose(string what, int by)
    {
        static Ware Next(Ware[] all, Ware at) => all.Length == 0 ? at : all[(Array.IndexOf(all, at) + 1) % all.Length];
        if (what == "askwant") _want = Next(Asked_, _want); else if (what == "askn") _wantN = Math.Clamp(_wantN + by, 1, 100);
        else if (what == "askpay") _wages = Next(Asked_.Where(w => w != _want && Me.Has(w) > 0).ToArray(), _wages); else _wagesN = Math.Max(1, _wagesN + by);
    }
}
