using LivingWorld.Sim;
namespace LivingWorld.Net;

// A fire on the ground burns the logs put on it (RealmFire.cs). Anybody may sit by one and put a log on. And what the keeper of an inn tells for a drink.
sealed partial class Dealings
{
    double Hour => Now.Hour % 24 + Part; List<string> _heard = new();

    Sheet? FirePage()
    {
        if (_realm.FireBy(At) is not { } f) return null; double left = _realm.HoursLeft(f, Hour); bool burns = left > 0;
        return new(burns ? "A fire" : "A dead fire", burns ? $"The wood on it will last about {Math.Max(1, Math.Round(left)):0} hour{(left >= 1.5 ? "s" : "")}. It burns what is put on it and nothing more." : "Ashes. A log would set it going again.", new Line[]
        {
            new($"You carry {Me.Has(Ware.Log)} log{(Me.Has(Ware.Log) == 1 ? "" : "s")}.{(_realm.WhyNotFeed(Me, f, Hour) is { } why ? "\n" + Faint(why) : "")}", new Knob("firefeed", "Put a log on", _realm.WhyNotFeed(Me, f, Hour) == null)),
            new("A fire keeps wolves at a distance, and an evening by one among people does the heart good.", new Knob("firesit", "Sit down by it", burns)),
        });
    }
    Sheet HeardPage() => new("What the keeper tells", $"{Me.Coins:N0} coins on you.", _heard.Select(t => new Line(t)).ToArray());

    /// <summary>On the page about themselves: a fire to light where they stand, and the keeper's word for a drink where there is an inn or a bar.</summary>
    void FireRows(List<Line> rows)
    {
        if (_realm.FireBy(At) == null) rows.Add(new($"A fire here: one log lights it and burns about {Realm.HoursALog:0} hours; it burns only what is put on it.{(_realm.WhyNoFire(Me, At) is { } why ? "\n" + Faint(why) : "")}", new Knob("firelight", "Light a fire", _realm.WhyNoFire(Me, At) == null)));
        if (_realm.CheerAt(Me, At) is { } o && (o.Bar == null || AtBar() != null)) rows.Add(HearRow(o));
    }
    Line HearRow(CheerToHave o) => new($"The keeper hears what is short, what work there is and who has come through, and tells it for a drink: {Coin(Realm.DrinkCosts(o))} coins.", new Knob("hear", "Stand them a drink and ask", Me.Coins >= Realm.DrinkCosts(o)));

    bool FireDo(string what, double now)
    {
        switch (what)
        {
            case "firelight": _word = _realm.LightFire(Me, At, Hour) != null ? "It catches. It will burn as long as the wood on it lasts." : _realm.WhyNoFire(Me, At) ?? "It will not catch."; if (_realm.FireBy(At) != null) Open("fire"); return true;
            case "firefeed": _word = _realm.FireBy(At) is { } f && _realm.FeedFire(Me, f, Hour) ? "You put a log on." : "You cannot."; return true;
            case "firesit": if (_realm.FireBy(At) is { } by) { _word = _realm.SitBy(Me, by, Saw().Count, Hour); if (_realm.Burns(by, Hour)) { _page = ""; _busy = Busy.Sit; _busyUntil = now + 1e9; _busyAt = At; } } return true;
            case "hear": if (_realm.AskKeeper(Me, At, Now.Hour % 24) is { } told) { _heard = told; Open("heard"); } else _word = "You cannot pay for the drink."; return true;
        }
        return false;
    }
}
