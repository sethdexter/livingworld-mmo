using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>One line on a page and the buttons under it. A button's id means something only to the server that sent it.</summary>
public sealed record Line(string Text, params Knob[] Knobs);
public readonly record struct Knob(string Id, string Label, bool Can) { public static implicit operator Knob((string Id, string Label, bool Can) k) => new(k.Id, k.Label, k.Can); }
/// <summary>A page as the server has written it. The game shows it and sends back which button was pressed; it knows nothing of the rules.</summary>
public sealed record Sheet(string Title, string Note, Line[] Lines);
/// <summary>What a player is in the middle of. It takes a while, and walking off gives it up.</summary>
public enum Busy : byte { None, Fell, Fish, Hunt, Gather, Till, Clear, Mind, Craft }
/// <summary>What goes along with somebody on the road, for everybody to see: beasts on a rope, a horse led or ridden, a cart and what draws it.</summary>
public readonly record struct Along(byte Led, bool Horse, bool Riding, bool Cart, bool ByHorse)
{
    internal byte Flags => (byte)((Horse ? 1 : 0) | (Riding ? 2 : 0) | (Cart ? 4 : 0) | (ByHorse ? 8 : 0));
    internal static Along Of(byte led, byte flags) => new(led, (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, (flags & 8) != 0);
}
/// <summary>What a player has made for a home of their own: things of the land, and no pieces of the building they stand in.</summary>
public enum Own : byte { None, Chest, Bed, Hearth, Bar, Door }
/// <summary>Something of a player's that stands on the ground: the gear of a workshop as far as it is built, or, with no craft, a heap of grain and logs, or something of their home.</summary>
public readonly record struct Thing(Job Craft, float X, float Y, float Built, int Grain, int Logs, Own Own = Own.None)
{
    /// <summary>The kit's pieces for the things of a home, by <see cref="Own"/>.</summary>
    public static readonly string[] Kit = { "", "chest_ironbound", "bed", "fireplace_stone", "bar_counter" };
}
/// <summary>How things stand with a player: what F would do here, their purse and pack, the way to a job, and what they are busy with.</summary>
public sealed record Standing(string Prompt, string Purse, string Way, Point To, Busy Doing, Along Along, float Swifter, Arm Arm, bool Limps, int Planks, int Blocks);

/// <summary>
/// What a player does with the people of the land: buying, selling, jobs, beds, a stall, wood and wild food. Everything is worked out
/// here, from where the server has the player standing. The simulation keeps its own rules; this only sees to it that nobody deals with
/// somebody who is not there, and that a button is one the page offered.
/// </summary>
sealed partial class Dealings
{
    const double PersonReach = 3, StallReach = 4.5, DoorReach = 3.5, WellReach = 8, Strays = 0.6, FellSeconds = 6, SeekSeconds = 7, SpellSeconds = 7, SpillReach = 2.2;
    /// <summary>A step back is no reason for a page to close.</summary>
    const double Slack = 2;
    const int WoodToFell = 12;

    readonly RealmFrames _frames; readonly Realm _realm; public readonly Settler Me;
    /// <summary>Where they are now, and the hour that is on for everybody. Set before each call.</summary>
    public Point At; public double Facing; public Frame Now = null!; public double Part; public Arm InHand;
    string _page = "", _word = "", _news = ""; List<RealmJob> _board = new(); Undertaking? _heading; readonly HashSet<string> _offered = new();
    Busy _busy; double _busyUntil; Point _busyAt; int _day = -1;

    public Dealings(RealmFrames frames, Settler me) { _frames = frames; _realm = frames.Realm; Me = me; }

    /// <summary>Something to tell the player once, or null.</summary>
    public string? Word() { string w = $"{_news} {_word}".Trim(); _news = _word = ""; return w == "" ? null : w; }
    /// <summary>News for them. It is kept apart from the answer to what they do themselves, which may come in the same moment and must not take its place.</summary>
    public void Say(string word) => _news = _news == "" ? word : _news + " " + word;
    /// <summary>Gives up what they were busy with.</summary>
    public void Stop() => _busy = Busy.None;
    /// <summary>The other players within reach of a hand. Set before each call.</summary>
    public List<(int Id, Dealings Deals)> Near = new();
    /// <summary>What the players have built, and which of the land's settlers this one is.</summary>
    public Yards Yards = new(); public int Who = -1;
    /// <summary>Whether there is no way out on foot from where they are, and what gets them over the wall.</summary>
    public Func<bool> ShutIn = () => false, ClimbOut = () => false;
    /// <summary>Demands a purse of somebody of the land, and says what came of it.</summary>
    public Func<int, string> Demand = _ => "";
    public bool Reading => _page != "";
    public Busy Doing => _busy;

    // ---- what is at hand ----

    enum Hand { Nothing, Spill, Chest, Home, Bar, Lodge, Bunk, Evening, HouseDoor, Ruin, Player, Job, Shop, Stall, Person, Door, Board, Herd, Ground, Water, Tree }

    (Hand What, int Id, Undertaking? Job, string Prompt) Look()
    {
        if (_realm.SpillAt(At, SpillReach) is { } lies) return (Hand.Spill, 0, null, lies.Of == Me ? "F  take up what is yours here" : lies.Free ? "F  take what lies here" : "F  take what lies here, which is not yours");
        if (Mine().FirstOrDefault(t => Map.Distance(t.Job.At, At) <= HireBoard.Near && Ready(t)) is { } job) return (Hand.Job, 0, job, "F  " + What(job.Job));
        // Their own chest before whoever and whatever is about; somebody else's only from close by, or if nobody is nearer.
        var chest = AtHand(); var mine = Nearest(); if (mine == Own.Bed) return (Hand.Home, 0, null, "F  see to your bed"); if (mine == Own.Bar) return (Hand.Bar, 0, null, "F  see to your bar"); if (mine == Own.Door) return (Hand.HouseDoor, 0, null, "F  see to your door"); if (chest?.Keeper == Me) return (Hand.Chest, chest.Id, null, "F  open your chest"); var bunk = Lent(); if (bunk != null && !(chest != null && Shares(chest) && Map.Distance(chest.At, At) <= Map.Distance(bunk.At, At))) return (Hand.Bunk, 0, null, "F  look at your friend's bed"); if (chest != null && Shares(chest)) return (Hand.Chest, chest.Id, null, "F  open your friend's chest");
        (Hand, int, Undertaking?, string) Theirs(Chest c) => (Hand.Chest, c.Id, null, "F  look at the chest, which is not yours"); if (chest != null && Map.Distance(chest.At, At) < 1.2) return Theirs(chest);
        var bed = ToLet(); (Hand, int, Undertaking?, string) Lodge = (Hand.Lodge, 0, null, "F  look at the bed, which is to let"); if (bed != null && Map.Distance(bed.Value.Bed.At, At) < 1.2) return Lodge;
        var bar = AtBar()?.Bar; (Hand, int, Undertaking?, string) Evening = (Hand.Evening, 0, null, "F  look at the bar, which is somebody else's"); if (bar != null && Map.Distance(bar.At, At) < 1.6) return Evening;
        if (_realm.ShopAt(Me, At) is { } x) { var c = Callings.Of(x.Job)!; return (Hand.Shop, 0, null, (x.Gear.Ready ? $"F  work as a {c.Name}" : $"F  work on {c.KitName}") + "  ·  K  your workshop"); }
        // A ruin in a village has stalls and neighbours close by. Whoever stands on its plot, or nearer to its door than to theirs, means the ruin.
        var ruin = _realm.RuinBy(At); double toRuin = ruin == null ? double.MaxValue : ruin.Pitch.Covers(At, 0) ? 0 : Map.Distance(ruin.Pitch.Door, At);
        if (Now.Counters.Where(c => Map.Distance(c.At, At) is var off && off < StallReach && off <= toRuin && (c.Family >= 0 || _realm.Booths[-1 - c.Family] is { Stands: true })).OrderBy(c => Map.Distance(c.At, At)).Cast<Counter?>().FirstOrDefault() is { } s)
            return (Hand.Stall, s.Family, null, s.Family < 0 ? _realm.Booths[-1 - s.Family].Keeper == Me ? "F  see to your stall" : "F  look over the stall" : $"F  look over the stall ({Realm.Named(s.Sells)})");
        // Whoever is nearest, those they face before those behind them, and the same words for all: who is a player is not to be read off a prompt.
        double Off(Point p) => Map.Distance(p, At) is var far && far < PersonReach ? far + (far < 0.1 ? 0 : 1 - Math.Cos(Math.Atan2(p.Y - At.Y, p.X - At.X) - Facing)) : double.MaxValue;
        double near = double.MaxValue; int who = -1; bool plays = false;
        foreach (var n in Near) if (Off(n.Deals.At) is var off && off < near) { near = off; who = n.Id; plays = true; }
        for (int i = 0; i < Now.Count; i++)
        {
            ref readonly var w = ref Now.Walkers[i]; if (_realm.Souls[w.Id] is not { Alive: true, Clan: < 0, Family: >= 0 } || !w.At(Part, out var there, out _, out _)) continue;
            double d = Off(there); if (d < near) { near = d; who = w.Id; plays = false; }
        }
        if (chest != null && Map.Distance(chest.At, At) < near) return Theirs(chest);
        if (bed != null && Map.Distance(bed.Value.Bed.At, At) < near) return Lodge;
        if (bar != null && Map.Distance(bar.At, At) < near) return Evening;
        // Somebody may stand at their work beside a ruin all day. The ruin is meant when it is nearer than they are, unless they are close enough to touch.
        if (ruin != null && toRuin < near && near >= 1.2) who = -1;
        if (who >= 0) return (plays ? Hand.Player : Hand.Person, who, null, "F  speak to whoever stands here");
        if (_realm.DoorAt(At) is { } door && Map.Distance(door.Door.Middle, At) < 1.8) return (Hand.HouseDoor, 0, null, "F  look at the door, which is not yours");
        foreach (var h in _realm.Houses) if (h is { Household: >= 0, Complete: true } && Map.Distance(h.Pitch.Door, At) is var off && off < DoorReach && off <= toRuin) return (Hand.Door, h.Household, null, $"F  knock at the {_realm.NameOf(_realm.Families[h.Household])} family's door");
        if (ruin != null) return (Hand.Ruin, 0, null, "F  look over the ruin");
        if (ByWell(0)) return (Hand.Board, 0, null, "F  ask at the well who needs work done");
        if (_realm.HoldingOf(Me) is { Beasts: > 0 } h2 && _realm.Pasture(h2.Place) is { } grass && Map.Distance(grass, At) < 150) return (Hand.Herd, 0, null, $"F  mind your {(h2.Beasts == 1 ? "beast" : $"{h2.Beasts} beasts")}  ·  L  your land and beasts");
        if (_realm.GroundAt(Me, At) is { What: not (Footing.None or Footing.New) } g && (g.What == Footing.Yours || !_realm.ByWater(At))) return (g.What == Footing.Yours ? Hand.Ground : Hand.Nothing, 0, null, g.What switch
        {
            Footing.Yours => (g.Strip!.Rough > 0 ? "F  clear your strip" : _realm.Season switch { 0 => "F  plough and sow your strip", 1 => "F  weed your strip", 2 => "F  reap your strip", _ => "This strip is yours" }) + "  ·  L  your land and beasts",
            Footing.Taken => g.No ?? "", _ => g.No ?? (g.What == Footing.Free ? "L  this strip is nobody's" : "L  there is room for one more strip here"),
        });
        if (_realm.HearthOf(Me, At) != null) return (Hand.Home, 0, null, "F  see to your hearth");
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
        // Nobody works, or goes in at a door, from the saddle.
        if (Me.Riding && (_busy != Busy.None || _realm.Houses.Exists(h => h.Household >= 0 && Map.Distance(h.Pitch.Door, At) < 1.6))) _realm.Mount(Me, false);
        if (_toLand is { } to && (to.Holder?.Keeper != Me || Map.Distance(to.At, At) < 6)) _toLand = null;
        string way = _toLand != null ? "your strip" : _marchAt != null && _march != null ? $"the trolls, by {By(_march)}" : _heading is { } t ? Ready(t) || t.Job.Kind is not (TaskKind.Bring or TaskKind.Tend) ? What(t.Job) : $"needs {t.Job.Count - t.Did} {Realm.Named(t.Job.What)}" : "";
        string purse = $"{Me.Coins:N0} coins  ·  {Me.Weight} of {Me.Limit} kg{(Me.DaysHungry > 0 ? $"  ·  hungry, {Me.DaysHungry} {(Me.DaysHungry == 1 ? "day" : "days")}" : "")}{(Me.DaysDry > 0 ? Me.DaysDry == 1 ? "  ·  thirsty" : $"  ·  parched, {Me.DaysDry} days" : "")}{(Me.Health < 100 ? $"  ·  {(Me.Limps ? "badly hurt" : "hurt")}, {Me.Health} of 100" : "")}{(Me.Hooded ? "  ·  hood up" : "")}";
        return new(_busy != Busy.None ? "" : Look().Prompt, purse, way, _toLand?.At ?? (_march != null ? _marchAt : null) ?? _heading?.Job.At ?? default, _busy, new((byte)Math.Min(255, Me.Has(Ware.Beast)), Me.HasHorse, Me.Riding, Me.Hitched, Me.ByHorse), (float)Me.Swifter, InHand, Me.Limps, Me.Has(Stuff.Plank), Me.Has(Stuff.Block));
    }

    // ---- what takes a while ----

    void Begin(Busy what, double now, double takes) { if (_busy != Busy.None) return; _page = ""; _busy = what; _busyUntil = now + takes; _busyAt = At; _word = what switch { Busy.Fish => "You wait over the water.", Busy.Hunt => "You go quietly, and look for tracks.", Busy.Gather => "You look through what grows here.", _ => "" }; }
    public void Goes(double now)
    {
        _clock = now; if (now >= _drankAt + 1) { _drankAt = now; Drink(); March(); }
        if (_day != Now.Day) { if (_day >= 0) Woken(); _day = Now.Day; }
        if (_busy == Busy.None) return; if (Map.Distance(At, _busyAt) > Strays) { _busy = Busy.None; return; } if (now < _busyUntil) return;
        var what = _busy; _busy = Busy.None;
        if (what == Busy.Fell) { int logs = _realm.CutTree(Me, At, 3); _word = logs > 0 ? $"{logs} logs." : Me.RoomFor(Ware.Log) == 0 ? "You cannot carry any more." : "There is nothing left here worth felling."; }
        else if (what is Busy.Till or Busy.Clear) _word = _realm.TillHere(Me, At).Say; else if (what == Busy.Mind) _word = _realm.Mind(Me, At).Say; else if (what == Busy.Craft) _word = _realm.WorkShop(Me, At).Say;
        else _word = _realm.Seek(Me, what switch { Busy.Fish => Wild.Fish, Busy.Hunt => Wild.Game, _ => Wild.Greens }, At).Say;
    }
    double _clock, _drankAt = -9; Croft? _toLand;
    /// <summary>By a brook, a river or a well they drink and fill the skin, and so does the horse. It is also how the land knows where they stand.</summary>
    void Drink()
    {
        bool dry = Me.DaysDry > 0, horse = Me.HasHorse && _realm.Water(Me, At); if (_realm.Drink(Me, At)) _word = dry ? "You drink your fill, and fill your waterskin." : horse ? "You fill your waterskin, and your horse drinks its fill." : "You fill your waterskin."; else if (horse) _word = "Your horse drinks its fill.";
    }
    string Ride(bool up)
    {
        if (!Me.HasHorse || up && _busy != Busy.None) return ""; return _realm.Mount(Me, up) || !up ? "" : Me.Hitched ? "Not with a cart behind you." : "Your horse is too weak to carry you.";
    }
    void Woken() => _word = Me.Slept switch { Night.Frozen => $"You slept out in the frost, and it has got into your bones. A bed, or {Realm.FireLogs} logs for a fire, would keep it off.", Night.Fire => "A fire kept the frost off you.", Night.Bed when Me.SleptUnder >= 0 => Me.NightWord, Night.Bed when Me.Bed >= 0 => $"You slept in a bed. {Me.BedCosts} coins.", Night.Home or Night.Cold => Me.NightWord, _ => _word };

    // ---- the page ----

    /// <summary>The page that is open, as it stands now. Null if there is none, or if whoever it was with is out of reach.</summary>
    public Sheet? Write()
    {
        if (_page == "") return null; var parts = _page.Split(':'); int id = parts.Length > 1 ? int.Parse(parts[1]) : -1;
        var sheet = parts[0] switch { "trade" => Trade(id), "chest" => ChestPage(id), "home" => HomePage(), "lodge" => LodgePage(), "ruin" => RuinPage(), "bunk" => BunkPage(), "bar" => BarPage(), "door" => DoorPage(), "evening" => EveningPage(), "booth" => Theirs(id), "hand" => Hands(id), "person" => Person(id), "gift" => Gift(id), "jobs" => Jobs(), "wanted" => WantedPage(), "beds" => Beds(), "stall" => Stall(), "mine" => MyPage(), "land" => Of(LandPage), "shop" => Of(ShopPage), "guild" => ByWell(Slack) || BySomebody() || _realm.ShopAt(Me, At) != null ? Of(GuildPage) : null, "muster" => ByWell(Slack) || BySomebody() ? Of(MusterPage) : null, _ => null };
        if (sheet == null) { _page = ""; _offered.Clear(); return null; }
        foreach (var l in sheet.Lines) foreach (var k in l.Knobs) if (k.Can) _offered.Add(k.Id);
        return sheet;
    }
    delegate void Writes(List<Line> rows, out string title, out string note); delegate bool MayWrite(List<Line> rows, out string title, out string note);
    static Sheet Of(Writes page) { var rows = new List<Line>(); page(rows, out string title, out string note); return new(title, note, rows.ToArray()); }
    static Sheet? Of(MayWrite page) { var rows = new List<Line>(); return page(rows, out string title, out string note) ? new(title, note, rows.ToArray()) : null; }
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
        foreach (var x in _realm.Forges(Me, family)) lines.Add(new($"Their smith would make you {Combat.Of(x.Arm).Name} for {Coin(x.Price)}. What it brings: {Combat.Of(x.Arm).Brings}.", new Knob($"forge:{family}:{(int)x.Arm}:{x.Price}", "Have it made", Me.Coins >= x.Price)));
        if (_realm.CheerAt(Me, At) is { Bar: null } inn && inn.Family == family) lines.Add(Evening(inn, "They keep an inn"));
        if (KeeperOf(family) is >= 0 and var keeps) lines.Add(ToKeeper(keeps));
        // Stalls crowd round the well, and whoever is at one is within hearing of the talk at it.
        if (ByWell(0)) lines.Add(new(Faint("People at the well are talking."), new Knob("jobs", "Ask who needs work done", true), new Knob("muster", "Ask about trolls", true)));
        return new(title, note, lines.ToArray());
        // The price goes with the button: nobody pays more, or is paid less, than the page said when they pressed it.
        Knob[] Lots(Bargain b, string does, string word, int most) => new[] { 1, 5, most }.Where(n => n == 1 || n <= most && n > 1).Distinct().Select(n => new Knob($"{does}:{family}:{(int)b.What}:{n}:{b.Price}", $"{word} {n}", most >= n && n > 0)).ToArray();
    }

    /// <summary>Who stands behind a stall within reach: one of the family whose it is, or whoever minds it for another player. Less than nothing if they have gone from it.</summary>
    int KeeperOf(int family)
    {
        foreach (var c in Now.Counters) if (c.Family == family && Map.Distance(c.At, At) < StallReach + Slack)
            foreach (var w in Now.Walkers.AsSpan(0, Now.Count)) if ((family >= 0 ? _realm.Souls[w.Id].Family == family : _realm.Booths[-1 - family].Clerk == w.Id) && _realm.Souls[w.Id] is { Alive: true, Clan: < 0, Family: >= 0 } && w.At(Part, out var there, out _, out _) && Map.Distance(there, c.At) < 2) return w.Id;
        return -1;
    }
    static Line ToKeeper(int id) => new("", new Knob($"person:{id}", "Speak to whoever stands behind it", true));

    /// <summary>Another player's stall, dealt with through whoever minds it.</summary>
    Sheet? Theirs(int id)
    {
        if (id < 0 || id >= _realm.Booths.Count || _realm.Booths[id] is not { Stands: true } b || !Now.Counters.Any(c => c.Family == -1 - id && Map.Distance(c.At, At) < StallReach + Slack)) return null;
        string title = $"A stall in {_realm.Places[b.Place].Name}"; if (!_realm.Serves(b, Me)) return new(title, b.Clerk < 0 ? "Nobody is minding it." : "They want nothing to do with you.", Array.Empty<Line>());
        var all = _realm.DealingAt(Me, b); var lines = new List<Line>();
        foreach (var x in all.OrderByDescending(x => x.Sells))
        {
            int most = x.Sells ? (int)Math.Min(x.Count, Math.Min(Me.Coins / Math.Max(1, x.Price), Me.RoomFor(x.What))) : Math.Min(x.Count, Me.Has(x.What)); string does = x.Sells ? "buyat" : "sellat", word = x.Sells ? "Buy" : "Sell";
            lines.Add(new(x.Sells ? $"{Large(Realm.Named(x.What))}  ·  {x.Count} to sell at {Coin(x.Price)} each" : $"It takes {x.Count} {Realm.Named(x.What)} at {Coin(x.Price)} each. You have {Me.Has(x.What)}.", new[] { 1, 5, most }.Where(n => n == 1 || n <= most && n > 1).Distinct().Select(n => new Knob($"{does}:{id}:{(int)x.What}:{n}:{x.Price}", $"{word} {n}", most >= n)).ToArray()));
        }
        if (KeeperOf(-1 - id) is >= 0 and var minds) lines.Add(ToKeeper(minds));
        return new(title, $"{_realm.Souls[b.Clerk].Name} minds it for somebody else. {(all.Count == 0 ? "There is nothing on it." : "")}", lines.ToArray());
    }

    /// <summary>What can be put in another player's hands. Nothing makes them give anything back.</summary>
    Sheet? Hands(int id)
    {
        if (Near.FirstOrDefault(n => n.Id == id).Deals is not { } them) return null; Drink(); them.Drink();       // so that the land knows where both of them stand
        if (!_realm.Beside(Me, them.Me)) return null; var lines = new List<Line>();
        if (SoughtHere(them.Me, them.At) is { } w) lines.Add(new($"[color=#d08770]{w.Place.Name} is looking for them, for {w.For}.[/color] {Worth(w.Price)} They are brought in by being struck down here."));
        bool lets = Yards.Find(Who)?.Helpers.Contains(them.Who) == true, letsMe = Yards.Find(them.Who)?.Helpers.Contains(Who) == true;
        lines.Add(new((lets ? "They may build on your houses, and take down what they put up themselves." : "You could let them build on your houses. They pay for what they put up, and can take down nothing of yours. Rent for the ground is yours to pay.") + (letsMe ? " You may build on theirs." : ""), new Knob($"{(lets ? "nohelp" : "help")}:{id}", lets ? "No more" : "Let them build", true)));
        PeaceRows(lines, id, them); var offers = Offers(id, "give", "givecoins", w => them.Me.RoomFor(w) > 0); lines.AddRange(offers);
        return new("Somebody stands before you", offers.Count == 0 ? "You have nothing to give." : "What you hand over is theirs. Nothing but their word brings anything back.", lines.ToArray());
    }

    /// <summary>What can be given to one of the land's people. It goes to their household.</summary>
    Sheet? Gift(int id)
    {
        if (Person(id) is not { } p) return null; var f = _realm.Families[_realm.Souls[id].Family]; if (!_realm.TakesFrom(Me, id)) return new(p.Title, "They want nothing from you.", Array.Empty<Line>());
        var lines = Offers(id, "giveto", "givecoinsto", _ => true); return new(p.Title, lines.Count == 0 ? "You have nothing to give." : $"What you give is for the {_realm.NameOf(f)} family to use. Whoever spares them a day's work is remembered.", lines.ToArray());
    }
    /// <summary>Everything in the pack, coins first, with a button for each lot of it.</summary>
    List<Line> Offers(int id, string goods, string coins, Func<Ware, bool> room)
    {
        var lines = new List<Line>(); if (Me.Coins > 0) lines.Add(new($"You have {Coin(Me.Coins)} coins.", new long[] { 10, 100, 1000 }.Select(n => new Knob($"{coins}:{id}:{n}", $"Give {n:N0}", Me.Coins >= n)).ToArray()));
        foreach (var w in Enum.GetValues<Ware>()) if (Me.Has(w) is > 0 and var have) lines.Add(new($"{Large(Realm.Named(w))}  ·  {have} in your pack", new[] { 1, 5, have }.Where(n => n <= have).Distinct().Select(n => new Knob($"{goods}:{id}:{(int)w}:{n}", $"Give {n}", room(w))).ToArray()));
        return lines;
    }

    Sheet? Person(int id)
    {
        if (id < 0 || id >= _realm.Souls.Count || _realm.Souls[id] is not { Alive: true, Clan: < 0, Family: >= 0 } p || _frames.Where(id, Part, Now) is not { Indoors: false } there || Map.Distance(there.At, At) > HireBoard.Near) return null;
        var (name, line, facts) = _frames.Describe(id);
        return new(name, Faint(line) + "\n" + string.Join("\n", facts), new[] { new Line("", new Knob($"trade:{p.Family}", "Trade with their family", !_realm.Shuns(_realm.Families[p.Family], Me)), new Knob("jobs", "Ask who needs work done", true), new Knob("beds", "Ask for a bed", true), new Knob($"gift:{id}", "Give them something", true)),
            new Line(Faint("Against the law, if anybody sees and tells:"), new Knob($"rob:{id}", "Demand their purse", InHand != Arm.None && p.Years(_realm.Day) >= 16), new Knob($"steal:{id}", "Take what they have", true)) });
    }

    Sheet? Jobs()
    {
        if (_realm.PlaceAt(At) is not { } s || !ByWell(Slack) && !BySomebody()) return null;
        _board = _realm.Board(s.Id).OrderByDescending(j => j.Pay).Take(20).ToList(); var lines = new List<Line>();
        if (_realm.Threats(s.Id).Count > 0) lines.Add(new("People talk of trolls near by.", new Knob("muster", "Hear what they say", true)));
        if (_realm.WantedIn(s.Id).Count > 0) lines.Add(new("People talk of somebody the village is looking for.", new Knob("wanted", "Hear whom", true)));
        if (_realm.Guilds.Any(g => g.Market == s.Market.Id)) lines.Add(new("Some of the crafts here keep a guild.", new Knob("guild", "Ask about them", true)));
        WrongRows(lines);
        lines.Add(new("", new Knob("beds", "Ask who has a bed for the night", true)));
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

    /// <summary>What there is to go unknown with, and how far they are known already.</summary>
    Line Guise()
    {
        var (named, told) = _realm.SoughtIn(Me); string sought = named > 0 ? $" Guards have your name in {(named == 1 ? "one place" : $"{named} places")}." : ""; if (told > 0) sought += $" In {(told == 1 ? "one place" : $"{told} places")} they were told of somebody dressed as you are.";
        if (Me.Hooded && _realm.PlaceAt(At) is { } near && _realm.WaryIn(Me, near) is { Wont: > 0 } w) sought += $"\n[color=#c9a227]With your face hidden {w.Wont} of the {w.Of} households of {near.Name} will not deal with you.[/color]";
        return new($"{(Me.Hooded ? "Your hood is up." : Me.HasHood ? "Your hood is down." : "You have no hood. One is cut from a length of cloth.")} Other clothes are a set that a tailor made.{sought}",
            Me.HasHood ? new Knob("hood", Me.Hooded ? "Put your hood down" : "Put your hood up", true) : new Knob("makehood", "Cut a hood", Me.Has(Ware.Cloth) > 0), new Knob("coat", "Put on other clothes", Me.Has(Ware.Clothes) > 0));
    }

    Sheet MyPage()
    {
        var pack = Enum.GetValues<Ware>().Where(w => Me.Has(w) > 0).Select(w => $"{Me.Has(w)} {Realm.Named(w)}").ToList(); var lines = new List<Line>();
        if (Me.Health < 100) lines.Add(new($"You are hurt, {Me.Health} of 100. It mends by itself if you eat, slowly, and faster with herbs on it.", new Knob("bind", "Bind it with a bundle of herbs", Me.Has(Ware.Herb) > 0)));
        lines.Add(new($"To fight with you have {string.Join(", ", Combat.Weapons.Where(w => w.Arm != Arm.None && Me.Owns(w.Arm)).Select(w => w.Name).DefaultIfEmpty("nothing"))}."));
        if (ShutIn()) lines.Add(new("[color=#d08770]You are shut in: there is no way out of here on foot.[/color] With some scraping you could get over the wall.", new Knob("climbout", "Climb out", true)));
        WearRows(lines, true); RuinRows(lines); lines.Add(Guise()); WrongRows(lines);
        StoneRows(lines);
        DoorRows(lines, true); CheerRows(lines);
        if (Nearest() is Own.Bed or Own.Bar) { HomeRows(lines); ChestRows(lines); } else { ChestRows(lines); HomeRows(lines); }
        WearRows(lines, false);
        for (int n = 0; n < _realm.Tasks.Count; n++)
            if (_realm.Tasks[n] is { State: JobState.Open } t && t.Who == Me) lines.Add(new($"{t.Job.Text}\n{t.Did} of {t.Job.Count} done  ·  {Coin(t.Held)} coins  ·  {Math.Max(0, t.Due - _realm.Day)} days left", new Knob("head:" + Name(t.Job), "Point the way", _heading != t), new Knob("drop:" + Name(t.Job), "Give it up", true)));
        if (Me.Bed >= 0) lines.Add(new($"You sleep with the {_realm.NameOf(_realm.Families[Me.Bed])} family of {_realm.Places[_realm.Families[Me.Bed].Place].Name}, for {Me.BedCosts} coins a night.", new Knob("leavebed", "Leave it", true)));
        lines.Add(new(_realm.HoldingOf(Me) is { } hold ? $"You hold {(hold.Strips.Count == 1 ? "one strip" : $"{hold.Strips.Count} strips")} of land by {_realm.Places[hold.Place].Name}, with {hold.Beasts} beasts and {hold.Oxen} oxen." : "You have no land and no beasts.", new Knob("land", "Land and beasts", true)));
        lines.Add(new(_realm.Benches.Count(b => b.Keeper == Me) is > 0 and var shops ? $"You have {(shops == 1 ? "a workshop" : $"{shops} workshops")}." : "You have no workshop.", new Knob("shop", "Your workshop", true)));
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
                new Knob($"shelve:{k}", "Put out all", Me.Has(w) > 0), new Knob($"back:{k}", "Take back", b.Has(w) > 0), new Knob($"ask:{k}:{Math.Max(1, ask - step)}", "Cheaper", ask > 1), new Knob($"ask:{k}:{ask + step}", "Dearer", ask > 0),
                b.Wanted(w) > 0 ? new Knob($"bid:{k}:0:0", $"Stop buying at {b.Bid(w)}", true) : new Knob($"bid:{k}:20:{Math.Max(1, (int)(s.Market.Price[k] * 0.8))}", $"Buy in, up to 20 at {Math.Max(1, (int)(s.Market.Price[k] * 0.8))}", true)));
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
            case "climbout": _word = ClimbOut() ? "You get over the wall and drop down on the far side." : "You cannot do that now."; Open(""); return;
            case "mine": if (_page == "mine") Open(""); else Open("mine"); return;
            case "land" or "shop": if (_page == what) Open(""); else Open(what); return;
            case "horse": _word = Ride(!Me.Riding); return;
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
            case "trade" or "jobs" or "beds" or "stall" or "land" or "shop" or "guild" or "muster" or "wanted": Open(what); break;
            case "buy" or "sell":
                bool buys = w[0] == "buy"; var ware = (Ware)N(2);
                if (_realm.Dealing(Me, N(1)).FirstOrDefault(b => b.What == ware && b.Sells == buys) is not { Count: > 0 } deal || (buys ? deal.Price > N(4) : deal.Price < N(4))) { _word = buys ? "They no longer have it at that price." : "They will not take it at that price now."; break; }
                var (n, coins) = buys ? _realm.BuyFrom(Me, N(1), ware, N(3)) : _realm.SellTo(Me, N(1), ware, N(3));
                _word = n == 0 ? buys ? "They no longer have it at that price." : "They will not take it now." : buys ? $"{n} {Realm.Named(ware)} for {coins:N0}." : $"{n} {Realm.Named(ware)} sold. {coins:N0} after the market's dues."; break;
            case "buyat" or "sellat":
                bool buying = w[0] == "buyat"; var there = _realm.Booths[N(1)]; var good = (Ware)N(2);
                if (_realm.DealingAt(Me, there).FirstOrDefault(b => b.What == good && b.Sells == buying) is not { Count: > 0 } asked || (buying ? asked.Price > N(4) : asked.Price < N(4))) { _word = "That is no longer the price here."; break; }
                var (some, sum) = buying ? _realm.BuyAt(Me, there, good, N(3)) : _realm.SellAt(Me, there, good, N(3)); _word = some == 0 ? "They will not do that now." : buying ? $"{some} {Realm.Named(good)} for {sum:N0}." : $"{some} {Realm.Named(good)} sold. {sum:N0} after the market's dues."; break;
            case "help" or "nohelp":
                if (Near.FirstOrDefault(n => n.Id == N(1)).Deals is not { } mate) { _word = "They are too far away."; break; } var ours = Yards.Of(Who).Helpers;
                if (w[0] == "help" ? ours.Add(mate.Who) : ours.Remove(mate.Who)) { _word = w[0] == "help" ? "They may build with you now." : "They may not build with you any more."; mate.Say(w[0] == "help" ? "Somebody lets you build on their houses. B takes up the builder's hand." : "Somebody no longer lets you build on their houses."); Yards.Version++; } break;
            case "ownup" or "forgive": _word = Peace(w[0], N(1)); break;
            case "give" or "givecoins":
                if (Near.FirstOrDefault(n => n.Id == N(1)).Deals is not { } other) { _word = "They are too far away."; break; }
                string gift = w[0] == "give" ? _realm.Give(Me, other.Me, (Ware)N(2), N(3)) is > 0 and var gave ? $"{gave} {Realm.Named((Ware)N(2))}" : "" : _realm.GiveCoins(Me, other.Me, N(2)) is > 0 and var coin ? $"{coin:N0} coins" : "";
                if (gift == "") _word = "They cannot take it."; else { _word = $"You hand over {gift}."; other.Say($"Somebody hands you {gift}."); } break;
            case "gift" or "person": Open(what); break;
            case "giveto" or "givecoinsto":
                if (Person(N(1)) == null) { _word = "They are too far away."; break; }
                string left = w[0] == "giveto" ? _realm.GiveTo(Me, N(1), (Ware)N(2), N(3)) is > 0 and var took ? $"{took} {Realm.Named((Ware)N(2))}" : "" : _realm.GiveCoinsTo(Me, N(1), N(2)) is > 0 and var paid ? $"{paid:N0} coins" : "";
                _word = left == "" ? "They will not take it." : $"You give {_realm.Souls[N(1)].Name} {left}."; break;
            case "take":
                if (_board.FirstOrDefault(j => "take:" + Name(j) == what) is not { } job) { _word = "That has been seen to."; break; }
                var got = _realm.TakeJob(Me, job); if (got != null) _heading = got; _word = got != null ? "It is yours. The arrow shows the way." : _realm.WhyNot(Me, job) ?? "That has been seen to."; break;
            case "forge": _word = _realm.Forges(Me, N(1)).Any(x => x.Arm == (Arm)N(2) && x.Price <= N(3)) && _realm.Forge(Me, N(1), (Arm)N(2)) ? $"{Large(Combat.Of((Arm)N(2)).Name)} is yours. G takes it in hand." : "They cannot make it at that price now."; break;
            case "bind": _word = _realm.Bind(Me) ? "You bind the wound with herbs." : "You need a bundle of herbs."; break;
            case "hood": _word = _realm.Hood(Me, !Me.Hooded).Say; break;
            case "makehood": _word = _realm.MakeHood(Me).Say; break;
            case "coat": _word = _realm.ChangeClothes(Me).Say; break;
            case "rob": _word = InHand == Arm.None ? "You have nothing in hand to threaten them with." : Demand(N(1)); Open(""); break;
            case "steal": _word = Said(_frames.Steal(Me, N(1), 5, At, Part, Now)); break;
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
            case "bid": if (stall != null) _realm.SetBid(stall, (Ware)N(1), N(2), N(3)); break;
            case "shut": if (stall != null) { _realm.CloseBooth(stall); Open(""); } break;
            default: _word = LandDo(w[0], N, At) ?? ShopDo(w[0], N, At) ?? GuildDo(w[0], N) ?? MusterDo(w[0], N, At) ?? StoneDo(w[0], N, At) ?? ChestDo(w[0], N, At) ?? HomeDo(w[0], N, At) ?? BarDo(w[0], N, At) ?? DoorDo(w[0], N, At) ?? LawDo(w[0], At) ?? _word; break;
        }
    }

    static string Said(Deed d) => d.Done && d.Coins > 0 ? $"You have {d.Coins:N0} coins of theirs. {d.Say}" : d.Done && d.Goods > 0 ? $"You have {d.Goods} of what was theirs. {d.Say}" : d.Say;
    /// <summary>Those of the land who can see or hear what goes on where this player stands.</summary>
    public List<int> Saw()
    {
        var saw = new List<int>(); double far = Now.Hour is >= 7 and < 19 ? Justice.SeesByDay : Justice.SeesByNight;
        for (int i = 0; i < Now.Count; i++) { ref readonly var w = ref Now.Walkers[i]; var p = _realm.Souls[w.Id]; if (p.Alive && p.Clan < 0 && p.Years(_realm.Day) >= 6) { bool seen = w.At(Part, out var q, out _, out _); if (Map.Distance(At, q) <= (seen ? far : Justice.HearsIndoors)) saw.Add(w.Id); } }
        return saw;
    }
    /// <summary>Takes what lies here. If it is somebody else's and they did not bring it on themselves, that is theft, for whoever sees it.</summary>
    void TakeUp()
    {
        if (_realm.SpillAt(At, SpillReach) is not { } s) return; var (what, value) = _realm.PickUp(Me, s); if (what == "") { _word = "There is nothing here that you can carry or use."; return; }
        _word = $"You take {what}." + (s.Of == Me || s.Free ? "" : " " + _realm.Wronged(CrimeKind.Theft, Me, s.Of, At, value, Saw()).Say);
    }

    void Use(double now)
    {
        var (what, id, job, _) = Look();
        switch (what)
        {
            case Hand.Spill: TakeUp(); break;
            case Hand.Chest: Open("chest:" + id); break;
            case Hand.Home: Open("home"); break;
            case Hand.Bar: Open("bar"); break;
            case Hand.Evening: Open("evening"); break;
            case Hand.HouseDoor: Open("door"); break;
            case Hand.Lodge: Open("lodge"); break;
            case Hand.Ruin: Open("ruin"); break;
            case Hand.Bunk: Open("bunk"); break;
            case Hand.Job: _word = _realm.Work(job!, At).Say; break;
            case Hand.Person: Open("person:" + id); break;
            case Hand.Player: Open("hand:" + id); break;
            case Hand.Stall: Open(id >= 0 ? "trade:" + id : _realm.Booths[-1 - id].Keeper == Me ? "stall" : "booth:" + (-1 - id)); break;
            case Hand.Door: Open("trade:" + id); break;
            case Hand.Board: Open("jobs"); break;
            case Hand.Shop: Begin(Busy.Craft, now, SpellSeconds); break;
            case Hand.Herd: Begin(Busy.Mind, now, SpellSeconds); break;
            case Hand.Ground: Begin(_realm.GroundAt(Me, At).Strip is { Rough: > 0 } ? Busy.Clear : Busy.Till, now, SpellSeconds); break;
            case Hand.Water: Begin(Busy.Fish, now, SeekSeconds); break;
            case Hand.Tree: Begin(Busy.Fell, now, FellSeconds); break;
        }
    }
}
