using LiteNetLib.Utils;
using LivingWorld.Sim;

namespace LivingWorld.Net;

public sealed partial class Host
{
    /// <summary>One of the land who has noticed somebody creeping about: since when, when last seen, and how far it has gone (0 looks, 1 has asked, 2 has called out).</summary>
    sealed class Watching { public double Since, Seen; public int Step; public Point At; }
    readonly Dictionary<(int Soul, int Guest), Watching> _watch = new();
    /// <summary>Whom each watcher is turned to, read when the people are laid out.</summary>
    readonly Dictionary<int, Point> _turned = new();

    /// <summary>
    /// Nobody is found out at a stroke. Whoever notices somebody crouching or sneaking turns to look; if it goes on they ask who is there; if it
    /// still goes on they call out, and from then they are on their guard and miss little of what that one does. Looked away from for a
    /// while, they let it go. There is no sign of any of it but what they do and say.
    /// </summary>
    void Watches()
    {
        var realm = _frames.Realm; _turned.Clear(); foreach (var (id, s) in _stares.ToArray()) if (_time < s.Until) _turned[id] = s.At.At; else { _stares.Remove(id); if (s.Leaves && !Loose(id) && _frames.Where(id, _part, _now) is { } from) Flies(id, from.At); }
        foreach (var g in _guests.Values)
        {
            bool creeps = (g.Deals.Low || g.Deals.Stirs == Stir.Soft) && !g.Brawl.Rooted(_time); var wary = new HashSet<int>();
            for (int i = 0; i < _now.Count; i++)
            {
                ref readonly var w = ref _now.Walkers[i]; var key = (w.Id, g.Who); _watch.TryGetValue(key, out var k); if (k != null && _time > k.Seen + Duel.LooksAway) { _watch.Remove(key); k = null; } if (!creeps && k == null) continue;
                if (w.Id < 0 || w.Id >= realm.Souls.Count || realm.Souls[w.Id] is not { Alive: true, Clan: < 0, Family: >= 0 } p || p.Years(realm.Day) < 6 || !w.At(_part, out var at, out _, out bool moving)) continue;
                if (creeps && (_frames.Notices(in w, _part, g.At, _now.Hour, g.Deals.Stirs, g.Deals.Me.TorchLit, g.Deals.Low) || k != null && Map.Distance(at, g.At) <= Duel.KeepsWatch && !_frames.WallBetween(at, g.At))) { if (k == null) _watch[key] = k = new() { Since = _time }; k.Seen = _time; k.At = g.At; }
                if (k == null || _time > k.Seen + Duel.LooksAway) continue; if (!moving) _turned[w.Id] = k.At; if (k.Step == 2) wary.Add(w.Id);
                if (k.Step == 0 && k.Seen >= k.Since + Duel.AsksAfter) { k.Step = 1; Says(w.Id, at, "Who's there?", 1); }
                else if (k.Step == 1 && k.Seen >= k.Since + Duel.CallsAfter) { k.Step = 2; wary.Add(w.Id); Says(w.Id, at, "You there! What are you creeping about for?", 2); Fetches(g, at, k.At); }
            }
            g.Deals.Watched = wary; Stops(g);
        }
        StopsTravellers(); AsksForTax(); SpeaksOfRights();
        // Whoever a child has crept up on turns round and says what they think of it.
        foreach (var prank in _now.Pranks ?? Array.Empty<Prank>())      // a land kept from before has none
        {
            if (_part < prank.At || (_part - prank.At) * _o.SecondsPerHour > 4 || Loose(prank.On) || Loose(prank.Child) || _gathers.Contains(prank.On)) continue; int on = -1, child = -1; for (int i = 0; i < _now.Count; i++) if (_now.Walkers[i].Id == prank.On) on = i; else if (_now.Walkers[i].Id == prank.Child) child = i;
            if (on < 0 || child < 0 || !_now.Walkers[on].At(_part, out var at, out _, out bool moving) || !_now.Walkers[child].At(_part, out var runs, out _, out _)) continue; if (!moving) _turned[prank.On] = runs;
            if (_lastSpoke.TryGetValue(prank.On, out double last) && _time < last + 30) continue; _lastSpoke[prank.On] = _time; Says(prank.On, at, Scolds[(prank.On + (int)(prank.At * 97)) % Scolds.Length], 1);
        }
        foreach (var gone in _watch.Where(x => _time > x.Value.Seen + Duel.LooksAway).Select(x => x.Key).ToList()) _watch.Remove(gone);
    }
    static readonly string[] Scolds = { "Oi! Away with you!", "I'll tell your mother!", "You little devil!", "Haven't you any chores?", "Get off with you, I'm working!" };
    /// <summary>When each player was last asked for a pass, and by whom.</summary>
    readonly Dictionary<int, (double Since, int Guard, bool Curfew, bool Arms)> _stopped = new();
    /// <summary>
    /// Where a place has grown afraid of strangers, a guard who sees one near asks for their pass, gives them time to find it or to pay
    /// the toll, and then looks at what they have.
    /// </summary>
    void Stops(Guest g)
    {
        var realm = _frames.Realm; var me = g.Deals.Me; if (g.Brawl.Rooted(_time)) return;
        if (_stopped.TryGetValue(g.Who, out var s)) { if (_time < s.Since + Duel.PassWait) return; _stopped.Remove(g.Who);
            if (s.Curfew || s.Arms) { for (int i = 0; i < _now.Count; i++) { ref readonly var w = ref _now.Walkers[i]; if (w.Id == s.Guard && !Loose(w.Id) && (s.Arms || !_frames.SameRoof(g.At, g.At)) && w.At(_part, out var from, out _, out _) && Map.Distance(from, g.At) <= 2 * Duel.StopsWithin && _frames.Notices(in w, _part, g.At, _now.Hour, g.Deals.Stirs, low: g.Deals.Low) && (s.Arms ? realm.ArmedStill(me, s.Guard) : realm.OutAfterDark(me, s.Guard, _now.Hour)) is { Say.Length: > 0 } told) Says(s.Guard, from, told.Say, 1); } return; }
            bool near = _frames.Where(s.Guard, _part, _now) is { } by && Map.Distance(by.At, g.At) <= 2 * Duel.StopsWithin;
            // Whoever walked off without paying is held to it; a pass is only looked at by a guard who is there to look.
            if (near || realm.TollAsked(me, s.Guard) != null && realm.PassFor(me, realm.Families[realm.Souls[s.Guard].Family].Place) == null) { var seen = realm.ShowPass(me, s.Guard); if (near && seen.Say.Length > 0) Says(s.Guard, _frames.Where(s.Guard, _part, _now)!.Value.At, seen.Say, 1); } return; }
        for (int i = 0; i < _now.Count; i++)
        {
            ref readonly var w = ref _now.Walkers[i]; if (w.Look != Look.Guard || Loose(w.Id) || realm.TollAsked(me, w.Id) == null && !realm.Curfew(me, w.Id, _now.Hour) && !realm.BansArms(me, w.Id) || !w.At(_part, out var at, out _, out _) || Map.Distance(at, g.At) > Duel.StopsWithin || !_frames.Notices(in w, _part, g.At, _now.Hour, g.Deals.Stirs, low: g.Deals.Low)) continue;
            if (realm.Curfew(me, w.Id, _now.Hour)) { if (_frames.SameRoof(g.At, g.At)) continue; _stopped[g.Who] = (_time, w.Id, true, false); Says(w.Id, at, "It is past dark, and you are not of this place. Get indoors.", 1); return; }
            if (realm.TollAsked(me, w.Id) == null) { if (!realm.BansArms(me, w.Id)) continue; _stopped[g.Who] = (_time, w.Id, false, true); Says(w.Id, at, "No stranger goes armed here. Put that away.", 1); return; }   // the toll first: a weapon drawn and put up again puts nothing off
            var place = realm.Families[realm.Souls[w.Id].Family].Place;
            if (realm.PassFor(me, place) != null) { g.Deals.Hold(Palm.Paper); if (realm.ShowPass(me, w.Id) is { Say.Length: > 0 } seen) Says(w.Id, at, seen.Say, 1); }
            else { realm.QuoteToll(me); _stopped[g.Who] = (_time, w.Id, false, false); Says(w.Id, at, "You are not of this place. There is a toll on strangers: pay it to me for a pass, and be quick.", 1); }
            return;
        }
    }
    /// <summary>Which households have paid the toll of which place, and until what day that holds: one pass covers the household, as a player's does.</summary>
    readonly Dictionary<(int Family, int Place), int> _tolled = new();
    /// <summary>
    /// The land's own people away from home are stopped just as a player is: the guard asks aloud, and their household pays.
    /// shortcut: only guards with a player in earshot do it, since the host is what sees who stands near whom; move it into the land's own day when tolls are to count in a village's books.
    /// </summary>
    void StopsTravellers()
    {
        var realm = _frames.Realm; if (_tolled.Count > 4096) foreach (var old in _tolled.Where(x => x.Value < realm.Day).Select(x => x.Key).ToList()) _tolled.Remove(old);
        for (int i = 0; i < _now.Count; i++)
        {
            ref readonly var w = ref _now.Walkers[i]; if (w.Look != Look.Guard || Loose(w.Id) || !w.At(_part, out var at, out _, out _)) continue; bool heard = false; foreach (var g in _guests.Values) if (Map.Distance(g.At, at) <= Protocol.Talks) { heard = true; break; } if (!heard) continue;
            for (int j = 0; j < _now.Count; j++)
            {
                ref readonly var t = ref _now.Walkers[j]; if (j == i || t.Id < 0 || t.Id >= realm.Souls.Count || realm.Souls[t.Id].Family < 0 || realm.Families[realm.Souls[t.Id].Family].Place == realm.Families[realm.Souls[w.Id].Family].Place || !t.At(_part, out var by, out _, out _) || Map.Distance(at, by) > Duel.StopsWithin || !_frames.Notices(in w, _part, by, _now.Hour, Stir.Plain)) continue;
                var paid = (realm.Souls[t.Id].Family, realm.Families[realm.Souls[w.Id].Family].Place); if (_tolled.TryGetValue(paid, out int until) && until >= realm.Day) continue;
                if (realm.TollOn(t.Id, w.Id)) { _tolled[paid] = realm.Day + Realm.PassDays; Says(w.Id, at, "You are not of this place. There is a toll on strangers: pay it to me for a pass, and be quick.", 1); break; }
            }
        }
    }
    /// <summary>Guards in earshot of a shout come over to look at where the trouble was seen.</summary>
    void Fetches(Guest g, Point shout, Point seen)
    {
        for (int j = 0; j < _now.Count; j++) { ref readonly var w = ref _now.Walkers[j]; if (w.Look == Look.Guard && _frames.Realm.Souls[w.Id].Alive && !Loose(w.Id) && w.At(_part, out var from, out _, out _) && Map.Distance(from, shout) <= Duel.GuardHears) g.Brawl.Chasers[w.Id] = new() { At = from, Looks = true, Goal = seen, Until = _time + Duel.GuardLooks }; }
    }
    /// <summary>One of the land says a thing aloud, to whoever is near enough and has them in view.</summary>
    void Says(int soul, Point at, string text, byte loud)
    {
        foreach (var o in _guests.Values) { int who = NumberOfSoul(o.Id, soul); if (who <= 0 || Map.Distance(o.At, at) > (loud == 2 ? Protocol.Yells : Protocol.Talks)) continue; var m = new NetDataWriter(); m.Put((byte)Tells.Heard); m.Put(who); m.Put(false); m.Put(loud); m.Put(text); Send(o, m); }
    }
}
