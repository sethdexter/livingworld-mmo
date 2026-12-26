using LivingWorld.Sim;
namespace LivingWorld.Net;

// The morning trolls set out for a village its bell rings, for everybody who is in it. What it then does is the land's own business
// (RealmTrolls.cs); a player gives their word in the trade box as they agree to anything else.
sealed partial class Dealings
{
    /// <summary>A raid they have heard the bell for: when and where, whether the place meant to stand, whether they had given their word, and how often it had been kept by then.</summary>
    sealed record Rung(int Day, int Place, int Hour, Point At, bool Stands, bool Word, int Kept, int Broken);
    Rung? _rung; Realm.Onset? _onset;
    /// <summary>The bell has just been rung where they are.</summary>
    public bool Bell { get; set; }
    /// <summary>The bell is not rung before it is light.</summary>
    const int RungFrom = 5;

    /// <summary>What a place knows on the morning trolls are coming for it, what it means to do, and when whoever stands with it has to be there.</summary>
    string Onset(Settlement s, Realm.Onset on)
    {
        string we = on.Stand > 0 ? $"{on.Stand} of {s.Name} stand against them." : on.TurnedOut == 0 ? "Nobody has turned out. People will keep out of their way." : $"{on.TurnedOut} have turned out, and reckon they would be the first to give way. As it is nobody stands: people will keep out of their way.";
        int others = _realm.Settlers.Count(w => w != Me && _realm.StandsWith(w, s.Id)); bool mine = _realm.StandsWith(Me, s.Id);
        string with = others == 0 ? "" : $" {(others == 1 ? "A stranger has" : $"{others} strangers have")} said they will stand with them."; string word = !mine ? "" : others > 0 ? " So have you." : " You have said you will stand with them.";
        return $"[color=#e0744a]{on.Trolls} trolls of {_realm.Clans[on.Clan].Name} are coming for {s.Name}[/color] and will be here {Realm.ByWhen(on.Hour)}. {we}{with}{word}{(on.Stand > 0 || mine ? $" Whoever stands with them has to be here by {on.Hour - 1}:20." : "")}";
    }
    static string Plain(string marked) => System.Text.RegularExpressions.Regex.Replace(marked, @"\[/?color[^\]]*\]", "");

    /// <summary>Lets the land know where they are while trolls are about, rings the bell for them once, and again if what the place means to do changes, and tells them how it went.</summary>
    void Alarmed()
    {
        _onset = null; if (_rung is { } r && (Now.Day > r.Day || Now.Hour > r.Hour)) Aftermath(r);
        // The hour that is being worked out may be the first of the next day.
        if (!_realm.RaidsAfoot || _realm.Day - 1 != Now.Day) return; _realm.Stands(Me, At);
        // Whoever gave their word is counted on wherever they are. Others hear of it where the bell is heard.
        var s = _realm.Places.FirstOrDefault(p => _realm.StandsWith(Me, p.Id)) ?? _realm.PlaceAt(At, 250); if (s == null || _realm.RaidOn(s.Id) is not { } on) return;
        bool word = _realm.StandsWith(Me, s.Id); if (word) _onset = on; if (Now.Hour < RungFrom && !word) return;
        bool rings = _rung is not { } was || was.Day != Now.Day || was.Place != s.Id || was.Stands != on.Stand > 0; if (!rings && _rung!.Word == word) return;
        _rung = new(Now.Day, s.Id, on.Hour, _realm.Fights.LastOrDefault(f => f.Place == s.Id && f.Day == Now.Day)?.At ?? s.Centre, on.Stand > 0, word, _realm.WordKept(s, Me), _realm.WordBroken(s, Me));
        if (rings) { Bell = true; Say($"The bell rings. {Plain(Onset(s, on))}{(on.Stand == 0 && on.TurnedOut > 0 && !word ? " Ask at the well what people mean to do." : "")}"); }
    }
    void Aftermath(Rung r)
    {
        var s = _realm.Places[r.Place]; var tale = _realm.Events.LastOrDefault(e => e.Kind == "raid" && e.Day == r.Day && e.Text.Contains($"fall on {s.Name}.")); if (tale == null && Now.Day == r.Day) return; _rung = null; if (tale == null) return;
        string mine = !r.Word ? "" : _realm.WordKept(s, Me) > r.Kept ? $" {s.Name} will remember that you came." : _realm.WordBroken(s, Me) > r.Broken ? " You were not there, and it will be remembered." : ""; Say(tale.Text + mine);
    }
    /// <summary>Where the trolls will come in, for whoever has said they will stand against them.</summary>
    (string Way, Point To)? Stand() => _onset is { } on && _rung is { } r ? ($"the trolls, by {on.Hour - 1}:20", r.At) : null;
}
