using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// Whom a village is looking for, what bringing them in is worth, and bringing them in. The rules are in RealmBounty.
public partial class RealmMain
{
    bool WantedPage(List<TownRow> rows, out string title, out string note)
    {
        title = note = ""; if (_realm.PlaceAt(MyPoint) is not { } s) return false; var me = _self!; var all = _realm.WantedIn(s.Id);
        title = $"Looked for at {s.Name}"; note = all.Count == 0 ? $"{s.Name} is looking for nobody." : "Whoever brings one of them in has the village's part of what they pay. Those they harmed have their loss back first, so somebody with an empty purse is worth nothing. Nobody is brought in who can still walk away.";
        for (int i = 0; i < all.Count; i++)
        {
            var (who, price, what) = all[i];
            if (who == me) { rows.Add(new($"You, for {what}. {s.Name} holds [color=#e3a857]{_realm.FineOn(me, s.Id):N0} coins[/color] against you.")); continue; }
            string? why = _realm.WhyNotBringIn(me, who, s.Id);
            rows.Add(new($"A stranger, for {what}. [color=#e3a857]{price:N0} coins[/color] of the fine to whoever brings them in, if they have it on them.{(why != null ? $"\n[color=#998c75]{why}[/color]" : "")}", ($"folk:bringin:{i}", "Hand them over", why == null)));
        }
        return true;
    }

    /// <summary>What a button on that page does. Null if it is none of these.</summary>
    string? WantedDo(string what, Func<int, int> N, Point at)
    {
        if (what != "bringin") return null; var me = _self!; if (_realm.PlaceAt(at) is not { } s) return ""; var all = _realm.WantedIn(s.Id); int i = N(2);
        return i >= 0 && i < all.Count && all[i].Who != me ? _realm.BringIn(me, all[i].Who, s.Id).Say : "";
    }
}
