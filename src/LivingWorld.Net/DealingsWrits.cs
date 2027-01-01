using LivingWorld.Sim;
namespace LivingWorld.Net;

// Modular issuable papers UI: compose clauses (kind, bearer vs named, coins vs ware, amount, expiry, torn counterfoil stub)
// and present, verify against stubs, or forge copies with visible Palm.Paper / Does poses.
sealed partial class Dealings
{
    WritKind _writKind = WritKind.Receipt;
    bool _writNamed;
    int _writWare = -1; // -1 = coins, >= 0 = Ware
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

    internal void WritComposerRows(List<Line> lines)
    {
        var kinds = AvailableWrits();
        if (!kinds.Contains(_writKind)) _writKind = kinds[0];
        var nearPlayer = Near.Select(n => n.Deals).FirstOrDefault(d => d.Me != Me && _realm.Beside(Me, d.Me));
        bool needsNamed = _writKind == WritKind.Warrant;
        bool useNamed = needsNamed || (_writNamed && nearPlayer != null);

        string toLabel = useNamed
            ? (nearPlayer != null ? $"To: {_realm.PersonOf(nearPlayer.Me)?.Name ?? "nearby person"}" : "To: (stand beside person)")
            : "To: Bearer";
        string whatLabel = _writKind is WritKind.Deed or WritKind.SafeConduct
            ? ""
            : _writWare < 0 ? $", {_writAmount:N0} coins" : $", {_writAmount:N0} {Realm.Named((Ware)_writWare)}";
        string termLabel = _writDays <= 0 ? "permanent" : $"{_writDays}d";
        bool hasSheet = Me.Has(Ware.Hide) > 0 || Me.Has(Ware.Cloth) > 0;
        bool room = Me.Papers.Count + (_writStub ? 2 : 1) <= Realm.PapersAtMost;
        bool canIssue = hasSheet && room && (!needsNamed || nearPlayer != null);

        lines.Add(new(
            $"Compose paper: [color=#e3a857]{Realm.WritTitle(_writKind)}[/color] ({toLabel}{whatLabel}, {termLabel}, {(_writStub ? "with torn stub" : "no stub")}).",
            new Knob("writkind", "Next kind", kinds.Count > 1),
            new Knob("writto", useNamed ? "Make to bearer" : "Name person beside you", !needsNamed && nearPlayer != null),
            new Knob("writwhat", _writWare < 0 ? "Use ware" : "Use coins", _writKind is WritKind.Release or WritKind.Receipt or WritKind.Contract),
            new Knob("writamt:-1", "Less", _writAmount > 1 && _writKind is not (WritKind.Deed or WritKind.SafeConduct)),
            new Knob("writamt:1", "More", _writKind is not (WritKind.Deed or WritKind.SafeConduct)),
            new Knob("writdays", $"Term ({termLabel})", _writKind != WritKind.Deed),
            new Knob("writstub", _writStub ? "No stub" : "Tear stub", true),
            new Knob("writissue", $"Issue {Realm.WritTitle(_writKind)}", canIssue)));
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
            case "writkind":
            {
                var kinds = AvailableWrits();
                int idx = kinds.IndexOf(_writKind);
                _writKind = kinds[(idx + 1) % kinds.Count];
                if (_writWare >= 0 && _writKind is not (WritKind.Release or WritKind.Receipt or WritKind.Contract)) _writWare = -1;
                return $"Paper kind: {Realm.WritTitle(_writKind)}.";
            }
            case "writto":
                _writNamed = !_writNamed;
                return _writNamed ? "The paper will name the person standing beside you." : "The paper will run to any bearer.";
            case "writwhat":
            {
                if (_writWare < 0)
                {
                    var chest = _realm.Chests.Where(c => c.Keeper == Me).OrderBy(c => Map.Distance(c.At, at)).FirstOrDefault();
                    var pick = Enum.GetValues<Ware>().FirstOrDefault(w => !Callings.Service(w) && (Me.Has(w) > 0 || chest?.Has(w) > 0), Ware.Grain);
                    _writWare = (int)pick;
                    _writAmount = Math.Clamp(_writAmount, 1, 20);
                }
                else
                {
                    var wares = Enum.GetValues<Ware>().Where(w => !Callings.Service(w) && (Me.Has(w) > 0 || _realm.Chests.Any(c => c.Keeper == Me && c.Has(w) > 0))).ToList();
                    int cur = wares.IndexOf((Ware)_writWare);
                    if (cur >= 0 && cur + 1 < wares.Count) _writWare = (int)wares[cur + 1];
                    else { _writWare = -1; _writAmount = 50; }
                }
                return _writWare < 0 ? "Denominated in coins." : $"Denominated in {Realm.Named((Ware)_writWare)}.";
            }
            case "writamt":
            {
                int dir = n(1);
                long step = _writWare >= 0 ? (dir > 0 ? 5 : -5) : (_writAmount >= 100 ? (dir > 0 ? 50 : -50) : (dir > 0 ? 10 : -10));
                _writAmount = Math.Clamp(_writAmount + step, 1, 100_000);
                return $"Amount set to {_writAmount:N0}.";
            }
            case "writdays":
                _writDays = _writDays switch { 0 => 7, 7 => 10, 10 => 30, _ => 0 };
                return _writDays == 0 ? "No expiry set." : $"Valid for {_writDays} days.";
            case "writstub":
                _writStub = !_writStub;
                return _writStub ? "Will tear off a matching counterfoil stub." : "Will issue as a single sheet with no stub.";
            case "writissue":
            {
                var nearPlayer = Near.Select(x => x.Deals).FirstOrDefault(d => d.Me != Me && _realm.Beside(Me, d.Me));
                Settler? subj = (_writKind == WritKind.Warrant || _writNamed) ? nearPlayer?.Me : null;
                var res = _realm.IssueWrit(Me, _writKind, at, subj, _writWare, _writAmount, _writDays, _writStub);
                if (res.Done) { Hold(Palm.Paper); Bend(Does.Knead); }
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
