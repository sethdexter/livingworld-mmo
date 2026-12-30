using LivingWorld.Sim;
namespace LivingWorld.Net;

// A fire on the ground burns the logs put on it (RealmFire.cs). Anybody may sit by one and put a log on. And what the keeper of an inn tells for a drink.
sealed partial class Dealings
{
    double Hour => Now.Hour % 24 + Part; List<string> _heard = new();

    Sheet? FirePage()
    {
        if (_realm.FireBy(At) is not { } f) return HearthPage(); double left = _realm.HoursLeft(f, Hour); bool burns = left > 0; var meal = new List<Line>(); MealRow(meal);
        return new(burns ? "A fire" : "A dead fire", burns ? $"The wood on it will last about {Math.Max(1, Math.Round(left)):0} hour{(left >= 1.5 ? "s" : "")}. It burns what is put on it and nothing more." : "Ashes. A log would set it going again.", new Line[]
        {
            new($"You carry {Me.Has(Ware.Log)} log{(Me.Has(Ware.Log) == 1 ? "" : "s")}.{(_realm.WhyNotFeed(Me, f, Hour) is { } why ? "\n" + Faint(why) : "")}", new Knob("firefeed", "Put a log on", _realm.WhyNotFeed(Me, f, Hour) == null)),
            new("A fire keeps wolves at a distance, and an evening by one among people does the heart good.", new Knob("firesit", "Sit down by it", burns), new Knob("charburn", "Burn a log to charcoal", burns && Me.Has(Ware.Log) > 0)),
        }.Concat(meal).ToArray());
    }
    /// <summary>A fireplace, anybody's: how its fire stands, and logs of their own to put in.</summary>
    Sheet? HearthPage()
    {
        if (_realm.HearthAt(At) is not { } h) return null; var lines = new List<Line>(); HearthRow(lines, h); MealRow(lines);
        return new(_realm.Burns(h, Hour) ? "A fire on the hearth" : "A cold hearth", h.Keeper == Me ? "The hearth is yours." : "It is somebody's hearth. Wood is wood, whoever brings it.", lines.ToArray());
    }
    void HearthRow(List<Line> rows, Hearth h)
    {
        string? why = _realm.WhyNotFeed(Me, h, Hour); int logs = Me.Has(Ware.Log);
        rows.Add(new($"{_realm.HearthSays(h, Hour)}\nYou carry {logs} log{(logs == 1 ? "" : "s")}.{(why != null ? " " + Faint(why) : "")}", new Knob("hearthfeed:1", "Put a log in", why == null), new Knob($"hearthfeed:{Realm.HearthHolds}", "Put in all it holds", why == null && logs > 1)));
    }
    Sheet HeardPage() => new("What the keeper tells", $"{Me.Coins:N0} coins on you.", _heard.Select(t => new Line(t)).ToArray());

    /// <summary>On the page about themselves: a fire to light where they stand.</summary>
    void FireRows(List<Line> rows)
    {
        if (_realm.FireBy(At) == null) rows.Add(new($"A fire here: one log lights it and burns about {Realm.HoursALog:0} hours; it burns only what is put on it.{(_realm.WhyNoFire(Me, At) is { } why ? "\n" + Faint(why) : "")}", new Knob("firelight", "Light a fire", _realm.WhyNoFire(Me, At) == null)));
    }
    /// <summary>What only an innkeeper offers: on their own page while they are by their inn, and at a bar somebody played keeps.</summary>
    Line HearRow(CheerToHave o) => new($"The keeper hears what is short, what work there is and who has come through, and tells it for a drink: {Coin(Realm.DrinkCosts(o))} coins.", new Knob("hear", "Stand them a drink and ask", Me.Coins >= Realm.DrinkCosts(o)));

    bool FireDo(string what, double now)
    {
        switch (what)
        {
            case "firelight": _word = _realm.LightFire(Me, At, Hour) != null ? "It catches. It will burn as long as the wood on it lasts." : _realm.WhyNoFire(Me, At) ?? "It will not catch."; if (_realm.FireBy(At) != null) Open("fire"); return true;
            case var feed when feed.StartsWith("hearthfeed:"): { int n = _realm.HearthAt(At) is { } h ? _realm.FeedHearth(Me, h, Hour, what.EndsWith(":1") ? 1 : Realm.HearthHolds) : 0; _word = n == 0 ? "You cannot." : n == 1 ? "You put a log in." : $"You put {n} logs in."; return true; }
            case "firefeed": _word = _realm.FireBy(At) is { } f && _realm.FeedFire(Me, f, Hour) ? "You put a log on." : "You cannot."; return true;
            case "charburn": if (_realm.FireBy(At) is { } pit && _realm.Burns(pit, Hour)) _word = Bent(Does.Fork, () => _realm.BurnsCharcoal(Me)); return true;
            case "firesit": if (_realm.FireBy(At) is { } by) { _word = _realm.SitBy(Me, by, Saw().Count, Hour); if (_realm.Burns(by, Hour)) { _page = ""; _busy = Busy.Sit; _busyUntil = now + 1e9; _busyAt = At; } } return true;
            case "hear": if (_realm.AskKeeper(Me, At, Now.Hour % 24) is { } told) { _heard = told; Open("heard"); } else _word = "You cannot pay for the drink."; return true;
        }
        return false;
    }
}
