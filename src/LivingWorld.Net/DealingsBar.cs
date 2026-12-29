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
    Sheet? EveningPage() => AtBar() is not { } o ? null : new("A bar", $"{Me.Coins:N0} coins on you.", new[] { new Line($"Ale is served here by the mug to anybody who comes in, at {_realm.Places[o.Hostel!.Place].Name}. {Longing()}"), HearRow(o) }, Village(Talk.Cheer));
    /// <summary>On the page about themselves: an evening to be had where they stand, or that they feel the want of one.</summary>
    void CheerRows(List<Line> rows)
    {
        if (_realm.CheerAt(Me, At) is { } o && (o.Bar == null || AtBar() != null)) rows.Add(o.Bar != null ? new($"Ale is served over a bar here to anybody who comes in, at {Coin(o.Price)} coins a mug. {Longing()}", new Knob("evening", "Speak to them", true)) : new($"{(_realm.InnOf(_realm.Families[o.Family]) is { } house ? $"{Realm.HouseName(house)}, kept by the {_realm.NameOf(_realm.Families[o.Family])} family and theirs by the village's book" : $"The {_realm.NameOf(_realm.Families[o.Family])} family keep an inn here")}. It is open to anybody, and a mug of ale is {Coin(o.Price)} coins. {(int)_realm.Families[o.Family].Stock[(int)Ware.Ale]} mugs stand in their casks. Speak to whoever keeps the bar, or knock at their door. {Longing()}"));
        else if (Me.CheerDue > 1) rows.Add(new(Faint($"{Longing()} An inn, or a bar that somebody keeps, would mend that.")));
    }
    string Longing() => Me.CheerDue >= Realm.CheerDueAtMost - 0.01 ? "It is long since you had one, and your work goes a tenth heavier for it." : Me.CheerDue > 1 ? $"You feel the want of one, and your work goes {Math.Max(1, (1 - Realm.Heart(Me)) * 100):0} in a hundred heavier for it." : "You do not feel the want of one yet.";
    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? BarDo(string what, Func<int, int> N, Point at) => what switch
    {
        "barmake" => Furnish(Own.Bar, at), "barbreak" => Unfurnish(Own.Bar, at, at) ?? "It is gone.",
        "barwork" => _realm.BarOf(Me, at) == null ? "It is gone." : _realm.WorkOnBar(Me, at) is > 0.01 and var left ? $"You work on it for the rest of the day. {left:0.#} days are still to do." : "The bar is finished.",
        "barserve" => N(1) > 0 ? _realm.ServeCheer(Me, at, true) ? "Cheer is served here from tomorrow, as long as there is ale and somebody to serve it." : "It is not ready." : _realm.ServeCheer(Me, at, false) ? "You stop serving." : "It is gone.",
        "cheerprice" => _realm.HostelAt(Me, at) is { } h ? $"An evening's cheer is {_realm.SetCheerPrice(Me, at, h.CheerAsks + N(1) * Math.Max(1, h.CheerAsks / 10))} now." : "It is gone.",
        _ => null
    };
}
