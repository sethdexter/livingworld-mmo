using LivingWorld.Sim;
namespace LivingWorld.Net;

// A workshop, the guilds, dressing stone, and coin put up against trolls. The rules are in RealmBench, RealmGuild, RealmBuilt and RealmMuster.
sealed partial class Dealings
{
    static string Stuffs(IEnumerable<(Ware W, double N)> all) => string.Join(", ", all.Select(k => $"{Math.Ceiling(k.N - 0.01):0} {Realm.Named(k.W)}"));

    void ShopPage(List<Line> rows, out string title, out string note)
    {
        var me = Me; var at = At; title = "Your workshop"; double left = me.DayLeft(_realm.Day);
        note = left < 0.01 ? "You have done a day's work." : $"You could do {(left > 0.9 ? "a whole day's" : left > 0.6 ? "most of a day's" : left > 0.3 ? "half a day's" : "a little more")} work today.";
        if (_realm.ShopAt(me, at) is { } x)
        {
            var c = Callings.Of(x.Job)!; double skill = me.CraftSkill(x.Job); title = $"Your workshop: {c.Name}";
            if (x.Lent >= 0)
            {
                string whose = _realm.NameOf(_realm.Families[x.Lent]); title = $"The {whose} family's workshop: {c.Name}"; bool paid = x.PaidOn == _realm.Day;
                if (paid) rows.Add(new($"You have {c.KitName} for today. A skilled hand makes {Stuffs(c.Makes)} in a day{(c.Takes.Length > 0 ? $" out of {Stuffs(c.Takes)}" : "")}. You are {(skill < 0.7 ? "a beginner" : skill < 0.95 ? "getting the hang of it" : "good at it")}.", ("atwork", "Work", left >= 0.01)));
                else if (_realm.BenchesToHire(me, at).Where(b => b.Family == x.Lent && b.Job == x.Job).ToList() is { Count: > 0 } again) rows.Add(new($"It stands idle today. They want [color=#e3a857]{again[0].Price:N0}[/color] for the day.", ($"hirebench:{x.Lent}:{(int)x.Job}", "Hire it for today", me.Coins >= again[0].Price)));
                else rows.Add(new("[color=#998c75]They need it themselves today.[/color]"));
                var lying = Enum.GetValues<Ware>().Where(w => !Callings.Service(w) && x.Has(w) > 0).ToList(); if (lying.Count > 0) rows.Add(new($"By the bench: {string.Join(", ", lying.Select(w => $"{x.Has(w)} {Realm.Named(w)}"))}.", ("clearbench", "Take it", lying.Any(w => me.RoomFor(w) > 0))));
                rows.Add(new("", ("leaveshop", "Give it back", true))); return;
            }
            if (!x.Gear.Ready) { var lacks = Realm.Lacks(x); rows.Add(new(lacks.Count > 0 ? $"For {c.KitName} you still need {string.Join(", ", lacks.Select(k => $"{k.N} {Realm.Named(k.W)}"))}." : $"Everything for {c.KitName} is here. It takes some days to put together.", ("atwork", "Work on it", left >= 0.01))); }
            else
            {
                rows.Add(new($"You have {c.KitName}{(x.Gear.Worn >= 1 ? ", worn out" : x.Gear.Worn > 0.6 ? ", much worn" : "")}. A skilled hand makes {Stuffs(c.Makes)} in a day{(c.Takes.Length > 0 ? $" out of {Stuffs(c.Takes)}" : "")}. You are {(skill < 0.7 ? "a beginner" : skill < 0.95 ? "getting the hang of it" : "good at it")}.", ("atwork", "Work", left >= 0.01)));
                var lies = Enum.GetValues<Ware>().Where(w => !Callings.Service(w) && x.Has(w) > 0).ToList(); if (lies.Count > 0) rows.Add(new($"By the bench: {string.Join(", ", lies.Select(w => $"{x.Has(w)} {Realm.Named(w)}"))}.", ("clearbench", "Take it", lies.Any(w => me.RoomFor(w) > 0))));
                if (_realm.GearFetches(x) is { } bid) rows.Add(new($"The {_realm.NameOf(_realm.Families[bid.Family])} family need {c.KitName}, and give [color=#e3a857]{bid.Price:N0}[/color] for yours.", ("sellshop", "Sell it", true)));
            }
            if (_realm.Guilds.FirstOrDefault(g => g.Job == x.Job && g.Market == _realm.Places[x.Place].Market.Id) is { } guild) rows.Add(new(guild == _realm.GuildOf(me) ? $"You are in the {c.Name}s' guild." : $"The {c.Name}s here keep a guild.", ("guild", "See the guild", true)));
            else if (x.Gear.Ready && _realm.GuildOf(me) == null) rows.Add(new($"The {c.Name}s here keep no guild. You could ask who would put a chest together with you.", ("callguild", "Call them together", true)));
            rows.Add(new("[color=#998c75]If you leave it, somebody in the village has the use of it.[/color]", ("leaveshop", "Leave it for good", true))); return;
        }
        foreach (var (family, job, price) in _realm.BenchesToHire(me, at).Take(5)) rows.Add(new($"The {_realm.NameOf(_realm.Families[family])} family are not using {Callings.Of(job)!.KitName} today. They want [color=#e3a857]{price:N0}[/color] for the day.", ($"hirebench:{family}:{(int)job}", "Hire it for today", me.Coins >= price)));
        foreach (var y in _realm.Benches.Where(b => b.Keeper == me)) rows.Add(new($"You have {(y.Lent >= 0 ? "the use of " : y.Gear.Ready ? "" : "the beginnings of ")}{Callings.Of(y.Job)!.KitName} in {_realm.Places[y.Place].Name}, {Map.Distance(y.At, at):N0} m from here."));
        string? no = _realm.NoShop(me, at); if (no != null) { rows.Add(new($"[color=#998c75]{no}[/color]")); return; }
        rows.Add(new("There is room for a workshop here. You can take over gear somebody has done with, or build your own."));
        foreach (var (family, job, price) in _realm.GearHere(me, at).GroupBy(g => g.Job).Select(g => g.First()).Take(6)) rows.Add(new($"The {_realm.NameOf(_realm.Families[family])} family have {Callings.Of(job)!.KitName} standing idle.", ($"buygear:{family}:{(int)job}", $"Buy it for {price:N0}", me.Coins >= price)));
        foreach (var c in Realm.OwnCrafts) rows.Add(new($"{Large(c.Name)}: {c.KitName} takes {Stuffs(c.Kit)} and about {c.KitDays / 0.7:0} days.", ($"beginshop:{(int)c.Job}", "Begin here", true)));
    }

