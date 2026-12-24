using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>One line on a page and the buttons under it. A button's id means something only to the server that sent it.</summary>
public sealed record Line(string Text, params Knob[] Knobs);
public readonly record struct Knob(string Id, string Label, bool Can);
/// <summary>A page as the server has written it. The game shows it and sends back which button was pressed; it knows nothing of the rules.</summary>
public sealed record Sheet(string Title, string Note, Line[] Lines);
/// <summary>What a player is in the middle of. It takes a while, and walking off gives it up.</summary>
public enum Busy : byte { None, Fell, Fish, Hunt, Gather }
/// <summary>How things stand with a player: what F would do here, their purse and pack, the way to a job, and what they are busy with.</summary>
public sealed record Standing(string Prompt, string Purse, string Way, Point To, Busy Doing);

/// <summary>
/// What a player does with the people of the land: buying, selling, jobs, beds, a stall, wood and wild food. Everything is worked out
/// here, from where the server has the player standing. The simulation keeps its own rules; this only sees to it that nobody deals with
/// somebody who is not there, and that a button is one the page offered.
/// </summary>
sealed class Dealings
{
    const double PersonReach = 3, StallReach = 4.5, DoorReach = 3.5, WellReach = 8, Strays = 0.6, FellSeconds = 6, SeekSeconds = 7;
    /// <summary>A step back is no reason for a page to close.</summary>
    const double Slack = 2;
    const int WoodToFell = 12;

    readonly RealmFrames _frames; readonly Realm _realm; public readonly Settler Me;
    /// <summary>Where they are now, and the hour that is on for everybody. Set before each call.</summary>
    public Point At; public Frame Now = null!; public double Part;
    string _page = "", _word = ""; List<RealmJob> _board = new(); Undertaking? _heading; readonly HashSet<string> _offered = new();
    Busy _busy; double _busyUntil; Point _busyAt; int _day = -1;

    public Dealings(RealmFrames frames, Settler me) { _frames = frames; _realm = frames.Realm; Me = me; }

    /// <summary>Something to tell the player once, or null.</summary>
    public string? Word() { if (_word == "") return null; string w = _word; _word = ""; return w; }
    public bool Reading => _page != "";
    public Busy Doing => _busy;

    // ---- what is at hand ----

    enum Hand { Nothing, Job, Stall, Person, Door, Board, Water, Tree }

    (Hand What, int Id, Undertaking? Job, string Prompt) Look()
    {
        if (Mine().FirstOrDefault(t => Map.Distance(t.Job.At, At) <= HireBoard.Near && Ready(t)) is { } job) return (Hand.Job, 0, job, "F  " + What(job.Job));
        if (Now.Counters.Where(c => Map.Distance(c.At, At) < StallReach && (c.Family >= 0 || _realm.Booths[-1 - c.Family].Keeper == Me)).OrderBy(c => Map.Distance(c.At, At)).Cast<Counter?>().FirstOrDefault() is { } s)
            return (Hand.Stall, s.Family, null, s.Family < 0 ? "F  see to your stall" : $"F  look over the stall ({Realm.Named(s.Sells)})");
        double near = PersonReach; int who = -1;
        for (int i = 0; i < Now.Count; i++)
        {
            ref readonly var w = ref Now.Walkers[i]; if (_realm.Souls[w.Id] is not { Alive: true, Clan: < 0, Family: >= 0 } || !w.At(Part, out var there, out _, out _)) continue;
            double d = Map.Distance(there, At); if (d < near) { near = d; who = w.Id; }
        }
        if (who >= 0) return (Hand.Person, who, null, $"F  speak to {_realm.Souls[who].Name}");
        foreach (var h in _realm.Houses) if (h is { Household: >= 0, Complete: true } && Map.Distance(h.Pitch.Door, At) < DoorReach) return (Hand.Door, h.Household, null, $"F  knock at the {_realm.NameOf(_realm.Families[h.Household])} family's door");
        if (ByWell(0)) return (Hand.Board, 0, null, "F  ask at the well who needs work done");
        if (_realm.ByWater(At)) return (Hand.Water, 0, null, "F  fish  ·  C  gather what grows");
        if (Sim.Land.At(At) is >= 0 and var c2 && c2 < Now.Trees.Length && Now.Trees[c2] >= WoodToFell) return (Hand.Tree, 0, null, "F  fell a tree  ·  H  hunt  ·  C  gather what grows");
        return (Hand.Nothing, 0, null, "");
    }
    IEnumerable<Undertaking> Mine() => _realm.Tasks.Where(t => t.Who == Me && t.State == JobState.Open);
    bool Ready(Undertaking t) => t.Job.Kind switch { TaskKind.Bring => Me.Has(t.Job.What) > 0, TaskKind.Tend => Me.Has(Ware.Herb) > 0, TaskKind.Clear => _realm.Clans[t.Job.Target].Lurk == null, _ => true };
    static string What(RealmJob j) => j.Kind switch { TaskKind.Bring => $"hand over the {Realm.Named(j.What)}", TaskKind.Build => "put in a day's building", TaskKind.Letter => "deliver the letter", TaskKind.Tend => "tend the sick", _ => "say the road is clear" };
    Booth? OwnStall() => _realm.PlaceAt(At) is { } s ? _realm.Booths.FirstOrDefault(b => b.Stands && b.Keeper == Me && b.Place == s.Id) : null;
    bool ByWell(double more) => Now.Works.Any(w => w.Plan == "well" && Map.Distance(w.Place.At, At) < WellReach + more);
    bool BySomebody() { foreach (var w in Now.Walkers.AsSpan(0, Now.Count)) if (_realm.Souls[w.Id] is { Alive: true, Clan: < 0, Family: >= 0 } && w.At(Part, out var there, out _, out _) && Map.Distance(there, At) < HireBoard.Near) return true; return false; }
    /// <summary>Whether a family can be dealt with from here: at its stall, at its door, or with one of them close by.</summary>
    bool Within(int family)
    {
        var f = _realm.Families[family];
        if (Now.Counters.Any(c => c.Family == family && Map.Distance(c.At, At) < StallReach + Slack)) return true;
        if (f.Home is { Complete: true } h && h.Household == family && Map.Distance(h.Pitch.Door, At) < DoorReach + Slack) return true;
        return f.Members.Any(i => _frames.Where(i, Part, Now) is { Indoors: false } there && Map.Distance(there.At, At) < HireBoard.Near);
    }

