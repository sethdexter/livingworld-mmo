using LivingWorld.Sim;
namespace LivingWorld.Net;

// What is said between a player and robbers, and between a player and whoever walks with them for pay.
sealed partial class Dealings
{
    /// <summary>What a player answers robbers who have stopped them, told to the host, who says what comes of it.</summary>
    public Func<string, string> AnswersThem = _ => "";
    /// <summary>The band that has just stepped out in front of them, or -1.</summary>
    public int HeldBy = -1; public bool PastTalking;
    public void StoppedBy(int clan) { HeldBy = clan; PastTalking = false; Open("stopped:" + clan); }
    public void LetGo() { HeldBy = -1; if (_page.StartsWith("stopped:")) Open(""); }

    Sheet? StoppedPage(int clan)
    {
        if (HeldBy != clan) return null; var g = _realm.Clans[clan]; var (coins, what, count) = _realm.Demanded(g, Me); string asks = $"{Coin(coins)} coins{(what is { } w ? $" and {count} {Realm.Named(w)}" : "")}";
        return new("Robbers", $"\u201cStand where you are. {char.ToUpper(asks[0]) + asks[1..]}, and you walk on.\u201d", new Line[]
        {
            new("They mean to have it. Hand it over and they let you by, now and for some days.", new Knob("held.pay", "Hand it over", true)),
            new(PastTalking ? Faint("They have heard you out, and want no more talk.") : "Some are not so sure of what they do. You could try to talk them out of it.", new Knob("held.talk", "Talk them down", !PastTalking)),
            new(_realm.WhyNotJoin(g, Me, InHand) is { } no ? Faint(no) : "They live by this road. So could you.", new Knob("held.join", "Ask to ride with them", _realm.WhyNotJoin(g, Me, InHand) == null)),
            new(Faint("Or run for it, or strike first. Whoever they beat down loses most of what they carry.")),
        });
    }

    /// <summary>What there is to say to somebody with regard to the roads: to a robber, to a carter, or to anybody who might walk with them or take to the road.</summary>
    void RoadRows(List<Line> lines, int id)
    {
        var p = _realm.Souls[id];
        if (_realm.GangOf(p) is { } g) { BandRows(lines, g); return; } if (p.Jail >= 0 || !Grown(id)) return;
        if (_realm.CartPays(Me, id) is { } pay) lines.Add(new($"They have a cart to bring along a bad road, and would give {Coin(pay)} coins a day to have somebody beside it.", new Knob($"walkwith:{id}", "Go with the cart", true)));
        if (_realm.Follows(id) == Me) lines.Add(new("They walk with you for pay.", new Knob($"sendhome:{id}", "Send them home", true)));
        else { var (asks, no) = _realm.GuardAsks(Me, id); if (no == null) lines.Add(new($"They would come with you and stand by you, for {Coin(asks)} coins a day.", new Knob($"guardme:{id}", "Hire them for the road", Me.Coins >= asks))); }
        if (InHand != Arm.None && (_realm.BandOf(Me) is not { } mine || mine.Leader == Me)) lines.Add(new(Faint("The roads bring something to whoever waits beside them. Those who are badly off might listen."), new Knob($"tothroad:{id}", "Ask them to take to the road with you", true)));
    }
    void BandRows(List<Line> lines, Clan g)
    {
        if (!g.With.Contains(Me)) { lines.Add(new(_realm.WhyNotJoin(g, Me, InHand) is { } no ? Faint(no) : $"{g.Members.Count} of them live in these woods, off the road.", new Knob("joinband:" + g.Id, "Ask to be one of them", _realm.WhyNotJoin(g, Me, InHand) == null))); return; }
        long due = g.Shares.GetValueOrDefault(Me); lines.Add(new($"You are one of {g.Name}'s. {g.Members.Count} live here, with {g.Coins:N0} coins and food for {g.Food / Math.Max(1, g.Members.Count):0} days.{(due > 0 ? $" {Coin(due)} coins are kept for you." : "")}", new Knob("shareband:" + g.Id, "Take your share", due > 0), new Knob("leaveband:" + g.Id, "Go your own way", true)));
        if (g.Leader != Me) { var not = _realm.WhyNotLead(g, Me, InHand); lines.Add(new(not != null ? Faint(not) : "They have nobody who says what is to be done.", new Knob("leadband:" + g.Id, "Say that you will lead", not == null))); return; }
        bool low = _realm.Day <= g.LowUntil; lines.Add(new(low ? "They are keeping to the camp." : $"They watch the road between {_realm.Places[g.RoadA].Name} and {_realm.Places[g.RoadB].Name}.", new Knob($"lielow:{g.Id}:{(low ? 0 : 10)}", low ? "Back to the road" : "Lie low for ten days", true)));
        foreach (var (a, b, worth) in _realm.Roads(At)) if ((a, b) != (Math.Min(g.RoadA, g.RoadB), Math.Max(g.RoadA, g.RoadB))) lines.Add(new($"{_realm.Places[a].Name} to {_realm.Places[b].Name}: some {worth:N0} coins' worth goes by in a day.", new Knob($"sendband:{g.Id}:{a}:{b}", "Move there", true)));
    }
    /// <summary>One of those was pressed. False if it was none of them.</summary>
    bool RoadPressed(string what, Func<int, int> n)
    {
        Clan? Band() => n(1) >= 0 && n(1) < _realm.Clans.Count ? _realm.Clans[n(1)] : null;
        switch (what.Split(':')[0])
        {
            case "held.pay" or "held.talk" or "held.join": _word = AnswersThem(what[5..]); break;
            case "joinband": if (Band() is { } g) _word = _realm.JoinsBand(g, Me, InHand); break;
            case "leaveband": _word = _realm.LeavesBand(Me); break;
            case "shareband": if (Band() is { } h) _word = $"You take the {_realm.CollectShare(h, Me):N0} coins that are yours."; break;
            case "leadband": if (Band() is { } l) _word = _realm.LeadsBand(l, Me, InHand); break;
            case "lielow": if (Band() is { } w) _word = _realm.LiesLow(w, Me, n(2)); break;
            case "sendband": if (Band() is { } s) _word = _realm.SendsTo(s, Me, n(2), n(3)); break;
            case "walkwith": _word = _realm.WalksWith(Me, n(1)); break;
            case "guardme": _word = _realm.HiresGuard(Me, n(1)); break;
            case "sendhome": _word = _realm.SendsHome(Me, n(1)); break;
            case "tothroad": _word = _realm.AsksToTheRoad(Me, n(1), At); break;
            default: return false;
        }
        return true;
    }
}
