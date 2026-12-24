using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// The player's dealings with the town beyond the market stall: the notice board and the jobs on it, a trade of their
// own, the state of their gear, rented workrooms, and a shop. The rules are in the simulation library (HireBoard,
// Professions, Wear, Premises, Crafts, Shops). This part finds what is at hand, asks the rules, and fills the panel.
public partial class Main
{
    /// <summary>Which page of the town panel is open, or "" for none.</summary>
    string _page = "";
    List<JobOffer> _papers = new();
    int _papersAt = -1;                 // the hour the board was last read
    Profession? _only;                  // the one profession shown on the board, or null for all
    double _pageSeenAt, _surveyedAt;
    /// <summary>The job the arrow points to.</summary>
    Contract? _heading;

    /// <summary>What is within reach, looked up a few times a second because the simulation has to be asked.</summary>
    Contract? _jobHere;
    Premise? _roomHere;
    string _roomName = "";
    List<(Contract Job, Point At)> _jobs = new();

    /// <summary>What F would do about the town here.</summary>
    enum Near { Nothing, Job, Board, Room, OwnGear, Shop }
    Near _near;
    Vector3 _nearAt;
    Fitting _nearFitting;

    const float DoorReach = 8.5f, JobReach = 11;
    static readonly string[] StallPieces = { "market_stall_red", "market_stall_green" };
    static readonly (string Piece, Fitting Fitting)[] GearPieces = { ("bread_oven", Fitting.Oven), ("forge", Fitting.Forge), ("herb_rack", Fitting.Infirmary) };
    static readonly Stuff[] Wares = { Stuff.Log, Stuff.Ore, Stuff.Grain, Stuff.Bread, Stuff.Tool };

    Point FeetAt => new(_player.Feet.X, -_player.Feet.Z);

    /// <summary>Stands the notice board on the market square.</summary>
    void SettleTown()
    {
        var square = V(Map.Market);
        _built.PutCommon("notice_board", square.X + 5.5f, square.Z + 3.5f, 1);
    }

    /// <summary>Runs something with the simulation held still. False if it is busy and the caller would not wait.</summary>
    bool Ask(Action what, bool wait)
    {
        if (_skip != null || !System.Threading.Monitor.TryEnter(_gate, wait ? System.Threading.Timeout.Infinite : 0)) return false;
        try { what(); return true; }
        finally { System.Threading.Monitor.Exit(_gate); }
    }

    // ---- what is at hand ----

    void Survey(bool wait) => Ask(() =>
    {
        _surveyedAt = _time;
        var world = _maker.World; var at = FeetAt;
        _jobs = world.ContractsOf(_settler).Select(c => (c, world.PlaceOf(c))).Where(x => x.Item2 != null).Select(x => (x.c, x.Item2!.Value)).ToList();
        _jobHere = _jobs.Where(j => Map.Distance(j.At, at) <= JobReach).OrderBy(j => Map.Distance(j.At, at)).Select(j => j.Job).FirstOrDefault();
        _roomHere = null;
        foreach (var f in Enum.GetValues<Fitting>())
            if (world.RoomAt(f, at) is { } r && r.Settler != _settler && Map.Distance(r.At, at) <= DoorReach) { _roomHere = r; _roomName = RoomName(world, r); break; }
        if (_heading != null && _jobs.All(j => j.Job != _heading)) _heading = null;
        if (_heading == null && _jobs.Count > 0) _heading = _jobs[0].Job;
    }, wait);

    static string RoomName(World world, Premise r) =>
        r.Settler != null ? $"a settler's {Workrooms.Names[(int)r.Fitting]}" : r.Owner >= 0 && world.Households[r.Owner].Members.Count > 0 ? $"{world.People[world.Households[r.Owner].Members[0]].Name}'s {Workrooms.Names[(int)r.Fitting]}" : $"the town's {Workrooms.Names[(int)r.Fitting]}";

    /// <summary>What F would do about the town where the player stands, in words, or null.</summary>
    string? TownHere(Vector3 feet)
    {
        _near = Near.Nothing;
        if (_jobHere is { State: JobState.Open } job) { _near = Near.Job; return $"F  {job.Next}"; }
        if (_built.Station(feet, BenchReach, "notice_board") is { } board) { _near = Near.Board; _nearAt = board; return "F  read the notice board"; }
        if (_built.Station(feet, BenchReach + 0.4f, StallPieces) is { } stall) { _near = Near.Shop; _nearAt = stall; return "F  see to your stall"; }
        foreach (var (piece, fitting) in GearPieces)
            if (_built.Station(feet, BenchReach, piece) is { } gear) { _near = Near.OwnGear; _nearAt = gear; _nearFitting = fitting; return $"F  use the {Lots.PartOf(piece)!.Label.ToLowerInvariant()}"; }
        if (_roomHere != null) { _near = Near.Room; _nearFitting = _roomHere.Fitting; _nearAt = V(_roomHere.At); return $"F  {_roomName}"; }
        return null;
    }

