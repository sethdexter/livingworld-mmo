using LivingWorld.Sim;
namespace LivingWorld.Net;

// A bar in a player's own house, the cheer served over it, and an evening of it for somebody else, there or at a village inn. The rules are in RealmCheer.cs; the box and whoever is hired are the beds' too (DealingsHome.cs).
sealed partial class Dealings
{
    Sheet? BarPage() { if (_realm.BarOf(Me, At) is not { } bar) return null; var lines = new List<Line>(); BarRows(lines, bar, false); return new("Your bar", $"{Me.Coins:N0} coins on you.", lines.ToArray()); }

    /// <summary>The bar they stand at: building it, serving over it, its price, the ale laid by.</summary>
    /// <param name="boxShown">True if the box is on the page already, with the beds.</param>
    void BarRows(List<Line> rows, Bar bar, bool boxShown)
    {
        var down = new Knob("barbreak", "Take it down", true);
        if (!bar.Ready) { rows.Add(new($"Your bar, not finished: {bar.Done:0.#} of {Realm.BarDays:0} days of work are in it.", new Knob("barwork", "Work on it", Me.DayLeft(_realm.Day) > 0.05), down)); return; }
        var h = _realm.HostelAt(Me, At); int ale = _realm.AleBy(bar); var place = _realm.PlaceAt(bar.At); int goes = place != null ? _realm.CheerGoesFor(place) : 0;
        string laid = ale > 0 ? $"{ale} ale laid by, enough for {Math.Floor(ale / Realm.AleInCheer):0} evenings." : "[color=#d08770]No ale is laid by. It is drawn from a chest of yours within a few steps of the bar.[/color]";
        if (!bar.Serves || h == null) { rows.Add(new($"Your bar stands ready. An evening's cheer goes for about {Coin(goes)} {(place != null ? $"at {place.Name}" : "here")}, and takes {Realm.AleInCheer:0.##} of an ale. {laid}", new Knob("barserve:1", "Serve cheer", place != null), down)); return; }
        string who = h.Host >= 0 ? $"{_realm.Souls[h.Host].Name} serves for {h.Wage} a day out of the box." : _realm.DoorKept(h) ? "You serve yourself while you are about." : "[color=#d08770]Nobody serves while you are away.[/color]";
        rows.Add(new($"Cheer is served over your bar at {Coin(h.CheerAsks)} an evening; it goes for about {goes} at {place?.Name}. {laid} {who}\n{h.Served:0.#} evenings served so far{(h.ServedLast > 0.05 ? $", {h.ServedLast:0.#} yesterday" : "")}.{(boxShown ? "" : $" In the box: {Coin(h.Till)} coins.")}{(h.Word != "" && h.WordOn >= _realm.Day - 3 ? $"\n[color=#c9a227]{h.Word}[/color]" : "")}",
            new Knob("cheerprice:-1", "Ask less", h.CheerAsks > 1), new Knob("cheerprice:1", "Ask more", true), new Knob("barserve:0", "Stop serving", true)));
        if (boxShown) return; var empty = new Knob("bedbox:-1", "Empty the box", h.Till > 0); var fill = new Knob("bedbox:1", "Put 100 in", Me.Coins >= 100);
        rows.Add(h.Host >= 0 ? new(Faint("With too little in the box for their day they go home."), empty, fill, new Knob("bedhost:0", "Send them home", true))
            : new($"Somebody of {place?.Name} would serve for about {Coin(_realm.HostAsks(h))} a day while you are away or out of the game.", empty, fill, new Knob("hands", "Ask who would", true)));
    }
    /// <summary>The evening to be had at the bar of somebody else's that they stand at, with no wall in between.</summary>
    CheerToHave? AtBar() => _realm.CheerAt(Me, At) is { Bar: { } bar } o && !Yards.Between(At, bar.At, 0, true) ? o : null;
    // The keeper must be beside the guest and the counter or bed, even on the final handshake.
    Sheet? AtHost(Hostel h, Point post, string title, string note, Talk about, int speaker, CheerToHave? cheer = null)
    {
        var keeper = Near.FirstOrDefault(n => n.Deals.Me == h.Keeper).Deals;
        int id = keeper != null && Map.Distance(keeper.At, post) < LivingWorld.Sim.Chest.Near && !Yards.Between(At, keeper.At, 0, true)
            ? int.MaxValue - Near.First(n => n.Deals == keeper).Id : h.Host >= 0 && AtPost(h.Host, Job.Innkeeper) && _frames.Reach(h.Host, Part, Now) is { } at &&
                Map.Distance(at, post) < LivingWorld.Sim.Chest.Near && !Yards.Between(At, at, 0, true) ? h.Host : -1;
        string name = id < 0 ? "" : id == h.Host ? _realm.Souls[id].Name : "The keeper";
        if (speaker < 0) return new(title, note, id < 0 ? new[] { new Line("Nobody is here to serve you.") }
            : new[] { new Line(name, new Knob($"{_page}:{id}", "Speak to the keeper", true)) });
        if (id != speaker) return null;
        return new(name, note, cheer is { } o ? new[] { HearRow(o) } : Array.Empty<Line>(), Village(about));
    }
    Sheet? EveningPage(int speaker) => AtBar() is not { } o ? null : AtHost(o.Hostel!, o.Bar!.At, "A bar", $"A mug costs {Coin(o.Price)}. {Longing()}", Talk.Cheer, speaker, o);
    /// <summary>On the page about themselves: an evening to be had where they stand, or that they feel the want of one.</summary>
    void CheerRows(List<Line> rows)
    {
        if (_realm.CheerAt(Me, At) is { } o && (o.Bar == null || AtBar() != null)) rows.Add(o.Bar != null ? new($"Ale is served over a bar here to anybody who comes in, at {Coin(o.Price)} coins a mug. {Longing()}", new Knob("evening", "Look at the bar", true)) : new($"{(_realm.InnOf(_realm.Families[o.Family]) is { } house ? $"{Realm.HouseName(house)}, kept by the {_realm.NameOf(_realm.Families[o.Family])} family and theirs by the village's book" : $"The {_realm.NameOf(_realm.Families[o.Family])} family keep an inn here")}. It is open to anybody, and a mug of ale is {Coin(o.Price)} coins. {(int)_realm.Families[o.Family].Stock[(int)Ware.Ale]} mugs stand in their casks. Speak to the innkeeper at work. {Longing()}"));
        if (_realm.InnAt(At) is { } inn)
        {
            string name = Realm.HouseName(inn);
            if (inn.Landlord == Me) rows.Add(new($"{name} is yours by the village's book since day {inn.Bought}. Its keepers lay a third of each day's takings aside for you: {Coin(inn.Rent)} coins lie there now. They would give {Coin(_realm.InnBack(inn))} to have it back.", new Knob("innrent", "Take your share", inn.Rent > 0 && inn.Owner >= 0), new Knob("innrun", "Send them home and run it yourself", inn.Owner >= 0), new Knob("innkeep", "Ask the keepers back", inn.Owner < 0 && _realm.KeptIt(inn) != null), new Knob($"innsell:{_realm.InnBack(inn)}", "Sell it back", _realm.InnBack(inn) > 0)));
            if (inn.Landlord == Me && inn.Owner < 0) rows.Add(new(Faint("You run it yourself. Stand behind the bar and open this page to serve over it. It pours the ale in barrels and chests of yours within a few steps of the bar, so make some here and fill them. Somebody of the village will serve for a wage while you are away.")));
            else if (_realm.WhyNotBuy(Me, inn) is var why && inn.Owner >= 0 && inn.Landlord == null) rows.Add(new($"{name} could be yours: its keepers would take {Coin(_realm.InnAsks(inn))} coins for it, write you the deed, and go on keeping it for two thirds of the takings.", new Knob($"innbuy:{_realm.InnAsks(inn)}", "Buy the inn", why == null)));
        }
        else if (Me.CheerDue > 1) rows.Add(new(Faint($"{Longing()} An inn, or a bar that somebody keeps, would mend that.")));
    }
    string Longing() => Me.CheerDue >= Realm.CheerDueAtMost - 0.01 ? "It is long since you had one, and your work goes a tenth heavier for it." : Me.CheerDue > 1 ? $"You feel the want of one, and your work goes {Math.Max(1, (1 - Realm.Heart(Me)) * 100):0} in a hundred heavier for it." : "You do not feel the want of one yet.";
    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? BarDo(string what, Func<int, int> N, Point at) => what switch
    {
        "innbuy" => _realm.InnAt(at) is { } w && _realm.BuyInn(Me, w, N(1)) ? $"{Realm.HouseName(w)} is yours. The deed is among your papers." : "They will not sell it so.",
        "innrun" => _realm.InnAt(at) is { } w && _realm.RunInn(Me, w) ? $"The keepers go home. {Realm.HouseName(w)} is yours to run: the bar behind the counter is your own now." : "It is not yours to run.",
        "innkeep" => _realm.InnAt(at) is { } w && _realm.KeepersBack(Me, w) ? "They come back and keep it as before." : "They are not to be had.",
        "innrent" => _realm.InnAt(at) is { } w && _realm.TakeRent(Me, w) is > 0 and var got ? $"You take your share: {got:N0} coins." : "Nothing lies there for you.",
        "innsell" => _realm.InnAt(at) is { } w && _realm.SellInn(Me, w, N(1)) ? $"{Realm.HouseName(w)} is its keepers' own again." : "They cannot pay that now.",
        "barmake" => Furnish(Own.Bar, at), "barbreak" => Unfurnish(Own.Bar, at, at) ?? "It is gone.",
        "barwork" => _realm.BarOf(Me, at) == null ? "It is gone." : _realm.WorkOnBar(Me, at) is > 0.01 and var left ? $"You work on it for the rest of the day. {left:0.#} days are still to do." : "The bar is finished.",
        "barserve" => N(1) > 0 ? _realm.ServeCheer(Me, at, true) ? "Cheer is served here from tomorrow, as long as there is ale and somebody to serve it." : "It is not ready." : _realm.ServeCheer(Me, at, false) ? "You stop serving." : "It is gone.",
        "cheerprice" => _realm.HostelAt(Me, at) is { } h ? $"An evening's cheer is {_realm.SetCheerPrice(Me, at, h.CheerAsks + N(1) * Math.Max(1, h.CheerAsks / 10))} now." : "It is gone.",
        _ => null
    };
}
