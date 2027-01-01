using LivingWorld.Sim;
namespace LivingWorld.Net;

// Rival faiths, preaching, shrines & tithes (§15), formal court trials & arson (§12).
// Kept in its own partial Dealings file so integration wires FaithRows, TrialRows, ArsonRows, and FaithTrialDo cleanly without merge conflicts.
sealed partial class Dealings
{
    int _draftTithe = 5;

    internal void FaithRows(List<Line> rows)
    {
        var here = _realm.PlaceAt(At, 400);
        bool atAltar = _realm.AtAltarOrShrine(Me, At);
        var myFaith = _realm.FaithOf(Me);

        if (myFaith == null && atAltar)
        {
            rows.Add(new(
                $"Stand at this altar to proclaim a new creed (tithe {_draftTithe}%).",
                new Knob("tithepct:-2", "Lower tithe", _draftTithe >= 2),
                new Knob("tithepct:5", "Raise tithe", _draftTithe <= 45),
                new Knob($"foundfaith:{_draftTithe}", $"Proclaim creed ({_draftTithe}% tithe)", true)));
        }
        else if (myFaith != null)
        {
            int followers = here == null ? 0 : here.Families.Count(i => !_realm.Families[i].Gone && _realm.Families[i].FaithIdPlusOne == myFaith.Id + 1);
            bool bannedHere = here != null && _realm.IsFaithBanned(myFaith, here.Id);
            bool founder = myFaith.FounderSettlerPlusOne == _realm.Settlers.ToList().IndexOf(Me) + 1;
            var knobs = new List<Knob>();
            if (here != null)
                knobs.Add(new("preach", bannedHere ? "Preach in defiance" : "Preach here", Me.PreachedDayPlusOne != _realm.Day + 1 && Me.DayLeft(_realm.Day) >= 0.25 - 1e-6));
            if (founder)
            {
                knobs.Add(new("tithes", "Gather tithes", myFaith.TithedOn < 0 || _realm.Day - myFaith.TithedOn >= Realm.ServiceEvery));
                if (here != null && myFaith.Coffer > 0 && Me.Coins > 0)
                    knobs.Add(new("tithepoor:50", "Alms from coffer (50)", true));
            }
            rows.Add(new(
                $"Your creed: [color=#e3a857]{myFaith.Name}[/color] ({myFaith.Rite}), tithe {myFaith.TithePercent}%, coffer tally {myFaith.Coffer:N0}.{(here != null ? $" {followers} households follow it in {here.Name}{(bannedHere ? " (banned here)" : "")}." : "")}",
                knobs.ToArray()));
        }

        if (here != null)
        {
            foreach (var f in _realm.Faiths)
            {
                if (f == myFaith) continue;
                int count = here.Families.Count(i => !_realm.Families[i].Gone && _realm.Families[i].FaithIdPlusOne == f.Id + 1);
                if (count == 0 && f.Place != here.Id) continue;
                bool banned = _realm.IsFaithBanned(f, here.Id);
                bool canBan = !banned && (_realm.LedBy(Me) == here || myFaith != null && f.TithePercent >= 15 && here.Families.Count(i => !_realm.Families[i].Gone && _realm.Families[i].FaithIdPlusOne == myFaith.Id + 1) * 2 > Math.Max(1, here.Families.Count(i => !_realm.Families[i].Gone)));
                rows.Add(canBan
                    ? new($"Rival creed: {f.Name} ({f.TithePercent}% tithe, {count} households in {here.Name}).", new Knob($"banfaith:{f.Id}", $"Ban {f.Name} in {here.Name}", true))
                    : new($"Rival creed: {f.Name} ({f.TithePercent}% tithe, {count} households in {here.Name}{(banned ? ", banned" : "")})."));
            }
        }
    }