    /// <summary>What a button on the workshop page does. Null if it is none of these.</summary>
    string? ShopDo(string what, Func<int, int> N, Point at)
    {
        var me = Me; var x = _realm.ShopAt(me, at);
        switch (what)
        {
            case "beginshop": return _realm.BeginShop(me, at, (Job)N(1)) is { } b ? Realm.Lacks(b).Count == 0 ? "Everything is here. Now it has to be put together." : "The spot is yours. What you had with you is laid down." : "There is no room for it here.";
            case "buygear": return _realm.BuyGear(me, at, N(1), (Job)N(2)) != null ? "They help you carry it over. It is yours." : "They will not let it go now.";
            case "hirebench": return _realm.HireBench(me, at, N(1), (Job)N(2)) is { } theirs ? $"It is yours for today. It stands at their door, {Map.Distance(theirs.At, at):0} m from here." : "They will not lend it now.";
            case "callguild": { var (made, would, craft) = _realm.CallGuild(me, at); return made != null ? $"{would} of the {craft} families will keep a chest with you. The guild begins." : craft == 0 ? "Nobody else here follows the craft." : $"{(would == 0 ? "None" : $"Only {would}")} of the {craft} families would join. It takes three with you, and each has to be better off for it."; }
            case "atwork": Open(""); Begin(Busy.Craft, _clock, SpellSeconds); return "";
            case "clearbench": return x != null && _realm.ClearBench(x) > 0 ? "It is in your pack." : "You cannot carry any more.";
            case "sellshop": return x != null && _realm.SellShop(x) ? "It has gone to somebody who needs it." : "They have found another.";
            case "leaveshop": { bool lent = x is { Lent: >= 0 }; if (x != null) _realm.LeaveShop(x); return lent ? "You give it back." : "You leave it to whoever has a use for it."; }
        }
        return null;
    }