    /// <summary>The F key, when what is nearest is the town's business.</summary>
    void UseTown()
    {
        Survey(wait: true);
        if (TownHere(_player.Feet) == null) return;
        switch (_near)
        {
            case Near.Job: DoJob(_jobHere!); break;
            case Near.Board: Open("board"); break;
            case Near.Shop: Open("shop"); break;
            case Near.Room or Near.OwnGear: Open("room"); break;
        }
    }

    // ---- work that takes a while ----

    /// <summary>Work in hand: what is shown, how long one round of it takes, and what happens at the end of each. It goes on while that returns true.</summary>
    sealed record Task_(string Doing, Clip Clip, Tool Held, float Seconds, Func<bool> Round);
    Task_? _task;
    float _taskDone;

    void Start(Task_ task)
    {
        ClosePage();
        if (_arm != Arm.None) TakeUp(Arm.None, false);
        _player.Goal = null; _player.Face(_nearAt); _player.Held = task.Held;
        _task = task; _taskDone = 0;
    }
    void StopTask() { if (_task == null) return; _task = null; _player.Rest(); _player.Held = Tool.None; }

    /// <summary>Call every frame on foot, before anything else is looked at.</summary>
    void Towning(float delta, Vector3 feet, bool away)
    {
        if (_time >= _surveyedAt + 0.3) Survey(wait: false);
        if (_task is { } task)
        {
            if (away || _down >= 0) StopTask();
            else
            {
                _taskDone += Mathf.Min(delta, 0.25f);
                _player.Work(task.Clip, _taskDone / Labour.StrokeSeconds % 1);
                if (_taskDone >= task.Seconds) { _taskDone = 0; if (!task.Round() && _task == task) StopTask(); }
            }
        }
        if (_page is "board" or "shop" or "room" or "goods" && feet.DistanceTo(_nearAt) > DoorReach + 4) ClosePage();       // walked off
        if (_page != "" && _time >= _pageSeenAt + 1) ShowPage(wait: false);
        PointTheWay(feet);
    }

    void PointTheWay(Vector3 feet)
    {
        if (_heading == null || _jobs.FirstOrDefault(j => j.Job == _heading) is not { Job: not null } job || _heading.State != JobState.Open) { _hud.SetWay(null); return; }
        var to = V(job.At) - feet; to.Y = 0;
        float yaw = _rig.Yaw, right = to.X * Mathf.Cos(yaw) - to.Z * Mathf.Sin(yaw), ahead = -to.X * Mathf.Sin(yaw) - to.Z * Mathf.Cos(yaw);
        int left = Math.Max(0, _heading.Due - (_frame.Day * 24 + _frame.Hour));
        string far = to.Length() <= JobReach ? "here" : $"{Mathf.Round(to.Length() / 10) * 10:0} m";
        _hud.SetWay($"{_heading.Next}  ·  {far}  ·  {Hours(left)} left", Mathf.Atan2(right, ahead));
    }

    static string Hours(int h) => h >= 48 ? $"{h / 24} days" : h == 1 ? "1 hour" : $"{h} hours";

    // ---- jobs ----

    void DoJob(Contract job)
    {
        if (job.Offer.Brings is { } brings && _settler.Has(brings.What) < brings.Count) { Step(); return; }       // the rules say what is missing
        switch (job.Offer.Kind)
        {
            case JobKind.RaiseHouse or JobKind.WallWork: Start(new("Building", Clip.Hammer, Tool.Hammer, 5 + 2 * job.Offer.Units, Step)); break;
            case JobKind.Mending or JobKind.Tending: Start(new(job.Offer.Kind == JobKind.Mending ? "Sewing" : "Seeing to them", Clip.Knead, Tool.None, 5, Step)); break;
            default: Step(); break;
        }
        bool Step()
        {
            JobStep done = default;
            Ask(() => done = _maker.World.Work(job, FeetAt), wait: true);
            string say = done.Say;
            if (done.Finished) say += $" You are paid {done.Paid:N0} coins.";
            if (done.Experience > 0) say += $" {done.Experience} experience.";
            if (done.NewLevel) say += $" You are now level {_settler.Career.Level(job.Offer.Profession)} in {Professions.Names[(int)job.Offer.Profession]}.";
            if (say != "") _hud.Flash(say);
            Survey(wait: true);
            return false;
        }
    }

