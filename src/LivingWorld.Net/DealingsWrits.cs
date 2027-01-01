using LivingWorld.Sim;
namespace LivingWorld.Net;

// Modular issuable papers UI: dedicated multi-row WritPage ("writ") opened from CarriedPage ("On you")
// to compose clauses (kind, bearer vs named person/known fugitive, coins vs ware, amount, expiry, torn counterfoil stub),
// plus buttons on carried writs to present, verify against stubs, or forge copies with visible Palm.Paper / Does poses.
sealed partial class Dealings
{
    WritKind _writKind = WritKind.Receipt;
    int _writTargetSettler = -1; // -1 = bearer, >= 0 = index into _realm.Settlers
    int _writWare = -1;          // -1 = coins, >= 0 = Ware
    long _writAmount = 50;
    int _writDays = 10;
    bool _writStub = true;

    List<WritKind> AvailableWrits()
    {
        var list = new List<WritKind> { WritKind.Receipt, WritKind.Contract };
        if (_realm.Chests.Any(c => c.Keeper == Me)) list.Add(WritKind.Release);
        if (_realm.Chests.Any(c => c.Keeper == Me && Map.Distance(c.At, At) <= Chest.Near * 2) ||
            _realm.Booths.Any(b => b.Keeper == Me && b.Stands && (b.Plot == null || Map.Distance(b.Plot.Value, At) <= 12)))
            list.Add(WritKind.Deed);
        if (_realm.PlaceAt(At, 400) is { } s && _realm.HoldsAuthority(Me, s))
        {
            list.Add(WritKind.SafeConduct);
            list.Add(WritKind.Warrant);
            list.Add(WritKind.BountySlip);
        }
        return list;
    }

    /// <summary>Settlers eligible to be named on a writ without exposing unknown hooded strangers: nearby players, fugitives already named by the village, wrongdoers whose face we saw, and fellow townsfolk.</summary>
    List<(int Index, string Label)> NamedWritTargets()
    {
        var result = new List<(int Index, string Label)>();
        var seen = new HashSet<int>();
        var settlers = _realm.Settlers;
        int meIdx = settlers.ToList().IndexOf(Me);
        if (meIdx >= 0) seen.Add(meIdx);

        foreach (var (_, d) in Near)
        {
            if (d.Me == Me || !_realm.Beside(Me, d.Me)) continue;
            int idx = settlers.ToList().IndexOf(d.Me);
            if (idx >= 0 && seen.Add(idx))
                result.Add((idx, d.Me.Hooded ? "Hooded person beside you" : _realm.PersonOf(d.Me)?.Name ?? "Person beside you"));
        }

        var here = _realm.PlaceAt(At, 400);
        if (here != null)
        {
            foreach (var (who, _, _) in _realm.WantedIn(here.Id))
            {
                int idx = settlers.ToList().IndexOf(who);
                if (idx >= 0 && seen.Add(idx))
                    result.Add((idx, (_realm.PersonOf(who)?.Name ?? "Known offender") + " (wanted)"));
            }
        }

        for (int i = 0; i < settlers.Count && result.Count < 6; i++)
        {
            if (seen.Contains(i)) continue;
            var s = settlers[i];
            bool knownWrongdoer = Knows(s).Count > 0;
            bool localTownsperson = here != null && _realm.PersonOf(s) is { Family: >= 0 } soul && _realm.Families[soul.Family].Place == here.Id;
            if (knownWrongdoer || localTownsperson)
            {
                seen.Add(i);
                result.Add((i, _realm.PersonOf(s)?.Name ?? "Known person"));
            }
        }
        return result;
    }

    internal void WritComposerRows(List<Line> lines)
    {
        lines.Add(new(
            "Compose and issue a structured paper from standard clauses (receipt, contract, store release, deed, or village writ) on a hide or length of cloth.",
            new Knob("writdesk", "Issue a paper...", true)));
    }

