using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>One line on a page and the buttons under it. A button's id means something only to the server that sent it.</summary>
public sealed record Line(string Text, params Knob[] Knobs);
public readonly record struct Knob(string Id, string Label, bool Can) { public static implicit operator Knob((string Id, string Label, bool Can) k) => new(k.Id, k.Label, k.Can); }
/// <summary>A page as the server has written it. The game shows it and sends back which button was pressed; it knows nothing of the rules.</summary>
public sealed record Sheet(string Title, string Note, Line[] Lines, Box? Box = null);
/// <summary>What a player is in the middle of. It takes a while, and walking off gives it up.</summary>
public enum Busy : byte { None, Fell, Fish, Hunt, Gather, Till, Clear, Mind, Craft, Raise, Split, Sit, Lie, Ride, Drive, Knock, Mine }
/// <summary>What goes along with somebody on the road, for everybody to see: beasts on a rope, a horse led or ridden, a cart and what draws it.</summary>
public readonly record struct Along(byte Led, bool Horse, bool Riding, bool Cart, bool ByHorse, bool ByHand = false, byte Load = 0, bool Bare = false)
{
    internal byte Flags => (byte)((Horse ? 1 : 0) | (Riding ? 2 : 0) | (Cart ? 4 : 0) | (ByHorse ? 8 : 0) | (ByHand ? 16 : 0) | (Load & 3) << 5 | (Bare ? 128 : 0));
    internal static Along Of(byte led, byte flags) => new(led, (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, (flags & 8) != 0, (flags & 16) != 0, (byte)(flags >> 5 & 3), (flags & 128) != 0);
    /// <summary>How full a cart looks with so many kilograms on it: empty, a little, half, full.</summary>
    public static byte Heaped(int kilograms) => (byte)(kilograms < 5 ? 0 : kilograms < 80 ? 1 : kilograms < 200 ? 2 : 3);
}
/// <summary>What a player has made for a home of their own: things of the land, and no pieces of the building they stand in.</summary>
public enum Own : byte { None, Chest, Bed, Hearth, Bar, Door, Fire, Ashes, Barrel, Crate, Sack, Cupboard, Trunk, Basket, Shelf, Tent, Dug, Scales, Wagon, Lying, Cart, Pouch, Satchel, Pack, Saddlebags, Sign }      // a new kind of vessel goes in before Tent, with a new Protocol.Version
/// <summary>Something of a player's that stands on the ground: the gear of a workshop as far as it is built, or, with no craft, a heap of grain and logs, or something of their home.</summary>
public readonly record struct Thing(Job Craft, float X, float Y, float Built, int Grain, int Logs, Own Own = Own.None)
{
    /// <summary>A commercial bench carries its shop flag in Logs, which is otherwise unused for benches.</summary>
    public bool IsShop => Craft != Job.None && Own == LivingWorld.Net.Own.None && Logs != 0;
    /// <summary>What lies half made on a workshop's bench goes in the place of the grain: which of <see cref="Realm.Handworks"/>, how much is done, whether it is in the fire, and in sixteen steps how hot or brown it is.</summary>
    public static int Lay((int Which, double Done, bool InFire, double Heat)? piece) => piece is not { Which: >= 0 } p ? 0 : p.Which + 1 | (int)(p.Done * 100) << 8 | (p.InFire ? 1 << 15 : 0) | (int)(p.Heat * 15) << 16;
    /// <summary>The same, read again. Null where no piece lies.</summary>
    public (Handwork Of, float Done, bool InFire, float Heat)? Lies => Craft == Job.None || (Grain & 255) is 0 || (Grain & 255) > Realm.Handworks.Length ? null : (Realm.Handworks[(Grain & 255) - 1], (Grain >> 8 & 127) / 100f, (Grain & 1 << 15) != 0, (Grain >> 16 & 15) / 15f);
    /// <summary>The kit's pieces for the things of a home, by <see cref="Own"/>.</summary>
    public static readonly string[] Kit = new[] { "", "chest_ironbound", "bed", "fireplace_stone", "bar_counter", "", "fire_open", "campfire" }.Concat(Holder.All.Take(Holder.Made).Skip(1).Select(h => h.Piece)).Append("camp_tent").Append("dung_heap_small").Append("market_scales").Append("").Append("sack").Append("").Concat(Enumerable.Repeat("", 5)).ToArray();
    /// <summary>How a thing that holds goods is told of: a chest as ever, the others after everything else, in the order of <see cref="Vessel"/>.</summary>
    public static Vessel? Holds(Own own) => own == LivingWorld.Net.Own.Chest ? Vessel.Chest : own is >= LivingWorld.Net.Own.Barrel and < LivingWorld.Net.Own.Tent ? (Vessel)(own - LivingWorld.Net.Own.Barrel + 1) : null;
    public static Own Of(Vessel kind) => kind == Vessel.Chest ? LivingWorld.Net.Own.Chest : kind >= Vessel.Cart ? LivingWorld.Net.Own.Cart + (kind - Vessel.Cart) : (Own)((int)LivingWorld.Net.Own.Barrel + (int)kind - 1);
}
/// <summary>How things stand with a player: what F would do here, their purse and pack, the way to a job, and what they are busy with.</summary>
public sealed record Standing(string Prompt, string Purse, string Way, Point To, Busy Doing, Along Along, float Swifter, Arm Arm, bool Limps, int Planks, int Blocks, bool Hooded, Chalk Chalk = default, float Pace = 0, byte Armour = 0, Palm Shows = Palm.Nothing, byte Arrows = 0, byte Limbs = 0, Point Lies = default, Does Hands = Does.Stand, bool Torch = false, Figure Looks = Figure.Townsman, int Seed = 0, Hold Holds = Hold.None, byte Bench = 0, Slumber Sleep = default, float LiesUp = 0, float LiesFacing = 0, bool Lantern = false, bool Drunk = false);

/// <summary>
/// What a player does with the people of the land: buying, selling, jobs, beds, a stall, wood and wild food. Everything is worked out
/// here, from where the server has the player standing. The simulation keeps its own rules; this only sees to it that nobody deals with
/// somebody who is not there, and that a button is one the page offered.
/// </summary>
sealed partial class Dealings
{
    const double PersonReach = 2.2, StallReach = 2.8, DoorReach = 2.2, Strays = 0.6, SeekSeconds = 7, SpellSeconds = 7, SpillReach = 1.5;
    /// <summary>How near a thing has to be to be used, how far to either side they still face it, and how far off somebody may be while a talk with them goes on: people do not stand still for it.</summary>
    const double HandReach = 1.8, Arc = 1.2, TalkReach = 6;
    /// <summary>Whether something is within reach and before them. What is right at their feet needs no turning to.</summary>
    bool Faces(Point p, double reach = HandReach) => Host.Ahead(At, Facing, p, reach, Arc);
    /// <summary>Whether they are at the spot of a job: a doorstep, or a place where something is being built, which is larger.</summary>
    bool AtJob(RealmJob j) => j.Kind == TaskKind.Field ? _realm.OnTheirLand(j, At) : Map.Distance(j.At, At) < 1.5 || Faces(j.At, j.Kind is TaskKind.Letter or TaskKind.Tend || j.Kind != TaskKind.Clear && j.Target < 0 ? 3 : 7);
    /// <summary>Whether they stand at a house's step, turned to the house.</summary>
    bool AtDoor(House h) => Map.Distance(h.Pitch.Door, At) < DoorReach && Faces(h.Pitch.Middle, double.MaxValue);
    /// <summary>Whether water begins a few steps before them.</summary>
    bool AtWater() => _realm.Land.Wet(At) || Enumerable.Range(1, 3).Any(i => _realm.Land.Wet(new(At.X + 1.5 * i * Math.Cos(Facing), At.Y + 1.5 * i * Math.Sin(Facing))));
    /// <summary>A step back is no reason for a page to close.</summary>
    const double Slack = 2;
    // Asked of the land itself: what is drawn may be some days old, and nobody should cut at what is no longer there.

    readonly RealmFrames _frames; readonly Realm _realm; public readonly Settler Me;
    /// <summary>Where they are now, and the hour that is on for everybody. Set before each call.</summary>
    public Point At; public double Facing; public float Up; public Frame Now = null!; public double Part; public Arm InHand;
    string _page = "", _word = "", _news = ""; Undertaking? _heading; readonly HashSet<string> _offered = new();
    Busy _busy; double _busyUntil; Point _busyAt; int _day = -1;

    public Dealings(RealmFrames frames, Settler me) { _frames = frames; _realm = frames.Realm; Me = me; me.Measured = !CarryAnything; }

    /// <summary>Something to tell the player once, or null.</summary>
    public string? Word() { string w = $"{_news}\n{_word}".Trim(); _news = _word = ""; return w == "" ? null : InKind(w); }
    /// <summary>News for them. It is kept apart from the answer to what they do themselves, which may come in the same moment and must not take its place.</summary>
    public void Say(string word) => _news = _news == "" ? word : _news + " " + word;
    /// <summary>The paper whose hand the next thing written is to be in, by its number; 0 is their own hand.</summary>
    int _copying;
    /// <summary>They write a paper: what was typed after "/write".</summary>
    public void Wrote(string text) { int had = Me.Papers.Count; try { WroteIt(text); } finally { if (Me.Papers.Count > had) Hold(Palm.Paper); } }
    void WroteIt(string text) { Say(_copying != 0 && Me.Papers.All(p => p.Id != _copying) ? "You no longer have the paper you were copying from." : _realm.Write(Me, text, Me.Papers.FirstOrDefault(p => p.Id == _copying)).Say); _copying = 0; }
    void PaperRows(List<Line> lines)
    {
        lines.Add(new(Faint(Me.Papers.Count == 0 ? "You carry no papers. Type /write and then the words to write one; it takes a length of cloth for the sheet." : "Papers you carry. Type /write and then the words to write another.")));
        int meIdx = _realm.Settlers.ToList().IndexOf(Me);
        bool hasCloth = Me.Has(Ware.Cloth) > 0;
        foreach (var p in Me.Papers)
        {
            var knobs = new List<Knob>();
            if (p.ManualCraft != Job.None)
                knobs.Add(new($"study:{p.Id}", $"Study {Callings.NameOf(p.ManualCraft)} notes", (!Me.StudiedManualDay.TryGetValue(p.ManualCraft, out int studied) || studied != _realm.Day + 1) && Me.CraftSkill(p.ManualCraft) < Math.Max(Mastery.Least, p.ManualSkill - Realm.ManualMargin) - 1e-6 && Me.DayLeft(_realm.Day) >= Realm.StudyWork - 1e-4));
            if (p.WritKind != WritKind.None)
                knobs.AddRange(WritPaperKnobs(p));
            if (p.Releases >= 0 && p.Count > 0)
            {
                knobs.Add(new($"redeem:{p.Id}", "Take it to the clerk", _realm.Honours(p) is { } stall && _realm.PlaceAt(At)?.Id == stall.Place));
                if (p.Hand != meIdx) knobs.Add(new($"forgeslip:{p.Id}", "Write another slip like it", hasCloth));
            }
            if (p.Owes > 0)
                knobs.Add(new($"forgedebt:{p.Id}", "Write another promise like it", hasCloth));
            if (p.Pass > 0)
                knobs.Add(new($"forgepass:{p.Id}", "Write another pass like it", hasCloth));
            if (Me.Papers.Any(q => q != p && q.Hand == p.Hand))
                knobs.Add(new($"compare:{p.Id}", "Lay it beside another in that hand", true));
            if (p.Hand >= 0 && p.Hand != meIdx && !p.IsStub)
            {
                knobs.Add(new($"copyhand:{p.Id}", _copying == p.Id ? "The next you write is in this hand" : "Write the next in this hand", _copying != p.Id));
                if (p.WritKind == WritKind.None && p.ManualCraft == Job.None && p.GuildCharterPlusOne == 0)
                    knobs.Add(new($"forgewill:{p.Id}", "Write a will in this hand that names you", hasCloth));
            }
            knobs.Add(new($"tear:{p.Id}", "Tear it up", true));
            lines.Add(new(_realm.Reads(Me, p), knobs.ToArray()));
        }
    }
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

    enum Hand { Nothing, Coach, Doorway, Site, Marked, Spill, Chest, Home, Bar, Lodge, Bunk, Evening, HouseDoor, Ruin, Player, Sleeper, Fire, Job, Shop, Stall, Person, Door, Herd, Ground, Water, Tree, Store, Beasts, Board, TaxChest, Rest, Rock, Tent, Here }

    /// <summary>The house going up that they have a day's building on and stand by, on any side of it and not only at its door.</summary>
    Undertaking? OnSite() => Mine().FirstOrDefault(t => _realm.PiecesToday(t) > 0 && Map.Distance(t.Job.At, At) <= HireBoard.Near && _realm.Families[t.Job.Client].Home!.Pitch.Covers(At, 5));
    string JobPrompt(Undertaking job) => _realm.PiecesToday(job) is not (> 0 and var go) ? "F  " + What(job.Job) : !_realm.CanPutUp(job) ? "F  call it a day's building: no planks left here for what is marked  ·  or bring your own" : $"B  put up what is marked: {Raising.Named(_realm.PiecesWanted(job).Take(go))}  ·  {go} to go";

    (Hand What, int Id, Undertaking? Job, string Prompt) LookAbout()
    {
        if (OwnStall(true) is { } reserved) return (Hand.Stall, -1 - reserved.Id, null, $"F  build your stall ({Realm.StallPlanks} planks)");
        if (OwnStall() is { } myBooth) return (Hand.Stall, -1 - myBooth.Id, null, "F  see to your stall");
        if (_realm.SpillAt(At, SpillReach) is { } lies) return (Hand.Spill, 0, null, lies.Of == Me ? "F  look at what is yours here" : lies.Free ? "F  look at what lies here" : "F  look at what lies here, which is not yours");
        // Whoever stands at an outline with something for it means to lay it down.
        var outline = Marks(); if (outline is { Has: true } brings && (_chalk.Plan == 0 || SitePrompt(false) == null)) return (Hand.Marked, 0, null, brings.Prompt);
        if (Mine().FirstOrDefault(t => AtJob(t.Job) && Ready(t)) is { } job) return (Hand.Job, 0, job, JobPrompt(job));
        // Their own chest before whoever and whatever is about; somebody else's only from close by, or if nobody is nearer.
        // A fireplace close by, anybody's, unless something of their own stands nearer: whoever comes may put wood in it.
        if (_realm.HearthAt(At, 1.6) is { } fireplace && Faces(fireplace.At) && new[] { _realm.ChestOf(Me, At)?.At, _realm.BedOf(Me, At)?.At, _realm.BarOf(Me, At)?.At }.All(p => p == null || Map.Distance(p.Value, At) > Map.Distance(fireplace.At, At))) return (Hand.Fire, 0, null, _realm.Burns(fireplace, Hour) ? "F  see to the fire on the hearth" : "F  look at the cold hearth");
        var chest = AtHand() is { } c0 && Faces(c0.At, c0.Kind == Vessel.Cart ? Chest.Near : HandReach) ? c0 : null; var mine = Nearest(true); if (mine == Own.Bed) return (Hand.Home, 0, null, "F  see to your bed"); if (mine == Own.Bar) return (Hand.Bar, 0, null, "F  see to your bar"); if (mine == Own.Door) return (Hand.HouseDoor, 0, null, DoorPrompt(_realm.DoorOf(Me, At)!, true)); if (chest?.Keeper == Me) return (Hand.Chest, chest.Id, null, chest.Kind == Vessel.Cart ? Belongings.ByTheCart : $"F  open your {chest.Name}"); var bunk = Lent() is { } b0 && Faces(b0.At) ? b0 : null; if (bunk != null && !(chest != null && Shares(chest) && Map.Distance(chest.At, At) <= Map.Distance(bunk.At, At))) return (Hand.Bunk, 0, null, "F  look at your friend's bed"); if (chest != null && Shares(chest)) return (Hand.Chest, chest.Id, null, $"F  open your friend's {chest.Name}");
        (Hand, int, Undertaking?, string) Theirs(Chest c) => (Hand.Chest, c.Id, null, $"F  look at the {c.Name}, which is not yours"); if (chest != null && Map.Distance(chest.At, At) < 1.2) return Theirs(chest);
        // A household's chest, from right beside it: before whoever is in the room, or nobody could look into it with the family at home.
        if (WagonBy() is { } wagon && Faces(wagon.At, 6)) return (Hand.Coach, wagon.C.Id, null, wagon.C.Owner == Me ? "F  see to your wagon" : "F  ask about a seat in the wagon");
        if (_frames.StoreAt(At) is >= 0 and var kept) return (Hand.Store, kept, null, $"F  look in the {_realm.NameOf(_realm.Families[kept])} family's chest");
        BedToHave? bed = ToLet() is { } o0 && Faces(o0.Bed.At) ? o0 : null; (Hand, int, Undertaking?, string) Lodge = (Hand.Lodge, 0, null, "F  look at the bed, which is to let"); if (bed != null && Map.Distance(bed.Value.Bed.At, At) < 1.2) return Lodge;
        var bar = AtBar()?.Bar is { } b1 && Faces(b1.At) ? b1 : null; (Hand, int, Undertaking?, string) Evening = (Hand.Evening, 0, null, "F  look at the bar, which is somebody else's"); if (bar != null && Map.Distance(bar.At, At) < 1.6) return Evening;
        if (_realm.ShopAt(Me, At) is { } x && Faces(x.At, 2.2)) { var c = Callings.Of(x.Job)!; return (Hand.Shop, 0, null, (x.Gear.Ready ? $"F  work as a {c.Name}" : $"F  work on {c.KitName}") + "  ·  K  your workshop"); }
        if (_chalk.Plan > 0 && SitePrompt(false) is { } site) return (Hand.Site, 0, null, site);
        if (outline is { } o2) return (Hand.Marked, 0, null, o2.Prompt);
        // A ruin in a village has stalls and neighbours close by. Whoever stands on its plot, or nearer to its door than to theirs, means the ruin.
        var ruin = _realm.RuinBy(At) is { } r0 && (r0.Pitch.Covers(At) || r0.Pitch.Covers(At, 2.2) && Faces(r0.Pitch.Middle, double.MaxValue)) ? r0 : null; double toRuin = ruin == null ? double.MaxValue : ruin.Pitch.Covers(At, 0) ? 0 : Map.Distance(ruin.Pitch.Door, At);
        if (Now.Counters.Where(c => Map.Distance(c.At, At) is var off && off <= toRuin && Faces(c.At, StallReach) && (c.Family >= 0 || _realm.Booths[-1 - c.Family] is { Stands: true }) && Tended(c.Family)).OrderBy(c => Map.Distance(c.At, At)).Cast<Counter?>().FirstOrDefault() is { } s)
            return (Hand.Stall, s.Family, null, s.Family < 0 ? _realm.Booths[-1 - s.Family].Keeper == Me ? "F  see to your stall" : "F  look over the stall" : $"F  look over the stall ({Realm.Named(s.Sells)})");
        // Whoever is nearest, those they face before those behind them, and the same words for all: who is a player is not to be read off a prompt.
        double Off(Point p) => Map.Distance(p, At) is var far && Faces(p, PersonReach) ? far + (far < 0.1 ? 0 : 1 - Math.Cos(Math.Atan2(p.Y - At.Y, p.X - At.X) - Facing)) : double.MaxValue;
        double near = double.MaxValue; int who = -1; bool plays = false;
        foreach (var n in Near) if (Off(n.Deals.At) is var off && off < near) { near = off; who = n.Id; plays = true; }
        for (int i = 0; i < Now.Count; i++)
        {
            ref readonly var w = ref Now.Walkers[i]; if (_realm.Souls[w.Id] is not { Alive: true, Clan: < 0, Family: >= 0 }) continue;
            // Whoever is in the room with them can be spoken to as well, on the same storey, unless they are asleep. Nor is whoever sleeps rough out of doors.
            if (!w.At(Part, out var there, out _, out _)) { if (!w.Inside(Part, 0, out var nook, out _) || nook.Pose == Pose.Sleeps || Math.Abs(nook.Up - Up) > 2 || !_frames.SameRoof(At, nook.At)) continue; there = nook.At; }
            else if ((w.Path == null || Part >= w.Stop) && w.PoseAt(Part) == Pose.Sleeps) continue;
            double d = Off(there); if (d < near) { near = d; who = w.Id; plays = false; }
        }
        // A door before them, a player's or the land's own, unless something else is nearer.
        var beyond = _realm.DoorAt(At) is { } built && Faces(built.Door.Middle) ? built : ((Door Door, Settler Keeper)?)null; double toDoor = beyond is { } b2 ? Map.Distance(b2.Door.Middle, At) : double.MaxValue, first = Math.Min(near, chest != null ? Map.Distance(chest.At, At) : double.MaxValue);
        // A seat, a bed or a stand at the bar, before the door and whoever is farther off than it.
        var rest = _busy == Busy.None ? ToRest(HandReach) : null; double toRest = rest is { } r1 ? Map.Distance(r1.At, At) : double.MaxValue; if (toRest < first && toRest < toDoor) return (Hand.Rest, 0, null, RestPrompt(rest!.Value));
        if (beyond is { } b3 && toDoor < first) return (Hand.HouseDoor, 0, null, DoorPrompt(b3.Door, b3.Keeper == Me));
        if (!(who >= 0 && who == Answering) && Doorway() is { } way && Map.Distance(way.At, At) < first) return (Hand.Doorway, way.Key, null, DoorwayPrompt(way));
        if (chest != null && Map.Distance(chest.At, At) < near) return Theirs(chest);
        if (bed != null && Map.Distance(bed.Value.Bed.At, At) < near) return Lodge;
        if (bar != null && Map.Distance(bar.At, At) < near) return Evening;
        // Somebody may stand at their work beside a ruin all day. The ruin is meant when it is nearer than they are, unless they are close enough to touch.
        if (ruin != null && toRuin < near && near >= 1.2) who = -1;
        if (_realm.FireBy(At, Math.Min(near, PersonReach)) is { } fire && Faces(fire.At, PersonReach)) return (Hand.Fire, fire.Id, null, _realm.Burns(fire, Hour) ? "F  sit down by the fire" : "F  look at the dead fire");
        foreach (var f in Fallen) if (f.Who != Me && Map.Distance(f.At, At) < near && Faces(f.At, PersonReach)) return (Hand.Sleeper, _realm.Settlers.ToList().IndexOf(f.Who), null, "F  bend over whoever lies struck down here");
        foreach (var abed in Asleep) if (abed != Me && abed.LiesAt is { } liesAt && Map.Distance(liesAt, At) < near && Faces(liesAt, PersonReach)) return (Hand.Sleeper, _realm.Settlers.ToList().IndexOf(abed), null, "F  bend over whoever lies asleep here");
        if (who >= 0)
        {
            if (!plays && (who >= _realm.Souls.Count || !_realm.Souls[who].Alive)) return (Hand.Nothing, 0, null, "");
            string label = plays ? "person" : Callings.Of(_realm.Souls[who].Calling)?.Name ?? "person";
            return (plays ? Hand.Player : Hand.Person, who, null, $"F  speak to the {label}");
        }
        if (_realm.BoardBy(At) is { } board && Faces(board.Place.At, 2.4)) return (Hand.Board, board.Id, null, "F  read the notice board");
        if (TaxChestHere() is { } keeps && Faces(keeps.ChestAt, 2)) return (Hand.TaxChest, keeps.Id, null, $"F  look at the chest of {keeps.Name}");
        // A house that is lived in has a door to knock at, also while it is being added to.
        foreach (var h in _realm.Houses) if (h is { Household: >= 0, Stage: House.Finished } && AtDoor(h) && Map.Distance(h.Pitch.Door, At) <= toRuin) return (Hand.Door, h.Household, null, $"F  knock at the {_realm.NameOf(_realm.Families[h.Household])} family's door");
        if (TentBy(DoorReach) is { } camp && Faces(camp.Tent.At, DoorReach) && Map.Distance(camp.Tent.At, At) <= toRuin) return (Hand.Door, camp.Id, null, $"F  call at the {_realm.NameOf(camp)} family's tent");
        if (ruin != null) return (Hand.Ruin, 0, null, "F  look over the ruin");
        if (_frames.HerdAt(At, 1.5, Now) is >= 0 and var beasts) return (Hand.Beasts, beasts, null, $"F  look over the {_realm.NameOf(_realm.Families[beasts])} family's animals");
        if (_realm.HoldingOf(Me) is { Beasts: > 0 } h2 && _realm.Pasture(h2.Place) is { } grass && Map.Distance(grass, At) < 25) return (Hand.Herd, 0, null, $"F  mind your {(h2.Beasts == 1 ? "beast" : $"{h2.Beasts} beasts")}  ·  L  your land and beasts");
        if (OnSite() is { } site2) return (Hand.Job, 0, site2, JobPrompt(site2));
        // A stall with nobody standing at it cannot be used. Said last, so that it never hides whoever or whatever else is by.
        if (Now.Counters.Any(c => Faces(c.At, StallReach) && !Tended(c.Family))) return (Hand.Nothing, 0, null, "Nobody is standing at the stall");
        if (OnGround() is { } on) return (on.Works ? Hand.Ground : Hand.Nothing, 0, null, on.Prompt);
        if (_realm.HearthOf(Me, At) is { } own && Faces(own.At)) return (Hand.Home, 0, null, "F  see to your hearth");
        if (_realm.TentFor(Me, At) != null) return _realm.TentOfTheirOwn(Me) != null ? (Hand.Tent, 0, null, "Z  lie down in your tent  ·  F  see to it") : (Hand.Nothing, 0, null, "Z  lie down in your family's tent");
        if (_realm.StandingStoneAt(At) != null) return (Hand.Here, 0, null, "F  look at the standing stone");
        if (_realm.ExcavationAt(At) != null) return (Hand.Here, 0, null, "F  work the excavation");
        if (_realm.SeamAt(At) != null) return (Hand.Rock, 1, null, "F  mine ore");
        if (_realm.RockAt(At) != null) return (Hand.Rock, 0, null, "F  break stone");
        if (_realm.ClayPitAt(At) != null) return (Hand.Rock, 2, null, "F  dig clay");
        if (AtWater()) return (Hand.Water, 0, null, "F  fish  ·  P  pick what grows");
        if (WoodBy()) return (Hand.Tree, 0, null, "H  hunt  ·  P  pick what grows" + (Me.Has(Ware.Log) > 0 ? "  ·  U  split logs into planks" : ""));
        return (Hand.Nothing, 0, null, "");
    }
    IEnumerable<Undertaking> Mine() => _realm.Tasks.Where(t => t.Who == Me && t.State == JobState.Open);
    bool Ready(Undertaking t) => t.Job.Kind switch { TaskKind.Bring => Me.Has(t.Job.What) > 0, TaskKind.Tend => Me.Has(Ware.Herb) > 0, TaskKind.Clear => _realm.Clans[t.Job.Target].Lurk == null, _ => true };
    string What(RealmJob j) => j.Kind switch { TaskKind.Bring => $"hand over the {Realm.Named(j.What)}", TaskKind.Build => "put in a day's building", TaskKind.Letter => "deliver the letter", TaskKind.Tend => "tend the sick", TaskKind.Field => _realm.FieldWork, TaskKind.Craft => $"work beside the {Callings.Of((Job)j.Target)!.Name}", _ => "say the road is clear" };
    Booth? OwnStall(bool reserved = false) => _realm.Booths
        .Where(b => b.Keeper == Me && (reserved ? b.Reserved : b.Stands) && b.Plot is { } p && Map.Distance(p, At) <= StallReach)
        .MinBy(b => Map.Distance(b.Plot!.Value, At));
    /// <summary>Whether they stand at the door of a household, where knocking brings somebody to it, or at the tent of one that has no door yet.</summary>
    bool ByADoor() => _realm.Houses.Exists(h => h is { Household: >= 0, Stage: House.Finished } && Map.Distance(h.Pitch.Door, At) < DoorReach + Slack) || TentBy(DoorReach + Slack) != null;
    /// <summary>The family whose tent stands within so many metres: one with neither a roof of its own nor anybody to lodge with.</summary>
    Family? TentBy(double reach) { foreach (var f in _realm.Families) if (f is { Gone: false, Members.Count: > 0 } && !Realm.Roofed(f) && (f.LodgesWith < 0 || _realm.Families[f.LodgesWith].Gone) && Map.Distance(f.Tent.At, At) < reach) return f; return null; }
    /// <summary>Where a household is called on, in words: at its door, at its tent, or at the door of whoever it lodges with.</summary>
    string Abode(Family f) => Realm.Roofed(f) ? $"the {_realm.NameOf(f)} family's door" : f.LodgesWith >= 0 && !_realm.Families[f.LodgesWith].Gone ? $"where the {_realm.NameOf(f)} family lodge" : $"the {_realm.NameOf(f)} family's tent";
    bool BySomebody() { foreach (var w in Now.Walkers.AsSpan(0, Now.Count)) if (_realm.Souls[w.Id] is { Alive: true, Clan: < 0, Family: >= 0 } && w.At(Part, out var there, out _, out _) && Map.Distance(there, At) < TalkReach) return true; return false; }
    /// <summary>Whether somebody of the land is old enough to be bartered with. A child cannot settle anything for their household.</summary>
    bool Grown(int soul) => _realm.Souls[soul].Grown(_realm.Day);
    /// <summary>Whether a family can be dealt with from here: at its stall, at its door, where it sleeps if it has no door of its own, or with a grown one of them close by.</summary>
    bool Within(int family)
    {
        var f = _realm.Families[family];
        if (KeeperOf(family) >= 0) return true;
        if (f.Home is { Stage: House.Finished } h && h.Household == family && Map.Distance(h.Pitch.Door, At) < DoorReach + Slack) return true;
        if (!Realm.Roofed(f) && Map.Distance(_realm.CalledAt(f), At) < DoorReach + Slack) return true;
        return f.Members.Any(i => Grown(i) && _frames.Reach(i, Part, Now) is { } there && Map.Distance(there, At) < TalkReach);
    }

    /// <summary>Which of the land they have stepped up to and face, or -1.</summary>
    public int Beside { get; private set; } = -1;
    public Standing Stands()
    {
        var mine = Mine().ToList(); if (_heading == null || !mine.Contains(_heading)) _heading = mine.FirstOrDefault();
        // Nobody works, or goes in at a door, from the saddle.
        if (Me.Riding && (_busy != Busy.None || _realm.Houses.Exists(h => h.Household >= 0 && Map.Distance(h.Pitch.Door, At) < 1.6))) _realm.Mount(Me, false);
        if (_toLand is { } to && (to.Holder?.Keeper != Me || Map.Distance(to.At, At) < 6)) _toLand = null;
        // A door somebody was told of is kept to until they are at it.
        Point? door = _toDoor >= 0 && _realm.Families[_toDoor] is { Gone: false } told && _realm.CalledAt(told) is var d && Map.Distance(d, At) >= DoorReach ? d : null; if (door == null) _toDoor = -1;
        // Somebody who was not at home is kept to until they are close by.
        if (_toSoul >= 0) { if (door == null && _realm.Souls[_toSoul] is { Alive: true } && _frames.Where(_toSoul, Part, Now) is { Indoors: false } o && Map.Distance(o.At, At) >= PersonReach) door = o.At; else _toSoul = -1; }
        var stand = Stand() ?? (_toLand == null && door == null ? Along() : null); // Boar tracks get the arrow only when nothing else wants it: they never take it from the job at the top.
        var trail = stand == null && door == null && _toLand == null && _heading == null ? Trail() : null; string way = trail != null ? "Boar tracks" : stand is { } st ? st.Way : door != null ? _toSoul >= 0 ? _realm.Souls[_toSoul].Name : Abode(_realm.Families[_toDoor]) : _toLand != null ? "your strip" : _heading is { } t ? Ready(t) || t.Job.Kind is not (TaskKind.Bring or TaskKind.Tend) ? What(t.Job) : $"needs {Realm.Counted(t.Job.Count - t.Did, t.Job.What)}" : "";
        var look = _busy == Busy.None || Perched ? Look() : default; if (Perched && !FromASeat(look.What)) look = (Hand.Nothing, 0, null, _perch!.Value.Kind == Rests.Bar ? "" : "F  get up"); Beside = look.What == Hand.Person ? look.Id : -1;
        _realm.SortPurse(Me, At); string purse = InKind($"{Me.Coins:N0} coins") + $"  ·  {Me.Weight} of {Me.Limit} kg{(Me.DayLeft(_realm.Day) / Settler.ADay is < 0.995 and var left ? $"  ·  {(1 - left) * 100:0}% exhausted" : "")}{(Me.DaysHungry > 0 ? $"  ·  hungry, {Me.DaysHungry} {(Me.DaysHungry == 1 ? "day" : "days")}" : "")}{(Me.DaysDry > 0 ? Me.DaysDry == 1 ? "  ·  thirsty" : $"  ·  parched, {Me.DaysDry} days" : "")}{(Me.Health < 100 ? $"  ·  {(Me.Limps ? "badly hurt" : "hurt")}, {Me.Health} of 100" : "")}{(Me.Hooded ? "  ·  hood up" : "")}";
        return new(_busy == Busy.Raise ? SitePrompt(true) ?? "" : _busy == Busy.Lie ? "You are asleep.  Z  get up" : _busy == Busy.Ride ? "You ride in the wagon. A step gets you down." : _busy == Busy.Drive ? _realm.CoachList.FirstOrDefault(c => c.Held == Me)?.Bound is { } bound ? $"F  see to the wagon  ·  bound for {_realm.Places[bound].Name}" : "F  see to the wagon, or get down" : _busy != Busy.None && !Perched ? "" : look.Prompt, purse, way, stand?.To ?? door ?? _toLand?.At ?? _heading?.Job.At ?? trail ?? default, _busy, new((byte)Math.Min(255, Me.Has(Ware.Beast)), Me.HasHorse, Me.Riding, Me.Hitched, Me.ByHorse, Me.ByHand, LivingWorld.Net.Along.Heaped(Me.Hauls), Me.HasHorse && !Me.On.HasFlag(Slings.Saddlebags)), (float)Math.Max(-0.9, (_busy == Busy.Drive && _drives != null ? _realm.DrivesAt(_drives) - 1 : Me.Swifter) - _realm.Hampered(Me) - Slowed), InHand, Me.Limps || _realm.WoundLeft(Me) > 0, Me.Has(Stuff.Plank), Me.Has(Stuff.Block), Me.Hooded, _chalk, Pace, Me.ArmourLeft > 0 ? (byte)Me.Armour : (byte)0, Shows, (byte)Math.Min(255, Me.Arrows), (byte)Lost.Bits(Me.LostLimbs), Body?.At ?? default, Handling, Me.TorchLit, Bench: _busy == Busy.Ride ? (byte)OnBench : _busy == Busy.Drive ? OnTheBox : (byte)0, Sleep: _busy == Busy.Lie ? _realm.Sleeping(Me, HourOfTheLand) : default, LiesUp: (float)(Body?.Up ?? 0), LiesFacing: (float)(Body?.Facing ?? 0), Lantern: Me.ByLantern, Drunk: _realm.PersonOf(Me) is { } soul && _realm.Tipsy(soul, (int)Hour % 24));
    }

    // ---- what takes a while ----

    /// <summary>How much of their stamina what they are at takes in a second: heavy work empties them in forty seconds. Out of breath, the work waits until some of it is back.</summary>
    public double Effort => _busy switch { Busy.Mine or Busy.Fell or Busy.Till or Busy.Clear or Busy.Raise or Busy.Split => 1 / 40.0, Busy.Craft => 1 / 60.0, Busy.Fish or Busy.Hunt or Busy.Gather or Busy.Mind => 1 / 120.0, _ => 0 };
    public bool Puffed;
    void Begin(Busy what, double now, double takes) { if (_busy != Busy.None) return; _beside = null; _page = ""; _busy = what; _busyUntil = now + takes; _busyAt = At; _word = what switch { Busy.Fish => "You wait over the water." + _realm.WarnRight(Me, At, Right.Fish), Busy.Hunt => "You go quietly, and look for tracks." + _realm.WarnRight(Me, At, Right.Game), Busy.Gather => "You look through what grows here.", Busy.Split => "You split your logs into planks. Walk off to stop.", _ => "" }; }
    public void Goes(double now)
    {
        if (Puffed && Effort > 0) { _busyUntil += now - _clock; if (_busy != Busy.Fell) _word = "You stop for breath."; } _clock = now; double hour = HourOfTheLand; if (_busy != Busy.Lie && hour > _upAt && hour - _upAt < 1) _realm.Recovers(Me, hour - _upAt); _upAt = hour; if (now >= _drankAt + 1) { _drankAt = now; Drink(); March(); Alarmed(); Creeps(); }
        if (_day != Now.Day) { if (_day >= 0) Woken(); _day = Now.Day; }
        // Up by some other way than getting up (sat down, or came back after the line broke): that sleep is over, or they could never lie down again.
        if (_busy != Busy.Lie && Me.RestsFrom > 0) _realm.Rise(Me, HourOfTheLand);
        if (Me.CheeredOn != _cheered) { if (_cheered != int.MinValue && Me.CheeredOn == _realm.Day) { if (_busy == Busy.None) { _page = ""; Settles(ToRest(3, Rests.Seat) ?? new Perch(Rests.Bar, At, Up, (float)Facing), now); } _drinks = _busy == Busy.Sit; } _cheered = Me.CheeredOn; }
        Dines(now); if (_busy != Busy.Sit) { _drinks = false; _perch = null; } if (_busy == Busy.None) _beside = null;
        // Asleep, the hours mend. Whoever was woken by somebody else is up already; a step away from where they lay gets them up too.
        if (_busy == Busy.Lie) { _realm.Resting(Me, HourOfTheLand); if (Me.RestsFrom <= 0) { _busy = Busy.None; return; } if (Map.Distance(At, _busyAt) > Strays) { GetUp(); return; } }
        if (_drives != null) DrivesOn(); if (_busy == Busy.Drive) return; if (_busy == Busy.Ride) { RidesOn(); return; }
        if (_busy == Busy.None) return; if (Map.Distance(At, _busyAt) > Strays) { _busy = Busy.None; return; } if (now < _busyUntil) return;
        var what = _busy; _busy = Busy.None; if (_beside is { } job) { _beside = null; Work(job); if (job.State == JobState.Open && AtJob(job.Job) && Me.DayLeft(_realm.Day) >= Realm.ASpell - 0.01) AtTheirs(job, now, _word); return; }
        if (what == Busy.Raise) OnePiece(now); else if (what == Busy.Split) OnePlank(now);
        else if (what is Busy.Fell or Busy.Mine) return;       // they have stopped cutting
        else if (what == Busy.Knock) Knocks?.Invoke(_knocksAt.Key, _knocksAt.Household, _knocksAt.At);
        else if (what is Busy.Till or Busy.Clear) OneSpell(now); else if (what == Busy.Mind) _word = _realm.Mind(Me, At).Say; else if (what == Busy.Craft) OneTurn(now);
        else
        {
            var found = _realm.Seek(Me, what switch { Busy.Fish => Wild.Fish, Busy.Hunt => Wild.Game, _ => Wild.Greens }, At); _word = found.Say;
            if (found.Count > 0 && what is Busy.Fish or Busy.Hunt) _word += _realm.Poached(Me, At, what == Busy.Fish ? Right.Fish : Right.Game, Saw());
        }
    }
    /// <summary>The hours since the land's first day, and how far into this one.</summary>
    double HourOfTheLand => Now.Day * 24.0 + Now.Hour + Part;
    void GetUp() { _word = _realm.Rise(Me, HourOfTheLand); _busy = Busy.None; }
    /// <summary>Somebody else wakes them: a hand at their purse, or a blow.</summary>
    public void Roused(string why) { if (_busy != Busy.Lie) return; GetUp(); _word = (why + " " + _word).Trim(); }
    /// <summary>What the guide waits for of going unseen, noted when it really happens: crouched, and quiet at somebody's back who has not noticed.</summary>
    void Creeps()
    {
        if (Low) _realm.Did(Me, "low"); if (Stirs != Stir.Soft) return;
        for (int i = 0; i < Now.Count; i++) { ref readonly var w = ref Now.Walkers[i]; var p = _realm.Souls[w.Id]; if (p.Alive && p.Clan < 0 && p.Years(_realm.Day) >= 6 && w.At(Part, out var there, out _, out _) && Map.Distance(there, At) < 2.5 && !_frames.Notices(in w, Part, At, Now.Hour, Stirs, Me.TorchLit, Low)) { _realm.Did(Me, "crept"); return; } }
    }
    double _clock, _upAt, _drankAt = -9; Croft? _toLand;
    /// <summary>The household whose door they asked the way to. Less than nothing if none.</summary>
    int _toDoor = -1, _toSoul = -1;
    /// <summary>For tests that call at doors at any hour: every knock is answered.</summary>
    public static bool KnockAnyHour;
    /// <summary>By a brook, a river or a well they drink and fill the skin, and so does the horse. It is also how the land knows where they stand.</summary>
    void Drink()
    {
        bool dry = Me.DaysDry > 0, horse = Me.HasHorse && _realm.Water(Me, At); if (_realm.Drink(Me, At)) _word = dry ? "You drink your fill, and fill your waterskin." : horse ? "You fill your waterskin, and your horse drinks its fill." : "You fill your waterskin."; else if (horse) _word = "Your horse drinks its fill.";
    }
    string Ride(bool up)
    {
        if (!Me.HasHorse || up && _busy != Busy.None) return ""; return _realm.Mount(Me, up) || !up ? "" : Me.Hitched ? "Not with a cart behind you." : "Your horse is too weak to carry you.";
    }
    void Woken() => _word = Me.Slept switch { Night.Frozen => $"You slept out in the frost, and it has got into your bones. A bed, or {Realm.FireLogs} logs for a fire, would keep it off.", Night.Fire => "A fire kept the frost off you.", Night.Bed when Me.SleptUnder >= 0 => Me.NightWord, Night.Bed when Me.Bed >= 0 => $"You slept in a bed. {Me.BedCosts} coins.", Night.Home or Night.Cold => Me.NightWord, _ => _word } + Warned();
    /// <summary>What the body says in the morning before it is too late: hunger and cold are seen coming.</summary>
    string Warned() => (Me.DaysHungry >= Realm.StarvesIn ? " You are starving." : Me.DaysHungry >= 5 ? $" You have not eaten for {Me.DaysHungry} days. A few more and you will not get up." : Me.DaysHungry >= 3 ? $" You have not eaten for {Me.DaysHungry} days, and it is wearing you down." : "") + (Me.Slept == Night.Frozen && Me.Health <= 40 ? " You are weak. Another night out in the frost could be your last." : "") + (Me.Bleeds ? " Your cut bled through the night. Bind it with herbs, or it will be the end of you." : "");

    // ---- the page ----

    /// <summary>The page that is open, as it stands now. Null if there is none, or if whoever it was with is out of reach.</summary>
    public Sheet? Write()
    {
        _offered.Clear();
        if (_page == "") return null; var parts = _page.Split(':'); int id = parts.Length > 1 ? int.Parse(parts[1]) : -1;
        var sheet = parts[0] switch { "stopped" => StoppedPage(id), "trade" => Trade(id), "chest" => ChestPage(id), "store" => StorePage(id), "spill" => SpillPage(), "wares" => WaresPage(), "heap" => HeapPage(), "tent" => TentPage(), "beasts" => _frames.HerdAt(At, 4, Now) == id ? new Sheet($"The {_realm.NameOf(_realm.Families[id])} family's animals", "Each one of them, the oldest first.", new Line[] { new(_realm.TellsHerd(_realm.Families[id].Animals, 20)) }) : null, "home" => HomePage(), "lodge" => LodgePage(), "ruin" => RuinPage(), "mark" => MarkPage(), "bunk" => BunkPage(), "bar" => BarPage(), "door" => DoorPage(), "barred" => BarredPage(id), "evening" => EveningPage(), "booth" => Theirs(id), "hand" => Hands(id), "asleep" => AsleepPage(id), "fire" => FirePage(), "coach" => CoachPage(), "board" => BoardPage(id), "taxchest" => TaxChestPage(id), "heard" => HeardPage(), "person" => Person(id), "jobs" => Jobs(), "asking" => AskPage(), "wanted" => WantedPage(), "beds" => Beds(), "horses" => Asked(Talk.Horses, "Horses in ", ""), "oxen" => Asked(Talk.Oxen, "Oxen in ", "Those who share your field lend you theirs for a day."), "benches" => Asked(Talk.Benches, "Workshops in ", "A bench is hired for the day. A kit is yours for good, and is set up where you stand."), "hands" => Asked(Talk.Hands, "Who would work for you in ", "Whoever could do with the work, those who ask least first."), "crafts" => Asked(Talk.Crafts, "Work done for you in ", "Whoever does it puts their own work down for it."), "strip" => Asked(Talk.Land, "Land by ", ""), "debts" => Tells ? Asked(Talk.Debts, "What you owe in ", "") : null, "stall" => Stall(), "mine" => MyPage(), "carried" => CarriedPage(), "writdesk" => WritPage(), "here" => HerePage(), "died" => DeathPage(), "purse" => PursePage(), "land" => Of(LandPage), "shop" => Of(ShopPage), "guild" => Tells || _realm.ShopAt(Me, At) != null ? Of(GuildPage) is { } g ? g with { Box = Village(Talk.Guilds) } : null : null, "muster" => Tells ? Of(MusterPage) is { } m ? m with { Box = Village(Talk.March) } : null : null, _ => null };
        if (sheet == null) { Unlay(); _page = ""; return null; }
        foreach (var l in sheet.Lines) foreach (var k in l.Knobs) if (k.Can) _offered.Add(k.Id);
        return InKind(sheet);
    }
    delegate void Writes(List<Line> rows, out string title, out string note); delegate bool MayWrite(List<Line> rows, out string title, out string note);
    static Sheet Of(Writes page) { var rows = new List<Line>(); page(rows, out string title, out string note); return new(title, note, rows.ToArray()); }
    static Sheet? Of(MayWrite page) { var rows = new List<Line>(); return page(rows, out string title, out string note) ? new(title, note, rows.ToArray()) : null; }
    void Open(string page) { if (page != _page) { _offered.Clear(); Unlay(); } _page = page; }

    static string Large(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
    static string Coin(long n) => $"[color=#e3a857]{n:N0}[/color]";
    static string Faint(string s) => $"[color=#998c75]{s}[/color]";

    Sheet? Trade(int family)
    {
        if (family < 0 || family >= _realm.Families.Count || _realm.Families[family] is not { Gone: false } f || !Within(family)) return null;
        Me.AtPost = -1;
        string title = $"The {_realm.NameOf(f)} family of {_realm.Places[f.Place].Name}"; var lines = new List<Line>();
        // At a door nobody answers unless one of them is in. Their stall, or one of them close by out of doors, is dealt with as ever.
        if (!KnockAnyHour && KeeperOf(family) < 0 && !f.Members.Any(i => Grown(i) && _frames.Where(i, Part, Now) is { Indoors: false } by && Map.Distance(by.At, At) < TalkReach) && _frames.AtHome(f, Part, Now) < 0)
        {
            if (_frames.OutOfDoors(f, At, Part, Now) is { } o) lines.Add(new($"{_realm.Souls[o.Who].Name} is out, {Map.Distance(o.At, At):N0} m from here. Whatever you would agree at this door can be agreed with any of them where they are.", new Knob($"find:{o.Who}", "Show me the way", true)));
            else lines.Add(new("None of them is to be seen out of doors either. Most households are in by dusk."));
            return new(title, "Nobody answers.", lines.ToArray());
        }
        // Whoever they shun is still told what the village holds against them, so that it can be put right.
        if (_realm.Shuns(f, Me)) { if (Tells && _realm.PlaceAt(At) is { } s && _realm.FineOn(Me, s.Id) > 0) lines.Add(Owes(s)); return new(title, "They want nothing to do with you.", lines.ToArray()); }
        if (KeeperOf(family) is >= 0 and var keeps) lines.Add(ToKeeper(keeps));
        // At the door the head of the house answers for all of it, if they are in.
        if (_realm.Head(f) is { } head) SpeaksWith(f, _frames.Where(head.Id, Part, Now) is { } h && Map.Distance(h.At, At) < (h.Indoors ? 30 : TalkReach) ? head.Id : f.Members.FirstOrDefault(i => i != head.Id && Grown(i), head.Id), lines);
        if (Answering >= 0 && _realm.Souls[Answering].Family == family) AskInRow(lines, Answering);
        // Whoever deals with a household can ask them about the rest of the village, unless it is only their goods that are here, with nobody behind them.
        if (Alarm() is { } alarm) lines.Add(alarm);
        if (Tells) lines.Add(new("", new Knob("jobs", "Ask what their neighbours want done", true)));
        // Whoever lodges with them is called on at the same door.
        foreach (var g in _realm.Families) if (g is { Gone: false, Members.Count: > 0 } && g.LodgesWith == family && !Realm.Roofed(g) && Within(g.Id)) lines.Add(new($"The {_realm.NameOf(g)} family lodge with them.", new Knob($"trade:{g.Id}", "Speak to them", true)));
        MoneyRows(lines, family);
        return new(title, "", lines.ToArray(), Box.With(_realm, Me, family, _swap, At));
    }

    /// <summary>Who stands behind a stall within reach: one of the family whose it is, or whoever minds it for another player. Less than nothing if they have gone from it.</summary>
    int KeeperOf(int family)
    {
        foreach (var c in Now.Counters) if (c.Family == family && Map.Distance(c.At, At) < StallReach + Slack)
            foreach (var w in Now.Walkers.AsSpan(0, Now.Count)) if ((family >= 0 ? _realm.Souls[w.Id].Family == family : _realm.Booths[-1 - family].Clerk == w.Id) && _realm.Souls[w.Id] is { Alive: true, Clan: < 0, Family: >= 0 } && w.At(Part, out var there, out _, out _) && Map.Distance(there, c.At) < 2) return w.Id;
        return -1;
    }
    bool Tended(int family) => family < 0 ? _realm.Booths[-1 - family].Keeper == Me || _realm.Booths[-1 - family].Manned : KeeperOf(family) >= 0;
    static Line ToKeeper(int id) => new("", new Knob($"person:{id}", "Speak to whoever stands behind it", true));

    /// <summary>Another player's stall, dealt with through whoever minds it.</summary>
    Sheet? Theirs(int id)
    {
        if (id < 0 || id >= _realm.Booths.Count || _realm.Booths[id] is not { Stands: true } b || !Now.Counters.Any(c => c.Family == -1 - id && Map.Distance(c.At, At) < StallReach + Slack)) return null;
        string title = $"A stall in {_realm.Places[b.Place].Name}"; if (!_realm.Serves(b, Me)) return new(title, !b.Manned ? "Nobody is minding it." : "They want nothing to do with you.", Array.Empty<Line>());
        var lines = new List<Line>();
        if (KeeperOf(-1 - id) is >= 0 and var clerk) lines.Add(ToKeeper(clerk));
        return new(title, b.Clerk < 0 ? "The owner minds it." : $"{_realm.Souls[b.Clerk].Name} minds it for somebody else.", lines.ToArray(), Box.With(_realm, Me, b, _swap));
    }

    /// <summary>Another player: the same box as with anybody, but they put down their own side of it.</summary>
    void Rights(List<Line> lines, int soul)
    {
        foreach (var r in Enum.GetValues<Right>()) if (_realm.SellsRight(Me, soul, r) is { } s) lines.Add(new($"{s.Name} {Realm.RightPrice(s, r)}", new Knob($"buyright:{soul}:{(int)r}", $"Buy it for {s.AsksFor(r):N0}", Me.Coins >= s.AsksFor(r) && Me.Papers.Count < Realm.PapersAtMost)));
        if (_realm.GivesLeave(Me, soul) is { } at) lines.Add(_realm.RefusesLeave(Me, soul) ? new(Faint($"They give you no leave to build in {at.Name}.")) : new($"In {at.Name} nobody builds without leave.", new Knob($"buyleave:{soul}", $"Leave for one plot, {at.BuildAsk:N0}", Me.Coins >= at.BuildAsk)));
        if (_realm.RefusedBy(Me, soul) is { } barred) lines.Add(new(barred ? "Their household gets no leave to build here." : "Their household may ask for leave to build here.", new Knob($"noleave:{soul}", barred ? "Let them ask again" : "Give them none", true)));
    }
    Sheet? Hands(int id)
    {
        if (Near.FirstOrDefault(n => n.Id == id).Deals is not { } them) return null; Drink(); them.Drink();       // so that the land knows where both of them stand
        if (!_realm.Beside(Me, them.Me)) return null; var lines = new List<Line>();
        Rights(lines, them.Me.Soul);
        if (_realm.HasRack(Me) && (them.Me.Health < 100 || them.Me.Bleeds || them.Me.Poisoned || _realm.WoundLeft(them.Me) > 0)) lines.Add(new("They are hurt.", new Knob($"dress:{id}", "Dress their wounds", Me.Has(Ware.Herb) > 0)));
        if (SoughtHere(them.Me, them.At) is { } w) lines.Add(new($"[color=#d08770]{w.Place.Name} is looking for them, for {w.For}.[/color] {Worth(w.Price)} They are brought in by being struck down here."));
        bool lets = Yards.Find(Who)?.Helpers.Contains(them.Who) == true, letsMe = Yards.Find(them.Who)?.Helpers.Contains(Who) == true;
        lines.Add(new((lets ? "They may build on your houses, and take down what they put up themselves." : "You could let them build on your houses. They pay for what they put up, and can take down nothing of yours. Rent for the ground is yours to pay.") + (letsMe ? " You may build on theirs." : ""), new Knob($"{(lets ? "nohelp" : "help")}:{id}", lets ? "No more" : "Let them build", true)));
        if (_realm.PersonOf(Me) is { Spouse: < 0 } single && single.Years(_realm.Day) >= World.OfAge && _realm.PersonOf(them.Me) is { Spouse: < 0 } free && free.Woman != single.Woman && free.Years(_realm.Day) >= World.OfAge) lines.Add(new(them.Me.Asked == Me ? "They have asked you to marry them." : Me.Asked == them.Me ? "You have asked them to marry you." : "You are both free to marry.", new Knob($"wedthem:{id}", them.Me.Asked == Me ? "Say yes" : "Ask them to marry you", Me.Asked != them.Me)));
        lines.Add(new(_realm.HeirOf(Me) == them.Me ? "Your will names them: what you own is theirs when you die, if the paper is still to be found." : "You could write a will that names them. It is a paper, on a length of cloth: what you own would be theirs when you die; what you carry lies where you fall.", new Knob($"will:{id}", _realm.HeirOf(Me) == them.Me ? "Tear your will up" : "Name them in your will", true)));
        if (Me.Papers.Count > 0) lines.Add(new("You could hand them a paper.", Me.Papers.Take(6).Select(p => new Knob($"givepaper:{id}:{p.Id}", $"Hand over \u201c{(p.Text.Length > 24 ? p.Text[..24] + "..." : p.Text)}\u201d", true)).ToArray()));
        if (Me.Doses > 0 && Behind(them)) lines.Add(new("Their back is to you. A dose could go into what they carry to eat.", new Knob($"dose:{id}", "Slip them the poison", true)));
        if (them.Bound) lines.Add(new("They are bound hand and foot.", new Knob($"loose:{id}", "Cut them loose", true)));
        if (Behind(them)) lines.Add(new("Their back is to you, and their purse hangs at their belt.", new Knob($"pick:{id}", "Try for their purse", true)));
        StewardRow(lines, them.Me.Soul);
        PeaceRows(lines, id, them);
        // Whoever plays and holds the office or the craft is asked the same things.
        if (_realm.PlaceAt(At) is { } here) MattersRows(lines, here, _realm.LedBy(them.Me)?.Id == here.Id, _realm.GuildOf(them.Me) != null);
        if (Partner is { } laid && laid._swap.Coins > 0) lines.Add(new("They have put money down.", new Knob($"weighs:{id}", "Weigh and bite it first", true)));
        return new("Somebody stands before you", "", lines.ToArray(), BoxWith(them));
    }

    /// <summary>The watch is the guards and whoever leads the place. Where it has neither, anybody speaks for it.</summary>
    bool Watches(Settlement s, Soul p) => p.Calling == Job.Guard || s.Leader == p.Id || s.Leader < 0 && !s.Families.Any(i => _realm.Families[i].Members.Any(m => _realm.Souls[m] is { Alive: true, Calling: Job.Guard }));
    void MattersRows(List<Line> lines, Settlement s, bool watch, bool guild)
    {
        if (watch && Me.GuardsAt == 0) lines.Add(new($"A village can use another guard: {_realm.WatchPays(s):N0} a day from its chest, with your own weapon.", new Knob($"standguard:{s.Id}", "Ask to stand guard", true)));
        if (watch && Me.GuardsAt == s.Id + 1) lines.Add(new($"You stand guard for {s.Name}.", new Knob("quitguard", "Give up the watch", true)));
        if (watch && _realm.WolfReward(Me, s.Id) is > 0 and var skins) lines.Add(new($"You have killed wolves that were at the beasts of {s.Name}. They would give [color=#e3a857]{skins:N0} coins[/color] for it.", new Knob("wolfpay", "Take it", true)));
        if (watch && _realm.WantedIn(s.Id).Count > 0) lines.Add(new("There is somebody the village is looking for.", new Knob("wanted", "Hear whom", true)));
        if (guild && _realm.Guilds.Any(g => g.Market == s.Market.Id)) lines.Add(new("Some of the crafts here keep a guild.", new Knob("guild", "Ask about them", true)));
    }

    /// <summary>Whether somebody is at their work where they are, and not on the way, at table or in bed.</summary>
    bool Working(int id)
    {
        foreach (ref readonly var w in Now.Walkers.AsSpan(0, Now.Count)) if (w.Id == id) return w.At(Part, out _, out _, out bool moving) ? !moving && w.WorksAt(Part) : w.Inside(Part, 0, out var nook, out _) && nook.Works;
        return false;
    }
    Sheet? Person(int id)
    {
        if (id < 0 || id >= _realm.Souls.Count || _realm.Souls[id] is not { Alive: true, Clan: < 0, Family: >= 0 } p || _frames.Reach(id, Part, Now) is not { } there || Map.Distance(there, At) > TalkReach) return null;
        var (name, line, facts) = _frames.Describe(id); if (_realm.ThinksOf(p, Me) is { } thinks) facts = facts.Append(thinks).ToArray();
        var f = _realm.Families[p.Family]; bool shuns = _realm.Shuns(f, Me);
        Me.AtPost = Working(id) ? id : -1;
        var lines = new List<Line>(); if (Alarm() is { } alarm) lines.Add(alarm);
        lines.Add(new("", new Knob("jobs", "Ask what people here want done", true)));
        // Each other matter is asked of whoever it belongs to: a bed of those who have one to let, the wanted and the wolf money of the watch, a guild of its own people.
        var home = _realm.Places[f.Place];
        if (!shuns && Grown(id) && _realm.Beds(Me, home.Id).Any(b => b.Family == p.Family && (!b.Inn || Me.AtPost == id && p.Calling == Job.Innkeeper))) lines.Add(new("", new Knob("beds", "Ask for a bed", true)));
        if (!shuns && Grown(id) && _realm.PlaceAt(At)?.Id == home.Id) MattersRows(lines, home, Watches(home, p), f.Guild != null);
        if (!shuns && p.Calling == Job.Innkeeper && Me.AtPost == id && _realm.CheerAt(Me, At) is { Bar: null } inn && inn.Family == p.Family) lines.Insert(0, HearRow(inn));
        // What a household makes or lets is had of whoever does it, at their work.
        if (!shuns && f.Members.Select(m => _realm.Souls[m]).FirstOrDefault(m => m.Alive && (m.Calling is Job.Innkeeper or Job.Smith or Job.Tanner or Job.Shoemaker or Job.Joiner || Realm.Handworks.Any(h => h.Craft == m.Calling && (h.Makes is Arm.Bow or Arm.Longbow || h.Arrows > 0 || h.Wears != Armour.None))) && !(m.Id == id && Me.AtPost == id)) is { } maker)
            lines.Add(new(Faint($"For what {(maker.Id == id ? "they do" : $"{maker.Name} does")}, speak with {(maker.Id == id ? "them" : maker.Name)} at their work.")));
        if (_realm.HasRack(Me) && _realm.Examine(p) is { } ails) lines.Insert(0, new(ails, p.Sick ? Realm.Remedies.Select((r, i) => new Knob($"physic:{id}:{i}", r, Me.Has(Ware.Herb) > 0)).ToArray() : new[] { new Knob($"physic:{id}:0", "Clean and bind it", Me.Has(Ware.Herb) > 0) }));
        if (_realm.HasDesk(Me))
        {
            bool sheet = Me.Has(Ware.Cloth) > 0; var writes = new List<Knob> { new($"scribe:{id}", "Write for them", sheet) };
            if (_realm.KinAway(id) is { } kin) writes.Add(new($"letter:{id}", $"Write their letter to {kin.Name}", sheet));
            if (_realm.HasBooks(id)) writes.Add(new($"books:{id}", "Write up their books", sheet));
            if (_realm.WantsDeed(id)) writes.Add(new($"deed:{id}", "Draw up a deed to their house", sheet));
            if (p.Family >= 0 && _realm.Places[_realm.Families[p.Family].Place] is var town && town.Leader == id && !_realm.ClerkOf(Me, town)) writes.Add(new($"clerk:{id}", "Ask to be their clerk", true));
            if (_realm.OwesWrit(Me, id)) writes.Add(new($"writ:{id}", "Serve the head's writ for unpaid tax", sheet));
            lines.Insert(0, new("You are a scribe. Each takes a sheet of cloth.", writes.ToArray()));
        }
        if (_realm.LetterFor(Me, id) is { } letter) lines.Insert(0, new($"You carry a letter for them, with {letter.Fee:N0} for the carrier.", new Knob($"deliver:{id}", "Hand over the letter", true)));
        if (_realm.TableOf(Me) != null)
        {
            var rites = new List<Knob> { new($"bless:{id}", "Bless them", true) };
            if (_realm.Betrothed(id) is { } dear) rites.Add(new($"marry:{id}", $"Marry them to {dear.Name}", true));
            if (_realm.Unburied(p.Family) is { } dead) rites.Add(new($"burial:{id}", $"Bury {dead.Name}", true));
            lines.Insert(0, new("You are a priest.", rites.ToArray()));
        }
        AskInRow(lines, id); PlaceRow(lines, id); RoadRows(lines, id); HireRows(lines, id);
        if (!shuns && _realm.IsMasterCraftsperson(id))
        {
            bool bound = Me.ApprenticedToPlusOne == p.Family + 1 && Me.ApprenticeCraft == p.Calling;
            if (bound) lines.Add(new($"You are apprenticed to {p.Name} in a {Callings.NameOf(p.Calling)}'s work ({Me.ApprenticeDays} {(Me.ApprenticeDays == 1 ? "day" : "days")} served).", new Knob($"serveapprentice:{id}", "Put in a day's apprentice service", Me.ApprenticeServedDay != _realm.Day + 1 && Me.DayLeft(_realm.Day) >= Realm.ApprenticeWork - 1e-4)));
            else lines.Add(new($"{p.Name} is {Mastery.InWords(p.SkillAt(p.Calling))} at a {Callings.NameOf(p.Calling)}'s work, and could take an apprentice.", new Knob($"apprentice:{id}", $"Ask to apprentice in {Callings.NameOf(p.Calling)}'s work", true)));
        }
        if (_realm.PersonOf(Me) is { Spouse: < 0 } mine && mine.Years(_realm.Day) >= World.OfAge && p.Spouse < 0 && p.Woman != mine.Woman && p.Years(_realm.Day) >= World.OfAge) lines.Add(new(_realm.WhyNotWed(Me, id) is { } why ? Faint(why) : "You are close enough to ask.", new Knob($"wed:{id}", "Ask them to marry you", _realm.WhyNotWed(Me, id) == null)));
        if (_realm.ChildOf(Me, p)) lines.Add(new(p.RaisedBy > 0 && _realm.Day - p.RaisedOn < Realm.RaisedFor ? $"You have taken them in. In {Realm.RaisedFor - (_realm.Day - p.RaisedOn)} days they count as your own." : p.Years(_realm.Day) < Realm.LivesOnFrom ? $"Your child. From {Realm.LivesOnFrom} on you could live on as them." : _realm.LivesOnAs(Me) == p ? "Your child. If you died, you would live on as them." : "Your child.", new Knob($"heir:{id}", "Name them to live on as", Me.Chosen != id + 1)));
        else if (_realm.WhyNotAdopt(Me, p) is var no && no == null) lines.Add(new("They have no mother or father living.", new Knob($"adopt:{id}", "Take them in as your own", true)));
        if (_realm.CanAskToFollow(Me, id)) lines.Add(new(Faint(_realm.RuleOf(f.Place) ?? $"Nobody leads {_realm.Places[f.Place].Name}. Whoever more than half of its households follow would."), new Knob($"follow:{id}", "Ask them to follow you", true)));
        Rights(lines, id);
        if (_realm.CanOrder(Me, id) && _realm.LedBy(Me) is { } mine_)
        {
            foreach (var r in Enum.GetValues<Right>()) if (Realm.HasGround(mine_, r)) lines.Add(new(Realm.RightPrice(mine_, r), new Knob($"right:{id}:{(int)r}:-50", "Less", mine_.AsksFor(r) > 0), new Knob($"right:{id}:{(int)r}:50", "More", mine_.AsksFor(r) < Realm.RightAtMost)));
            lines.Add(new(Realm.LeavePrice(mine_), new Knob($"leave:{id}:-50", "Less", mine_.BuildAsk > 0), new Knob($"leave:{id}:50", "More", mine_.BuildAsk < Realm.RightAtMost)));
            if (_realm.CanLetGo(Me, id)) lines.Add(new($"They guard {mine_.Name}, and answer to you while you lead it.", new Knob($"guardgo:{id}", "Let them go", true)));
            else if (_realm.GuardPay(Me, id) is { } wage) lines.Add(new($"They would guard {mine_.Name} for {wage:N0} a day out of its chest.", new Knob($"guardhire:{id}", "Take them on as a guard", mine_.Treasury >= wage * Realm.GuardDays)));
            lines.Add(new($"You {(mine_.Leader == Me.Soul ? "lead" : "keep")} {mine_.Name}{(mine_.Leader == Me.Soul ? "" : $" for {_realm.Souls[mine_.Leader].Name}, who is away")}. Tell them what each household is to pay: {Realm.InAHundred(mine_.HouseTax)} of what it has coming in now.", new Knob($"tax:{id}:0:-5", "Less", mine_.HouseTax > 0), new Knob($"tax:{id}:0:5", "More", mine_.HouseTax < 1)));
            lines.Add(new($"And of every sale: {(mine_.SaleTax < 0 ? $"what the place needs, {Realm.InAHundred(mine_.Dues)} just now" : $"{Realm.InAHundred(mine_.SaleTax)}")}.", new Knob($"tax:{id}:1:-5", "Less", mine_.SaleTax != 0), new Knob($"tax:{id}:1:5", "More", mine_.SaleTax < 1), new Knob("standdown", "Lead them no more", mine_.Leader == Me.Soul)));
            HallRows(lines, mine_, id);
        }
        StewardRow(lines, id);
        if (_realm.TollAsked(Me, id) is { } toll && _realm.PassFor(Me, f.Place) == null) lines.Add(new(Faint("This place is wary of strangers just now. Its guards ask a toll of whoever is not of the place."), new Knob($"pass:{id}", $"Pay the toll of {toll:N0} for a pass", Me.Coins >= toll)));
        if (_realm.PermitAsked(Me, id) is { } permit) lines.Add(new(Faint("No stranger keeps a stall here without a permit just now."), new Knob($"permit:{id}", $"Pay {permit:N0} for a permit to trade", Me.Coins >= permit)));
        if (_realm.WorksFor(id) is { } office) lines.Insert(0, new(office));
        if (!shuns && Grown(id)) MoneyRows(lines, p.Family);
        if (p.Calling == Job.Guard) foreach (var owed in Me.Papers.Where(q => q.Owes > 0 && q.DueOn <= _realm.Day && _realm.Families[q.Owes - 1].Place == f.Place)) lines.Add(new(_realm.Reads(Me, owed), new Knob($"judge:{owed.Id}:{id}", "Ask the guard to have it paid", true)));
        if (p.Calling == Job.Guard && _realm.CouldLookInto(Me, f.Place)) lines.Add(new(Faint("Something was done here that nobody saw and nobody has answered for."), new Knob($"lookinto:{id}", "Go over the ground yourself", true)));
        if (_realm.BribeAsked(Me, id) is { } asks) lines.Add(new(Faint("They are a guard, and this place has something on you. Some guards can be bought; some remember who tried."), new Knob($"bribe:{id}", $"Offer them {asks:N0} to forget it", Me.Coins >= asks)));
        if (p.Years(_realm.Day) >= 16) lines.Add(new(Faint("With a spare set of clothes you could make yourself look like them."), new Knob($"dresslike:{id}", "Dress as them", Me.Has(Ware.Clothes) > 0 && Me.PassesFor != id + 1)));
        lines.Add(new(Faint("Against the law, if anybody sees and tells:"), new Knob($"rob:{id}", "Demand their purse", InHand != Arm.None && p.Years(_realm.Day) >= 16))); lines.Add(new(Faint(string.Join("\n", facts))));
        SpeaksWith(f, id, lines);
        return new(name, shuns ? Faint(line) + "\nThey want nothing to do with you." : Faint(line) + (Grown(id) ? "" : "\nThey are a child, and do not barter. Speak to somebody grown of their household."), lines.ToArray(), shuns || !Grown(id) || !_realm.TakesFrom(Me, id) ? null : Box.With(_realm, Me, p.Family, _swap, At));
    }

    /// <summary>What anybody in a village tells of when asked. What a household wants done is told of with the way to its door, and agreed there with them; what the village itself wants can be taken on here.</summary>
    Sheet? Jobs()
    {
        if (_realm.PlaceAt(At) is not { } s || !Tells) return null;
        var lines = new List<Line>();
        if (Alarm() is { } alarm) lines.Add(alarm);
        else if (_realm.Threats(s.Id).Count > 0) lines.Add(new(_realm.Threats(s.Id).Any(x => !_realm.Clans[x.Clan].Folk) ? "People talk of trolls near by." : "People talk of robbers on the roads.", new Knob("muster", "Hear what they say", true)));
        foreach (var (j, door, no) in _realm.Hearsay(Me, s.Id))
            lines.Add(new($"{j.Text} {(j.Measure > 0 ? Realm.Wage(j) : Coin(j.Pay) + " coins")}, within {j.Days} days.{(no != null ? " " + Faint(no) : "")}", new Knob($"seek:{j.Client}", Within(j.Client) ? "Agree it with them" : $"Show me {(Realm.Roofed(_realm.Families[j.Client]) ? "their door" : "where they live")} ({Map.Distance(door, At):0} m)", true)));
        if (_realm.FineOn(Me, s.Id) > 0) lines.Add(Owes(s));
        WrongRows(lines);
        Askings(lines, s);
        lines.Add(new("", new Knob("beds", "Ask who has a bed for the night", true)));
        // With nothing of its own wanted, the village has no box to put anything in.
        var own = Village(Talk.Work);
        return new($"What is wanted in {s.Name}", "What people here say their neighbours need and can pay for. Go to whoever wants it and agree it with them. What the village itself wants done can be taken on here.", lines.ToArray(), own is { Pledges.Length: 0 } ? null : own);
    }
    /// <summary>What everybody speaks of first while trolls are coming for their village, whatever else they were asked.</summary>
    Line? Alarm() => Tells && _realm.PlaceAt(At) is { } s && _realm.RaidOn(s.Id) is { } on ? new($"[color=#e0744a]Trolls are coming for {s.Name} {Realm.ByWhen(on.Hour)}.[/color]", new Knob("muster", "Hear what people mean to do", true)) : null;
    static Line Owes(Settlement s) => new($"[color=#d08770]{s.Name} holds something against you.[/color] Paid of your own accord, no guard need fetch you for it.", new Knob("debts", "Hear what it is", true));
    /// <summary>A job by what it is, not by where it stands in the list, which moves when somebody else takes one.</summary>
    static string Name(RealmJob j) => $"{(int)j.Kind}:{j.Place}:{j.Client}:{(int)j.What}:{j.Target}:{j.Count}:{j.Pay}";

    Sheet? Beds()
    {
        if (_realm.PlaceAt(At) is not { } s || !Tells) return null; var had = Me.Bed >= 0 ? new[] { new Line($"You have a bed with the {_realm.NameOf(_realm.Families[Me.Bed])} family, for {Me.BedCosts} a night.", new Knob("leavebed", "Leave it", true)) } : Array.Empty<Line>();
        return new($"A bed in {s.Name}", $"Paid each night, until you leave it. Wounds mend faster in a bed, and the frost stays out. A bed at an inn is asked of the innkeeper at their work. Without one, a fire of {Realm.FireLogs} logs keeps you from freezing in winter.", had, Village(Talk.Beds));
    }

    /// <summary>What there is to go unknown with, and how far they are known already.</summary>
    string Sought()
    {
        var (named, told) = _realm.SoughtIn(Me); string sought = named > 0 ? $" Guards have your name in {(named == 1 ? "one place" : $"{named} places")}." : ""; if (told > 0) sought += $" In {(told == 1 ? "one place" : $"{told} places")} they were told of somebody dressed as you are.";
        if (_realm.Underhand(Me) is { } trade) sought += $"\nBy what you have done you are {trade}. Nobody knows it but you.";
        if (_realm.PlaceAt(At) is { } ruled && _realm.RulesFor(Me, ruled.Id) is { Count: > 0 } rules) sought += $"\n[color=#c9a227]{ruled.Name} is wary of strangers just now: {string.Join("; ", rules)}.[/color]";
        if (Me.Hooded && _realm.PlaceAt(At) is { } near && _realm.WaryIn(Me, near) is { Wont: > 0 } w) sought += $"\n[color=#c9a227]With your face hidden {w.Wont} of the {w.Of} households of {near.Name} will not deal with you.[/color]";
        return sought.Trim();
    }
    Line Guise()
    {
        return new($"{(Me.Hooded ? "Your hood is up." : Me.HasHood ? "Your hood is down." : "You have no hood. One is cut from a length of cloth.")} Other clothes are a set that a tailor made.",
            Me.HasHood ? new Knob("hood", Me.Hooded ? "Put your hood down" : "Put your hood up", true) : new Knob("makehood", "Cut a hood", Me.Has(Ware.Cloth) > 0), new Knob("coat", "Put on other clothes", Me.Has(Ware.Clothes) > 0));
    }

    /// <summary>They have died for good: what the page says of it, and who they are now.</summary>
    public void Dead() => Open("died");
    Sheet DeathPage()
    {
        var lines = new List<Line> { new(_realm.WhoIs(Me) ?? "You are nobody's kin here.", new Knob("close", "Go on", true)) };
        if (Me.CanChooseRebirth)
        {
            var knobs = new List<Knob> { new("rebornchild", "Begin as a child of a village household", true) };
            for (int i = 0; i < _realm.Settlers.Count; i++)
            {
                var f = _realm.Settlers[i];
                if (f != Me && _realm.KinOf(f) is { Gone: false } kin && _realm.Places[kin.Place].Living && Realm.Roofed(kin))
                    knobs.Add(new($"rebornkin:{i}", $"Join {_realm.PersonOf(f)?.Name ?? "friend"}'s household", true));
            }
            lines.Add(new("With no child of your own to carry on, choose where to begin again:", knobs.ToArray()));
        }
        return new("You have died", Me.DeathWord, lines.ToArray());
    }

    /// <summary>What is about the things they carry, reached from the bag page.</summary>
    Sheet CarriedPage()
    {
        var lines = new List<Line>(); var arms = Combat.Weapons.Where(w => w.Arm != Arm.None && Me.Owns(w.Arm)).ToList();
        if (arms.Count > 0) lines.Add(new("Each weapon is a thing with its own maker and wear.", arms.Select(w => new Knob("look:" + w.Arm, "Look over the " + w.Name, true)).ToArray()));
        if (Me.Armour != Armour.None) lines.Add(new("Armour is worn until you take it off.", new Knob("doff", "Take it off", true)));
        if (Me.Keys.Count > 0) lines.Add(new($"You carry {(Me.Keys.Count == 1 ? "a key" : $"{Me.Keys.Count} keys")}: to {string.Join(", to ", Me.Keys.Select(k => _realm.KeyTo(Me, k)))}. A lock opens to whoever holds its key. Whoever robs you asleep or dead has them."));
        lines.Add(Guise());
        lines.Add(new(Me.PassesFor > 0 && Me.PassesFor <= _realm.Souls.Count ? $"You are dressed as {_realm.Souls[Me.PassesFor - 1].Name}, and are taken for them while your hands are empty. Their own household is not fooled." : Me.DressedAs != Job.None ? $"You are dressed as a {Me.DressedAs.ToString().ToLowerInvariant()}, and are taken for one while your hands are empty." : "A set of clothes can be made over to pass as a kind of person.", Realm.Guises.Select(k => new Knob($"dressas:{(int)k}", $"As a {k.ToString().ToLowerInvariant()}", Me.Has(Ware.Clothes) > 0 && Me.DressedAs != k)).ToArray()));
        PaperRows(lines);
        WritComposerRows(lines);
        var knownCrafts = Enum.GetValues<Job>().Where(j => j != Job.None && Mastery.Level(Me.CraftSkill(j)) >= Realm.ManualLevel).OrderByDescending(j => Me.CraftSkill(j)).ToList();
        if (knownCrafts.Count > 0)
        {
            bool hasSheet = (Me.Has(Ware.Hide) > 0 || Me.Has(Ware.Cloth) > 0) && Me.Papers.Count < Realm.PapersAtMost;
            lines.Add(new("Set down a trade manual on a hide or length of cloth for a craft you know well:", knownCrafts.Select(j => new Knob($"penmanual:{(int)j}", $"Pen {Callings.NameOf(j)} manual", hasSheet)).ToArray()));
        }
        var inspectable = new[] { Ware.Log, Ware.Plank, Ware.Stone, Ware.Ore, Ware.Iron, Ware.Clay, Ware.Hide, Ware.Leather, Ware.Wool, Ware.Cloth, Ware.Grain }.Where(w => Me.Has(w) > 0).ToList();
        if (inspectable.Count > 0)
            lines.Add(new("Raw and dressed stock carries its own grain, temper and provenance:", inspectable.Select(w => new Knob($"inspectstock:{(int)w}", $"Inspect {Realm.Named(w)}", true)).ToArray()));
        if (Me.Has(Ware.Herb) >= Realm.PoisonHerbs) lines.Add(new(Faint("Herbs steeped strong make a dose of poison."), new Knob("brewpoison", "Steep a dose", true)));
        return new("On you", $"{Me.Coins:N0} coins on you.", lines.ToArray());
    }

    /// <summary>What can be made, lit, mended and locked where they stand, reached from the building panel.</summary>
    Sheet? TentPage() { if (_realm.TentOfTheirOwn(Me) is not { } tent || Map.Distance(tent.At, At) >= Realm.StrikesWithin) return null; var lines = new List<Line>(); TentRows(lines); return new("Your tent", "", lines.ToArray()); }

    Sheet HerePage()
    {
        var lines = new List<Line>(); bool byTent = _realm.TentOfTheirOwn(Me) is { } pitched && Map.Distance(pitched.At, At) < Realm.StrikesWithin; 
        bool door = _realm.DoorOf(Me, At) != null; if (!door) WearRows(lines, true); StoneRows(lines); StandingStoneRows(lines); ExcavationRows(lines); FaithRows(lines); ArsonRows(lines); CheerRows(lines); FireRows(lines); if (!byTent) TentRows(lines);
        if (Nearest() is Own.Bed or Own.Bar) { HomeRows(lines); ChestRows(lines); } else { ChestRows(lines); HomeRows(lines); }
        if (!door) WearRows(lines, false);
        return new("Here", "What can be made, lit and built where you stand.", lines.ToArray());
    }

    Sheet MyPage()
    {
        var pack = Enum.GetValues<Ware>().Where(w => Me.Has(w) > 0).Select(w => $"{Realm.Counted(Me.Has(w), w)}").ToList(); var lines = new List<Line>();
        if (_realm.WhoIs(Me) is { } who) lines.Add(new(who)); if (_realm.StewardInWords(Me.Soul) is { } keeps) lines.Add(new(keeps + ".", new Knob($"nosteward:{Me.Soul}", "Give it up", true)));
        if (Me.Health < 100) lines.Add(new($"You are hurt, {Me.Health} of 100. It mends by itself if you eat, slowly, and faster with herbs on it.", new Knob("bind", "Bind it with a bundle of herbs", Me.Has(Ware.Herb) > 0)));
        if (_realm.PersonOf(Me) is { } self && self.Years(_realm.Day) >= World.OfAge) lines.Add(new(Faint(_realm.LivesOnAs(Me) is { } child ? $"If you died, you would live on as {child.Name}, who is {child.Years(_realm.Day)}." : self.Spouse >= 0 ? $"You are married to {_realm.Souls[self.Spouse].Name}. You have no child of eight or more to live on as." : "You have no child to live on as. Marry, or take in a child who has no parents and raise them for two years. Without one you would begin again with nothing.")));
        if (_realm.PersonOf(Me) is { } aged && aged.Years(_realm.Day) >= Realm.OldFrom) lines.Add(new(Faint($"You are {aged.Years(_realm.Day)}. Few here live much past sixty-five: settle what you mean to leave, and to whom.")));
        if (_realm.WillOf(Me) is { } will) lines.Add(new($"The will that would be honoured names {_realm.PersonOf(_realm.Settlers[will.Wills])?.Name ?? "another who plays"}." + (Me.Papers.Contains(will) ? "" : " You do not carry it yourself."), new Knob("nowill", "Tear up the will you carry", Me.Papers.Any(p => p.Wills >= 0))));
        if (Me.NearDeaths + Me.Finished > 0) lines.Add(new(Faint($"Death is not for good yet. It would have had you {Me.NearDeaths + Me.Finished} {(Me.NearDeaths + Me.Finished == 1 ? "time" : "times")} by now.")));
        if (_realm.BodyInWords(Me) is { } body) lines.Add(new(body, new Knob("bind", "Bind it with herbs", (_realm.WoundLeft(Me) > 0 || Me.Poisoned && Me.PoisonedNights > 0) && Me.Has(Ware.Herb) > 0)));
        if (Sought() is { Length: > 0 } wanted) lines.Add(new(wanted));
        WrongRows(lines);
        if (ShutIn()) lines.Add(new("[color=#d08770]You are shut in: there is no way out of here on foot.[/color] With some scraping you could get over the wall.", new Knob("climbout", "Climb out", true)));
        for (int n = 0; n < _realm.Tasks.Count; n++)
            if (_realm.Tasks[n] is { State: JobState.Open } t && t.Who == Me) lines.Add(new($"{t.Job.Text}\n{t.Did} of {t.Job.Count} done  ·  {Coin(t.Held)} coins  ·  {Math.Max(0, t.Due - _realm.Day)} days left", new Knob("head:" + Name(t.Job), "Point the way", _heading != t), new Knob("drop:" + Name(t.Job), "Give it up", true)));
        if (Me.Bed >= 0) lines.Add(new($"You sleep with the {_realm.NameOf(_realm.Families[Me.Bed])} family of {_realm.Places[_realm.Families[Me.Bed].Place].Name}, for {Me.BedCosts} coins a night.", new Knob("leavebed", "Leave it", true)));
        lines.Add(new(_realm.HoldingOf(Me) is { } hold ? $"You hold {(hold.Strips.Count == 1 ? "one strip" : $"{hold.Strips.Count} strips")} of land by {_realm.Places[hold.Place].Name}, with {hold.Beasts} beasts and {hold.Oxen} oxen." : "You have no land and no beasts.", new Knob("land", "Land and beasts", true)));
        lines.Add(new(_realm.Benches.Count(b => b.Keeper == Me) is > 0 and var shops ? $"You have {(shops == 1 ? "a workshop" : $"{shops} workshops")}." : "You have no workshop.", new Knob("shop", "Your workshop", true)));
        if (_realm.PlaceAt(At) is { } here && _realm.CanPlot(Me, here, At))
            lines.Add(new($"{here.Name} has a market. A stall there takes {Realm.StallPlanks} planks to put up. The ground costs {Realm.RentAt(here)} coins a day, and somebody to mind it about {_realm.ClerkAsks(here)}.", new Knob("plot", $"Buy a stall plot, {Realm.PlotPrice(here):N0}", _realm.FineOn(Me, here.Id) == 0 && Me.Coins >= Realm.PlotPrice(here))));
        foreach (var b in _realm.Booths.Where(b => b.Stands && b.Keeper == Me)) lines.Add(new($"Your stall in {_realm.Places[b.Place].Name}: {b.Till:N0} coins in the till, {b.TookToday:N0} taken yesterday{(!b.Manned ? ", nobody minding it" : "")}.", new Knob("stall", "See to it", OwnStall() == b)));
        return new("You", $"{Me.Coins:N0} coins. In your pack: {(pack.Count == 0 ? "nothing" : string.Join(", ", pack))}.", lines.ToArray());
    }

    Sheet? Stall()
    {
        if (OwnStall() is not { } b) return null; var s = _realm.Places[b.Place]; var lines = new List<Line>(); long spare = b.Till - _realm.StallCosts(s) * 3;
        lines.Add(new("", new Knob("hands", "Ask who would mind it", b.Clerk < 0), new Knob("till:100", "Put in 100", Me.Coins >= 100), new Knob($"till:{-Math.Max(2, spare)}", spare < 2 ? "Take the takings" : $"Take {spare:N0}, leaving three days' pay", spare >= 2), new Knob("till:-1", "Empty the till", b.Till > 0), new Knob("shut", "Give up the stall", true), new Knob("wares", "Open the goods", true)));
        if (!b.Grocer) lines.Add(new($"With shelves and barrels this would be a grocer's shop. They take {Realm.ShopPlanks} planks.", new Knob("grocer", "Fit it out", Me.Has(Ware.Plank) >= Realm.ShopPlanks)));
        foreach (var w in Enum.GetValues<Ware>())
        {
            if (Callings.Service(w) || b.Has(w) == 0 && Me.Has(w) == 0) continue; int k = (int)w, ask = b.Ask(w), step = Math.Max(1, ask / 10), goes = _realm.GoesFor(s.Market, w), some = _realm.ToSpare(Me, w); double aDay = Realm.WouldGo(s.Market, w);
            lines.Add(new($"{Large(Realm.Named(w))}  ·  {b.Has(w)} on the stall{(ask > 0 ? $" at {Coin(ask)}" : "")}, {Me.Has(w)} in your pack. {(aDay < 0.2 ? "Hardly anybody here buys them." : $"For {goes} about {Math.Max(1, aDay):0} a day would go.")}",
                some > 0 && some < Me.Has(w) ? new Knob($"shelve:{k}:{some}", $"Put out {some}, keep {Me.Has(w) - some}", true) : new Knob($"shelve:{k}:{Me.Has(w)}", "Put out all", Me.Has(w) > 0), new Knob($"back:{k}", "Take back", b.Has(w) > 0),
                new Knob($"ask:{k}:{goes}", $"Ask {goes}", ask != goes), new Knob($"ask:{k}:{Math.Max(1, ask - step)}", "Cheaper", ask > 1), new Knob($"ask:{k}:{ask + step}", "Dearer", ask > 0)));
        }
        if (b.Clerk >= 0 && Enum.GetValues<Ware>().Where(w => b.Has(w) > 0).Take(6).ToList() is { } out_) lines.Add(new("A slip in your hand tells your clerk to give its bearer goods off the stall. It is a paper: whoever holds it collects.", out_.Select(w => new Knob($"slip:{(int)w}:{Math.Min(5, b.Has(w))}", $"A slip for {Math.Min(5, b.Has(w))} {Realm.Named(w)}", Me.Has(Ware.Cloth) > 0)).Append(new Knob($"slip:{Realm.CoinSlip}:50", "A slip for 50 coins from the till", Me.Has(Ware.Cloth) > 0)).ToArray()));
        // What the stall buys: what is already dealt in, and what the market here sells most of.
        foreach (var w in Enum.GetValues<Ware>().Where(w => !Callings.Service(w) && (b.Wanted(w) > 0 || b.Has(w) > 0)).Concat(Enum.GetValues<Ware>().Where(w => !Callings.Service(w)).OrderByDescending(w => s.Market.Sold[(int)w] * s.Market.Price[(int)w]).Take(8)).Distinct())
        {
            int k = (int)w, upTo = b.Wanted(w), bid = b.Bid(w), usual = Math.Max(1, (int)(s.Market.Price[k] * 0.9)), step = Math.Max(1, bid / 10);
            lines.Add(upTo > 0 ? new($"Buys {Realm.Named(w)} until there are {upTo}, for up to {Coin(bid)} each", new Knob($"bid:{k}:{upTo + 10}:{bid}", "10 more", true), new Knob($"bid:{k}:{upTo}:{Math.Max(1, bid - step)}", "Give less", bid > 1), new Knob($"bid:{k}:{upTo}:{bid + step}", "Give more", true), new Knob($"bid:{k}:0:0", "Stop buying", true))
                : new($"{Large(Realm.Named(w))} could be bought in for about {usual}", new Knob($"bid:{k}:10:{usual}", "Buy up to 10", true)));
        }
        return new($"Your {(b.Grocer ? "grocer's shop" : "stall")} in {s.Name}", $"{b.Till:N0} coins in the till. {(b.Clerk >= 0 ? $"{_realm.Souls[b.Clerk].Name} minds it for {b.Wage} a day." : b.AtCounter ? "You are minding it." : $"Nobody minds it, so it is shut. A helper wants about {_realm.ClerkAsks(s)} a day out of the till.")}", lines.ToArray());
    }

    // ---- what they ask for ----

    /// <summary>A key they have pressed, or a button of the page. Anything else is met with a shrug.</summary>
    public void Do(string what, double now)
    {
        _turfOn = -9;
        switch (what)
        {
            case "close": if (_page == "died") Me.CanChooseRebirth = false; Open(""); return;
            case "alight": if (_busy == Busy.Ride) { _busy = Busy.None; _rides = -1; _word = "You get down from the wagon."; } else if (_busy == Busy.Drive) { _busy = Busy.None; DrivesOn(); } return;
            case "climbout": _word = ClimbOut() ? "You get over the wall and drop down on the far side." : "You cannot do that now."; Open(""); return;
            case "mine": if (_page == "mine") Open(""); else Open("mine"); return;
            case "land" or "shop" or "carried" or "writdesk" or "here" or "heap" or "wares" or "stall": if (_page == what) Open(""); else Open(what); return;
            case "horse": _word = Ride(!Me.Riding); return;
            case "use": if (_page == "" && HeldBy >= 0) Open("stopped:" + HeldBy); else if (_page == "spill") { TakeUp(); Open(""); } else if (_page != "") Open(""); else if (_busy == Busy.Drive) Open("coach"); else Use(now); return;
            case "knock": Knock(now); return;
            case "hunt": if (!Track()) Begin(Busy.Hunt, now, SeekSeconds); return;
            case "split": Split(now); return;
            case "raise": Raise(now); return;
            case "gather": Begin(Busy.Gather, now, SeekSeconds); return;
            case "torch": if (_busy != Busy.Lie && !Bound) _word = _realm.Torch(Me, InHand); return;
            case "lie":
                if (_busy == Busy.Lie) GetUp();
                else if (_busy == Busy.None && !Me.Riding && !Bound) LiesDown(ToRest(Realm.BedWithin, Rests.Bed) is { } bed && MayLie(bed) ? bed : null, now);
                return;
        }
        if (FieldDo(what) || BagDo(what) || TreeDo(what, now) || SwapDo(what) || AimDo(what)) return;
        if (!_offered.Contains(what)) { _word = "That has changed."; return; }
        // Only what this server wrote on this player's page comes this far, so it can be taken apart as it was put together. They may have walked on since.
        if (Write() == null) { _word = "You are too far away."; return; }
        if (FireDo(what, now)) return;
        if (RoadPressed(what, i => int.Parse(what.Split(':')[i]))) return;
        var w = what.Split(':'); int N(int i) => int.Parse(w[i]); var stall = OwnStall(); var here = _realm.PlaceAt(At);
        // Held out only once something came of it: a paper gone, come or looked at, coins paid, a dose made or used.
        var held = HeldFor(w[0]); (int Papers, long Coins, int Doses) had = (Me.Papers.Count, Me.Coins, Me.Doses); bool looked = w[0] == "compare" && Me.Papers.Any(p => p.Id == N(1));
        try { Press(); } finally { if (held != Palm.Nothing && (looked || had != (Me.Papers.Count, Me.Coins, Me.Doses))) Hold(held); }
        void Press() { switch (w[0])
        {
            case "askwant" or "askn" or "askpay" or "askm": Compose(w[0], N(1)); break;
            case "askpost": _word = _realm.Post(Me, At, _want, _wantN, _wages, _wagesN); Open("jobs"); break;
            case "supply": _word = _realm.Supply(Me, At, N(1)); break;
            case "collect": _word = _realm.Collect(Me, At, N(1)); break;
            case "asking" or "trade" or "jobs" or "beds" or "stall" or "land" or "shop" or "guild" or "muster" or "wanted" or "horses" or "oxen" or "benches" or "hands" or "crafts" or "strip" or "debts" or "evening" or "carried" or "writdesk": Open(what); break;
            case "rifle": Rifle(N(1), w[2] == "purse"); break;
            case "fleece": StripDown(N(1), w[2] == "purse"); break;
            case "tie": _word = Felled(N(1)) is { } bound ? _realm.Child(Me) ? "You are too young for that." : Binds(bound.Who) : "They are gone."; Open(""); break;
            case "finish": _word = Felled(N(1)) is { } felled ? _realm.Child(Me) ? "You are too young for that." : Finishes(felled.Who) : "They are gone."; Open(""); break;
            case "eatwith": _word = StandsBy(N(1)) && AtMeal(N(1)) ? _realm.EatWith(Me, N(1)) : "They have finished."; Open(""); break;
            case "buyright": _word = StandsBy(N(1)) ? _realm.BuyRight(Me, N(1), (Right)N(2)).Say : "They have gone."; Open(""); break;
            case "buyleave": _word = StandsBy(N(1)) ? _realm.BuyLeave(Me, N(1)).Say : "They have gone."; Open(""); break;
            case "leave": _word = StandsBy(N(1)) ? _realm.OrderLeave(Me, N(1), N(2)) : "They have gone."; break;
            case "noleave": _word = StandsBy(N(1)) ? _realm.Refuses(Me, N(1)) : "They have gone."; break;
            case "right": _word = StandsBy(N(1)) ? _realm.OrderRight(Me, N(1), (Right)N(2), N(3)) : "They have gone."; break;
            case "pass": _word = Person(N(1)) == null ? "They have gone." : _realm.BuyPass(Me, N(1)).Say; Open(""); break;
            case "follow": _word = Person(N(1)) == null ? "They have gone." : _realm.AskToFollow(Me, N(1)); break;
            case "standguard": _word = _realm.StandGuard(Me, _realm.Places[N(1)]); break;
            case "quitguard": _word = _realm.LeaveWatch(Me); break;
            case "guardhire": _word = Person(N(1)) == null ? "They have gone." : _realm.HireGuard(Me, N(1)); break;
            case "guardgo": _word = Person(N(1)) == null ? "They have gone." : _realm.LetGuardGo(Me, N(1)); break;
            case "takeup": TakeUp(); break;
            case "taxtake": Hold(_realm.PaysInCoin(At) ? Palm.Coins : Palm.Goods); _word = TaxChestHere() is { } keeps && keeps.Id == N(1) ? _realm.TakeFromChest(Me, keeps, N(2) / 100.0, Saw(), Now.Hour) : "You are not at it."; break;
            case "tax": _word = Person(N(1)) == null ? "They have gone." : _realm.OrderTax(Me, N(1), N(2) == 1, N(3)); break;
            case "hall": _word = !(Person(N(1)) != null && _realm.CanOrder(Me, N(1))) && (TaxChestHere() is not { } by || by != _realm.LedBy(Me)) ? "They have gone." : _realm.NameHall(Me, N(2)); break;
            case "steward": _word = StandsBy(N(1)) ? _realm.NameSteward(Me, N(1)) : "They have gone."; break;
            case "nosteward": _word = N(1) == Me.Soul || StandsBy(N(1)) ? _realm.EndSteward(Me, N(1)) : "They have gone."; break;
            case "standdown": _word = _realm.StandDown(Me); break;
            case "permit": _word = Person(N(1)) == null ? "They have gone." : _realm.BuyPermit(Me, N(1)).Say; Open(""); break;
            case "lookinto": _word = Person(N(1)) == null ? "They have gone." : _realm.LookInto(Me, _realm.Families[_realm.Souls[N(1)].Family].Place).Say; Open(""); break;
            case "forgepass": _word = _realm.ForgePass(Me, N(1)).Say; break;
            case "bribe": _word = Person(N(1)) == null ? "They have gone." : _realm.Bribe(Me, N(1)).Say; Open(""); break;
            case "dresslike": _word = Person(N(1)) == null ? "They have gone." : _realm.DressLike(Me, N(1)).Say; Open(""); break;
            case "wed": _word = _realm.Propose(Me, N(1)); Open(""); break;
            case "adopt": _word = Person(N(1)) == null ? "They have gone." : _realm.Adopt(Me, _realm.Souls[N(1)]); break;
            case "heir": _word = Person(N(1)) != null && _realm.Names(Me, _realm.Souls[N(1)]) ? "You have named them. If you die, you live on as them, once they are old enough." : "They have gone."; break;
            case "wedthem": if (Near.FirstOrDefault(n => n.Id == N(1)).Deals is { } dear) { _word = _realm.ProposeTo(Me, dear.Me); dear.Say(_realm.PersonOf(Me)?.Spouse >= 0 ? "You are married, and keep house together." : "Somebody has asked you to marry them."); } break;
            case "mendarmour": _word = _realm.MendArmour(Me, At); break;
            case "forgewill": _word = Me.Papers.FirstOrDefault(p => p.Id == N(1)) is { } from ? _realm.Wills(Me, Me, from).Say : "You have no such paper."; break;
            case "slip": _word = stall != null ? _realm.WriteSlip(Me, stall, N(1), N(2)).Say is { Length: > 0 } wrote ? wrote : "That cannot be written." : "You have no stall here."; break;
            case "compare": _word = Me.Papers.FirstOrDefault(p => p.Id == N(1)) is { } doubt && Me.Papers.FirstOrDefault(q => q != doubt && q.Hand == doubt.Hand) is { } beside ? _realm.Compare(Me, doubt, beside) : "There is nothing to lay beside it."; break;
            case "forgeslip": _word = Me.Papers.FirstOrDefault(p => p.Id == N(1)) is { Releases: >= 0, Count: > 0 } like && _realm.Honours(like) is { } theirs ? _realm.WriteSlip(Me, theirs, like.Releases, like.Count, like).Say : "You have no such slip."; break;
            case "redeem": _word = _realm.Redeem(Me, N(1), At).Say; break;
            case "pin": _word = _realm.Pin(Me, BoardHere(N(1)), N(2)) ? "You pin it up." : "It cannot be pinned up here."; break;
            case "unpin": _word = _realm.Unpin(Me, BoardHere(N(1)), N(2)) ? "You take it down." : "It cannot be taken down."; break;
            case "hauldrop": int dropped = _realm.DropHaul(Me, N(2)); _word = dropped > 0 ? $"You deliver {dropped}." : "Nothing to deliver."; break;
            case "haulcancel": _word = _realm.CancelHaul(Me, N(2)) ? "Order cancelled and escrow refunded." : "Cannot cancel that order."; break;
            case "tear": _word = _realm.TearUp(Me, N(1)) ? "You tear it up." : "You have no such paper."; break;
            case "copyhand": _copying = Me.Papers.Any(p => p.Id == N(1)) ? N(1) : 0; _word = _copying == 0 ? "You have no such paper." : "You study the hand. The next paper you write will be in it."; break;
            case "givepaper": if (Near.FirstOrDefault(n => n.Id == N(1)).Deals is { } taker && _realm.Beside(Me, taker.Me) && _realm.HandPaper(Me, taker.Me, N(2))) { _word = "You hand it over."; taker.Say("You are handed a paper. It is in your pack."); } else _word = "They cannot take it."; Open(""); break;
            case "dose": Slip(N(1)); Open(""); break;
            case "brewpoison": _word = _realm.BrewPoison(Me).Say; break;
            case "loose": _word = Frees(N(1)); Open(""); break;
            case "pick": Lift(N(1)); Open(""); break;
            case "doff": _word = _realm.Doff(Me, At); break;
            case "nowill": _word = _realm.Wills(Me, null).Say; break;
            case "will": if (Near.FirstOrDefault(n => n.Id == N(1)).Deals is { } heir) { bool named = _realm.HeirOf(Me) == heir.Me; if (!named && _copying != 0 && Me.Papers.All(p => p.Id != _copying)) { _copying = 0; _word = "You no longer have the paper you were copying from."; } else { var did = _realm.Wills(Me, named ? null : heir.Me, named || _copying == 0 ? null : Me.Papers.FirstOrDefault(p => p.Id == _copying)); _copying = 0; _word = did.Say; } } Open(""); break;
            case "help" or "nohelp":
                if (Near.FirstOrDefault(n => n.Id == N(1)).Deals is not { } mate) { _word = "They are too far away."; break; } var ours = Yards.Of(Who).Helpers;
                if (w[0] == "help" ? ours.Add(mate.Who) : ours.Remove(mate.Who)) { _word = w[0] == "help" ? "They may build with you now." : "They may not build with you any more."; mate.Say(w[0] == "help" ? "Somebody lets you build on their houses. B takes up the builder's hand." : "Somebody no longer lets you build on their houses."); Yards.Version++; } break;
            case "ownup" or "forgive": _word = Peace(w[0], N(1)); break;
            case "person": Open(what); break;
            case "forcedoor": ForceDoorway(N(1)); break;
            case "askin": AskIn(N(1)); break;
            // Whoever wants the work is dealt with at once if they are within reach. If not, the arrow leads to their door.
            case "seek":
                if (N(1) < 0 || N(1) >= _realm.Families.Count || _realm.Families[N(1)] is not { Gone: false } wants) { _word = "They have gone from here."; break; }
                if (Within(N(1))) { Open("trade:" + N(1)); break; }
                _toDoor = N(1); _toSoul = -1; _toLand = null; Open(""); _word = $"The arrow leads to {Abode(wants)}."; break;
            case "find":
                if (N(1) < 0 || N(1) >= _realm.Souls.Count || _realm.Souls[N(1)] is not { Alive: true, Clan: < 0 } sought || _frames.Where(N(1), Part, Now) is not { Indoors: false }) { _word = "They are not to be seen any more."; break; }
                _toSoul = N(1); _toDoor = -1; _toLand = null; Open(""); _word = $"The arrow leads to where {sought.Name} is now."; break;
            case "look": _word = Enum.TryParse<Arm>(w.Length > 1 ? w[1] : "", out var turned) ? _realm.LooksOver(Me, turned) : "You have no such thing."; break;
            case "physic": _word = StandsBy(N(1)) ? _realm.Physic(Me, N(1), N(2)) : "They have gone."; Bend(Does.Knead); break;
            case "scribe": _word = StandsBy(N(1)) ? _realm.WriteFor(Me, N(1), false) : "They have gone."; Bend(Does.Knead); break;
            case "books": _word = StandsBy(N(1)) ? _realm.WriteFor(Me, N(1), true) : "They have gone."; Bend(Does.Knead); break;
            case "letter": _word = StandsBy(N(1)) ? _realm.WriteLetter(Me, N(1)) : "They have gone."; Bend(Does.Knead); break;
            case "deed": _word = StandsBy(N(1)) ? _realm.WriteDeed(Me, N(1)) : "They have gone."; Bend(Does.Knead); break;
            case "clerk": _word = StandsBy(N(1)) ? _realm.AskClerk(Me, N(1)) : "They have gone."; break;
            case "stonevision": { var vis = _realm.SeekVision(Me, At); _word = vis.Say; if (vis.Done) Bend(Does.Knead); } break;
            case "stonepry": { var pried = _realm.PryStandingStone(Me, At); _word = pried.Say; if (pried.Done) Bend(Does.Knead); } break;
            case "stoneraise": { var raised = _realm.RaiseRitualStone(Me, At); _word = raised.Say; if (raised.Done) Bend(Does.Knead); } break;
            case "inspectstock": _word = _realm.InspectBatch(Me, (Ware)N(1)); Bend(Does.Knead); break;
            case "excdig": { var dug = _realm.DigExcavation(Me, At); _word = dug.Say; if (dug.Done) Bend(Does.Mine); } break;
            case "excshore": { var shored = _realm.ShoreExcavation(Me, At); _word = shored.Say; if (shored.Done) Bend(Does.Hammer); } break;
            case "excbail": { var bailed = _realm.BailExcavation(Me, At); _word = bailed.Say; if (bailed.Done) Bend(Does.Knead); } break;
            case "excvent": { var vented = _realm.VentExcavation(Me, At); _word = vented.Say; if (vented.Done) Bend(Does.Knead); } break;
            case "excclear": { var cleared = _realm.ClearCollapse(Me, At); _word = cleared.Say; if (cleared.Done) Bend(Does.Mine); } break;
            case "excprospect": { _word = _realm.ProspectGround(Me, At); Bend(Does.Knead); } break;
            case "exctunnel": { var tun = _realm.DriveTunnel(Me, At); _word = tun.Say; if (tun.Done) Bend(Does.Mine); } break;
            case "excenter": { var tr = _realm.TraverseTunnel(Me, At); _word = tr.Say; if (tr.Done) { Mounts = tr.To; MountsFacing = Facing; Open(""); } } break;
            case "excsap": { var sap = _realm.SapTunnel(Me, At, Saw()); _word = sap.Say; if (sap.Done) Bend(Does.Mine); } break;
            case "rebornchild": { var rc = _realm.RebornAsVillageChild(Me); _word = rc.Say; if (rc.Done) Open(""); } break;
            case "rebornkin": { int fi = N(1); if (fi >= 0 && fi < _realm.Settlers.Count) { var rk = _realm.RebornIntoFriendsKin(Me, _realm.Settlers[fi]); _word = rk.Say; if (rk.Done) Open(""); } } break;
            case "penmanual": { var penned = _realm.PenManual(Me, (Job)N(1)); _word = penned.Say; if (penned.Done) { Hold(Palm.Paper); Bend(Does.Knead); } } break;
            case "study": { var studied = _realm.StudyManual(Me, N(1)); _word = studied.Say; if (studied.Done) { Hold(Palm.Paper); Bend(Does.Knead); } } break;
            case "apprentice": _word = StandsBy(N(1)) ? _realm.AskApprentice(Me, N(1)).Say : "They have gone."; break;
            case "serveapprentice":
                if (!StandsBy(N(1))) { _word = "They have gone."; break; }
                var served = _realm.ServeApprentice(Me, N(1)); _word = served.Say;
                if (served.Done) Bend(Folk.AtBench(Me.ApprenticeCraft) is Does.Hammer ? Does.Hammer : Does.Knead);
                break;
            case "writ": _word = StandsBy(N(1)) ? _realm.ServeWrit(Me, N(1)) : "They have gone."; Bend(Does.Serve); break;
            case "deliver": _word = StandsBy(N(1)) ? _realm.GiveLetter(Me, N(1)) : "They have gone."; Bend(Does.Serve); break;
            case "bless": _word = StandsBy(N(1)) ? _realm.Bless(Me, N(1)) : "They have gone."; Bend(Does.Serve); break;
            case "marry": if (StandsBy(N(1))) { var other = _realm.Betrothed(N(1)); _word = _realm.Marry(Me, N(1)); if (other != null) { ToChapel(new() { N(1), other.Id }, At, "Goes to be married"); Bend(Does.Serve, 4000); } } break;
            case "burial": if (StandsBy(N(1))) { var (said, mourners) = _realm.Burial(Me, _realm.Souls[N(1)].Family); _word = said; ToChapel(mourners, At, "Goes to the burial"); Bend(Does.Serve, 4000); } break;
            case "dress": if (Near.FirstOrDefault(n => n.Id == N(1)).Deals is { } patient && _realm.Beside(Me, patient.Me)) { _word = _realm.Dress(Me, patient.Me); Bend(Does.Knead); } break;
            case "bind": _word = _realm.Bind(Me) ? "You bind the wound with herbs." : "You need a bundle of herbs."; break;
            case "wolfpay": _word = WolfPay(); break;
            case "hood": _word = _realm.Hood(Me, !Me.Hooded).Say; break;
            case "makehood": _word = _realm.MakeHood(Me).Say; break;
            case "dressas": _word = _realm.Child(Me) ? "You are too young to pass for one." : _realm.DressAs(Me, (Job)N(1)).Say; break;
            case "coat": _word = _realm.ChangeClothes(Me).Say; break;
            case "rob": _word = _realm.Child(Me) ? "You are too young to threaten anybody." : InHand == Arm.None ? "You have nothing in hand to threaten them with." : Demand(N(1)); Open(""); break;
            case "steal": { var deed = _frames.StealFrom(Me, N(1), 5, At, Part, Now, Watched.Count > 0 ? Stir.Loud : Stirs, Low); if (deed is { Done: true, Seen: 0 }) _realm.Did(Me, "stole"); _word = Said(deed); break; }      // called out already: the place is roused
            case "head": _heading = Mine().FirstOrDefault(t => "head:" + Name(t.Job) == what) ?? _heading; break;
            case "drop": if (Mine().FirstOrDefault(t => "drop:" + Name(t.Job) == what) is { } off) _realm.GiveUp(off); break;
            case "leavebed": _realm.LeaveBed(Me); _word = "You give up the bed."; break;
            case "plot":
                if (here == null || Now.Counters.Any(c => c.Family >= 0 && Map.Distance(c.At, At) < RealmFrames.StallApart)) _word = "There is no room for a stall here.";
                else if (_realm.BuyPlot(Me, here, At, Facing) is { } refusedPlot) _word = refusedPlot;
                else Open("");
                break;
            case "grocer": if (stall != null && _realm.FitGrocer(stall)) _word = "Your shelves and barrels are in. You are a grocer."; break;
            case "till": if (stall != null) _realm.MoveCoins(stall, N(1) == -1 ? -stall.Till : N(1)); break;
            case "shelve": if (stall != null) { if (_realm.WhyMonopolyBars(Me, stall.Place, (Ware)N(1)) is { } barred) _word = barred; else if (_realm.Shelve(stall, (Ware)N(1), N(2)) == 0) _word = "The stall will not hold any more."; } break;
            case "back": if (stall != null) _realm.Unshelve(stall, (Ware)N(1), stall.Has((Ware)N(1))); break;
            case "ask": if (stall != null) _realm.SetAsk(stall, (Ware)N(1), N(2)); break;
            case "bid": if (stall != null) _realm.SetBid(stall, (Ware)N(1), N(2), N(3)); break;
            case "shut": if (stall != null) { _realm.CloseBooth(stall); Open(""); } break;
            case "mark": _word = MarkDo(w) ?? _word; break;
            default:
                var pieceBefore = Me.Piece;
                _word = MoneyDo(w[0], N, At) ?? WagonDo(w[0], N) ?? LandDo(w[0], N, At) ?? ShopDo(w[0], N, At) ?? GuildDo(w[0], N) ?? MusterDo(w[0], N, At) ?? StoneDo(w[0], N, At) ?? ChestDo(w[0], N, At) ?? HomeDo(w[0], N, At) ?? CoachDo(w[0], N) ?? BarDo(w[0], N, At) ?? DoorDo(w[0], N, At) ?? LawDo(w[0], At) ?? FaithTrialDo(w[0], N, At) ?? WritDo(w[0], N, At) ?? _word;
                if (w[0] == "hwdone" && pieceBefore is { Of.Makes: not Arm.None } finished && Me.Piece == null)
                    _realm.StampCraftedProvenance(Me, finished.Of.Makes, finished.Of.Takes.Length > 0 ? finished.Of.Takes[0].W : null);
                break;
        } }
    }

    static string Said(Deed d) => d.Done && d.Coins > 0 ? $"You have {d.Coins:N0} coins of theirs. {d.Say}" : d.Done && d.Goods > 0 ? $"You have {d.Goods} of what was theirs. {d.Say}" : d.Say;
    /// <summary>Those of the land who can see or hear what goes on where this player stands.</summary>
    /// <summary>How they are moving just now, which the host keeps up to date: it decides how far what they do is heard.</summary>
    public Stir Tread = Stir.Plain;
    /// <summary>Whether they are crouched, which the host keeps up to date too: in the dark it decides how far off they are seen.</summary>
    public bool Low;
    /// <summary>Whether they stand where the other cannot see them: outside what is in front of the other's face.</summary>
    bool Behind(Dealings them) { double turn = (Math.Atan2(At.Y - them.At.Y, At.X - them.At.X) - them.Facing) % (2 * Math.PI); if (turn > Math.PI) turn -= 2 * Math.PI; else if (turn < -Math.PI) turn += 2 * Math.PI; return Math.Abs(turn) > Justice.SightArc; }
    /// <summary>Another player they stand close behind, unseen by them, with nothing between; or the word why not.</summary>
    Dealings? AtTheirBack(int id)
    {
        if (Near.FirstOrDefault(n => n.Id == id).Deals is not { } them) { _word = "They are gone."; return null; } Drink(); them.Drink(); if (!_realm.Beside(Me, them.Me)) { _word = "They are gone."; return null; }
        if (Map.Distance(At, them.At) > Realm.PurseReach || Math.Abs(Up - them.Up) > 1 || _frames.WallBetween(At, them.At) || Yards.Between(At, them.At, Math.Min(Up, them.Up), true)) { _word = "You are not near enough to reach their belt."; return null; }
        if (_realm.Child(Me)) { _word = "You are too young for that."; return null; } if (!Behind(them)) { _word = "They are looking at you."; return null; } return them;
    }
    /// <summary>Slips a dose of poison into what another player carries to eat. They know nothing of it until night; whoever saw it knows now.</summary>
    void Slip(int id)
    {
        if (AtTheirBack(id) is not { } them) return; var saw = Saw(); if (!_realm.Poison(Me, them.Me)) { _word = "You have no poison."; return; }
        _word = "It is done, and they noticed nothing. It will tell on them by night." + (saw.Count > 0 ? " " + _realm.Wronged(CrimeKind.Blows, Me, them.Me, At, 0, saw, unaware: true).Say : "");
    }
    void Lift(int id)
    {
        if (AtTheirBack(id) is not { } them) return; int hour = Now.Day * 24 + Now.Hour; if (Me.LiftedHour == hour + 1) { _word = "Your hands are not steady yet. Leave it a while."; return; }
        var saw = Saw(); var (coins, fumbled) = _realm.PickPocket(Me, them.Me, hour);
        if (fumbled) { them.Say("You feel a hand at your purse."); _word = "You fumble it, and they feel your hand. " + _realm.Wronged(CrimeKind.Theft, Me, them.Me, At, 1, saw).Say; return; }
        _word = coins == 0 ? "Their purse is empty." : $"You have {coins:N0} of their coins, and they felt nothing." + (saw.Count > 0 ? " " + _realm.Wronged(CrimeKind.Theft, Me, them.Me, At, coins, saw, unaware: true).Say : "");
    }
    /// <summary>How much stir they make, with what they wear: mail and plate ring however softly somebody goes.</summary>
    public Stir Stirs => Me.Armour is Armour.Mail or Armour.Plate ? Stir.Loud : Tread;
    /// <summary>Those of the land who have called them out for creeping and are on their guard: they miss little.</summary>
    public HashSet<int> Watched = new();
    long _showsUntil; Palm _shows;
    /// <summary>What they have in hand for a moment, for all to see.</summary>
    public Palm Shows => Environment.TickCount64 < _showsUntil ? _shows : Palm.Nothing;
    /// <summary>Takes a thing in hand for a few seconds: nothing passes between people, or is read by a guard or a clerk, unseen.</summary>
    public void Hold(Palm what) { _shows = what; _showsUntil = Environment.TickCount64 + 4000; }
    long _handsUntil; Does _hands; Point _handsAt;
    /// <summary>What their hands are at over a bench, for all to see: the work of its trade, for a stroke at a time or for a whole spell.</summary>
    /// <summary>They sat down to their evening's cheer and sit over it still, mug in hand, for all to see.</summary>
    bool _drinks; int _cheered = int.MinValue;
    public Does Handling => Eating && _busy == Busy.Sit && _perch?.Kind != Rests.Bar ? Perched ? Does.Dine : Does.Eat : Perched && _perch!.Value.Kind == Rests.Bar ? Does.Talk : _busy == Busy.Sit && _drinks ? Does.Drink : Perched ? Does.Seated : _busy == Busy.Craft ? AtTrade is not Job.None and var trade ? Folk.AtBench(trade) : Does.Knead : _busy == Busy.None && Environment.TickCount64 < _handsUntil && Map.Distance(At, _handsAt) < 0.5 ? _hands : Does.Stand;
    /// <summary>The tool or the mug in their hand, for all to see.</summary>
    public LivingWorld.Net.Hold Holds(Arm arm, int seed) => Shows != Palm.Nothing ? LivingWorld.Net.Hold.None : Eating ? Tools.Food(Me.Mouthful) : Tools.For(_busy, _drinks ? Does.Drink : Handling, AtTrade, arm, seed, Me, _realm.LandTool);
    /// <summary>They stand over somebody with their weapon raised, for all to see, for so long.</summary>
    public void Stands(int ms) => Bend(Does.Chop, ms);
    void Bend(Does work, int ms = 1600) { _hands = work; _handsAt = At; _handsUntil = Environment.TickCount64 + ms; }
    static Palm HeldFor(string knob) => knob switch { "redeem" or "pin" or "unpin" or "givepaper" or "tear" or "compare" or "paperput" or "papertake" or "forgepass" or "forgeslip" or "forgewill" or "will" or "slip" or "scribe" or "books" or "letter" or "deliver" or "records" or "deed" or "writ" or "penmanual" or "study" or "serveapprentice" => Palm.Paper, "buyright" or "buyleave" or "pass" or "permit" or "bribe" => Palm.Coins, "dose" or "brewpoison" or "physic" or "dress" => Palm.Vial, _ => Palm.Nothing };
    public List<int> Saw(Stir? how = null)
    {
        var saw = new List<int>(); var tread = how ?? Stirs;
        for (int i = 0; i < Now.Count; i++) { ref readonly var w = ref Now.Walkers[i]; var p = _realm.Souls[w.Id]; if (p.Alive && p.Clan < 0 && p.Years(_realm.Day) >= 6 && _frames.Notices(in w, Part, At, Now.Hour, Watched.Contains(w.Id) ? Stir.Loud : tread, Me.TorchLit, Low && !Watched.Contains(w.Id))) saw.Add(w.Id); }
        return saw;
    }
    /// <summary>Takes what lies here. If it is somebody else's and they did not bring it on themselves, that is theft, for whoever sees it.</summary>
    void TakeUp()
    {
        if (_realm.SpillAt(At, SpillReach) is not { } s) return; var (what, value) = _realm.PickUp(Me, s); if (what == "") { _word = "There is nothing here that you can carry or use."; return; }
        _word = $"You take {what}." + (s.Of == Me || s.Free ? "" : " " + _realm.Wronged(CrimeKind.Theft, Me, s.Of, At, value, Saw()).Say);
    }

    void StandingStoneRows(List<Line> rows)
    {
        if (_realm.StandingStoneAt(At) is { } stone)
        {
            bool canVision = Me.Health > Realm.VisionBloodCost + 5 && (Me.LastVisionDayPlusOne <= 0 || _realm.Day - (Me.LastVisionDayPlusOne - 1) >= Realm.VisionCooldownDays);
            bool hasTool = Me.HasTool(Ware.Pick) || Me.Owns(Arm.Pick) || Me.HasTool(Ware.Crowbar);
            var knobs = new List<Knob> { new("stonevision", "Pay blood for a vision", canVision) };
            if (!stone.Ritual) knobs.Add(new("stonepry", "Pry a carved stone loose", hasTool && Me.DayLeft(_realm.Day) >= 0.2));
            rows.Add(new(stone.Ritual ? "A carved ritual stone stands upright here, cold to the touch." : "An ancient ring of weathered monoliths rises from the earth here. Those who bleed into the groove sometimes see what is coming; disturbing the stones drains the land around them.", knobs.ToArray()));
        }
        if (Me.StoneShards > 0)
            rows.Add(new($"You carry {(Me.StoneShards == 1 ? "a carved fragment" : $"{Me.StoneShards} carved fragments")} of a standing stone.", new Knob("stoneraise", "Set up a ritual stone here", !_realm.Land.Wet(At) && _realm.StandingStoneAt(At, 8) == null && Me.DayLeft(_realm.Day) >= 0.15)));
    }

    void ExcavationRows(List<Line> rows)
    {
        bool hasDigTool = Me.HasTool(Ware.Pick) || Me.Owns(Arm.Pick) || Me.HasTool(Ware.Spade);
        if (_realm.ExcavationAt(At) is { } ex)
        {
            string state = ex.Collapsed ? " [color=#d08770]Caved in with fallen rock.[/color]"
                : (ex.Flooded ? " [color=#5e8fb8]Flooded with seeping water.[/color]" : "") + (ex.BadAir ? " [color=#c9a227]Foul gas lingers down in the cut.[/color]" : "");
            string shoring = ex.Props > 0 ? $"{ex.Props} {(ex.Props == 1 ? "set" : "sets")} of timber pit-props" : "unshored earth walls";
            var knobs = new List<Knob>();
            if (ex.Collapsed)
            {
                knobs.Add(new("excclear", "Clear fallen rock", hasDigTool && Me.DayLeft(_realm.Day) >= 0.2));
            }
            else
            {
                if (ex.Flooded) knobs.Add(new("excbail", Me.Has(Ware.Pot) > 0 ? "Bail water with pot" : "Bail standing water", Me.DayLeft(_realm.Day) >= (Me.Has(Ware.Pot) > 0 ? 0.10 : 0.23)));
                if (ex.BadAir) knobs.Add(new("excvent", "Vent foul air", Me.DayLeft(_realm.Day) >= 0.08));
                knobs.Add(new("excshore", $"Timber pit-props ({Realm.PropsPlanks} planks)", ex.Props < ex.Depth + 1 && Me.Has(Ware.Plank) >= Realm.PropsPlanks && Me.DayLeft(_realm.Day) >= 0.1));
                knobs.Add(new("excdig", "Dig deeper", !ex.Flooded && ex.Depth < Realm.MaxExcavationDepth && hasDigTool && Me.DayLeft(_realm.Day) >= 0.25));
                if (ex.TunnelToId > 0) knobs.Add(new("excenter", "Enter tunnel", !ex.Flooded && !ex.Collapsed));
                else if (ex.Depth >= 2 && ex.Props >= 2) knobs.Add(new("exctunnel", $"Drive tunnel ({Realm.PropsPlanks} planks)", !ex.Flooded && hasDigTool && Me.Has(Ware.Plank) >= Realm.PropsPlanks && Me.DayLeft(_realm.Day) >= 0.3));
                if (ex.Props > 0 || ex.TunnelToId > 0) knobs.Add(new("excsap", "Collapse pit-props (sap)", (Me.TorchLit && !Me.ByLantern) || Me.HasTool(Ware.Crowbar) || Me.HasTool(Ware.Axe) || Me.Owns(Arm.Axe)));
            }
            knobs.Add(new("excprospect", "Prospect ground", Me.DayLeft(_realm.Day) >= 0.08));
            rows.Add(new($"Excavation (depth {ex.Depth} of {Realm.MaxExcavationDepth}, {shoring}{(ex.TunnelToId > 0 ? ", linked tunnel" : "")}).{state}", knobs.ToArray()));
        }
        else if (!_realm.Land.Wet(At) && (hasDigTool || _realm.ExcavationAt(At, Realm.ExcavationApart) == null))
        {
            if (hasDigTool && _realm.ExcavationAt(At, Realm.ExcavationApart) == null)
                rows.Add(new(Faint("The ground here can be opened into a trench or shaft with a pick or a spade; deeper cuts want timber pit-props."), new Knob("excdig", "Sink an excavation", Me.DayLeft(_realm.Day) >= 0.25), new Knob("excprospect", "Prospect ground", Me.DayLeft(_realm.Day) >= 0.08)));
        }
    }
    /// <summary>The household's work they are at just now, a spell at a time, and seen at it as they would be at their own.</summary>
    Undertaking? _beside;
    Job AtTrade => _beside?.Job is { Kind: TaskKind.Craft } j ? (Job)j.Target : _realm.ShopAt(Me, At)?.Job ?? Job.None;
    void AtTheirs(Undertaking job, double now, string word = "") { if (_busy != Busy.None) return; Begin(job.Job.Kind == TaskKind.Craft ? Busy.Craft : _realm.ToClear(At) ? Busy.Clear : Busy.Till, now, SpellSeconds); _beside = job; _word = word; }
    void Work(Undertaking job) { var step = _realm.Work(job, At); _word = step.Say; if (step.Moved) Rebuilt = true; }
    void Use(double now)
    {
        var (what, id, job, _) = Look(); if (Perched && !FromASeat(what)) { _busy = Busy.None; return; }
        switch (what)
        {
            case Hand.Rest: Rest(now); break;
            case Hand.Spill: Open("spill"); break;
            case Hand.Site: Raise(now); break;
            case Hand.Marked: if (LaysHere() is { } laid) { _word = laid; Bend(Does.Hammer); } else Open("mark"); break;
            case Hand.Chest: Open("chest:" + id); break;
            case Hand.Store: Open("store:" + id); break;
            case Hand.Coach: Open("coach"); break;
            case Hand.Beasts: Open("beasts:" + id); break;
            case Hand.Home: Open("home"); break;
            case Hand.Bar: Open("bar"); break;
            case Hand.Evening: Open("evening"); break;
            case Hand.HouseDoor: SwingDoor(); break;
            case Hand.Doorway: SwingDoorway(id); break;
            case Hand.Lodge: Open("lodge"); break;
            case Hand.Ruin: Open("ruin"); break;
            case Hand.Tent: Open("tent"); break;
            case Hand.Here: Open("here"); break;
            case Hand.Bunk: Open("bunk"); break;
            case Hand.Job: if (job!.Job.Kind is TaskKind.Field or TaskKind.Craft && Me.DayLeft(_realm.Day) >= Realm.ASpell - 0.01) AtTheirs(job, now); else Work(job); break;
            case Hand.Person: Open(id == Answering ? "trade:" + _realm.Souls[id].Family : "person:" + id); break;
            case Hand.Player: Open("hand:" + id); break;
            case Hand.Sleeper: Open("asleep:" + id); break;
            case Hand.Fire: Open("fire"); break;
            case Hand.Board: Open("board:" + id); break;
            case Hand.TaxChest: Open("taxchest:" + id); break;
            case Hand.Stall:
                if (id < 0 && _realm.Booths[-1 - id] is { Reserved: true } plot)
                {
                    if (_realm.BuildStall(Me, plot, At)) Open("stall");
                    else _word = $"You need {Realm.StallPlanks} planks to build your stall here.";
                }
                else Open(id >= 0 ? "trade:" + id : _realm.Booths[-1 - id].Keeper == Me ? "stall" : "booth:" + (-1 - id));
                break;
            case Hand.Door: if (Knocks != null && _realm.Houses.Exists(h => h.Household == id && AtDoor(h))) Knock(now); else Open("trade:" + id); break;
            case Hand.Shop: Begin(Busy.Craft, now, SpellSeconds); break;
            case Hand.Herd: Begin(Busy.Mind, now, SpellSeconds); break;
            case Hand.Ground: Till(now); break;
            case Hand.Water: Begin(Busy.Fish, now, SeekSeconds); break;
            case Hand.Rock: BeginMining(id, now); break;
            case Hand.Tree: _word = "There is nothing left here worth felling."; break;     // a tree is asked for by itself: see TreeDo
        }
    }
}
