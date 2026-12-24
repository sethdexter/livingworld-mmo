using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// The player's own workshops: the page for them, F at the bench, and the gear where it stands. The rules are in RealmBench.
public partial class RealmMain
{
    bool LookAtShop(Point at)
    {
        if (_realm.ShopAt(_self!, at) is not { } x) return false;
        _hand = Hand.Shop; var c = Callings.Of(x.Job)!; _prompt = Busy ? "" : x.Gear.Ready ? $"F  work as a {c.Name}  ·  K  your workshop" : $"F  work on {c.KitName}  ·  K  your workshop"; return true;
    }

    static string Stuffs(IEnumerable<(Ware W, double N)> all) => string.Join(", ", all.Select(k => $"{Math.Ceiling(k.N - 0.01):0} {Realm.Named(k.W)}"));

    void ShopPage(List<TownRow> rows, out string title, out string note)
    {
        var me = _self!; var at = MyPoint; title = "Your workshop"; double left = me.DayLeft(_realm.Day);
        note = left < 0.01 ? "You have done a day's work." : $"You could do {(left > 0.9 ? "a whole day's" : left > 0.6 ? "most of a day's" : left > 0.3 ? "half a day's" : "a little more")} work today."; rows.Add(new("", ("folk:morning", "Let the day go by until morning", _skip == null)));
        if (_realm.ShopAt(me, at) is { } x)
        {
            var c = Callings.Of(x.Job)!; double skill = me.CraftSkill(x.Job); title = $"Your workshop: {c.Name}";
            if (x.Lent >= 0)
            {
                string whose = _realm.NameOf(_realm.Families[x.Lent]); title = $"The {whose} family's workshop: {c.Name}"; bool paid = x.PaidOn == _realm.Day;
                if (paid) rows.Add(new($"You have {c.KitName} for today. A skilled hand makes {Stuffs(c.Makes)} in a day{(c.Takes.Length > 0 ? $" out of {Stuffs(c.Takes)}" : "")}. You are {(skill < 0.7 ? "a beginner" : skill < 0.95 ? "getting the hang of it" : "good at it")}.", ("folk:atwork", "Work (F)", left >= 0.01)));
                else if (_realm.BenchesToHire(me, at).Where(b => b.Family == x.Lent && b.Job == x.Job).ToList() is { Count: > 0 } again) rows.Add(new($"It stands idle today. They want [color=#e3a857]{again[0].Price:N0}[/color] for the day.", ($"folk:hirebench:{x.Lent}:{(int)x.Job}", "Hire it for today", me.Coins >= again[0].Price)));
                else rows.Add(new("[color=#998c75]They need it themselves today.[/color]"));
                var lying = Enum.GetValues<Ware>().Where(w => !Callings.Service(w) && x.Has(w) > 0).ToList(); if (lying.Count > 0) rows.Add(new($"By the bench: {string.Join(", ", lying.Select(w => $"{x.Has(w)} {Realm.Named(w)}"))}.", ("folk:clearbench", "Take it", lying.Any(w => me.RoomFor(w) > 0))));
                rows.Add(new("", ("folk:leaveshop", "Give it back", true))); return;
            }
            if (!x.Gear.Ready) { var lacks = Realm.Lacks(x); rows.Add(new(lacks.Count > 0 ? $"For {c.KitName} you still need {string.Join(", ", lacks.Select(k => $"{k.N} {Realm.Named(k.W)}"))}." : $"Everything for {c.KitName} is here. It takes some days to put together.", ("folk:atwork", "Work on it (F)", left >= 0.01))); }
            else
            {
                rows.Add(new($"You have {c.KitName}{(x.Gear.Worn >= 1 ? ", worn out" : x.Gear.Worn > 0.6 ? ", much worn" : "")}. A skilled hand makes {Stuffs(c.Makes)} in a day{(c.Takes.Length > 0 ? $" out of {Stuffs(c.Takes)}" : "")}. You are {(skill < 0.7 ? "a beginner" : skill < 0.95 ? "getting the hang of it" : "good at it")}.", ("folk:atwork", "Work (F)", left >= 0.01)));
                var lies = Enum.GetValues<Ware>().Where(w => !Callings.Service(w) && x.Has(w) > 0).ToList(); if (lies.Count > 0) rows.Add(new($"By the bench: {string.Join(", ", lies.Select(w => $"{x.Has(w)} {Realm.Named(w)}"))}.", ("folk:clearbench", "Take it", lies.Any(w => me.RoomFor(w) > 0))));
                // Somebody else at the bench: what lies there for them, what is in the till, and what a day is worth to you.
                var mine = c.Takes.Where(t => me.Has(t.W) > 0).ToList(); if (mine.Count > 0) rows.Add(new($"What lies by the bench is there for whoever works at it.", ("folk:layby", $"Lay your {string.Join(" and ", mine.Select(t => Realm.Named(t.W)))} by the bench", true)));
                long wants = _realm.HandAsks(x); string work = c.Takes.Length == 0 ? "" : _realm.WorkLaidBy(x) < 0.05 ? " Nothing lies by the bench for them to work with." : $" There is work for about {Math.Max(1, _realm.WorkLaidBy(x)):0} {(_realm.WorkLaidBy(x) < 1.5 ? "day" : "days")} by the bench.";
                rows.Add(new($"In the till for wages: [color=#e3a857]{x.Till:N0}[/color].", ("folk:benchtill:100", "Put in 100", me.Coins >= 100), ("folk:benchtill:1000", "Put in 1,000", me.Coins >= 1000), ("folk:benchtillout", "Take it out", x.Till > 0)));
                rows.Add(x.Most > 0 ? new($"You give up to [color=#e3a857]{x.Most:N0}[/color] for a day's help here.{work}{(x.Word.Length > 0 ? $"\n{x.Word}" : "")}", ($"folk:seekhand:{x.Most + Math.Max(1, x.Most / 5)}", "Offer more", true), ($"folk:seekhand:{x.Most - Math.Max(1, x.Most / 5)}", "Offer less", x.Most > 1), ("folk:seekhand:0", "Ask for nobody", true))
                    : new($"Nobody works here but you. The readiest in the village would want about [color=#e3a857]{wants:N0}[/color] for a day.{work}", ($"folk:seekhand:{wants + Math.Max(1, wants / 5)}", $"Offer up to {wants + Math.Max(1, wants / 5):N0} a day", true)));
                if (_realm.GearFetches(x) is { } bid) rows.Add(new($"The {_realm.NameOf(_realm.Families[bid.Family])} family need {c.KitName}, and give [color=#e3a857]{bid.Price:N0}[/color] for yours.", ("folk:sellshop", "Sell it", true)));
            }
            if (_realm.Guilds.FirstOrDefault(g => g.Job == x.Job && g.Market == _realm.Places[x.Place].Market.Id) is { } guild) rows.Add(new(guild == _realm.GuildOf(me) ? $"You are in the {c.Name}s' guild." : $"The {c.Name}s here keep a guild.", ("folk:guild", "See the guild", true)));
            else if (x.Gear.Ready && _realm.GuildOf(me) == null) rows.Add(new($"The {c.Name}s here keep no guild. You could ask who would put a chest together with you.", ("folk:callguild", "Call them together", true)));
            rows.Add(new("[color=#998c75]If you leave it, somebody in the village has the use of it.[/color]", ("folk:leaveshop", "Leave it for good", true))); return;
        }
        foreach (var (family, job, price) in _realm.BenchesToHire(me, at).Take(5)) rows.Add(new($"The {_realm.NameOf(_realm.Families[family])} family are not using {Callings.Of(job)!.KitName} today. They want [color=#e3a857]{price:N0}[/color] for the day.", ($"folk:hirebench:{family}:{(int)job}", "Hire it for today", me.Coins >= price)));
        foreach (var y in _realm.Benches.Where(b => b.Keeper == me)) rows.Add(new($"You have {(y.Lent >= 0 ? "the use of " : y.Gear.Ready ? "" : "the beginnings of ")}{Callings.Of(y.Job)!.KitName} in {_realm.Places[y.Place].Name}, {Map.Distance(y.At, at):N0} m from here."));
        string? no = _realm.NoShop(me, at); if (no != null) { rows.Add(new($"[color=#998c75]{no}[/color]")); return; }
        rows.Add(new("There is room for a workshop here. You can take over gear somebody has done with, or build your own."));
        foreach (var (family, job, price) in _realm.GearHere(me, at).GroupBy(g => g.Job).Select(g => g.First()).Take(6)) rows.Add(new($"The {_realm.NameOf(_realm.Families[family])} family have {Callings.Of(job)!.KitName} standing idle.", ($"folk:buygear:{family}:{(int)job}", $"Buy it for {price:N0}", me.Coins >= price)));
        foreach (var c in Realm.OwnCrafts) rows.Add(new($"{Large(c.Name)}: {c.KitName} takes {Stuffs(c.Kit)} and about {c.KitDays / 0.7:0} days.", ($"folk:beginshop:{(int)c.Job}", "Begin here", true)));
    }