    // ---- the panel ----

    void Open(string page)
    {
        if (_skip != null) return;
        CloseTrade(); Follow(-1);
        _page = page;
        if (page == "board") _papersAt = -1;
        ShowPage(wait: true);
    }
    void ClosePage() { _page = ""; _hud.HideTown(); }

    static readonly (string Id, string Label)[] Own = { ("jobs", "Jobs"), ("trade", "Your trade"), ("gear", "Gear") };

    void ShowPage(bool wait)
    {
        if (_page == "") return;
        Ask(() =>
        {
            _pageSeenAt = _time;
            var rows = new List<TownRow>(); var tabs = new List<(string, string, bool)>();
            string title, note = "";
            if (Own.Any(o => o.Id == _page)) { title = "You and the town"; foreach (var (id, label) in Own) tabs.Add(("own:page:" + id, label, id == _page)); }
            else title = "";
            switch (_page)
            {
                case "jobs": note = JobsPage(rows); break;
                case "trade": note = TradePage(rows); break;
                case "gear": note = GearPage(rows); break;
                case "board": title = "The notice board"; note = BoardPage(rows, tabs); break;
                case "goods": title = "Other goods"; note = GoodsPage(rows); break;
                case "room": note = RoomPage(rows, out title); break;
                case "shop": title = "Your stall"; note = ShopPage(rows); break;
            }
            _hud.SetTown(title, note, tabs, rows);
        }, wait);
    }

    static string Faded(string s) => $"[color=#998c75]{s}[/color]";
    static string Warn(string s) => $"[color=#e0744a]{s}[/color]";

    string JobsPage(List<TownRow> rows)
    {
        int now = _frame.Day * 24 + _frame.Hour, n = 0;      // the hour on screen: the simulation is one ahead
        foreach (var c in _maker.World.ContractsOf(_settler))
            rows.Add(new($"{c.Next}\n{Faded($"{c.Offer.Pay:N0} coins  ·  {Hours(Math.Max(0, c.Due - now))} left")}", ($"own:head:{n}", _heading == c ? "The arrow shows the way" : "Show the way", _heading != c), ($"own:quit:{n++}", "Give it up", true)));
        return rows.Count == 0 ? "You have no job in hand. The notice board on the market square has work that people need done today." : Faded("Give a job up and that family will not hire you again for some weeks.");
    }

