using LivingWorld.Sim;
namespace LivingWorld.Net;

// A bed and a hearth on a floor of a player's own. The rules are in RealmHome.cs.
sealed partial class Dealings
{
    /// <summary>Which of their own chest, bed, bar and door they stand nearest to, of those within reach.</summary>
    Own Nearest(bool faced = false) => new (Own Own, Point? At)[] { (Own.Chest, _realm.ChestOf(Me, At)?.At), (Own.Bed, _realm.BedOf(Me, At)?.At), (Own.Bar, _realm.BarOf(Me, At)?.At), (Own.Door, _realm.DoorOf(Me, At) is { } d && Map.Distance(d.Middle, At) < 1.2 ? d.Middle : null) }.Where(x => x.At != null && (!faced || Faces(x.At.Value))).OrderBy(x => Map.Distance(x.At!.Value, At)).Select(x => x.Own).FirstOrDefault();
    /// <summary>A bed somebody else lets by the night, if they can lay a hand on it: within reach, and with no wall in between.</summary>
    BedToHave? ToLet() => _realm.LetBedAt(Me, At) is { } o && !Yards.Between(At, o.Bed.At, 0, true) ? o : null;
    Sheet? LodgePage() => ToLet() is not { } o ? null : new("A bed to let", $"{Me.Coins:N0} coins on you.", new Line[]
    {
        new($"A night here, at {_realm.Places[o.Hostel.Place].Name}, is {Coin(o.Price)} coins, paid now and for tonight only."),
        new(Faint($"It mends you like any bed, if night finds you within {Realm.HomeWithin:0} m of it or you have left the game."))
    }, Village(Talk.Lodging));
    /// <summary>The bed a friend lends them that they stand at, with no wall in between.</summary>
    Berth? Lent() => _realm.LentBedAt(Me, At) is { } b && LetIn(b.Keeper) && !Yards.Between(At, b.At, 0, true) ? b : null;
    Sheet? BunkPage()
    {
        if (Lent() is not { } b) return null; string? why = _realm.WhyNotLent(Me, b); int need = _realm.LogsANight(b);
        return new("A friend's bed", $"{Me.Coins:N0} coins on you.", new Line[]
        {
            new($"They lend it to you, for nothing. {Stands(_realm.Walled(b.Keeper, b.At), _realm.RoofOver(b.Keeper, b.At))} A winter night takes [color=#e3a857]{(need == 1 ? "one log" : $"{need} logs")}[/color], from your pack or a chest of theirs by the bed.{(why is { Length: > 0 } ? "\n" + Faint(why) : "")}", new Knob("bunk", "Take it for tonight", why == null)),
            new(Faint($"It mends you like any bed, if night finds you within {Realm.HomeWithin:0} m of it or you have left the game. They sleep in another."))
        });
    }
    /// <summary>The bed or hearth of theirs they stand at, by itself.</summary>
    Sheet? HomePage()
    {
        var b = _realm.BedOf(Me, At); if (b == null && _realm.HearthOf(Me, At) == null) return null; var lines = new List<Line>(); HomeRows(lines); return new(b == null ? "Your hearth" : "Your bed", $"{Me.Coins:N0} coins on you.", lines.ToArray());
    }
    /// <summary>The bed or hearth they stand at, or what one would take here.</summary>
    void HomeRows(List<Line> rows)
    {
        var bed = _realm.BedOf(Me, At); var hearth = _realm.HearthOf(Me, At);
        if (bed != null)
        {
            int need = _realm.LogsANight(bed), have = _realm.LogsInReach(bed); double walled = _realm.Walled(Me, bed.At); bool fire = _realm.HearthBy(bed) != null;
            var roof = _realm.RoofOver(Me, bed.At); string room = Stands(walled, roof) + (roof < 0.99 ? " A whole roof would spare logs." : "");
            if (bed.Let) rows.Add(new($"A bed of yours, let to travellers. {room} A winter night takes [color=#e3a857]{(need == 1 ? "one log" : $"{need} logs")}[/color] {(fire ? "on the hearth" : "on an open fire")}.", new Knob("bedbreak", "Take it apart", true)));
            else rows.Add(new($"Your bed. Sleeping here costs you nothing, and mends you like any bed. {room} {(fire ? "In winter the hearth in the room keeps the frost off it for as long as the wood put in the hearth burns." : $"A winter night takes [color=#e3a857]{(need == 1 ? "one log" : $"{need} logs")}[/color] on an open fire; you have {have} within reach. A hearth in the room would burn a log twice as long.")}\n{Faint($"You sleep here when night finds you within {Realm.HomeWithin:0} m of it.{(Me.Bed >= 0 ? " The bed you pay for stands empty those nights." : "")}")}{(Me.SleptHomeOn >= _realm.Day - 1 && Me.NightWord != "" ? $"\n[color=#c9a227]{Me.NightWord}[/color]" : "")}", new Knob("bedbreak", "Take it apart", true)));
            if (!bed.Let && (bed.Shared || Yards.Find(Who)?.Helpers.Count > 0)) rows.Add(new((bed.Shared ? "Those you let build with you may take this bed for a night, for nothing. When one of them does, you sleep in another." : "You could lend this bed to those you let build with you.") + (_realm.LentTonight(bed) != null ? "\n[color=#c9a227]A friend has it tonight.[/color]" : ""), new Knob($"bedshare:{(bed.Shared ? 0 : 1)}", bed.Shared ? "Lend it no more" : "Lend it", true)));
            GuestRows(rows, bed);
        }
        if (hearth != null) { HearthRow(rows, hearth); rows.Add(new("Your hearth. A fire in it keeps its heat in the room.", new Knob("hearthbreak", "Take it down", true))); }
        var bar = _realm.BarOf(Me, At); if (bar != null) BarRows(rows, bar, bed != null);
        if (bed != null || hearth != null || bar != null || _realm.ChestOf(Me, At) != null) return;
        string? noBed = _realm.WhyNoBed(Me, At), noHearth = _realm.WhyNoHearth(Me, At); if (noBed != null && noBed.StartsWith("A bed wants") || noBed == "Something stands here already.") return;
        rows.Add(new($"A bed on this floor: {Realm.PlanksForABed} planks, a length of cloth, a hammer and a quarter of the day. A hearth: {Realm.BlocksForAHearth} dressed blocks and a plank.{(noBed != null ? "\n" + Faint(noBed) : "")}{(noHearth != null ? "\n" + Faint(noHearth) : "")}", new Knob("bedmake", "Make a bed", noBed == null), new Knob("hearthmake", "Lay a hearth", noHearth == null)));
        string? noBar = _realm.WhyNoBar(Me, At); if (noBar == null || !noBar.StartsWith("People go")) rows.Add(new($"A bar on this floor, to serve cheer over out of your ale: {Realm.PlanksForABar} planks, {Realm.PotsForABar} pots, a hammer and {Realm.BarDays:0} days of work.{(noBar != null ? "\n" + Faint(noBar) : "")}", new Knob("barmake", "Build a bar", noBar == null)));
    }
    /// <summary>Their tent: where it stands and striking it, or what one takes.</summary>
    void TentRows(List<Line> rows)
    {
        if (_realm.TentOfTheirOwn(Me) is not { } tent) { rows.Add(new(Faint($"A tent of your own takes {Realm.ClothForATent} lengths of cloth or {Realm.ClothForATent} hides, and {Realm.PolesForATent} logs for its poles. B, then Tent under Street, pitches it where you point."))); return; }
        double far = Map.Distance(tent.At, At); bool by = far < Realm.StrikesWithin;
        rows.Add(new($"Your tent stands {(by ? "here" : $"{far:0} m from here")}. Z by it lies you down in it: fair sleep, {Realm.TentMendsAnHour:0} an hour where the bare ground mends {Realm.RoughMendsAnHour:0} and a bed {Realm.BedMendsAnHour:0}.", new Knob("tentstrike", "Strike it", by)));
    }
    string Strike()
    {
        var tent = _realm.TentOfTheirOwn(Me); if (tent == null) return "You have no tent standing."; int cloth = Me.Has(tent.Hides ? Ware.Hide : Ware.Cloth), logs = Me.Has(Ware.Log); if (_busy == Busy.Lie) GetUp();
        if (!_realm.StrikeTent(Me, At)) return "Too far away. Walk closer."; bool all = Me.Has(tent.Hides ? Ware.Hide : Ware.Cloth) - cloth == Realm.ClothForATent && Me.Has(Ware.Log) - logs == Realm.PolesForATent;
        return all ? $"You strike your tent. Its {(tent.Hides ? "hides" : "cloth")} and poles are in your pack again." : $"You strike your tent. What of its {(tent.Hides ? "hides" : "cloth")} and poles you cannot carry lies where it stood.";
    }
    /// <summary>What weather has done to all they have built: first on the page once the roof suffers, otherwise after the rest.</summary>
    void WearRows(List<Line> rows, bool first)
    {
        if (first && Me.HomeFellOn >= 0 && _realm.Day - Me.HomeFellOn is >= 0 and < 30 and var ago) rows.Add(new($"[color=#c9a227]What you built has fallen in{(ago == 0 ? " today" : ago == 1 ? ", a day ago" : $", {ago} days ago")}. Nobody had set a plank in it for years. What was still sound of it lies where it stood.[/color]"));
        if (first && Me.BrokeOn >= 0 && _realm.Day - Me.BrokeOn is >= 0 and < 30 and var since) rows.Add(new($"[color=#c9a227]{(Me.BrokeWithHome == 1 ? "A bed, hearth or bar of yours" : $"{Me.BrokeWithHome} of your beds, hearths and bars")} came down with what {(Me.BrokeWithHome == 1 ? "it" : "they")} stood in{(since == 0 ? " today" : since == 1 ? ", a day ago" : $", {since} days ago")}. What is left of {(Me.BrokeWithHome == 1 ? "it" : "them")} lies there, yours to pick up until somebody else finds it. A chest stays where it stood, in the open.[/color]"));
        if (_realm.SteadOf(Me) is not { Timber: > 0, Cells.Count: > 0 } st) return; double leaks = _realm.Leaks(Me); if (leaks > 0 != first) return; string? why = _realm.WhyNotPatch(Me, At); bool there = _realm.BuiltBy(At) == Me; int wants = (int)Math.Floor(st.Worn); if (wants < 1 && !there) return;
        string roof = leaks <= 0 ? "The roof is sound." : leaks < 0.3 ? "The roof lets in a little of the weather." : leaks < 0.7 ? "[color=#d08770]The roof lets the weather in, and a winter night there takes more logs.[/color]" : "[color=#d08770]There is little roof left to speak of.[/color]";
        double years = (_realm.DaysToFallIn(Me) ?? 0) / World.DaysPerYear; string falls = wants < 1 ? "" : years < 1 ? " [color=#d08770]Left as it is, it falls in within the year.[/color]" : $" Left as it is, it falls in in about {years:0} {(years < 1.5 ? "year" : "years")}.";
        rows.Add(new($"There are {st.Timber} planks in what you have built, and weather spoils about one in twenty-five a year. {(wants < 1 ? "None wants replacing yet." : wants == 1 ? "One wants replacing." : $"{wants} want replacing.")} {roof}{falls}{(wants >= 1 && why != null ? "\n" + Faint(why) : "")}", wants < 1 ? Array.Empty<Knob>() : new[] { new Knob("patch", "Set new planks", why == null) }));
        if (_realm.PatchOffer(Me, At) is { } o) rows.Add(new($"{_realm.Souls[o.Who].Name} would leave their own work today and set {(o.Planks == 1 ? "one" : o.Planks)} of your planks for {Coin(o.Price)}.", new Knob("crafts", "Speak to them", true)));
        else if (wants >= 1 && there && _realm.PlanksBy(Me, At) < 1) rows.Add(new(Faint("With planks on you, or in a chest of yours a few steps off, somebody of the village might do it for pay.")));
    }
    string Patch(Point at) { string? why = _realm.WhyNotPatch(Me, at); int n = _realm.PatchUp(Me, at); return n > 0 ? $"You take out what is rotten and set {(n == 1 ? "a new plank" : $"{n} new planks")}." : why ?? "You have not the strength for it."; }

    /// <summary>Letting the bed they stand at to travellers: its price, who opens the door, the box.</summary>
    void GuestRows(List<Line> rows, Berth bed)
    {
        var h = _realm.HostelAt(Me, At);
        if (!bed.Let)
        {
            string? why = _realm.WhyNotLet(Me, At); int goes = _realm.PlaceAt(bed.At) is { } s ? _realm.GoesFor(s) : 0;
            rows.Add(new($"You keep this bed for yourself. Let to travellers it would stand with every other bed in the village{(why == null ? $", where a night goes for about {Coin(goes)}" : "")}; you would sleep in another.{(why != null ? "\n" + Faint(why) : "")}", new Knob("bedlet:1", "Let it to travellers", why == null)));
        }
        if (h == null) return; var place = _realm.Places[h.Place]; int let = _realm.BedsLet(h), fit = _realm.BedsFit(h);
        string who = h.Host >= 0 ? $"{_realm.Souls[h.Host].Name} keeps the house for {h.Wage} a day out of the box." : _realm.DoorKept(h) ? "You open the door yourself while you are about." : "[color=#d08770]Nobody opens the door while you are away.[/color]";
        string warm = _realm.Season == 3 && fit < let ? $" [color=#d08770]Only {fit} can be kept warm tonight: a guest's fire wants its logs in a chest by the bed.[/color]" : "";
        double part = bed.Let ? _realm.Shelters(bed) : 1; string shelter = part >= 0.995 ? "" : part < 0.05 ? " [color=#d08770]With nothing round or over it this bed is no lodging to a traveller: they can lie under the sky for nothing.[/color]" : $" [color=#d08770]To a traveller this bed is {Math.Round(part * 100)}% of a night's lodging: {(_realm.RoofOver(Me, bed.At) is < 0.99 ? "the room is open to the sky" : _realm.Leaks(Me) > 0 ? "the roof lets the weather in" : "the room stands open")}. They pay for as much.[/color]";
        rows.Add(new($"{(bed.Let ? "This bed is let. " : "")}{(let == 1 ? "One bed" : $"{let} beds")} of yours at {place.Name} {(let == 1 ? "is" : "are")} let at {Coin(h.Asks)} a night; a bed goes for about {_realm.GoesFor(place)} there.{shelter}{warm} {who}\nIn the box: {Coin(h.Till)} coins. {h.Guests} guests so far{(h.LastNight > 0 ? $", {h.LastNight} last night" : "")}.{(h.Word != "" && h.WordOn >= _realm.Day - 3 ? $"\n[color=#c9a227]{h.Word}[/color]" : "")}",
            new Knob("bedprice:-1", "Ask less", h.Asks > 1), new Knob("bedprice:1", "Ask more", true), new Knob("bedbox:-1", "Empty the box", h.Till > 0), new Knob("bedbox:1", "Put 100 in", Me.Coins >= 100)));
        var keep = new Knob("bedlet:0", "Keep this bed for yourself", bed.Let);
        rows.Add(h.Host >= 0 ? new(Faint("With too little in the box for their day they go home."), new Knob("bedhost:0", "Send them home", true), keep)
            : new($"Somebody of {place.Name} would keep the house for about {Coin(_realm.HostAsks(h))} a day, so that guests are let in while you are away or out of the game.", new Knob("hands", "Ask who would", true), keep));
    }
    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? HomeDo(string what, Func<int, int> N, Point at) => what switch
    {
        "taketimber" => TakeTimber(at, N(1)),
        "bedmake" => Furnish(Own.Bed, at), "hearthmake" => Furnish(Own.Hearth, at),
        "tentstrike" => Strike(),
        "bedbreak" => Unfurnish(Own.Bed, at, at) ?? "It is gone.", "hearthbreak" => Unfurnish(Own.Hearth, at, at) ?? "It is gone.",
        "bedlet" => N(1) > 0 ? _realm.LetBed(Me, at, true) ? "It is let. Travellers who ask in the village will hear of it." : _realm.WhyNotLet(Me, at) ?? "It cannot be let." : _realm.LetBed(Me, at, false) ? "You keep it for yourself again." : _realm.BedOf(Me, at) != null ? Owing : "It is gone.",
        "bedshare" => !_realm.Lend(Me, at, N(1) > 0) ? "It is gone." : N(1) > 0 ? "Those you let build with you may sleep in it now." : "You lend it no more.",
        "bunk" => Lent() == null ? "It is gone." : _realm.TakeLentBed(Me, at) ? "It is yours for tonight. Be near it when night comes." : _realm.WhyNotLent(Me, Lent()!) ?? "That has changed.",
        "patch" => Patch(at),
        "bedprice" => _realm.HostelAt(Me, at) is { } h ? $"A night is {_realm.SetBedPrice(Me, at, h.Asks + N(1) * Math.Max(1, h.Asks / 10))} now." : "It is gone.",
        "bedbox" => _realm.HostelAt(Me, at) is not { } h ? "It is gone." : _realm.MoveTakings(Me, at, N(1) > 0 ? 100 : -h.Till) switch { > 0 and var n => $"{n:N0} coins into the box.", < 0 and var n => $"{-n:N0} coins out of the box.", _ => "There is nothing to move." },
        "bedhost" => _realm.SendHostHome(Me, at) ? "You send them home." : "They have gone already.",
        _ => null
    };

    const string Owing = "Somebody has paid for this bed tonight, and you have not the coins to give them back.";
    /// <summary>Makes one of the things of a home on a square of their own, from the page or with the build menu, and says what came of it.</summary>
    public string Furnish(Own own, Point at, int? turn = null) => own switch
    {
        // The piece's own turn is the view's; the land reckons which way the tent opens, a quarter turn off it.
        Own.Tent => _realm.WhyNoTent(Me, at) ?? (_realm.PitchTent(Me, at, ((turn ?? 0) - 90) * Math.PI / 180) != null ? "Your tent stands. Z by it lies you down in it. J by it, or a right click with the tent chosen here, strikes it." : "No tent could be pitched there."),
        Own.Chest => _realm.WhyNoChest(Me, at, turn: turn) ?? (_realm.MakeChest(Me, at, turn: turn) != null ? "You knock a chest together. J shows what is in it." : "No chest could be made there."),
        Own.Bed => _realm.WhyNoBed(Me, at, turn: turn) ?? (_realm.MakeBed(Me, at, turn: turn) != null ? "It is made. Night will find you in it if you are near." : "No bed could be made there."),
        Own.Hearth => _realm.WhyNoHearth(Me, at, turn: turn) ?? (_realm.MakeHearth(Me, at, turn: turn) != null ? "The hearth is laid." : "No hearth could be laid there."),
        Own.Bar => _realm.WhyNoBar(Me, at, turn: turn) ?? (_realm.MakeBar(Me, at, turn: turn) is { } made ? $"The bar is laid out. {Math.Max(0, Realm.BarDays - made.Done):0.#} days of work are still to do." : "No bar could be built there."),
        _ when Thing.Holds(own) is { } kind => _realm.WhyNoChest(Me, at, kind, turn: turn) ?? (_realm.MakeChest(Me, at, kind, turn: turn) is { } made ? $"A {made.Name} of your own. F by it shows what is in it." : "It could not be made there."),
        _ => ""
    };
    /// <summary>Takes such a thing apart again, if one of theirs is there. Null if there is none.</summary>
    public string? Unfurnish(Own own, Point at, Point from)
    {
        if (own == Own.Tent) return _realm.TentOfTheirOwn(Me) is not { } tent || Map.Distance(tent.At, at) > Realm.StrikesWithin ? null : Map.Distance(tent.At, from) > Realm.StrikesWithin ? "Too far away. Walk closer." : Strike();
        if (own != Own.Chest && Thing.Holds(own) is { } kind) return _realm.ChestOf(Me, at, kind) is not { } c ? null : Map.Distance(c.At, from) > Yards.Reach + Yards.Slack ? "Too far away. Walk closer." : _realm.BreakUp(Me, c.At, kind) ? $"You take the {c.Name} apart." : $"The {c.Name} must be empty before it comes apart.";
        Point? there = own switch { Own.Chest => _realm.ChestOf(Me, at, Vessel.Chest)?.At, Own.Bed => _realm.BedOf(Me, at)?.At, Own.Hearth => _realm.HearthOf(Me, at)?.At, Own.Bar => _realm.BarOf(Me, at)?.At, _ => null }; if (there is not { } spot) return null;
        if (Map.Distance(spot, from) > Yards.Reach + Yards.Slack) return "Too far away. Walk closer.";
        return own switch
        {
            Own.Chest => _realm.BreakUp(Me, spot, Vessel.Chest) ? "You take the chest apart and keep the planks." : "The chest must be empty before it comes apart.",
            Own.Bed => _realm.BreakUpBed(Me, spot) ? "You take it apart and keep the planks and the tick." : Owing,
            Own.Bar => _realm.BreakUpBar(Me, spot) ? "You take it down and keep the pots and most of the planks." : null,
            _ => _realm.BreakUpHearth(Me, spot) ? "You take it down and keep the blocks." : null
        };
    }
}