    public Standing Stands()
    {
        var mine = Mine().ToList(); if (_heading == null || !mine.Contains(_heading)) _heading = mine.FirstOrDefault();
        string way = _heading is { } t ? Ready(t) || t.Job.Kind is not (TaskKind.Bring or TaskKind.Tend) ? What(t.Job) : $"needs {t.Job.Count - t.Did} {Realm.Named(t.Job.What)}" : "";
        string purse = $"{Me.Coins:N0} coins  ·  {Me.Weight} of {Me.Limit} kg{(Me.DaysHungry > 0 ? $"  ·  hungry, {Me.DaysHungry} {(Me.DaysHungry == 1 ? "day" : "days")}" : "")}{(Me.Health < 100 ? $"  ·  {(Me.Limps ? "badly hurt" : "hurt")}, {Me.Health} of 100" : "")}";
        return new(_busy != Busy.None ? "" : Look().Prompt, purse, way, _heading?.Job.At ?? default, _busy);
    }

    // ---- what takes a while ----

    void Begin(Busy what, double now, double takes) { if (_busy != Busy.None) return; _page = ""; _busy = what; _busyUntil = now + takes; _busyAt = At; _word = what switch { Busy.Fish => "You wait over the water.", Busy.Hunt => "You go quietly, and look for tracks.", Busy.Gather => "You look through what grows here.", _ => "" }; }
    public void Goes(double now)
    {
        if (_day != Now.Day) { if (_day >= 0) Woken(); _day = Now.Day; }
        if (_busy == Busy.None) return; if (Map.Distance(At, _busyAt) > Strays) { _busy = Busy.None; return; } if (now < _busyUntil) return;
        var what = _busy; _busy = Busy.None;
        if (what == Busy.Fell) { int logs = _realm.CutTree(Me, At, 3); _word = logs > 0 ? $"{logs} logs." : Me.RoomFor(Ware.Log) == 0 ? "You cannot carry any more." : "There is nothing left here worth felling."; }
        else _word = _realm.Seek(Me, what switch { Busy.Fish => Wild.Fish, Busy.Hunt => Wild.Game, _ => Wild.Greens }, At).Say;
    }
    void Woken() => _word = Me.Slept switch { Night.Frozen => $"You slept out in the frost, and it has got into your bones. A bed, or {Realm.FireLogs} logs for a fire, would keep it off.", Night.Fire => "A fire kept the frost off you.", Night.Bed when Me.Bed >= 0 => $"You slept in a bed. {Me.BedCosts} coins.", _ => _word };

    // ---- the page ----