    // ---- guilds ----

    bool GuildPage(List<Line> rows, out string title, out string note)
    {
        title = note = ""; if (_realm.PlaceAt(At) is not { } s) return false; var me = Me; var seat = _realm.Places[s.Market.Seat]; title = $"Guilds around {seat.Name}";
        note = "People of one craft keep a chest together when each of them is better off for it. It pays when somebody is sick or has no gear. They do not sell under each other, and they show each other how.";
        foreach (var g in _realm.Guilds.Where(g => g.Market == s.Market.Id).OrderByDescending(g => _realm.GuildOf(me) == g).ThenByDescending(g => g.Fellows.Count))
        {
            var c = Callings.Of(g.Job)!; bool mine = _realm.GuildOf(me) == g; int years = (_realm.Day - g.Begun) / World.DaysPerYear; string? no = _realm.NotInGuild(me, g);
            string text = $"{Large(c.Name)}s: {g.Fellows.Count} in it{(years > 0 ? $", for {years} {(years == 1 ? "year" : "years")}" : ", newly begun")}. [color=#e3a857]{g.Chest:N0}[/color] in the chest, and each puts in {g.Due:N0} every thirty days.{(g.Least >= 1 ? $" Nobody sells {Realm.Named(c.Makes[0].W)} for less than {Math.Ceiling(g.Least):0}." : "")}";
            if (!mine) { rows.Add(new($"{text}{(no != null ? $" [color=#998c75]{no}[/color]" : "")}", ("joinguild:" + g.Id, $"Join for {g.Due:N0}", no == null))); continue; }
            long gives = _realm.GuildGives(me); rows.Add(new(text + " You are one of them.", ("askguild", gives > 0 ? $"Ask for {gives:N0} towards new gear" : "Ask for help", gives > 0), ("leaveguild", "Leave it", true)));
        }
        if (rows.Count == 0) rows.Add(new("No craft here has a guild."));
        return true;
    }
    /// <summary>What a button on that page does. Null if it is none of these.</summary>
    string? GuildDo(string what, Func<int, int> N) => what switch
    {
        "joinguild" => _realm.Guilds.FirstOrDefault(g => g.Id == N(1)) is { } g && _realm.JoinGuild(Me, g) ? "They shake your hand. You are one of them." : "They will not have you.",
        "leaveguild" => _realm.LeaveGuild(Me) ? "You leave the guild. What you put in stays in the chest." : "",
        "askguild" => _realm.AskGuild(Me) is > 0 and var n ? $"They give you {n:N0} from the chest." : "There is nothing in it for you now.",
        _ => null
    };

    // ---- against the trolls ----

    bool MusterPage(List<Line> rows, out string title, out string note)
    {
        title = note = ""; if (_realm.PlaceAt(At) is not { } s) return false; var me = Me; title = $"Trolls near {s.Name}"; note = "Nobody is sent. People go when the coin and what they fear outweigh the risk. Each gets what they asked for, and all who were there share what is over and what they find in a camp.";
        foreach (var (clan, road, _, at) in _realm.Threats(s.Id))
        {
            var m = _realm.MusterFor(s.Id, clan, road); var c = _realm.Clans[clan]; string key = $"{clan}:{(road ? 1 : 0)}", what = $"{(road ? $"{c.Name}'s trolls are watching a road" : $"{c.Name}'s camp")}, {Map.Distance(at, s.Centre) / 1000:0.0} km off.";
            if (m == null) { rows.Add(new(what, ($"callout:{key}:0", "Ask who would go", true), ($"callout:{key}:500", "Put up 500", me.Coins >= 500))); continue; }
            long mine = m.Gifts.Where(g => g.Who == me).Sum(g => g.Coins); var row = new List<Knob>();
            string state = m.Out >= 0 ? $"{m.Party.Count} {(m.Party.Count == 1 ? "goes" : "go")} {(m.Out > _realm.Day - 1 ? "in the morning" : "today")}. They mean to be there at {m.Hour}:00."
                : m.Asks < 0 ? $"It wants about {m.Wants} people, and there are not that many here who would go for any money." : m.Asks == 0 ? "Enough people would go for nothing, to be rid of them." : $"{(m.Willing == 0 ? "Nobody" : m.Willing)} would go for that. It wants about {m.Wants}, and they would come for [color=#e3a857]{m.Asks:N0}[/color] in all.";
            if (m.Out < 0) { long lacks = Math.Max(0, m.Asks - m.Purse); if (lacks > 0) row.Add(($"callout:{key}:{lacks}", $"Put up the {lacks:N0} it lacks", me.Coins >= lacks)); row.Add(($"callout:{key}:500", "Put up 500", me.Coins >= 500)); if (mine > 0) row.Add(($"takeback:{key}", $"Take back your {mine:N0}", true)); }
            rows.Add(new($"{what} There are said to be {_realm.SaidToBe(m)} of them. [color=#e3a857]{m.Purse:N0}[/color] coins lie ready. {state}", row.ToArray()));
        }
        if (rows.Count == 0) rows.Add(new("Nobody has seen any trolls within a day's walk."));
        return true;
    }
    /// <summary>What a button on that page does. Null if it is none of these.</summary>
    string? MusterDo(string what, Func<int, int> N, Point at)
    {
        if (what is not ("callout" or "takeback")) return null; var me = Me; if (_realm.PlaceAt(at) is not { } s) return ""; var m = _realm.MusterFor(s.Id, N(1), N(2) == 1);
        switch (what)
        {
            case "callout": return _realm.CallOut(me, at, N(1), N(2) == 1, N(3)) == null ? "Nobody will hear of it." : N(3) > 0 ? $"{N(3):N0} coins are put up. People will sleep on it." : "The word goes round.";
            default: return m != null && _realm.TakeBack(me, m) ? "You have your coin back." : "It is too late for that.";
        }
    }


    // ---- stone ----

    void StoneRows(List<Line> rows)
    {
        var me = Me; int rough = me.Has(Stuff.Stone); if (rough < 1) return; bool tool = me.Has(Ware.Tool) > 0; double left = me.DayLeft(_realm.Day);
        rows.Add(new($"You carry {rough} rough stone. Dressed into blocks it builds walls and chimneys. {(tool ? "A whole day dresses about ten." : "[color=#998c75]You need a tool for that.[/color]")}", ("dress", "Dress stone for a while", tool && left >= 0.01)));
        if (_realm.DressingOffer(me, At) is { } o) { var p = _realm.Souls[o.Who]; rows.Add(new($"{p.Name} would leave other work today and dress {o.Blocks} of them for [color=#e3a857]{o.Price:N0}[/color].", ("havedressed", "Have it done", me.Coins >= o.Price))); }
    }
    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? StoneDo(string what, Point at) => what switch
    {
        "dress" => _realm.DressStone(Me).Say,
        "havedressed" => _realm.HaveDressed(Me, at) is > 0 and var n ? $"They sit down to it. You have {n} more blocks." : "Nobody has the time for it today.",
        _ => null
    };
}