    internal Sheet WritPage()
    {
        var kinds = AvailableWrits();
        if (!kinds.Contains(_writKind)) _writKind = kinds[0];
        if (_writWare >= 0 && _writKind is not (WritKind.Release or WritKind.Receipt or WritKind.Contract)) _writWare = -1;

        var targets = NamedWritTargets();
        bool needsNamed = _writKind == WritKind.Warrant;
        if (_writTargetSettler >= 0 && targets.All(t => t.Index != _writTargetSettler))
            _writTargetSettler = -1;
        if (needsNamed && _writTargetSettler < 0 && targets.Count > 0)
            _writTargetSettler = targets[0].Index;

        var rows = new List<Line>();

        // 1. Document kind row
        rows.Add(new(
            $"1. Kind of paper: [color=#e3a857]{Realm.WritTitle(_writKind)}[/color].",
            kinds.Select(k => new Knob($"writsetkind:{(int)k}", Large(Realm.WritTitle(k)), k != _writKind)).ToArray()));

        // 2. Bearer vs Named recipient / warrant subject row
        var toKnobs = new List<Knob>();
        if (!needsNamed)
            toKnobs.Add(new Knob("writsetto:-1", "To bearer", _writTargetSettler >= 0));
        foreach (var (idx, label) in targets)
            toKnobs.Add(new Knob($"writsetto:{idx}", label, _writTargetSettler != idx));

        string toDesc = _writTargetSettler >= 0
            ? targets.First(t => t.Index == _writTargetSettler).Label
            : needsNamed ? "[color=#d08770]none (stand beside suspect or name a known village offender)[/color]" : "any bearer";
        rows.Add(new($"2. Made out to: [color=#e3a857]{toDesc}[/color].", toKnobs.ToArray()));

        // 3. Denomination & amount rows (for writs carrying a sum or goods)
        if (_writKind is not (WritKind.Deed or WritKind.SafeConduct))
        {
            if (_writKind is WritKind.Release or WritKind.Receipt or WritKind.Contract)
            {
                var chest = _realm.Chests.Where(c => c.Keeper == Me).OrderBy(c => Map.Distance(c.At, At)).FirstOrDefault();
                var wares = Enum.GetValues<Ware>().Where(w => !Callings.Service(w) && (Me.Has(w) > 0 || chest?.Has(w) > 0)).Take(6).ToList();
                if (_writWare >= 0 && !wares.Contains((Ware)_writWare)) wares.Insert(0, (Ware)_writWare);
                var denomKnobs = new List<Knob> { new("writsetware:-1", "Coins", _writWare >= 0) };
                foreach (var w in wares)
                    denomKnobs.Add(new Knob($"writsetware:{(int)w}", Large(Realm.Named(w)), _writWare != (int)w));
                rows.Add(new($"3. Drawn in: [color=#e3a857]{(_writWare < 0 ? "coins" : Realm.Named((Ware)_writWare))}[/color].", denomKnobs.ToArray()));
            }

            string sumText = _writWare < 0 ? $"{_writAmount:N0} coins" : $"{_writAmount:N0} {Realm.Named((Ware)_writWare)}";
            Knob[] amtKnobs = _writWare < 0
                ? new[]
                {
                    new Knob("writdelta:-50", "-50", _writAmount > 1),
                    new Knob("writdelta:-10", "-10", _writAmount > 1),
                    new Knob("writdelta:10", "+10", _writAmount < 100_000),
                    new Knob("writdelta:50", "+50", _writAmount < 100_000),
                    new Knob("writdelta:250", "+250", _writAmount < 100_000),
                }
                : new[]
                {
                    new Knob("writdelta:-5", "-5", _writAmount > 1),
                    new Knob("writdelta:-1", "-1", _writAmount > 1),
                    new Knob("writdelta:1", "+1", _writAmount < 100_000),
                    new Knob("writdelta:5", "+5", _writAmount < 100_000),
                    new Knob("writdelta:20", "+20", _writAmount < 100_000),
                };
            rows.Add(new($"   Amount: [color=#e3a857]{sumText}[/color].", amtKnobs));
        }

        // 4. Term & counterfoil stub row
        string termLabel = _writKind == WritKind.Deed ? "permanent" : _writDays <= 0 ? "no expiry" : $"{_writDays} days";
        var termKnobs = new List<Knob>();
        if (_writKind != WritKind.Deed)
        {
            foreach (var (d, lbl) in new[] { (0, "No expiry"), (7, "7 days"), (10, "10 days"), (30, "30 days") })
                termKnobs.Add(new Knob($"writsetdays:{d}", lbl, _writDays != d));
        }
        termKnobs.Add(new Knob("writstub", _writStub ? "Single sheet (no stub)" : "Tear counterfoil stub", true));
        rows.Add(new($"4. Term & proof: [color=#e3a857]{termLabel}[/color], [color=#e3a857]{(_writStub ? "with torn counterfoil stub" : "no stub")}[/color].", termKnobs.ToArray()));

        // 5. Issue & back row
        bool hasSheet = Me.Has(Ware.Hide) > 0 || Me.Has(Ware.Cloth) > 0;
        bool room = Me.Papers.Count + (_writStub ? 2 : 1) <= Realm.PapersAtMost;
        bool hasRequiredSubject = !needsNamed || _writTargetSettler >= 0;
        bool canIssue = hasSheet && room && hasRequiredSubject;
        string note = !hasSheet ? "[color=#d08770]You need a hide or length of cloth for the sheet.[/color]"
            : !room ? "[color=#d08770]Your pack holds too many papers already.[/color]"
            : !hasRequiredSubject ? "[color=#d08770]An arrest warrant must name a suspect.[/color]"
            : "Takes one hide or length of cloth. With a quill or writing desk (or village office) it bears your wax seal.";

        rows.Add(new(
            note,
            new Knob("writissue", $"Issue {Realm.WritTitle(_writKind)}", canIssue),
            new Knob("carried", "Back to On you", true)));

        return new("Issue a paper", "Standard clauses bind stores, debts, titles, and village offices. An intercepted bearer paper pays whoever brings it; a torn counterfoil stub exposes forged copies.", rows.ToArray());
    }