    /// <summary>The page that is open, as it stands now. Null if there is none, or if whoever it was with is out of reach.</summary>
    public Sheet? Write()
    {
        if (_page == "") return null; var parts = _page.Split(':'); int id = parts.Length > 1 ? int.Parse(parts[1]) : -1;
        var sheet = parts[0] switch { "trade" => Trade(id), "person" => Person(id), "jobs" => Jobs(), "beds" => Beds(), "stall" => Stall(), "mine" => MyPage(), _ => null };
        if (sheet == null) { _page = ""; _offered.Clear(); return null; }
        foreach (var l in sheet.Lines) foreach (var k in l.Knobs) if (k.Can) _offered.Add(k.Id);
        return sheet;
    }
    void Open(string page) { if (page != _page) _offered.Clear(); _page = page; }

    static string Large(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
    static string Coin(long n) => $"[color=#e3a857]{n:N0}[/color]";
    static string Faint(string s) => $"[color=#998c75]{s}[/color]";

    Sheet? Trade(int family)
    {
        if (family < 0 || family >= _realm.Families.Count || _realm.Families[family] is not { Gone: false } f || !Within(family)) return null;
        string title = $"The {_realm.NameOf(f)} family of {_realm.Places[f.Place].Name}"; if (_realm.Shuns(f, Me)) return new(title, "They want nothing to do with you.", Array.Empty<Line>());
        var all = _realm.Dealing(Me, family); var lines = new List<Line>();
        string note = all.Count == 0 ? "They have nothing to spare today, and want for nothing you could bring." : $"They have {f.Coins:N0} coins.";
        foreach (var b in all.Where(b => b.Sells)) lines.Add(new($"{Large(Realm.Named(b.What))}  ·  {b.Count} to sell at {Coin(b.Price)} each", Lots(b, "buy", "Buy", (int)Math.Min(b.Count, Math.Min(Me.Coins / b.Price, Me.RoomFor(b.What))))));
        foreach (var b in all.Where(b => !b.Sells)) lines.Add(new($"They want {b.Count} {Realm.Named(b.What)} and give {Coin(b.Price)} each. You have {Me.Has(b.What)}.", Lots(b, "sell", "Sell", Math.Min(b.Count, Me.Has(b.What)))));
        return new(title, note, lines.ToArray());
        // The price goes with the button: nobody pays more, or is paid less, than the page said when they pressed it.
        Knob[] Lots(Bargain b, string does, string word, int most) => new[] { 1, 5, most }.Where(n => n == 1 || n <= most && n > 1).Distinct().Select(n => new Knob($"{does}:{family}:{(int)b.What}:{n}:{b.Price}", $"{word} {n}", most >= n && n > 0)).ToArray();
    }

    Sheet? Person(int id)
    {
        if (id < 0 || id >= _realm.Souls.Count || _realm.Souls[id] is not { Alive: true, Clan: < 0, Family: >= 0 } p || _frames.Where(id, Part, Now) is not { Indoors: false } there || Map.Distance(there.At, At) > HireBoard.Near) return null;
        var (name, line, facts) = _frames.Describe(id);
        return new(name, Faint(line) + "\n" + string.Join("\n", facts), new[] { new Line("", new Knob($"trade:{p.Family}", "Trade with their family", !_realm.Shuns(_realm.Families[p.Family], Me)), new Knob("jobs", "Ask who needs work done", true), new Knob("beds", "Ask for a bed", true)) });
    }

    Sheet? Jobs()
    {
        if (_realm.PlaceAt(At) is not { } s || !ByWell(Slack) && !BySomebody()) return null;
        _board = _realm.Board(s.Id).OrderByDescending(j => j.Pay).Take(20).ToList(); var lines = new List<Line> { new("", new Knob("beds", "Ask who has a bed for the night", true)) };
        foreach (var j in _board) { string? no = _realm.WhyNot(Me, j, listed: true); lines.Add(new($"{j.Text}\n{Coin(j.Pay)} coins  ·  within {j.Days} days{(no != null ? "\n" + Faint(no) : "")}", new Knob("take:" + Name(j), "Take it on", no == null))); }
        return new($"Work in {s.Name}", _board.Count == 0 ? "Nobody needs anything done today that they can pay for." : "What people here need and can pay for. The pay is set aside when you take it on.", lines.ToArray());
    }
    /// <summary>A job by what it is, not by where it stands in the list, which moves when somebody else takes one.</summary>
    static string Name(RealmJob j) => $"{(int)j.Kind}:{j.Place}:{j.Client}:{(int)j.What}:{j.Target}:{j.Count}:{j.Pay}";

    Sheet? Beds()
    {
        if (_realm.PlaceAt(At) is not { } s || !ByWell(Slack) && !BySomebody()) return null; var all = _realm.Beds(Me, s.Id).Take(12).ToList();
        return new($"A bed in {s.Name}", all.Count == 0 ? $"Nobody here has a bed to spare for you. In winter a fire of {Realm.FireLogs} logs keeps the frost off." : "Paid each night, until you leave it. Wounds mend faster in a bed, and the frost stays out.",
            all.Select(b => new Line($"{(b.Inn ? "The inn of" : "A corner with")} the {_realm.NameOf(_realm.Families[b.Family])} family, for {Coin(b.Price)} a night", Me.Bed == b.Family ? new Knob("leavebed", "Leave it", true) : new Knob($"bed:{b.Family}", "Take it", Me.Coins >= b.Price))).ToArray());
    }

    Sheet MyPage()
    {
        var pack = Enum.GetValues<Ware>().Where(w => Me.Has(w) > 0).Select(w => $"{Me.Has(w)} {Realm.Named(w)}").ToList(); var lines = new List<Line>();
        for (int n = 0; n < _realm.Tasks.Count; n++)
            if (_realm.Tasks[n] is { State: JobState.Open } t && t.Who == Me) lines.Add(new($"{t.Job.Text}\n{t.Did} of {t.Job.Count} done  ·  {Coin(t.Held)} coins  ·  {Math.Max(0, t.Due - _realm.Day)} days left", new Knob("head:" + Name(t.Job), "Point the way", _heading != t), new Knob("drop:" + Name(t.Job), "Give it up", true)));
        if (Me.Bed >= 0) lines.Add(new($"You sleep with the {_realm.NameOf(_realm.Families[Me.Bed])} family of {_realm.Places[_realm.Families[Me.Bed].Place].Name}, for {Me.BedCosts} coins a night.", new Knob("leavebed", "Leave it", true)));
        if (_realm.PlaceAt(At) is { } here && here.Market.Seat == here.Id && OwnStall() == null)
            lines.Add(new($"{here.Name} has a market. A stall there takes {Realm.StallPlanks} planks to put up. The ground costs {Realm.RentAt(here)} coins a day, and somebody to mind it about {_realm.ClerkAsks(here)}.", new Knob("open", "Take a stall", _realm.FineOn(Me, here.Id) == 0 && Me.Has(Ware.Plank) >= Realm.StallPlanks)));
        foreach (var b in _realm.Booths.Where(b => b.Stands && b.Keeper == Me)) lines.Add(new($"Your stall in {_realm.Places[b.Place].Name}: {b.Till:N0} coins in the till, {b.TookToday:N0} taken yesterday{(b.Clerk < 0 ? ", nobody minding it" : "")}.", new Knob("stall", "See to it", OwnStall() == b)));
        return new("You", $"{Me.Coins:N0} coins. In your pack: {(pack.Count == 0 ? "nothing" : string.Join(", ", pack))}.", lines.ToArray());
    }

    Sheet? Stall()
    {
        if (OwnStall() is not { } b) return null; var s = _realm.Places[b.Place]; var lines = new List<Line>();
        lines.Add(new("", new Knob("clerk", "Hire a helper", b.Clerk < 0 && b.Till >= _realm.ClerkAsks(s)), new Knob("till:100", "Put in 100", Me.Coins >= 100), new Knob("till:-1", "Empty the till", b.Till > 0), new Knob("shut", "Give up the stall", true)));
        foreach (var w in Enum.GetValues<Ware>())
        {
            if (Callings.Service(w) || b.Has(w) == 0 && Me.Has(w) == 0) continue; int k = (int)w, ask = b.Ask(w), step = Math.Max(1, ask / 10);
            lines.Add(new($"{Large(Realm.Named(w))}  ·  {b.Has(w)} on the stall{(ask > 0 ? $" at {Coin(ask)}" : "")}, {Me.Has(w)} in your pack. They go for about {s.Market.Price[k]:0} here.",
                new Knob($"shelve:{k}", "Put out all", Me.Has(w) > 0), new Knob($"back:{k}", "Take back", b.Has(w) > 0), new Knob($"ask:{k}:{Math.Max(1, ask - step)}", "Cheaper", ask > 1), new Knob($"ask:{k}:{ask + step}", "Dearer", ask > 0)));
        }
        return new($"Your stall in {s.Name}", $"{b.Till:N0} coins in the till. {(b.Clerk >= 0 ? $"{_realm.Souls[b.Clerk].Name} minds it for {b.Wage} a day." : $"Nobody minds it, so it is shut. A helper wants about {_realm.ClerkAsks(s)} a day out of the till.")}", lines.ToArray());
    }

    // ---- what they ask for ----

    /// <summary>A key they have pressed, or a button of the page. Anything else is met with a shrug.</summary>
    public void Do(string what, double now)
    {
        switch (what)
        {
            case "close": Open(""); return;
            case "mine": if (_page == "mine") Open(""); else Open("mine"); return;
            case "use": if (_page != "") Open(""); else Use(now); return;
            case "hunt": Begin(Busy.Hunt, now, SeekSeconds); return;
            case "gather": Begin(Busy.Gather, now, SeekSeconds); return;
        }
        if (!_offered.Contains(what)) { _word = "That has changed."; return; }
        // Only what this server wrote on this player's page comes this far, so it can be taken apart as it was put together. They may have walked on since.
        if (Write() == null) { _word = "You are too far away."; return; }
        var w = what.Split(':'); int N(int i) => int.Parse(w[i]); var stall = OwnStall(); var here = _realm.PlaceAt(At);
        switch (w[0])
        {
            case "trade" or "jobs" or "beds" or "stall": Open(what); break;
            case "buy" or "sell":
                bool buys = w[0] == "buy"; var ware = (Ware)N(2);
                if (_realm.Dealing(Me, N(1)).FirstOrDefault(b => b.What == ware && b.Sells == buys) is not { Count: > 0 } deal || (buys ? deal.Price > N(4) : deal.Price < N(4))) { _word = buys ? "They no longer have it at that price." : "They will not take it at that price now."; break; }
                var (n, coins) = buys ? _realm.BuyFrom(Me, N(1), ware, N(3)) : _realm.SellTo(Me, N(1), ware, N(3));
                _word = n == 0 ? buys ? "They no longer have it at that price." : "They will not take it now." : buys ? $"{n} {Realm.Named(ware)} for {coins:N0}." : $"{n} {Realm.Named(ware)} sold. {coins:N0} after the market's dues."; break;
            case "take":
                if (_board.FirstOrDefault(j => "take:" + Name(j) == what) is not { } job) { _word = "That has been seen to."; break; }
                var got = _realm.TakeJob(Me, job); if (got != null) _heading = got; _word = got != null ? "It is yours. The arrow shows the way." : _realm.WhyNot(Me, job) ?? "That has been seen to."; break;
            case "head": _heading = Mine().FirstOrDefault(t => "head:" + Name(t.Job) == what) ?? _heading; break;
            case "drop": if (Mine().FirstOrDefault(t => "drop:" + Name(t.Job) == what) is { } off) _realm.GiveUp(off); break;
            case "bed": _word = _realm.TakeBed(Me, N(1)) ? $"The bed is yours from tonight, for {Me.BedCosts} a night." : "They cannot take you in now."; break;
            case "leavebed": _realm.LeaveBed(Me); _word = "You give up the bed."; break;
            case "open": if (here != null && _realm.OpenBooth(Me, here.Id) != null) Open("stall"); else _word = "There is no room for a stall of yours here."; break;
            case "clerk": if (stall != null) _word = _realm.HireClerk(stall) ? $"{_realm.Souls[stall.Clerk].Name} will mind it from tomorrow." : "Nobody here will do it."; break;
            case "till": if (stall != null) _realm.MoveCoins(stall, N(1) < 0 ? -stall.Till : N(1)); break;
            case "shelve": if (stall != null && _realm.Shelve(stall, (Ware)N(1), Me.Has((Ware)N(1))) == 0) _word = "The stall will not hold any more."; break;
            case "back": if (stall != null) _realm.Unshelve(stall, (Ware)N(1), stall.Has((Ware)N(1))); break;
            case "ask": if (stall != null) _realm.SetAsk(stall, (Ware)N(1), N(2)); break;
            case "shut": if (stall != null) { _realm.CloseBooth(stall); Open(""); } break;
        }
    }

    void Use(double now)
    {
        var (what, id, job, _) = Look();
        switch (what)
        {
            case Hand.Job: _word = _realm.Work(job!, At).Say; break;
            case Hand.Person: Open("person:" + id); break;
            case Hand.Stall: Open(id < 0 ? "stall" : "trade:" + id); break;
            case Hand.Door: Open("trade:" + id); break;
            case Hand.Board: Open("jobs"); break;
            case Hand.Water: Begin(Busy.Fish, now, SeekSeconds); break;
            case Hand.Tree: Begin(Busy.Fell, now, FellSeconds); break;
        }
    }
}
