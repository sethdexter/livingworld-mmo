using LivingWorld.Sim;

namespace LivingWorld.Net;

// The land's own thieves at work: how they are seen to go about it, and who calls out.
public sealed partial class Host
{
    /// <summary>The thefts of the day on show. The land may be a day ahead of that in the last hour, so they are kept until its own day comes.</summary>
    IReadOnlyList<RealmFrames.Thieving> _thefts = Array.Empty<RealmFrames.Thieving>(); double _theftsAt;

    /// <summary>Whoever sees somebody steal cries out, a guard who comes for them says so, and whoever is taken has something to say for themselves.</summary>
    void Thievery()
    {
        double was = _theftsAt, now = _now.Day * 24.0 + _now.Hour + _part; _theftsAt = now; if (_frames.Thievings is { Count: > 0 } fresh && fresh[0].What.Day == _now.Day) _thefts = fresh;
        if (_guests.Count == 0 || now - was is <= 0 or > 1) return;
        foreach (var t in _thefts)
        {
            var x = t.What; if (x.SeenBy < 0) continue; double day = x.Day * 24.0; bool Comes(double hour) => was < day + hour && now >= day + hour;
            void Call(int id, string text) { if (Realm.Souls[id].Alive && Whereabouts(id) is { } at) Says(id, at, text, 2); }
            if (Comes(t.At + 0.01)) Call(x.SeenBy, (x.Mark == x.SeenBy || Realm.Souls[x.SeenBy].Family == x.From ? CriesKin : CriesThief)[x.Thief % 2]);
            if (Comes(t.Away + 0.01) && t.Guard >= 0 && t.Guard != x.SeenBy) Call(t.Guard, "Stop there! Hold that thief!");
            if (Comes(t.Away + 0.03) && x.Taken) Call(x.Thief, x.What == Lift.Larder ? "Let me go! You'll not see me here again!" : "I'll give it back! Let me go!");
        }
    }
    /// <summary>Whether somebody creeps to a door just now, and what they bear off: a sack (told as grain), a bag of coins, or nothing.</summary>
    (bool Creeps, Hold Bears) ThiefLook(int id, bool moving)
    {
        foreach (var t in _thefts)
        {
            if (t.What.Thief != id || t.What.Day != _now.Day) continue; double hour = _now.Hour + _part;
            return (moving && t.What.What == Lift.Larder && hour > t.At - 0.4 && hour < t.At, moving && !t.What.Taken && hour >= t.Away && hour < t.Away + 0.6 ? t.What.What == Lift.Purse ? Hold.TaxBag : Hold.Grain : Hold.None);
        }
        return default;
    }
}