    internal void TrialRows(List<Line> rows, Settlement s)
    {
        if (_realm.FineOn(Me, s.Id) > 0) return;
        for (int i = 0; i < _realm.Settlers.Count; i++)
        {
            var them = _realm.Settlers[i];
            if (them == Me) continue;
            bool suspect = _realm.Wrongs.Any(c => c.By == them && !c.Settled && (c.Place == s.Id || c.Named.Contains(s.Id) || c.Told.Contains(s.Id) || c.Harmed == Me));
            var forgedPaper = Me.Papers.FirstOrDefault(p => p.Writer == i && (p.Forged || p.Seal >= 0 && p.Seal != p.Hand) || p.PactGuildPlusOne > 0 && (_realm.GuildOf(them)?.Id == p.PactGuildPlusOne - 1 || p.Writer == i || p.Hand == i));
            if (!suspect && forgedPaper == null) continue;

            var knobs = new List<Knob> { new($"trial:{i}:0", "Bring to trial", true) };
            foreach (var p in Me.Papers.Take(3))
                knobs.Add(new($"trial:{i}:{p.Id}", $"Trial with paper #{p.Id}", true));
            bool named = _realm.IsExiled(them, s.Id) || _realm.Wrongs.Any(c => c.By == them && !c.Settled && c.Named.Contains(s.Id)) || Knows(them).Count > 0 || !them.Hooded && Near.Any(n => n.Deals.Me == them);
            string accusedLabel = named && _realm.PersonOf(them) is { } person ? person.Name : forgedPaper != null ? $"whoever penned paper #{forgedPaper.Id}" : "the suspected wrongdoer";
            rows.Add(new($"Call a hearing in {s.Name} against {accusedLabel} to weigh witnesses, handwriting, and wax seals.", knobs.ToArray()));
        }
        foreach (int soulId in _realm.Wrongs.Where(c => !c.FrameCleared && c.FramedSoulPlusOne > 0 && (c.Place == s.Id || c.Told.Contains(s.Id))).Select(c => c.FramedSoulPlusOne - 1).Distinct())
        {
            if (soulId < 0 || soulId >= _realm.Souls.Count) continue;
            string name = _realm.Souls[soulId].Name;
            rows.Add(new($"{name} stands accused by witness sight in {s.Name}, though their kin say otherwise.", new Knob($"clearframed:{s.Id}:{soulId}", $"Clear framed villager: {name}", true)));
        }
    }

    internal void ArsonRows(List<Line> rows)
    {
        if (!Me.TorchLit) return;
        rows.Add(new("You hold a burning torch. Setting timber alight is arson, and flames rise for all to see.", new Knob("arson", "Set timber alight", true)));
    }

    internal string? FaithTrialDo(string what, Func<int, int> N, Point at)
    {
        switch (what)
        {
            case "tithepct":
                _draftTithe = Math.Clamp(_draftTithe + N(1), 0, 50);
                return $"Tithe set to {_draftTithe}%.";
            case "foundfaith":
            {
                string who = _realm.PersonOf(Me)?.Name ?? "Wanderer";
                var (made, say) = _realm.FoundFaith(Me, at, $"{who}'s Way", "keeping the sacred flame", N(1));
                if (made != null) Bend(Does.Serve, 4000);
                return say;
            }
            case "preach":
            {
                var (done, _, gathered, say) = _realm.Preach(Me, at);
                if (gathered.Count > 0) ToChapel(gathered, at, "Listens to the preaching");
                if (done || gathered.Count > 0) Bend(Does.Serve, 5000);
                return say;
            }
            case "tithes":
            {
                var (done, sum, _, say) = _realm.CollectTithes(Me, at);
                if (done && sum > 0) { Hold(PaysWith); Bend(Does.Serve); }
                return say;
            }
            case "tithepoor":
            {
                if (_realm.PlaceAt(at, 400) is not { } s) return "There is no village here.";
                var res = _realm.DistributeTithes(Me, s.Id, N(1), true);
                if (res.Done) { Hold(PaysWith); Bend(Does.Serve); }
                return res.Say;
            }
            case "banfaith":
            {
                if (_realm.PlaceAt(at, 400) is not { } s) return "There is no village here.";
                var res = _realm.BanFaith(Me, N(1), s.Id);
                if (res.Done) Bend(Does.Serve);
                return res.Say;
            }
            case "trial":
            {
                if (_realm.PlaceAt(at, 400) is not { } s) return "There is no village here.";
                int idx = N(1), paperId = N(2);
                if (idx < 0 || idx >= _realm.Settlers.Count) return "They are not here.";
                var paper = paperId > 0 ? Me.Papers.FirstOrDefault(p => p.Id == paperId) : null;
                if (paper != null) Hold(Palm.Paper);
                Bend(Does.Serve, 4000);
                var res = _realm.HoldTrial(Me, _realm.Settlers[idx], s.Id, paper);
                if (res.Convicted && res.Paid > 0 && paper == null) Hold(PaysWith);
                return res.Say;
            }
            case "clearframed":
            {
                var res = _realm.ClearFramedAtTrial(Me, N(1), N(2));
                if (res.Done) Bend(Does.Serve);
                return res.Say;
            }
            case "arson":
            {
                var deed = _realm.SetArson(Me, at, Saw(Stir.Loud));
                if (deed.Done) Bend(Does.Knead, 4000);
                return deed.Say;
            }
            default:
                return null;
        }
    }
}