    /// <summary>What a button on the workshop page does. Null if it is none of these.</summary>
    string? ShopDo(string what, Func<int, int> N, Point at)
    {
        var me = _self!; var x = _realm.ShopAt(me, at);
        switch (what)
        {
            case "beginshop": return _realm.BeginShop(me, at, (Job)N(2)) is { } b ? Realm.Lacks(b).Count == 0 ? "Everything is here. Now it has to be put together." : "The spot is yours. What you had with you is laid down." : "There is no room for it here.";
            case "buygear": return _realm.BuyGear(me, at, N(2), (Job)N(3)) != null ? "They help you carry it over. It is yours." : "They will not let it go now.";
            case "hirebench": return _realm.HireBench(me, at, N(2), (Job)N(3)) is { } theirs ? $"It is yours for today. It stands at their door, {Map.Distance(theirs.At, at):0} m from here." : "They will not lend it now.";
            case "callguild": { var (made, would, craft) = _realm.CallGuild(me, at); return made != null ? $"{would} of the {craft} families will keep a chest with you. The guild begins." : craft == 0 ? "Nobody else here follows the craft." : $"{(would == 0 ? "None" : $"Only {would}")} of the {craft} families would join. It takes three with you, and each has to be better off for it."; }
            case "atwork": ClosePage(); StartAtBench(); return "";
            case "layby": { int n = 0; if (x != null) foreach (var (w, _) in Callings.Of(x.Job)!.Takes) n += _realm.LayBy(me, at, w, me.Has(w)); return n > 0 ? "It lies by the bench." : "You have nothing for it with you."; }
            case "benchtill": return _realm.FillTill(me, at, N(2)) > 0 ? "It is in the till." : "You have not that much.";
            case "benchtillout": return _realm.FillTill(me, at, -(x?.Till ?? 0)) < 0 ? "You take it out again." : "The till is empty.";
            case "seekhand": return !_realm.SeekHand(me, at, N(2)) ? "That cannot be done here." : N(2) == 0 ? "You ask for nobody." : $"Word goes round that there is a day's work here for up to {N(2):N0}. Whoever wants it comes in the morning.";
            case "clearbench": return x != null && _realm.ClearBench(x) > 0 ? "It is in your pack." : "You cannot carry any more.";
            case "sellshop": return x != null && _realm.SellShop(x) ? "It has gone to somebody who needs it." : "They have found another.";
            case "leaveshop": { bool lent = x is { Lent: >= 0 }; if (x != null) _realm.LeaveShop(x); return lent ? "You give it back." : "You leave it to whoever has a use for it."; }
        }
        return null;
    }
    void StartAtBench() { if (Busy || Rooted) return; _tillingWhat = Hand.Shop; _tilling = TillSeconds; _me.Goal = null; _tillingAs = Clip.Knead; _me.Held = Tool.None; }

