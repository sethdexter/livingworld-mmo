using LivingWorld.Sim;
namespace LivingWorld.Net;

// Asking one of a household to be let into their home. A yes lasts the rest of the day: walking in alarms nobody, and the door is not barred to them.
sealed partial class Dealings
{
    readonly Dictionary<int, int> _letIn = new();
    public bool LetIn(int household) => _letIn.TryGetValue(household, out int day) && day == _realm.Day;
    /// <summary>What the one asked says back, over their head. Set by the host.</summary>
    public Action<int, string> Replies = (_, _) => { };

    /// <summary>The household whose home a grown soul could let them into, or -1.</summary>
    int HomeToAskInto(int soul)
    {
        if (soul < 0 || soul >= _realm.Souls.Count || _realm.Souls[soul] is not { Alive: true, Clan: < 0, Family: >= 0 } p || !Grown(soul)) return -1;
        var f = _realm.Families[p.Family]; int home = Realm.Roofed(f) ? f.Id : f.LodgesWith;
        return home >= 0 && _realm.Houses.Exists(h => h is { Stage: House.Finished } && h.Household == home) && _realm.KinOf(Me)?.Id != home && Me.Bed != home ? home : -1;
    }
    void AskInRow(List<Line> lines, int soul)
    {
        if (HomeToAskInto(soul) is >= 0 and var home) lines.Add(LetIn(home) ? new(Faint("You have been asked in for today.")) : new("", new Knob($"askin:{soul}", "Ask to come in", true)));
    }
    /// <summary>They say yes to whoever they think no ill of; by night, only to somebody they have come to like.</summary>
    void AskIn(int soul)
    {
        if (HomeToAskInto(soul) is not (>= 0 and var home)) { _word = "That has changed."; return; }
        var p = _realm.Souls[soul]; double regard = _realm.PersonOf(Me) is { } me ? _realm.FeelingAbout(p, me.Id) : 0; bool night = BarredHours(Now.Hour);
        bool yes = !_realm.Shuns(_realm.Families[home], Me) && (night ? regard > 0.1 : regard >= 0);
        if (yes) _letIn[home] = _realm.Day;
        Replies(soul, yes ? "Come in, and welcome." : night && regard >= 0 ? "Not at this hour." : "No. You'll not come in here.");
        _word = yes ? $"{p.Name} says you may come in, for today." : $"{p.Name} will not have you in.";
    }
}
