using LivingWorld.Sim;
namespace LivingWorld.Net;

// Who leads and who gathers the tax, as anybody near by sees and hears it. The rules are Realm's (RealmRule.cs).
public sealed partial class Host
{
    readonly HashSet<int> _leaders = new(), _gathers = new(); readonly Dictionary<int, int> _took = new(); readonly HashSet<int> _keep = new();
    /// <summary>The door each place's gatherer was last heard at, on what day and since when, and whether the household has answered.</summary>
    readonly Dictionary<int, (int Day, int Call, double Since, bool Answered)> _asked = new();
    bool Leading(int soul) => soul >= 0 && _leaders.Contains(soul);
    /// <summary>Whoever leads walks and talks with the staff in hand, and puts it by for any tool. A steward who keeps the place for them has its keys.</summary>
    Hold Rules(int soul, Does does, Hold has) => Leading(soul) && does is Does.Stand or Does.Walk or Does.Run or Does.Talk && has == Hold.None ? Hold.StaffLeader : soul >= 0 && _keep.Contains(soul) && does is Does.Stand or Does.Walk or Does.Run or Does.Talk && has == Hold.None ? Hold.Keys : has;
    Hold HoldOf(Guest g, int seed) { var has = g.Deals.Holds(g.Brawl.Arm, seed); return g.Brawl.Arm == Arm.None && g.Deals.Doing == Busy.None && g.Deals.Shows == Palm.Nothing ? Rules(g.Deals.Me.Soul, Does.Stand, has) : has; }
    void WhoRules() { _leaders.Clear(); _gathers.Clear(); _keep.Clear(); _rights.Clear(); foreach (var s in Realm.Places) foreach (var c in s.RightCalls(_now.Day)) { _rights.TryAdd(c.Who, c); _rights.TryAdd(c.By, c); } foreach (var s in Realm.Places) { if (s.Leader >= 0) _leaders.Add(s.Leader); if (Realm.Keeping(s) is >= 0 and var k) _keep.Add(k); if (Gathering(s)) _gathers.Add(s.Collector); if (Helps(s)) _gathers.Add(s.Takings[^1].Who); } }
    bool Gathering(Settlement s) => s.Collector >= 0 && s.TaxedOn == _now.Day && s.TaxCalls.Count > 0;

    /// <summary>Whoever leads goes to the chest for some of it today.</summary>
    bool Helps(Settlement s) => s.Leader >= 0 && s.Takings.Count > 0 && s.Takings[^1] is var t && t.Day == _now.Day;
    bool AtIt(Settlement s) => Helps(s) && _frames.Where(s.Takings[^1].Who, _part, _now) is { } w && Map.Distance(w.At, s.AtChest) < 0.5;
    /// <summary>For pictures: the tax is being gathered, and whoever leads is out of doors near where it begins.</summary>
    bool LedInSight(Settlement s) => _o.Guarded ? Gathering(s) && s.Escort >= 0 && s.TaxCalls.Count > 2 : Gathering(s) && s.TaxCalls.Count > 5 && s.Collector != s.Leader && _frames.Where(s.Leader, 0, _now) is { Indoors: false } at && Map.Distance(at.At, s.TaxCalls[0].At) < 60;

    Settlement? KeptInSight() => Realm.Places.Find(s => Realm.Keeping(s) is >= 0 and var k && _frames.Where(k, 0.02, _now) is { } w && _frames.Where(k, 0.2, _now) is { } then && Map.Distance(w.At, s.AtChest) < 0.5 && Map.Distance(then.At, s.AtChest) < 0.5);
    /// <summary>For pictures: somebody leads a village, names a steward and goes away.</summary>
    void LeavesASteward()
    {
        for (int i = 0; i < 40 && Realm.SettleAsChild() is { } who; i++) { Realm.GrowUp(who); Realm.Acclaim(who); if (Realm.LedBy(who) is { } s && Realm.Souls.Exists(p => Realm.CanName(who, p.Id) && Realm.NameSteward(who, p.Id).Contains("whenever"))) { Realm.LieDown(who, Realm.HomeOf(Realm.KinOf(who)!), 0); break; } }
        for (int h = 0; h < 24 * 20 && KeptInSight() == null; h++) _now = _frames.Next();
    }