    string TradePage(List<TownRow> rows)
    {
        var career = _settler.Career; int day = _maker.World.Day;
        for (int i = 0; i < Professions.Count; i++)
        {
            var p = (Profession)i; bool mine = career.Main == p;
            string standing = $"level {career.Level(p)}  ·  {career.Experience(p)} of {Professions.ExperienceForLevel(career.Level(p) + 1)} experience";
            rows.Add(new($"{(mine ? $"[color=#e3a857]{Professions.Names[i]}[/color]" : Professions.Names[i])}  {Faded(standing + (Professions.HasWork(p) ? "" : "  ·  no jobs on the board yet"))}",
                mine ? Array.Empty<(string, string, bool)>() : new[] { ($"own:take-up:{i}", career.Main == null ? "Take it up" : $"Change to it ({Professions.DaysToChange} days)", true) }));
        }
        return career.Main is not { } m ? "You have no trade yet. Your first is free to take up. Better paid jobs want someone who knows the work."
            : career.LearningUntil > day ? $"You are learning {Professions.Names[(int)m]}, for {career.LearningUntil - day} more days." : $"Your trade is {Professions.Names[(int)m]}. {career.Done} jobs done, {career.Failed} let down.";
    }

    string GearPage(List<TownRow> rows)
    {
        for (int i = 0; i < Upkeep.Kinds; i++)
        {
            var g = (Gear)i; float now = _settler.Condition(g); bool clothes = g == Gear.Clothes;
            string state = now >= Upkeep.Dull ? $"{now:0} of 100" : clothes ? _settler.InRags ? "in rags" : "threadbare" : "dull: the work goes slower";
            string name = char.ToUpper(Upkeep.Names[i][0]) + Upkeep.Names[i][1..];
            rows.Add(new($"{name}  {(now >= Upkeep.Dull ? Faded(state) : Warn(state))}",
                ($"own:patch:{i}", clothes ? "Patch them" : "Put an edge on it", now < Math.Min(Upkeep.ByHand, _settler.Best(g))),
                ($"own:renew:{i}", clothes ? "Make new, 1 cloth" : "Swap for a new one, 1 tool", now < 99 && _settler.Has(clothes ? Stuff.Cloth : Stuff.Tool) > 0)));
        }
        return $"Making do costs nothing, but only brings a thing to {Upkeep.ByHand:0}. A smith does better, at the smithy.";
    }

    string BoardPage(List<TownRow> rows, List<(string, string, bool)> tabs)
    {
        var world = _maker.World; int now = world.Day * 24 + world.Hour;
        if (_papersAt != now) { _papersAt = now; _papers = world.Board(); }
        tabs.Add(("own:only:-1", "All", _only == null));
        foreach (var p in _papers.Select(o => o.Profession).Distinct().OrderBy(p => p)) tabs.Add(($"own:only:{(int)p}", Professions.Names[(int)p], _only == p));
        for (int i = 0; i < _papers.Count; i++)
        {
            var o = _papers[i];
            if (_only != null && o.Profession != _only) continue;
            string? no = world.WhyNot(_settler, o);
            string brings = o.Brings is { } b ? $"  ·  needs {Labour.Count(b.What, b.Count)}" : "";
            rows.Add(new($"{o.Title}\n{Faded($"{o.Pay:N0} coins  ·  within {Hours(o.Hours)}{brings}")}{(no != null ? "\n" + Warn(no) : "")}", ($"own:take:{i}", "Take this job", no == null)));
        }
        return rows.Count == 0 ? "Nobody needs anything of this kind today." : Faded("Each paper is a real need. If somebody else sees to it first, it comes down. The pay is held until the job is done.");
    }

    /// <summary>The market's other stalls: grain, bread, tools and cloth.</summary>
    string GoodsPage(List<TownRow> rows)
    {
        foreach (var what in new[] { Stuff.Grain, Stuff.Bread, Stuff.Tool, Stuff.Cloth })
        {
            if (World.GoodOf(what) is not { } good || _maker.World.OfferAt(good, Math.Max(0, _stallWas)) is not { } o) { rows.Add(new(Faded($"Nobody near this stall sells {Labour.Many[(int)what]} today."))); continue; }
            int pays = World.PaysFor(what, o.Price), can = (int)Math.Min(Math.Min(o.Stock, _settler.RoomFor(what)), _settler.Coins / Math.Max(1, o.Price));
            int sell = pays > 0 ? (int)Math.Min(Math.Min(_settler.Has(what), o.Room), o.Purse / pays) : 0, lots = what is Stuff.Tool or Stuff.Cloth ? 2 : 10;
            rows.Add(new($"{o.Name}  {Faded($"{o.Job.ToString().ToLower()}, {Labour.Many[(int)what]} at {o.Price:N0}, has {o.Stock}. You carry {_settler.Has(what)}.")}",
                ($"own:buy:{what}:1", $"Buy 1 for {o.Price:N0}", can >= 1), ($"own:buy:{what}:{lots}", $"Buy {lots}", can >= lots), ($"own:sell:{what}:1", $"Sell 1 for {pays - pays / 16:N0}", sell >= 1), ($"own:sell:{what}:9999", "Sell all", sell >= 2)));
        }
        return "";
    }
    int _stallWas;

    /// <summary>The room F was pressed at: the player's own gear, or a place in somebody's workroom.</summary>
    Premise? RoomNow()
    {
        var world = _maker.World;
        if (_near != Near.OwnGear) return _roomHere;
        var at = new Point(_nearAt.X, -_nearAt.Z);
        return world.Premises.FirstOrDefault(r => r.Stands && r.Settler == _settler && r.Fitting == _nearFitting && Map.Distance(r.At, at) < 3);
    }

    string RoomPage(List<TownRow> rows, out string title)
    {
        var world = _maker.World; var room = RoomNow(); string kind = Workrooms.Names[(int)_nearFitting];
        bool mine = room?.Settler == _settler, may = room != null && world.MayUse(_settler, room);
        title = room == null || mine ? $"Your {kind}" : char.ToUpper(_roomName[0]) + _roomName[1..];
        string note;
        if (room == null) { note = $"It is not a {kind} yet: nobody knows of it. Open it, and townsfolk of the trade can rent a place by the day."; rows.Add(new("", ("own:open-room", $"Open it as a {kind}", true))); }
        else if (mine)
        {
            note = $"{room.Used} of {room.Places} places are taken today. It has earned {room.Taken:N0} coins.";
            rows.Add(new($"A place is {room.Fee} coins a day", ("own:fee:-10", "10 less", room.Fee > Workrooms.LowestFee), ("own:fee:10", "10 more", room.Fee < Workrooms.HighestFee), ("own:close-room", "Close it", true)));
        }
        else
        {
            note = may ? "You have paid for a place here today." : $"A place here is {room.Fee} coins for the day. {Math.Max(0, room.Places - room.Used)} of {room.Places} are free.";
            if (!may) rows.Add(new("", ("own:rent", $"Take a place for {room.Fee} coins", room.Used < room.Places && _settler.Coins >= room.Fee)));
        }
        foreach (var craft in Craft.All)
            if (craft.Fitting == _nearFitting)
                rows.Add(new($"{(craft == Craft.Bake ? "Bake bread from grain" : "Forge tools from ore")}  {Faded($"you carry {Labour.Count(craft.From, _settler.Has(craft.From))}")}", ("own:make", craft == Craft.Bake ? "Bake" : "Forge", _settler.Has(craft.From) > 0 && (may || craft.AtHome > 0))));
        if (_nearFitting == Fitting.Forge)
        {
            int smith = SmithOf(room); var person = smith >= 0 ? world.People[smith] : null;
            for (int i = 0; i < Upkeep.Kinds; i++)
            {
                var g = (Gear)i;
                if (g == Gear.Clothes || _settler.Condition(g) > 80) continue;
                var ways = new List<(string, string, bool)>();
                if (person != null) ways.Add(($"own:mend-by:{i}", $"{person.Name} mends it for {world.MendingFee(person)}", _settler.Coins >= world.MendingFee(person)));
                ways.Add(($"own:mend:{i}", "Mend it yourself, 1 ore", may && _settler.Has(Stuff.Ore) > 0));
                rows.Add(new($"Your {Upkeep.Names[i]}  {Faded($"{_settler.Condition(g):0} of 100")}", ways.ToArray()));
            }
        }
        return note;
    }

    /// <summary>The smith who keeps a smithy, or -1.</summary>
    int SmithOf(Premise? room) => room is not { Owner: >= 0 } ? -1 : _maker.World.Households[room.Owner].Members.Where(id => _maker.World.People[id] is { Alive: true, Job: Job.Smith }).DefaultIfEmpty(-1).First();

    Shop? ShopNow() { var at = new Point(_nearAt.X, -_nearAt.Z); return _maker.World.Shops.FirstOrDefault(s => s.Stands && s.Keeper == _settler && Map.Distance(s.At, at) < 3); }

    string ShopPage(List<TownRow> rows)
    {
        var world = _maker.World;
        if (ShopNow() is not { } shop)
        {
            var at = new Point(_nearAt.X, -_nearAt.Z);
            rows.Add(new("", ("own:open-shop", "Open for trade here", true)));
            return $"Ground rent here is {Shopkeeping.RentAt(at)} coins a day, and a clerk wants {Shopkeeping.Wage}. Both come out of the till each morning, so put coins in it.";
        }
        rows.Add(new($"Till  {shop.Till:N0} coins", ("own:till:200", "Put in 200", _settler.Coins >= 200), ("own:till:1000", "Put in 1,000", _settler.Coins >= 1000), ("own:till:-9999999", "Take it all", shop.Till > 0)));
        foreach (var what in Wares)
        {
            int i = (int)what, usual = world.AveragePrice[(int)World.GoodOf(what)!.Value] is var a && a > 0 ? (int)Math.Round((double)a) : 10, step = Math.Max(1, usual / 20), ask = shop.Asks[i];
            if (_settler.Has(what) == 0 && shop.Stock[i] == 0) continue;
            string name = char.ToUpper(Labour.Many[i][0]) + Labour.Many[i][1..];
            rows.Add(new($"{name}  {Faded($"{shop.Stock[i]} on the shelf, {_settler.Has(what)} in your pack. {(ask > 0 ? $"You ask {ask:N0}" : "Not for sale")}; the market asks about {usual:N0}.")}",
                ($"own:shelve:{what}", "Put on the shelf", _settler.Has(what) > 0), ($"own:unshelve:{what}", "Take back", shop.Stock[i] > 0),
                ($"own:ask:{what}:{(ask > 0 ? Math.Max(1, ask - step) : usual)}", ask > 0 ? "Ask less" : $"Sell at {usual:N0}", true), ($"own:ask:{what}:{ask + step}", "Ask more", ask > 0), ($"own:ask:{what}:0", "Take off sale", ask > 0)));
        }
        rows.Add(new("", ("own:close-shop", "Shut up shop", shop.Stock.All(n => n == 0))));
        string clerk = shop.Clerk >= 0 ? $"{world.People[shop.Clerk].Name} minds it. " : "";
        return $"{(shop.Open ? "Open today. " : "Shut today: it opens in the morning if the till can pay the rent and a clerk. ")}{clerk}{shop.Customers} customers today, {shop.SoldFor:N0} coins taken, {shop.Regulars} regulars.";
    }

    // ---- the buttons ----

    /// <summary>A button of the town panel, as "take:3" or "ask:Bread:12".</summary>
    void Town(string order)
    {
        var words = order.Split(':');
        int N(int at = 1) => at < words.Length && int.TryParse(words[at], out int n) ? n : -1;
        if (words[0] == "close") { ClosePage(); return; }
        if (words[0] == "page") { Open(words[1]); return; }
        if (words[0] == "panel") { if (Own.Any(o => o.Id == _page)) ClosePage(); else Open(_settler.Career.Main == null && _jobs.Count == 0 ? "trade" : "jobs"); return; }
        if (words[0] == "goods") { _stallWas = _stall; _nearAt = _player.Feet; Open("goods"); return; }
        if (words[0] == "only") { _only = N() < 0 ? null : (Profession)N(); ShowPage(true); return; }
        if (words[0] == "make") { Make(); return; }
        string say = "";
        Ask(() =>
        {
            var world = _maker.World;
            var what = words.Length > 1 && Enum.TryParse<Stuff>(words[1], out var s) ? s : Stuff.Log;
            Contract? InHand() => world.ContractsOf(_settler).ElementAtOrDefault(Math.Max(0, N()));
            switch (words[0])
            {
                case "head": _heading = InHand(); break;
                case "quit": if (InHand() is { } job) { world.GiveUp(job); say = "You give the job up, and the coins go back."; } break;
                case "take-up": if (world.TakeUp(_settler, (Profession)N())) say = _settler.Career.LearningUntil > world.Day ? "You begin to learn it." : $"{Professions.Names[N()]} is your trade now."; break;
                case "patch": say = _settler.PatchUp((Gear)N()) ? "It will do for now." : ""; break;
                case "renew": say = _settler.Renew((Gear)N()) ? "As good as new." : ""; break;
                case "take" when N() >= 0 && N() < _papers.Count:
                    var taken = world.TakeJobFor(_settler, _papers[N()]);
                    say = taken == null ? "That need has passed." : taken.Next + ".";
                    if (taken != null) _heading = taken;
                    _papersAt = -1;
                    break;
                case "buy" or "sell" when World.GoodOf(what) is { } good && world.OfferAt(good, Math.Max(0, _stallWas)) is { } keeper:
                    var (n, coins) = words[0] == "buy" ? world.BuyFrom(_settler, keeper.Seller, what, N(2)) : world.SellTo(_settler, keeper.Seller, what, N(2));
                    say = n > 0 ? $"{(words[0] == "buy" ? "Bought" : "Sold")} {Labour.Count(what, n)} for {coins:N0} coins." : "They will not, today.";
                    break;
                case "open-room": say = world.OpenRoom(_settler, _nearFitting, new(_nearAt.X, -_nearAt.Z)) != null ? $"Your {Workrooms.Names[(int)_nearFitting]} is open." : "It cannot be opened here."; break;
                case "close-room": if (RoomNow() is { } shut && world.CloseRoom(_settler, shut)) say = "It is your own again."; break;
                case "fee": if (RoomNow() is { } dear) world.SetFee(_settler, dear, dear.Fee + int.Parse(words[1])); break;
                case "rent": say = RoomNow() is { } let && world.RentRoom(_settler, let) ? "The place is yours for today." : "They will not let you have a place."; break;
                case "mend": say = world.MendAtForge(_settler, (Gear)N(), RoomNow() is { } forge ? forge.At : FeetAt).Say; break;
                case "mend-by": if (SmithOf(RoomNow()) is >= 0 and var smith) say = world.HaveMended(_settler, smith, (Gear)N(), RoomNow()!.At).Say; break;
                case "open-shop": say = world.OpenShop(_settler, new(_nearAt.X, -_nearAt.Z)) != null ? "Put goods on the shelf, a price on them and coins in the till. It opens in the morning." : "You have as many shops as you can see to."; break;
                case "close-shop": if (ShopNow() is { } old && world.CloseShop(_settler, old)) say = "You shut up shop."; break;
                case "till": if (ShopNow() is { } till) world.MoveCoins(_settler, till, long.Parse(words[1])); break;
                case "shelve": if (ShopNow() is { } to) { world.Shelve(_settler, to, what, 9999); if (to.Asks[(int)what] == 0) world.SetAsk(_settler, to, what, Math.Max(1, (int)Math.Round((double)world.AveragePrice[(int)World.GoodOf(what)!.Value]))); } break;
                case "unshelve": if (ShopNow() is { } from) world.Unshelve(_settler, from, what, 9999); break;
                case "ask": if (ShopNow() is { } shop) world.SetAsk(_settler, shop, what, N(2)); break;
            }
        }, wait: true);
        if (say != "") _hud.Flash(say);
        Survey(wait: true);
        ShowPage(wait: true);
    }

    void Make()
    {
        if (Craft.All.FirstOrDefault(c => c.Fitting == _nearFitting) is not { } craft) return;
        int each = Math.Max(1, (int)(2 / craft.Seconds)), total = 0;
        Start(new(craft == Craft.Bake ? "Baking" : "Forging", craft == Craft.Bake ? Clip.Knead : Clip.Hammer, craft == Craft.Bake ? Tool.None : Tool.Hammer, craft.Seconds * each, () =>
        {
            (int Made, string Say) got = default;
            Ask(() => got = _maker.World.Make(_settler, craft, RoomNow() is { } r ? r.At : FeetAt, each), wait: true);
            total += got.Made;
            if (got.Made > 0 && _settler.Has(craft.From) > 0) return true;
            _hud.Flash(total > 0 ? $"{Labour.Count(craft.To, total)} made." : got.Say ?? "");
            return false;
        }));
    }

    // ---- checks ----

    /// <summary>The town panel's part of the self-test: a job from the board to the pay, a trade, gear, an oven of the player's own, a rented smithy and a stall.</summary>
    async System.Threading.Tasks.Task TownTest(Action<bool, string> check, Func<double, System.Threading.Tasks.Task> wait, Vector3 open)
    {
        var world = _maker.World;
        void Stand(Point p) => Place(V(p));
        var board = V(Map.Market) + new Vector3(5.5f, 0, 3.5f);
        Place(board + new Vector3(0.9f, 0, 0.9f)); await wait(0.5);
        check(_use == Use.Town && _near == Near.Board, $"at the notice board, F would read it: {_use}, {_near}");
        Do("use");
        check(_page == "board" && _hud.TownOpen && _papers.Count > 5, $"the board has papers on it: {_papers.Count}");
        // A letter if there is one; else something that can be brought from the pack.
        int letter = -1;
        foreach (var kind in new[] { JobKind.Letters, JobKind.Firewood, JobKind.Loaves, JobKind.Tending, JobKind.Mending, JobKind.RaiseHouse, JobKind.Carriage })
            if (letter < 0) letter = _papers.FindIndex(o => o.Kind == kind && world.WhyNot(_settler, o) == null);
        if (letter >= 0)
        {
            Do($"own:take:{letter}"); Do("own:close"); await wait(0.5);
            check(_heading != null && _jobs.Count == 1, $"a job is taken and the arrow shows the way: {_heading?.Next}");
            if (_heading?.Offer.Brings is { } brings) _settler.Take(brings.What, brings.Count);
            long purse = _settler.Coins, pay = _heading?.Offer.Pay ?? 0;
            for (int i = 0; i < 12 && _jobs.Count > 0; i++) { Stand(_jobs[0].At); await wait(0.5); if (_near == Near.Job) Do("use"); await wait(_task != null ? 9 : 0.1); }
            check(_jobs.Count == 0 && _settler.Coins > purse, $"the job is done at the door and paid for: {_settler.Coins - purse} of {pay} coins");
        }
        else check(false, "there is a job to take");
        Do("own:panel");
        check(_page is "trade" or "jobs", "J opens the panel about the player");
        Do("own:take-up:5"); 
        check(_settler.Career.Main == (Profession)5, $"a trade is taken up: {_settler.Career.Main}");
        for (int i = 0; i < 340; i++) _settler.Stroke(Gear.Axe);
        float worn = _settler.Condition(Gear.Axe);
        Do("own:page:gear"); Do($"own:patch:{(int)Gear.Axe}");
        check(worn < Upkeep.Dull && _settler.Condition(Gear.Axe) == Upkeep.ByHand, $"a worn axe is given an edge by hand: {worn:0} to {_settler.Condition(Gear.Axe):0}");
        Do("own:close");

        // An oven of their own, on open ground.
        var oven = open + new Vector3(-8, 0, 14);
        check(_built.PutAt("bread_oven", oven.X, oven.Z), "an oven is put up by hand");
        Place(oven + new Vector3(0.8f, 0, 1.2f)); await wait(0.5);
        check(_near == Near.OwnGear, $"F would use it: {_near}");
        _settler.Take(Stuff.Grain, 6);
        Do("use"); Do("own:open-room");
        check(world.Premises.Any(r => r.Settler == _settler && r.Stands), "it is opened as a bakehouse");
        int loaves = _settler.Has(Stuff.Bread);
        Do("own:make"); check(_task != null, "baking begins"); await wait(6);
        check(_task == null && _settler.Has(Stuff.Grain) == 0 && _settler.Has(Stuff.Bread) == loaves + 6, $"six sacks are baked into bread: {_settler.Has(Stuff.Bread) - loaves}");

        // A place in somebody's smithy.
        if (world.Premises.FirstOrDefault(r => r.Fitting == Fitting.Forge && r.Settler == null && world.Usable(r) && r.Used < r.Places) is { } smithy)
        {
            _settler.Take(Stuff.Ore, 1);
            var plot = V(smithy.At); Place(plot + new Vector3(0, 0, 7)); await wait(0.5);
            if (_near == Near.Job) await wait(0.5);
            Do("use");
            check(_page == "room", $"at a smith's door the panel shows the smithy: {_near}, {_roomName}");
            Do("own:rent"); Do("own:make"); await wait(7.5);
            check(_settler.Has(Stuff.Tool) == 1, $"a place is rented and a tool forged: {_settler.Has(Stuff.Tool)}");
            Do("own:close");
        }
        else check(false, "there is a smithy with a place free");

        // A stall of their own.
        var pitch = open + new Vector3(-8, 0, 20);
        check(_built.PutAt("market_stall_red", pitch.X, pitch.Z), "a stall is put up by hand");
        Place(pitch + new Vector3(0, 0, 2.4f)); await wait(0.5);
        Do("use"); check(_page == "shop", $"F sees to it: {_near}");
        Do("own:open-shop"); Do("own:shelve:Bread"); Do("own:till:200");
        check(ShopNow() is { } shop && shop.Stock[(int)Stuff.Bread] > 0 && shop.Asks[(int)Stuff.Bread] > 0, "bread is on its shelf with a price on it");
        Do("own:close");
        long whole; lock (_gate) whole = world.CountCoins();
        check(whole == world.CoinsAtStart, "after all that, every coin is still accounted for");
        check(!_hud.TownOpen && _page == "", "the panel is closed");
    }

    /// <summary>Pictures of the town panel.</summary>
    async System.Threading.Tasks.Task TownShots(Func<string, double, System.Threading.Tasks.Task> snap, Func<int, System.Threading.Tasks.Task> frames)
    {
        var world = _maker.World;
        _settler.Take(Stuff.Log, 6); _settler.Take(Stuff.Ore, 4); _settler.Take(Stuff.Bread, 12);
        for (int i = 0; i < 260; i++) { _settler.Stroke(Gear.Axe); if (i < 160) _settler.Stroke(Gear.Clothes); if (i % 3 == 0) _settler.Stroke(Gear.Pick); }
        Place(V(Map.Market) + new Vector3(6.4f, 0, 4.4f), 22, 0.6f); await frames(20);
        Open("board"); await snap("40-notice-board", 0.6);
        int n = _papers.FindIndex(o => world.WhyNot(_settler, o) == null);
        if (n >= 0) Do($"own:take:{n}");
        Do("own:page:jobs"); await snap("41-jobs-in-hand", 0.6);
        Do("own:take-up:6"); Do("own:page:trade"); await snap("42-your-trade", 0.6);
        Do("own:page:gear"); await snap("43-gear", 0.6);
        Do("own:close");
        if (world.Premises.FirstOrDefault(r => r.Fitting == Fitting.Forge && r.Settler == null && world.Usable(r)) is { } smithy)
        {
            Place(V(smithy.At) + new Vector3(0, 0, 7), 24, 0.6f); await frames(20);
            _near = Near.Room; _nearFitting = Fitting.Forge; Survey(true); Open("room"); await snap("44-a-smithy", 0.6);
        }
        Do("own:close");
    }
}
