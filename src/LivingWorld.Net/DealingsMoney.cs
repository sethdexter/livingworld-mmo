using System.Text.RegularExpressions;
using LivingWorld.Sim;
namespace LivingWorld.Net;

// What is in a purse, and what can be done with it: weighed, clipped, melted, struck, buried, lent, left with a keeper. The rules are in RealmCoinage.cs and RealmDebts.cs.
sealed partial class Dealings
{
    /// <summary>They are seen at it only if something came of it.</summary>
    string Bent(Does work, Func<string> act) { double left = Me.DayLeft(_realm.Day); long had = Me.Coins; string said = act(); if (Me.DayLeft(_realm.Day) < left || Me.Coins != had) Bend(work, 4000); return said; }
    /// <summary>Where nobody has struck coin yet people pay in goods, and every price is said so.</summary>
    string InKind(string s) => s.Contains("coin") && !_realm.PaysInCoin(At) ? Told_().Replace(Worth_().Replace(s, "worth"), "$1$2 worth of goods").Replace(" coins", " goods") : s;
    [GeneratedRegex(@"([\d,]+)(\[/color\])? coins\b")] private static partial Regex Told_(); [GeneratedRegex(@"coins' worth")] private static partial Regex Worth_();
    Sheet InKind(Sheet s) => _realm.PaysInCoin(At) || _page.StartsWith("purse") ? s : s with { Note = InKind(s.Note), Lines = s.Lines.Select(l => new Line(InKind(l.Text), l.Knobs.Select(k => k with { Label = InKind(k.Label) }).ToArray())).ToArray(), Box = s.Box is { } b ? b with { Says = InKind(b.Says), InKind = true, Pledges = b.Pledges.Select(p => p with { Name = InKind(p.Name), Worth = InKind(p.Worth) }).ToArray() } : null };
    Palm PaysWith => _realm.PaysInCoin(At) ? Palm.Coins : Palm.Goods;

    Sheet PursePage()
    {
        _realm.SortPurse(Me, At); var lines = new List<Line>(); bool forge = _realm.AtForge(Me, At), tool = Me.HasTool(Ware.Shears); int i = 0;
        foreach (var l in Me.Purse)
        {
            int n = i++; var knobs = new List<Knob>(); if (n > 0) knobs.Add(new($"payfirst:{n}", "Pay with this first", true));
            if (l.Goods) knobs.Add(new($"unpack:{l.Of}", "Take one out for the pack", true)); if (l.Coin) { knobs.Add(new($"clip:{n}", "Clip the edges", tool)); knobs.Add(new($"melt:{n}", "Melt it for the silver", true)); }
            lines.Add(new(Large(_realm.Tells(Me, l)) + ".", knobs.ToArray()));
        }
        for (int k = 0; k < Me.Refused.Count; k++) lines.Add(new($"[color=#d08770]Nobody here takes these:[/color] {_realm.Tells(Me, Me.Refused[k])}.", new Knob($"meltbad:{k}", "Melt it for the silver", true)));
        if (lines.Count == 0) lines.Add(new("Your purse is empty."));
        lines.Add(new(Me.KnowsCoin ? "You have weighed so much coin that you see a bad one at a glance." : "To know good coin from bad you have to weigh it and bite it. Whoever has done it often enough sees it at a glance.", new Knob("weigh", "Weigh and bite it", Me.Purse.Concat(Me.Refused).Any(l => l.Coin && !l.Weighed)), new Knob("wary", Me.Wary ? "Take coin as it comes" : "Look at every coin you are given", true)));
        foreach (var w in new[] { Ware.Cloth, Ware.Hide }) if (Me.Has(w) > 0) lines.Add(new($"You have {Realm.Counted(Me.Has(w), w)} in your pack.", new Knob($"putaway:{(int)w}", "Put one by as money", true)));
        if (forge)
        {
            lines.Add(new("This is your own forge. Silver can be struck here, a quarter of a day and a measure of charcoal at a time. The less silver in a coin the more of them there are, until people weigh them.", new Knob("strike:95:-1", "Strike full weight", true), new Knob("strike:80:-1", "Four parts silver in five", true), new Knob("strike:60:-1", "Three parts in five", true)));
            foreach (int id in Me.Purse.Concat(Me.Refused).Where(l => l.Coin && !l.False && _realm.Mints[l.Mint].Keeper != Me).Select(l => l.Mint).Distinct()) lines.Add(new(Faint($"You have coin of {_realm.Mints[id].Name} to copy the stamp from. It is against the law, if anybody sees."), new Knob($"strike:50:{id}", "Strike false ones, half silver", true)));
        }
        if (_realm.SeamAt(At) != null) lines.Add(new("There is ore in the rock here, and a little silver with it.", new Knob("mineore", "Dig for a quarter of the day", true)));
        lines.Add(new("Money is safe in the ground as long as nobody sees where the earth was turned.", new Knob("bury:50", "Bury 50", Me.Coins >= 50), new Knob("bury:200", "Bury 200", Me.Coins >= 200), new Knob("bury:1000000", "Bury all of it", Me.Coins > 0), new Knob("digup", "Dig here", true)));
        foreach (var h in _realm.Hoards.Where(h => h.Of == Me)) lines.Add(new(Faint($"You have {h.Coins:N0} buried {Map.Distance(h.At, At):N0} m from here.")));
        foreach (var l in _realm.Loans.Where(l => l.Who == Me)) lines.Add(new($"You owe the {_realm.NameOf(_realm.Families[l.Family])} family of {_realm.Places[_realm.Families[l.Family].Place].Name} {l.Sum:N0}, {(l.Due >= _realm.Day ? $"within {l.Due - _realm.Day} days" : "today")}.{(l.Count > 0 ? $" They hold {Realm.Counted(l.Count, l.Pledge)} until then." : " They have your word for it.")}"));
        var here = _realm.PlaceAt(At, 400); if (here != null) foreach (var x in _realm.Mints.Where(x => here.Market.HasSeen(x))) lines.Add(new(Faint($"In {here.Name} the coin of {x.Name} is {(here.Market.TrustIn(x) switch { < Realm.TakesAbove => "refused", < 0.5 => "taken with a frown", < 0.75 => "taken", _ => "trusted" })}.{(x.Shut ? " It is forbidden to strike." : "")}")));
        return new("Your purse", _realm.PaysInCoin(At) ? $"{Me.Coins:N0} coins." : $"Goods and silver worth {Me.Coins:N0}. Nobody around here has struck enough coin to pay with, so people trade in goods.", lines.ToArray());
    }