    /// <summary>At each door the tax is asked for aloud, and whoever is at home answers. Once a second.</summary>
    void AsksForTax()
    {
        var realm = _frames.Realm;
        foreach (var s in realm.Places)
        {
            if (Helps(s) && _took.GetValueOrDefault(s.Id, -1) != _now.Day) for (int i = 0; i < _now.Count; i++) { ref readonly var w = ref _now.Walkers[i]; if (w.Id == s.Takings[^1].Who && w.At(_part, out var by_, out _, out bool goes) && !goes && Map.Distance(by_, s.AtChest) < 1) { _took[s.Id] = _now.Day; Says(w.Id, by_, w.Id == s.Leader ? "I see to this village. This is what I am owed for it." : "They are away, and I do the work. They will not miss this.", 1); } }
            if (!Gathering(s) || Loose(s.Collector)) continue; Point? stands = null;
            for (int i = 0; i < _now.Count; i++) { ref readonly var w = ref _now.Walkers[i]; if (w.Id != s.Collector) continue; if (w.At(_part, out var spot, out _, out bool moving) && !moving && w.PoseAt(_part) == Pose.Talks) stands = spot; break; }
            if (stands is not { } at) continue; bool Here(int k) => k >= 0 && k < s.TaxCalls.Count && Map.Distance(s.TaxCalls[k].At, at) < 2.5;     // they step aside for whoever is at the door already
            // The next door is the first one here they have not asked at. Two households under one roof are asked one after the other.
            if (!_asked.TryGetValue(s.Id, out var a) || a.Day != _now.Day) a = (_now.Day, -1, 0, true); int door = a.Call; if (!Here(door) || a.Answered && _time > a.Since + 8) for (int k = door + 1; k < s.TaxCalls.Count; k++) if (Here(k)) { door = k; break; }
            if (!Here(door)) continue; var call = s.TaxCalls[door];
            if (a.Call != door) { _asked[s.Id] = (_now.Day, door, _time, false); Says(s.Collector, at, $"The tax for {s.Name}: {call.Asked:N0}{(realm.PaysInCoin(at) ? "" : ", in goods,")} from this house.", 1); continue; }
            if (a.Answered || _time < a.Since + 3) continue; _asked[s.Id] = a with { Answered = true };
            if (call.Family < 0 || realm.Families[call.Family] is not { Gone: false } f) continue;
            if (_frames.AtHome(f, _part, _now) is not (>= 0 and var who) || _frames.Where(who, _part, _now) is not { } by) { Says(s.Collector, at, call.Said switch { TaxSaid.Refuses => "Nobody comes to the door. They will not pay, then.", _ => "Nobody in. They have left it out for me." }, 1); continue; }
            string leads = s.Leader >= 0 ? realm.Souls[s.Leader].Name : "anybody";
            Says(who, by.At, call.Said switch { _ when call.Forced => $"With a guard at the door? Take your {call.Paid:N0}, then.", TaxSaid.Pays => "Here it is, all of it.", TaxSaid.Poor => call.Paid > 0 ? $"Take {call.Paid:N0}. We must eat on the rest." : "We have nothing to spare. Look for yourself.", TaxSaid.Hides => $"{call.Paid:N0} is all there is in the house.", _ => $"Not a coin. We do not answer to {leads}." }, 1);
        }
    }

    readonly Dictionary<int, RightCall> _rights = new(); readonly Dictionary<RightCall, (double Since, bool Answered)> _dealt = new();
    /// <summary>What passes between whoever buys a right and whoever sells it: coins first, and then the paper. Whoever is caught without one pays there and then.</summary>
    Palm RightIn(int soul, Point at)
    {
        if (!_rights.TryGetValue(soul, out var c) || Map.Distance(Realm.StandsFor(c, soul).At, at) > 3) return Palm.Nothing; bool given = _dealt.TryGetValue(c, out var d) && _time > d.Since + 5; var coins = Realm.PaysInCoin(at) ? Palm.Coins : Palm.Goods;
        return c.Paid == 0 ? Palm.Nothing : c.Caught ? soul == c.Who == !given ? coins : Palm.Nothing : soul == c.Who == given ? Palm.Paper : coins;
    }
    /// <summary>What they say to each other over it, once both stand there. Once a second.</summary>
    void SpeaksOfRights()
    {
        foreach (var gone in _dealt.Keys.Where(c => !_rights.ContainsValue(c)).ToList()) _dealt.Remove(gone);
        foreach (var c in _rights.Values.Distinct())
        {
            bool There(int id) => !Loose(id) && _frames.Where(id, _part, _now) is { Indoors: false } w && Map.Distance(w.At, Realm.StandsFor(c, id).At) < 3; if (!There(c.Who)) continue; bool both = There(c.By); if (c.Caught && !both) continue;
            if (c.Pulls) { if (_dealt.TryAdd(c, (_time, true))) Says(c.Who, Realm.StandsFor(c, c.Who).At, "Nobody gave leave for this. Down it comes.", 1); continue; }
            var (at, to) = Realm.StandsFor(c, c.Who); string sum = Realm.PaysInCoin(at) ? $"{c.Paid:N0}" : $"{c.Paid:N0} in goods";
            if (!_dealt.TryGetValue(c, out var d)) { _dealt[c] = (_time, false); if (c.Caught) Says(c.By, to, c.What == "building" ? "Nobody gave you leave to build here. You know what it costs." : $"You have no {c.What} right here. You know what it costs.", 1); else Says(c.Who, at, c.What == "building" ? $"Leave for my household to build here: {sum}." : $"The {c.What} right for my household: {sum}.", 1); }
            else if (!d.Answered && _time > d.Since + 4) { _dealt[c] = d with { Answered = true }; if (c.Caught) Says(c.Who, at, c.Paid > 0 ? $"Take {sum}, then. My house has to live." : "I have nothing to give you.", 1); else if (both) Says(c.By, to, c.What == "building" ? "Here is the paper. That plot, and no other." : $"Here is the paper. It is good for {Realm.RightDays} days.", 1); }
        }
    }
}
