using LivingWorld.Sim;
using System.Collections.Generic;
namespace LivingWorld.View;

// Rough stone into dressed blocks for building: by the player's own hand, or a neighbour's for pay. The rules are in RealmBuilt.
public partial class RealmMain
{
    void StoneRows(List<TownRow> rows)
    {
        var me = _self!; GroundRows(rows, me); WayRows(rows, me); int rough = me.Has(Stuff.Stone); if (rough < 1) return; bool tool = me.Has(Ware.Tool) > 0; double left = me.DayLeft(_realm.Day);
        rows.Add(new($"You carry {rough} rough stone. Dressed into blocks it builds walls and chimneys (B). {(tool ? "A whole day dresses about ten." : "[color=#998c75]You need a tool for that.[/color]")}", ("folk:dress", "Dress stone for a while", tool && left >= 0.01)));
        if (_realm.DressingOffer(me, MyPoint) is { } o) { var p = _realm.Souls[o.Who]; rows.Add(new($"{p.Name} would leave other work today and dress {o.Blocks} of them for [color=#e3a857]{o.Price:N0}[/color].", ("folk:havedressed", "Have it done", me.Coins >= o.Price))); }
    }
    /// <summary>What the ground under the player's own building costs, and what it would cost where they stand.</summary>
    void GroundRows(List<TownRow> rows, Settler me)
    {
        if (_realm.SteadOf(me) is { } st && (st.Rent > 0 || st.Owes >= 1))
            rows.Add(new($"What you have built stands on {st.Cells.Count} squares. {(st.Rent > 0 ? $"The village wants [color=#e3a857]{(st.Rent < 10 ? $"{st.Rent:0.#}" : $"{st.Rent:N0}")}[/color] a day for the ground, since whoever would have built there now walks further." : "No village wants anything for the ground.")}{(st.Owes >= 1 ? $" You owe [color=#c9a227]{st.Owes:N0}[/color]." : "")}{(st.Word.Length > 0 ? $"\n[color=#c9a227]{st.Word}[/color]" : "")}"));
        double here = _realm.GroundRent(MyPoint) * 10; if (here > 0) rows.Add(new($"[color=#998c75]Building here would cost about {(here < 10 ? $"{here:0.#}" : $"{here:N0}")} a day in ground rent for every ten squares. Beyond the last house ground is free.[/color]"));
    }
    /// <summary>The households what they built is in the way of: what each says, and a button to make it good.</summary>
    void WayRows(List<TownRow> rows, Settler me)
    {
        if (_realm.SteadOf(me) is not { } st) return; int down = _realm.PulledDown(me).Count;
        if (down > 0) rows.Add(new($"[color=#c9a227]{down} {(down == 1 ? "square" : "squares")} of what you built {(down == 1 ? "has" : "have")} been pulled down by people it stood in the way of.[/color]"));
        foreach (var h in st.Hinders)
        {
            var f = _realm.Families[h.Family]; string name = $"The {_realm.NameOf(f)} family of {_realm.Places[h.Place].Name}"; long owed = (long)System.Math.Ceiling(h.Owed);
            string says = h.Shut ? $"{name} cannot get out for what you have built." : h.Extra >= Realm.FeltFurther ? $"{name} walk [color=#e3a857]{h.Extra:N0} m[/color] further to the well round what you have built. That costs them {(h.ADay < 10 ? $"{h.ADay:0.#}" : $"{h.ADay:N0}")} a day in work not done.{(h.Told ? " They have told the village and will not deal with you." : " They ask you to take it away or pay for the trouble.")}" : $"{name} are still owed for the way you blocked{(h.Pulled > 0 ? $" and for pulling down {h.Pulled} {(h.Pulled == 1 ? "square" : "squares")} of it" : "")}.{(h.Told ? " They will not deal with you until it is paid." : "")}";
            rows.Add(owed >= 1 ? new(says, ($"folk:makegood:{h.Family}", $"Pay them {owed:N0}", me.Coins > 0)) : new(says));
        }
    }
    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? StoneDo(string what, System.Func<int, int> num, Point at) => what switch
    {
        "makegood" => _realm.MakeGood(_self!, num(2)) is > 0 and var paid ? $"You pay them {paid:N0}." : "You have nothing to pay them with.",
        "dress" => _realm.DressStone(_self!).Say,
        "havedressed" => _realm.HaveDressed(_self!, at) is > 0 and var n ? $"They sit down to it. You have {n} more blocks." : "Nobody has the time for it today.",
        _ => null
    };
}
