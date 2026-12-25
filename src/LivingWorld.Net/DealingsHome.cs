using LivingWorld.Sim;
namespace LivingWorld.Net;

// A bed and a hearth on a floor of a player's own. The rules are in RealmHome.cs.
sealed partial class Dealings
{
    /// <summary>The bed or hearth they stand at, or what one would take here.</summary>
    void HomeRows(List<Line> rows)
    {
        var bed = _realm.BedOf(Me, At); var hearth = _realm.HearthOf(Me, At);
        if (bed != null)
        {
            int need = _realm.LogsANight(bed), have = _realm.LogsInReach(bed); double walled = _realm.Walled(Me, bed.At); bool fire = _realm.HearthBy(bed) != null;
            string room = walled > 0.99 ? "The room is walled in on every side." : walled >= 0.6 ? "Walls stand round it, with a way in." : walled > 0.2 ? "There is a wall or two by it, no more." : "Nothing stands round it.";
            rows.Add(new($"Your bed. Sleeping here costs you nothing, and mends you like any bed. {room} A winter night takes [color=#e3a857]{(need == 1 ? "one log" : $"{need} logs")}[/color] {(fire ? "on the hearth" : "on an open fire")}; you have {have} within reach.{(fire ? "" : " A hearth in the room would spare some.")}\n{Faint($"You sleep here when night finds you within {Realm.HomeWithin:0} m of it.{(Me.Bed >= 0 ? " The bed you pay for stands empty those nights." : "")}")}{(Me.SleptHomeOn >= _realm.Day - 1 && Me.NightWord != "" ? $"\n[color=#c9a227]{Me.NightWord}[/color]" : "")}", new Knob("bedbreak", "Take it apart", true)));
        }
        if (hearth != null) rows.Add(new($"Your hearth.{(hearth.LitOn >= _realm.Day - 1 ? " The ashes are still warm." : " It is cold.")} A fire in it keeps its heat in the room.", new Knob("hearthbreak", "Take it down", true)));
        if (bed != null || hearth != null || _realm.ChestOf(Me, At) != null) return;
        string? noBed = _realm.WhyNoBed(Me, At), noHearth = _realm.WhyNoHearth(Me, At); if (noBed != null && noBed.StartsWith("A bed wants") || noBed == "Something stands here already.") return;
        rows.Add(new($"A bed on this floor: {Realm.PlanksForABed} planks, a length of cloth, a tool and a quarter of the day. A hearth: {Realm.BlocksForAHearth} dressed blocks and a plank.{(noBed != null ? "\n" + Faint(noBed) : "")}{(noHearth != null ? "\n" + Faint(noHearth) : "")}", new Knob("bedmake", "Make a bed", noBed == null), new Knob("hearthmake", "Lay a hearth", noHearth == null)));
    }
    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? HomeDo(string what, Point at) => what switch
    {
        "bedmake" => Furnish(Own.Bed, at), "hearthmake" => Furnish(Own.Hearth, at),
        "bedbreak" => Unfurnish(Own.Bed, at, at) ?? "It is gone.", "hearthbreak" => Unfurnish(Own.Hearth, at, at) ?? "It is gone.",
        _ => null
    };

    /// <summary>Makes one of the things of a home on a square of their own, from the page or with the build menu, and says what came of it.</summary>
    public string Furnish(Own own, Point at) => own switch
    {
        Own.Chest => _realm.WhyNoChest(Me, at) ?? (_realm.MakeChest(Me, at) != null ? "You knock a chest together. J shows what is in it." : "No chest could be made there."),
        Own.Bed => _realm.WhyNoBed(Me, at) ?? (_realm.MakeBed(Me, at) != null ? "It is made. Night will find you in it if you are near." : "No bed could be made there."),
        Own.Hearth => _realm.WhyNoHearth(Me, at) ?? (_realm.MakeHearth(Me, at) != null ? "The hearth is laid." : "No hearth could be laid there."),
        _ => ""
    };
    /// <summary>Takes such a thing apart again, if one of theirs is there. Null if there is none.</summary>
    public string? Unfurnish(Own own, Point at, Point from)
    {
        Point? there = own switch { Own.Chest => _realm.ChestOf(Me, at)?.At, Own.Bed => _realm.BedOf(Me, at)?.At, Own.Hearth => _realm.HearthOf(Me, at)?.At, _ => null }; if (there is not { } spot) return null;
        if (Map.Distance(spot, from) > Yards.Reach + Yards.Slack) return "Too far away. Walk closer.";
        return own switch
        {
            Own.Chest => _realm.BreakUp(Me, spot) ? "You take the chest apart and keep the planks." : "The chest must be empty before it comes apart.",
            Own.Bed => _realm.BreakUpBed(Me, spot) ? "You take it apart and keep the planks and the tick." : null,
            _ => _realm.BreakUpHearth(Me, spot) ? "You take it down and keep the blocks." : null
        };
    }
}
