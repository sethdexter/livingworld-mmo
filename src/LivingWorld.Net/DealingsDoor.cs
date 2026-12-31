using LivingWorld.Sim;
namespace LivingWorld.Net;

// The doors of what players have built: a lock, mending, and breaking one in. The rules are in RealmDoors.cs; whom a locked door stops is in HostYards.cs.
sealed partial class Dealings
{
    Sheet? DoorPage()
    {
        var lines = new List<Line>(); bool mine = _realm.DoorOf(Me, At) != null; if (mine) WearRows(lines, true); DoorRows(lines, mine); if (mine) WearRows(lines, false); if (lines.Count == 0) return null; return new(mine ? "Your door" : "A door", mine ? $"{Me.Coins:N0} coins on you." : "It is not yours.", lines.ToArray());
    }

    /// <summary>The door they stand at, their own or another's.</summary>
    /// <param name="all">True to tell of their doors elsewhere too, if something has happened to them.</param>
    void DoorRows(List<Line> rows, bool all)
    {
        string News(Door d) => d.Word != "" && d.WordOn >= _realm.Day - 3 ? $"\n[color=#c9a227]{d.Word}[/color]" : ""; var here = _realm.DoorOf(Me, At);
        if (here is { Broken: true })
        {
            string? why = _realm.WhyNotMend(Me, At);
            rows.Add(new($"Your door, broken in. The doorway stands open to the weather and to anybody until it is mended, which takes {(Realm.PlanksToMendADoor == 1 ? "a plank" : $"{Realm.PlanksToMendADoor} planks")}, a hammer and a quarter of the day.{(why != null ? "\n" + Faint(why) : "")}{News(here)}", new Knob("doormend", "Mend it", why == null)));
        }
        else if (here is { Locked: true } && !_realm.HoldsKey(Me, here)) { bool tool = Me.HasTool(Ware.Crowbar), day = Me.DayLeft(_realm.Day) >= Realm.LockTakes - 0.01; rows.Add(new($"Your door, with a lock on it. [color=#d08770]You do not carry its key, and it does not open to you.[/color] To break it in takes a quarter of the day, and the edge off a crowbar; then it wants mending.{(!tool ? "\n" + Faint("You have no crowbar.") : !day ? "\n" + Faint("There is not enough of the day left.") : "")}{News(here)}", new Knob("doorown", "Break your door in", tool && day))); }
        else if (here is { Locked: true }) rows.Add(new($"Your door, with a lock on it. {(here.Key > 0 ? "You carry its key. " : "")}{(_realm.OpenHouse(here) ? "While somebody keeps the house it opens to whoever comes for a bed or an evening. What you would keep from them wants a lock of its own." : "It opens to whoever carries its key, to those you let build here and to a guest who has paid for a bed behind it, and to nobody else unless they break it in.")} It keeps out the weather and the neighbours as a wall does.{News(here)}"));
        else if (here != null)
        {
            var offer = _realm.DoorLockOffer(Me, At); string says = "Your door. It keeps out the weather and the neighbours as a wall does, but anybody else may lift the latch.";
            if (Me.Has(Ware.Lock) > 0) rows.Add(new(says + News(here), new Knob("ownlock:1", "Put your lock on it", true))); else rows.Add(offer is { } o ? new($"{says} {_realm.Souls[o.Who].Name} the smith would put a lock on it for {Coin(o.Price)}, out of their own iron.{News(here)}", new Knob("crafts", "Speak to them", true)) : new($"{says} {Faint("No smith near here has the iron to spare for a lock.")}{News(here)}"));
        }
        else if (_realm.DoorAt(At) is { } x)
        {
            bool tool = Me.HasTool(Ware.Crowbar), day = Me.DayLeft(_realm.Day) >= Realm.LockTakes - 0.01;
            rows.Add(x.Door.Broken ? new("Somebody's door, broken in. The doorway stands open.") : new($"Somebody's door. {(x.Door.Locked ? !_realm.OpensTo(x.Door, Me) ? "It is locked." : _realm.OpenHouse(x.Door) ? "It has a lock, but the house is open, and somebody lets you in." : "It is locked, and opens to you: you have a bed here tonight." : "It is on the latch, and opens to anybody.")} To break it in takes a quarter of the day, and the edge off a crowbar.{(!tool ? "\n" + Faint("You have no crowbar.") : !day ? "\n" + Faint("There is not enough of the day left.") : "")}", new Knob("doorbreak", "Break it in", tool && day)));
        }
        if (here is { Locked: true, Key: > 0 } && Me.HasKey(here.Key) && _realm.KeyOffer(Me, At) is { } second) rows.Add(new($"{_realm.Souls[second.Who].Name} the smith would cut a second key to this door from yours for {Coin(second.Price)}.", new Knob("keycut", "Have one cut", Me.Coins >= second.Price)));
        if (_realm.DoorOf(Me, At) == null && _realm.DoorAt(At) is { Door.Broken: false }) rows.Add(new(Faint("Breaking it in is a crime, if anybody sees it.")));
        if (all) foreach (var d in _realm.SteadOf(Me)?.Doors.Where(d => d != here && (d.Broken || News(d) != "")) ?? Array.Empty<Door>())
            rows.Add(new($"A door of yours {Map.Distance(d.Middle, At):N0} m from here{(_realm.PlaceAt(d.Middle, 400) is { } s ? $", at {s.Name}," : "")} {(d.Broken ? "has been broken in, and stands open until you mend it." : "has had something happen to it.")}{News(d)}"));
    }

    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? DoorDo(string what, Func<int, int> N, Point at) => what switch
    {
        "ownlock" => _realm.FitOwnLock(Me, at, N(1) > 0) ? "You nail the lock on. The key is on you." : "That has changed.",
        "doorown" => _realm.DoorOf(Me, at) != null && _realm.BreakDoor(Me, at) ? "You break your own door in. The doorway stands open until it is mended." : "You cannot break it now.",
        "doormend" => _realm.MendDoor(Me, at) ? "You mend the door. It shuts again." : _realm.WhyNotMend(Me, at) ?? "You are too weak for it.",
        "doorbreak" => _realm.DoorAt(at) is not { } x || x.Keeper == Me ? "That has changed." : _realm.BreakDoor(Me, at) ? $"The door gives. The doorway stands open. {_realm.BrokeIn(Me, at, Saw())?.Say}".TrimEnd() : "You cannot break it in now.",
        _ => null
    };
}
