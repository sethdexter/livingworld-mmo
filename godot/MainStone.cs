using LivingWorld.Sim;
using System.Collections.Generic;
namespace LivingWorld.View;

// Rough stone into dressed blocks for building: by the player's own hand, or a neighbour's for pay. The rules are in RealmBuilt.
public partial class RealmMain
{
    void StoneRows(List<TownRow> rows)
    {
        var me = _self!; int rough = me.Has(Stuff.Stone); if (rough < 1) return; bool tool = me.Has(Ware.Tool) > 0; double left = me.DayLeft(_realm.Day);
        rows.Add(new($"You carry {rough} rough stone. Dressed into blocks it builds walls and chimneys (B). {(tool ? "A whole day dresses about ten." : "[color=#998c75]You need a tool for that.[/color]")}", ("folk:dress", "Dress stone for a while", tool && left >= 0.01)));
        if (_realm.DressingOffer(me, MyPoint) is { } o) { var p = _realm.Souls[o.Who]; rows.Add(new($"{p.Name} would leave other work today and dress {o.Blocks} of them for [color=#e3a857]{o.Price:N0}[/color].", ("folk:havedressed", "Have it done", me.Coins >= o.Price))); }
    }
    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? StoneDo(string what, Point at) => what switch
    {
        "dress" => _realm.DressStone(_self!).Say,
        "havedressed" => _realm.HaveDressed(_self!, at) is > 0 and var n ? $"They sit down to it. You have {n} more blocks." : "Nobody has the time for it today.",
        _ => null
    };
}