    /// <summary>What a household would do about money: lend, borrow, keep it for them.</summary>
    void MoneyRows(List<Line> lines, int family)
    {
        lines.Add(new("", new Knob("purse", "Look in your purse", true)));
        if (_realm.LoanWith(Me, family) is { } l) lines.Add(new($"You owe them {l.Sum:N0} within {Math.Max(0, l.Due - _realm.Day)} days.", new Knob($"repay:{family}", "Pay it back", Me.Coins >= l.Sum)));
        else
        {
            var may = Enum.GetValues<Ware>().Select(w => (W: w, N: Callings.Service(w) ? 0 : _realm.WouldLend(Me, family, w))).Where(x => x.N >= 20).OrderByDescending(x => x.N).Take(2).Select(x => new Knob($"borrow:{family}:{(int)x.W}", $"Borrow {x.N:N0} against your {Realm.Named(x.W)}", true)).ToList(); long word = _realm.WouldLend(Me, family, null); if (word > 0) may.Add(new($"borrow:{family}:-1", $"Borrow {word:N0} on your word", true));
            if (may.Count > 0) lines.Add(new(Faint($"They have money to lend, for one in ten on top within {Realm.LoanDays} days."), may.ToArray()));
        }
        if (_realm.KeepsMoney(family) && Me.Coins >= Realm.KeepersCut) lines.Add(new(Faint("They keep money for others, and give a paper for it. If they spend it, that is all you have."), new[] { 100L, 500, Me.Coins }.Where(n => n <= Me.Coins && n >= Realm.KeepersCut).Distinct().Select(n => new Knob($"keep:{family}:{n}", $"Leave {n:N0} with them", true)).ToArray()));
        if (_realm.WouldBorrow(Me, family) is >= 20 and var n1) lines.Add(new(Faint("They have run short, and would borrow."), new Knob($"lend:{family}", $"Lend them {n1:N0}", true)));
        foreach (var p in Me.Papers.Where(p => p.Owes == family + 1)) lines.Add(new(_realm.Reads(Me, p), new Knob($"present:{p.Id}", "Hand it to them to be paid", true)));
    }

    /// <summary>What a button about money does. Null if it is none of these.</summary>
    string? MoneyDo(string what, Func<int, int> N, Point at)
    {
        string Shown(string said, Palm? palm = null) { Hold(palm ?? PaysWith); return said; }
        switch (what)
        {
            case "purse": Open("purse"); return "";
            case "weigh": return Shown(_realm.WeighPurse(Me), Palm.Coins);
            case "wary": _realm.BeWary(Me, !Me.Wary); return Me.Wary ? "You will look at every coin, and hand back what is light." : "You will take coin as it comes.";
            case "payfirst": return _realm.PayFirstWith(Me, N(1)) ? "" : "That has changed.";
            case "unpack": return Shown(_realm.Unpack(Me, at, (Ware)N(1)), Palm.Goods);
            case "putaway": return Shown(_realm.PutAway(Me, at, (Ware)N(1)), Palm.Goods);
            case "clip": return Shown(Bent(Does.Saw, () => _realm.Clip(Me, N(1))), Palm.Coins);
            case "melt": return Bent(Does.Hammer, () => N(1) < Me.Purse.Count ? _realm.Melt(Me, at, Me.Purse[N(1)]) : "That has changed.");
            case "meltbad": return Bent(Does.Hammer, () => N(1) < Me.Refused.Count ? _realm.Melt(Me, at, Me.Refused[N(1)]) : "That has changed.");
            case "strike": return Bent(Does.Hammer, () => _realm.StrikeCoin(Me, at, N(1) / 100.0, N(2) >= 0 && N(2) < _realm.Mints.Count ? _realm.Mints[N(2)] : null));
            case "mineore": return Bent(Does.Mine, () => _realm.Mines(Me, at, Saw()));
            case "bury": return Bent(Does.Fork, () => _realm.Bury(Me, at, N(1)));
            case "digup": return Bent(Does.Fork, () => _realm.DigUp(Me, at));
            case "borrow": return Shown(_realm.Borrow(Me, N(1), N(2) < 0 ? null : (Ware)N(2)));
            case "repay": return Shown(_realm.Repay(Me, N(1)));
            case "keep": return Shown(_realm.Deposit(Me, N(1), N(2)));
            case "lend": return Shown(_realm.Lend(Me, N(1)));
            case "present": return Shown(_realm.Present(Me, N(1)), Palm.Paper);
            case "judge": return Shown(_realm.Judged(Me, N(1), N(2)), Palm.Paper);
            case "forgedebt": return Shown(_realm.ForgePromise(Me, N(1)), Palm.Paper);
            case "weighs": return Near.FirstOrDefault(n => n.Id == N(1)).Deals is { } them && them.Partner == this ? Shown(_realm.Weighs(Me, them.Me, them._swap.Coins), Palm.Coins) : "They have put nothing down.";
        }
        return null;
    }
}