    internal Knob[] WritPaperKnobs(Paper p)
    {
        if (p.WritKind == WritKind.None) return Array.Empty<Knob>();
        int meIdx = _realm.Settlers.ToList().IndexOf(Me);
        bool hasSheet = (Me.Has(Ware.Hide) > 0 || Me.Has(Ware.Cloth) > 0) && Me.Papers.Count < Realm.PapersAtMost;
        var knobs = new List<Knob>();
        if (!p.IsStub && !p.Redeemed)
            knobs.Add(new Knob($"presentwrit:{p.Id}", $"Present {Realm.WritTitle(p.WritKind)}", _realm.CanPresentWrit(Me, p, At)));
        if (!p.IsStub && p.StubNumber > 0)
            knobs.Add(new Knob($"matchstub:{p.Id}", $"Match stub #{p.StubNumber}", Me.Papers.Any(s => s.IsStub && s.StubNumber == p.StubNumber)));
        if (!p.IsStub && p.Hand >= 0 && p.Hand != meIdx)
            knobs.Add(new Knob($"forgewrit:{p.Id}", $"Copy {Realm.WritTitle(p.WritKind)}", hasSheet));
        return knobs.ToArray();
    }

    internal string? WritDo(string what, Func<int, int> n, Point at)
    {
        switch (what)
        {
            case "writsetkind":
            {
                var k = (WritKind)n(1);
                if (AvailableWrits().Contains(k)) _writKind = k;
                if (_writWare >= 0 && _writKind is not (WritKind.Release or WritKind.Receipt or WritKind.Contract)) _writWare = -1;
                return $"Paper kind: {Realm.WritTitle(_writKind)}.";
            }
            case "writsetto":
            {
                int idx = n(1);
                _writTargetSettler = idx >= 0 && idx < _realm.Settlers.Count && NamedWritTargets().Any(t => t.Index == idx) ? idx : -1;
                return _writTargetSettler < 0 ? "Made out to any bearer." : "Named recipient set.";
            }
            case "writsetware":
            {
                int w = n(1);
                if (w < 0) { _writWare = -1; _writAmount = Math.Max(10, _writAmount); return "Denominated in coins."; }
                if (w < Callings.Wares && !Callings.Service((Ware)w))
                {
                    _writWare = w;
                    _writAmount = Math.Clamp(_writAmount, 1, 20);
                    return $"Denominated in {Realm.Named((Ware)w)}.";
                }
                return null;
            }
            case "writdelta":
            {
                _writAmount = Math.Clamp(_writAmount + n(1), 1, 100_000);
                return $"Amount set to {_writAmount:N0}.";
            }
            case "writsetdays":
            {
                _writDays = Math.Clamp(n(1), 0, 365);
                return _writDays == 0 ? "No expiry set." : $"Valid for {_writDays} days.";
            }
            case "writstub":
                _writStub = !_writStub;
                return _writStub ? "Will tear off a matching counterfoil stub." : "Will issue as a single sheet with no stub.";
            case "writissue":
            {
                var targets = NamedWritTargets();
                Settler? subj = _writTargetSettler >= 0 && _writTargetSettler < _realm.Settlers.Count && targets.Any(t => t.Index == _writTargetSettler)
                    ? _realm.Settlers[_writTargetSettler]
                    : null;
                var res = _realm.IssueWrit(Me, _writKind, at, subj, _writWare, _writAmount, _writDays, _writStub);
                if (res.Done) { Hold(Palm.Paper); Bend(Does.Knead); Open("carried"); }
                return res.Say;
            }
            case "presentwrit":
            {
                var res = _realm.PresentWrit(Me, n(1), at);
                Hold(Palm.Paper); Bend(Does.Serve);
                return res.Say;
            }
            case "matchstub":
            {
                var p = Me.Papers.FirstOrDefault(x => x.Id == n(1));
                if (p == null) return "You carry no such paper.";
                Hold(Palm.Paper);
                return _realm.CompareWithStub(Me, p);
            }
            case "forgewrit":
            {
                var res = _realm.ForgeWrit(Me, n(1));
                if (res.Done) { Hold(Palm.Paper); Bend(Does.Knead); }
                return res.Say;
            }
        }
        return null;
    }
}
