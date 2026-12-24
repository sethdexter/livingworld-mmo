using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// The guilds of a market: who is in them, what they hold to, and joining one. The rules are in RealmGuild.
public partial class RealmMain
{
    bool GuildPage(List<TownRow> rows, out string title, out string note)
    {
        title = note = ""; if (_realm.PlaceAt(MyPoint) is not { } s) return false; var me = _self!; var seat = _realm.Places[s.Market.Seat]; title = $"Guilds around {seat.Name}";
        note = "People of one craft keep a chest together when each of them is better off for it. It pays when somebody is sick or has no gear. They do not sell under each other, and they show each other how.";
        foreach (var g in _realm.Guilds.Where(g => g.Market == s.Market.Id).OrderByDescending(g => _realm.GuildOf(me) == g).ThenByDescending(g => g.Fellows.Count))
        {
            var c = Callings.Of(g.Job)!; bool mine = _realm.GuildOf(me) == g; int years = (_realm.Day - g.Begun) / World.DaysPerYear; string? no = _realm.NotInGuild(me, g);
            string text = $"{Large(c.Name)}s: {g.Fellows.Count} in it{(years > 0 ? $", for {years} {(years == 1 ? "year" : "years")}" : ", newly begun")}. [color=#e3a857]{g.Chest:N0}[/color] in the chest, and each puts in {g.Due:N0} every thirty days.{(g.Least >= 1 ? $" Nobody sells {Realm.Named(c.Makes[0].W)} for less than {Math.Ceiling(g.Least):0}." : "")}";
            if (!mine) { rows.Add(new($"{text}{(no != null ? $" [color=#998c75]{no}[/color]" : "")}", ("folk:joinguild:" + g.Id, $"Join for {g.Due:N0}", no == null))); continue; }
            long gives = _realm.GuildGives(me); rows.Add(new(text + " You are one of them.", ("folk:askguild", gives > 0 ? $"Ask for {gives:N0} towards new gear" : "Ask for help", gives > 0), ("folk:leaveguild", "Leave it", true)));
        }
        if (rows.Count == 0) rows.Add(new("No craft here has a guild."));
        return true;
    }
    /// <summary>What a button on that page does. Null if it is none of these.</summary>
    string? GuildDo(string what, Func<int, int> N) => what switch
    {
        "joinguild" => _realm.Guilds.FirstOrDefault(g => g.Id == N(2)) is { } g && _realm.JoinGuild(_self!, g) ? "They shake your hand. You are one of them." : "They will not have you.",
        "leaveguild" => _realm.LeaveGuild(_self!) ? "You leave the guild. What you put in stays in the chest." : "",
        "askguild" => _realm.AskGuild(_self!) is > 0 and var n ? $"They give you {n:N0} from the chest." : "There is nothing in it for you now.",
        _ => null
    };
}