    // ---- the gear on the ground ----

    readonly Dictionary<int, KitBatch> _gearShown = new(); double _gearAt = -9;
    /// <summary>What stands in the player's workshops. It rises as it is built.</summary>
    void DrawGear()
    {
        if (_time < _gearAt + 1) return; _gearAt = _time; List<(int Piece, Point At, float Built)>? all = null;
        Ask(() => all = _realm.Benches.Select(b => { var c = Callings.Of(b.Job)!; double lacks = 0; for (int i = 0; i < c.Kit.Length; i++) lacks += b.Gear.In[i] / c.Kit[i].N / c.Kit.Length; return (_houses.Kit.Pieces.FindIndex(p => p.Name == c.Bench), b.At, b.Gear.Ready ? Kit.AllBuilt : (float)(0.12 + 0.3 * lacks + 0.7 * b.Gear.Built / c.KitDays)); }).ToList(), wait: false);
        if (all == null) return; foreach (var batch in _gearShown.Values) batch.Clear();
        foreach (var (piece, at, built) in all) { if (piece < 0) continue; if (!_gearShown.TryGetValue(piece, out var batch)) _gearShown[piece] = batch = new KitBatch(this, _houses.Kit.Pieces[piece].Mesh); batch.Put(new Transform3D(Basis.Identity, Main.V(at)), 0.5f, 1, built, 1); }
        foreach (var batch in _gearShown.Values) batch.Upload();
    }
}
