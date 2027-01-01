using LivingWorld.Sim;
namespace LivingWorld.Net;

// A workshop, the guilds, dressing stone, and coin put up against trolls. The rules are in RealmBench, RealmGuild, RealmBuilt and RealmMuster.
sealed partial class Dealings
{
    /// <summary>They are seen to walk to the chapel by, or to the priest, and stand before them.</summary>
    void ToChapel(List<int> come, Point at, string says)
    {
        var to = _realm.ChapelBy(at)?.Place.At ?? at;
        for (int k = 0; k < come.Count; k++) { double a = k * 2.4, r = 2 + 0.25 * k; _frames.Calls(come[k], new(to.X + r * Math.Cos(a), to.Y + r * Math.Sin(a)), to, "", says, "Goes home"); }
    }

    int _hwAngle;

    static string Stuffs(IEnumerable<(Ware W, double N)> all) => string.Join(", ", all.Select(k => $"{Realm.Counted(Math.Ceiling(k.N - 0.01), k.W)}"));

    void ShopPage(List<Line> rows, out string title, out string note)
    {
        var me = Me; var at = At; title = "Your workshop"; double left = me.DayLeft(_realm.Day) / Settler.ADay;
        note = left < 0.01 ? "You are exhausted." : $"You are {(left > 0.9 ? "fresh" : left > 0.6 ? "a little tired" : left > 0.3 ? "tired" : "nearly exhausted")}.";
        if (_realm.TableOf(me) is { } table)
        {
            rows.Add(new($"You are a priest. Every {Realm.ServiceEvery}th day you can hold a service at a chapel. Speak to people to bless, marry or bury. Offerings held: {table.Alms:N0}."));
            rows.Add(new(_realm.WhyNoService(me, at) ?? "The village will come.", ("service", "Hold the service", _realm.WhyNoService(me, at) == null), ("alms:1", "Give to the poor", table.Alms > 0), ("alms:0", "Give to the chapel", table.Alms > 0)));
        }
        if (_realm.ShopAt(me, at) is { } x)
        {
            var c = Realm.BenchOf(x.Job); double skill = me.CraftSkill(x.Job); title = $"Your workshop: {c.Name}";
            if (x.Lent >= 0)
            {
                string whose = _realm.Household(_realm.Families[x.Lent]); title = $"The workshop of {whose}: {c.Name}"; bool paid = x.PaidOn == _realm.Day;
                if (paid) rows.Add(new($"You have {c.KitName} for today. A skilled hand makes {Stuffs(c.Makes)} in a day{(c.Takes.Length > 0 ? $" out of {Stuffs(c.Takes)}" : "")}. You are {(skill < 0.7 ? "a beginner" : skill < 0.95 ? "getting the hang of it" : "good at it")}.", ("atwork", "Work", left >= 0.01)));
                else if (_realm.BenchesToHire(me, at).Where(b => b.Family == x.Lent && b.Job == x.Job).ToList() is { Count: > 0 } again) rows.Add(new($"It stands idle today. They want [color=#e3a857]{again[0].Price:N0}[/color] for the day.", ("benches", "Ask for it", true)));
                else rows.Add(new("[color=#998c75]They need it themselves today.[/color]"));
                var lying = Enum.GetValues<Ware>().Where(w => !Callings.Service(w) && x.Has(w) > 0).ToList(); if (lying.Count > 0) rows.Add(new($"By the bench: {string.Join(", ", lying.Select(w => $"{Realm.Counted(x.Has(w), w)}"))}.", ("clearbench", "Take it", lying.Any(w => me.RoomFor(w) > 0))));
                rows.Add(new("", ($"trade:{x.Lent}", $"Deal with {whose}", Within(x.Lent)), ("leaveshop", "Give it back", true))); return;
            }
            if (x.Job == Job.Healer && x.Gear.Ready)
            {
                rows.Add(new($"Your herb rack. With it you are a healer: with herbs on you, speak to the sick, or go up to a hurt player. {(skill < 0.7 ? "You are a beginner." : skill < 0.95 ? "You are getting the hang of it." : "You are good at it.")}"));
                rows.Add(new("", ("leaveshop", "Leave it for good", true))); return;
            }
            if (x.Plot is { } plot && x.Gear.Ready)
            {
                rows.Add(new($"Your plot: {plot.Size:0} square metres dug, {plot.Sown:0} planted, {Math.Floor(plot.Ripe):0} greens ready to pick. Each spell you pick, plant, water and weed, or dig more, as it wants. Greens to plant with are saved or bought.", ("atwork", "Work the plot", left >= 0.01)));
                rows.Add(new("", ("leaveshop", "Leave it for good", true))); return;
            }
            if (x.Job == Job.Scribe && x.Gear.Ready) { double hand = me.CraftSkill(Job.Scribe); rows.Add(new($"Your writing desk. With it you are a scribe: speak to people to write their letters and books. {(hand < 0.7 ? "You are a beginner." : hand < 0.95 ? "You are getting the hang of it." : "You write a good hand.")}")); rows.Add(new(_realm.WhyNoRecords(me, at) ?? "The village's records are due.", ("records", "Write up the records", _realm.WhyNoRecords(me, at) == null), ("leaveshop", "Leave it for good", true))); return; }
            if (x.Job == Job.Priest && x.Gear.Ready) { rows.Add(new("Your candle table.", ("leaveshop", "Leave it for good", true))); return; }
            if (!x.Gear.Ready) { var lacks = Realm.Lacks(x); rows.Add(new(lacks.Count > 0 ? $"For {c.KitName} you still need {string.Join(", ", lacks.Select(k => $"{Realm.Counted(k.N, k.W)}"))}." : $"Everything for {c.KitName} is here. It takes some days to put together.", ("atwork", "Work on it", left >= 0.01))); }
            else
            {
                rows.Add(new($"You have {c.KitName}{(x.Gear.Worn >= 1 ? ", worn out" : x.Gear.Worn > 0.6 ? ", much worn" : "")}. A skilled hand makes {Stuffs(c.Makes)} in a day{(c.Takes.Length > 0 ? $" out of {Stuffs(c.Takes)}" : "")}. You are {(skill < 0.7 ? "a beginner" : skill < 0.95 ? "getting the hang of it" : "good at it")}.", ("atwork", "Work", left >= 0.01)));
                if (me.Armour != Armour.None && me.ArmourLeft < Realm.Takes(me.Armour) && x.Job == (me.Armour == Armour.Padded ? Job.Tailor : Job.Smith)) rows.Add(new(_realm.WhyNoMending(me, at) ?? $"Your {Realm.Named(me.Armour)[2..]} has taken blows and can be mended here.", new Knob("mendarmour", "Mend it", _realm.WhyNoMending(me, at) == null)));
                // Work by their own hand, a piece at a time: what comes of it is what they did to it and when.
                var made = Realm.Handworks.Select((h, i) => (H: h, I: i)).Where(t => t.H.Craft == x.Job).ToList();
                if (me.Piece is { } piece)
                {
                    var done = new Knob("hwdone", piece.Of.Hot ? "Quench it" : "Call it done", !piece.InFire); rows.Add(piece.Of.Oven ? new(_realm.PieceInWords(me, _clock), piece.InFire ? new Knob("hwdone", "Take it out", true) : new Knob("hwfire:1", "Put it in the oven", true)) : piece.Of.Hot ? new(_realm.PieceInWords(me, _clock), piece.InFire ? new Knob("hwfire:0", "Draw it out", true) : new Knob("hwfire:1", "Back in the fire", true), done) : new(_realm.PieceInWords(me, _clock), done));
                    if (!piece.Of.Oven || !piece.InFire)
                    {
                        string angleWord = _hwAngle == 1 ? (piece.Of.Hot ? "draw on edge (faster, pulls line)" : "deep cut (faster, pulls line)") : _hwAngle == 2 ? "true the line (straightens bend)" : "flat and steady";
                        rows.Add(new($"Tool angle: [color=#e3a857]{angleWord}[/color].",
                            new Knob("hwangle:0", "Flat & steady", _hwAngle != 0 && !piece.InFire),
                            new Knob("hwangle:1", piece.Of.Hot ? "Draw on edge" : "Deep cut", _hwAngle != 1 && !piece.InFire),
                            new Knob("hwangle:2", "True the line", _hwAngle != 2 && !piece.InFire)));
                        for (int k = 0; k < piece.Of.Parts.Length; k++) rows.Add(new($"{(piece.Of.Hot ? "Strike" : "Work")} the {piece.Of.Parts[k].Part}:", new Knob($"hwhit:{k}:1", piece.Of.Hot ? "lightly" : "with care", !piece.InFire), new Knob($"hwhit:{k}:2", piece.Of.Hot ? "firmly" : "steadily", !piece.InFire), new Knob($"hwhit:{k}:3", piece.Of.Hot ? "hard" : "fast", !piece.InFire)));
                    }
                }
                else if (made.Count > 0) rows.Add(new("Make a thing with your own hands. What you do to it and when decides what it is worth; nothing tells you but the look of the piece.", made.Select(t => new Knob($"hwbegin:{t.I}", $"{t.H.Name}: {string.Join(", ", t.H.Takes.Select(k => Realm.Counted(k.N, k.W)))}", _realm.WhyNoHandwork(me, at, t.H, Hour) == null)).ToArray()));
                var lies = Enum.GetValues<Ware>().Where(w => !Callings.Service(w) && x.Has(w) > 0).ToList(); if (lies.Count > 0) rows.Add(new($"By the bench: {string.Join(", ", lies.Select(w => $"{Realm.Counted(x.Has(w), w)}"))}.", ("clearbench", "Take it", lies.Any(w => me.RoomFor(w) > 0))));
                // Somebody else at the bench: only when this place has shop status.
                if (x.Shop)
                {
                    var mine = c.Takes.Where(t => me.Has(t.W) > 0).ToList(); if (mine.Count > 0) rows.Add(new($"What lies by the bench is there for whoever works at it.", ("layby", $"Lay your {string.Join(" and ", mine.Select(t => Realm.Named(t.W)))} by the bench", true)));
                    long wants = _realm.HandAsks(x); string work = c.Takes.Length == 0 ? "" : _realm.WorkLaidBy(x) < 0.05 ? " Nothing lies by the bench for them to work with." : $" There is work for about {Math.Max(1, _realm.WorkLaidBy(x)):0} {(_realm.WorkLaidBy(x) < 1.5 ? "day" : "days")} by the bench.";
                    rows.Add(new($"In the till for wages: [color=#e3a857]{x.Till:N0}[/color].", ("benchtill:100", "Put in 100", me.Coins >= 100), ("benchtill:1000", "Put in 1,000", me.Coins >= 1000), ("benchtillout", "Take it out", x.Till > 0)));
                    rows.Add(x.Most > 0 ? new($"You give up to [color=#e3a857]{x.Most:N0}[/color] for a day's help here.{work}{(x.Word.Length > 0 ? $"\n{x.Word}" : "")}", ($"seekhand:{x.Most + Math.Max(1, x.Most / 5)}", "Offer more", true), ($"seekhand:{x.Most - Math.Max(1, x.Most / 5)}", "Offer less", x.Most > 1), ("seekhand:0", "Ask for nobody", true))
                        : new($"Nobody works here but you. The readiest in the village would want about [color=#e3a857]{wants:N0}[/color] for a day.{work}", ("hands", "Let it be known in the village", true)));
                    rows.Add(new("This place has shop status.", ("shopstatus:0", "Close shop", true)));
                }
                else rows.Add(new("This is a personal bench. Give it shop status to hire help.", ("shopstatus:1", "Open as a shop", true)));
                if (_realm.GearFetches(x) is { } bid) rows.Add(new($"{_realm.Household(_realm.Families[bid.Family], true)} need {c.KitName}, and give [color=#e3a857]{bid.Price:N0}[/color] for yours.", ("benches", "Speak of it", true)));
            }
            if (_realm.Guilds.FirstOrDefault(g => g.Job == x.Job && g.Market == _realm.Places[x.Place].Market.Id) is { } guild) rows.Add(new(guild == _realm.GuildOf(me) ? $"You are in the {c.Name}s' guild." : $"The {c.Name}s here keep a guild.", ("guild", "See the guild", true)));
            else if (x.Gear.Ready && _realm.GuildOf(me) == null) rows.Add(new($"The {c.Name}s here keep no guild. You could ask who would put a chest together with you.", ("callguild", "Call them together", true)));
            rows.Add(new("[color=#998c75]If you leave it, somebody in the village has the use of it.[/color]", ("leaveshop", "Leave it for good", true))); return;
        }
        if (_realm.PlaceAt(at) is { } here && _realm.Terms(me, here.Id, Talk.Benches, at) is { Count: > 0 } idle) rows.Add(new($"There is gear standing idle in {here.Name}: a day at somebody's bench{(idle.Exists(t => t.Id.StartsWith("kit")) ? ", or a kit for good" : "")}.", ("benches", "Ask about it", true)));
        // What others have left half made on their benches here lies in plain sight.
        foreach (var s in _realm.PiecesLying(me, at)) rows.Add(new($"A half-made {s.Piece!.Of.Name} lies on {(_realm.PersonOf(s)?.Name ?? "somebody")}'s bench.", new Knob($"hwtake:{_realm.Settlers.ToList().IndexOf(s)}", "Take it", me.Piece == null)));
        foreach (var y in _realm.Benches.Where(b => b.Keeper == me)) rows.Add(new($"You have {(y.Lent >= 0 ? "the use of " : y.Gear.Ready ? "" : "the beginnings of ")}{Realm.BenchOf(y.Job).KitName} in {_realm.Places[y.Place].Name}, {Map.Distance(y.At, at):N0} m from here."));
        string? no = _realm.NoShop(me, at); if (no != null) { rows.Add(new($"[color=#998c75]{no}[/color]")); return; }
        rows.Add(new("There is room for a workshop here. You can build your own gear."));
        rows.Add(new($"Market gardener: a plot of your own takes {Stuffs(Realm.BenchOf(Job.Gardener).Kit)}, on good soil.", ($"beginshop:{(int)Job.Gardener}", "Begin here", true)));
        rows.Add(new($"Healer: an herb rack takes {Stuffs(Realm.BenchOf(Job.Healer).Kit)}.", ($"beginshop:{(int)Job.Healer}", "Begin here", true)));
        rows.Add(new($"Priest: a candle table takes {Stuffs(Realm.BenchOf(Job.Priest).Kit)}.", ($"beginshop:{(int)Job.Priest}", "Begin here", true)));
        rows.Add(new($"Scribe: a writing desk takes {Stuffs(Realm.BenchOf(Job.Scribe).Kit)}.", ($"beginshop:{(int)Job.Scribe}", "Begin here", true)));
        rows.Add(new($"Grocer: take a stall in a market, then fit it out from its own page with {Realm.ShopPlanks} planks."));
        // What pays best here comes first, by what the households would give for it today.
        foreach (var c in Realm.OwnCrafts.OrderByDescending(Pays)) rows.Add(new($"{Large(c.Name)}: {c.KitName} takes {Stuffs(c.Kit)} and about {Realm.ADays(c.KitDays / 0.7)}. {(Pays(c) > 0 ? $"A day at it would leave you about [color=#e3a857]{Pays(c):N0}[/color] here." : Pays(c) > -1e5 ? "[color=#998c75]It would cost you more than it brought today.[/color]" : "[color=#998c75]The stuff for it is not to be had here, or not for your coins.[/color]")}", ($"beginshop:{(int)c.Job}", "Begin here", true)));
    }

    (int Place, double At, List<Living> All)? _pays;
    /// <summary>What a day at a craft would leave them here with gear of their own. Every door is asked for it, so the answer is kept for a while.</summary>
    double Pays(Livelihood c)
    {
        if (_realm.PlaceAt(At) is not { } s) return -1e6; if (_pays is not { } p || p.Place != s.Id || _clock > p.At + 10) _pays = p = (s.Id, _clock, _realm.LivingsHere(Me, s).Select(l => Realm.Steady(l, s)).ToList());
        return p.All.Where(l => l.Job == c.Job).Select(l => (double)(l.Gain + l.Hire)).DefaultIfEmpty(-1e6).First();
    }
    /// <summary>One spell at the bench, and on with the next, until the day or the stuff is done or they walk off.</summary>
    void OneTurn(double now)
    {
        var did = _realm.WorkShop(Me, At); _word = did.Say; if (!did.Done || _realm.ShopAt(Me, At) == null) return; if (Me.DayLeft(_realm.Day) < 0.01) { _word += " That has exhausted you."; return; }
        _busy = Busy.Craft; _busyUntil = now + SpellSeconds;
    }

    /// <summary>What a button on the workshop page does. Null if it is none of these.</summary>
    string? ShopDo(string what, Func<int, int> N, Point at)
    {
        var me = Me; var x = _realm.ShopAt(me, at);
        switch (what)
        {
            case "beginshop": return _realm.BeginShop(me, at, (Job)N(1)) is { } b ? Realm.Lacks(b).Count == 0 ? "Everything is here. Now it has to be put together." : "The spot is yours. What you had with you is laid down." : "There is no room for it here.";
            case "callguild": { var (made, would, craft) = _realm.CallGuild(me, at); return made != null ? $"{would} of the {craft} families will keep a chest with you. The guild begins." : craft == 0 ? "Nobody else here follows the craft." : $"{(would == 0 ? "None" : $"Only {would}")} of the {craft} families would join. It takes three with you, and each has to be better off for it."; }
            case "hwbegin": _hwAngle = 0; return N(1) >= 0 && N(1) < Realm.Handworks.Length ? _realm.BeginHandwork(me, at, Realm.Handworks[N(1)], _clock, Hour) : "There is no such thing.";
            case "hwangle": _hwAngle = Math.Clamp(N(1), 0, 2); return _hwAngle == 1 ? "You turn the tool to draw and shape fast." : _hwAngle == 2 ? "You sight along the piece to true its line." : "You set the tool flat and steady.";
            case "hwfire": Bend(Does.Serve); return _realm.ToFire(me, at, N(1) == 1, _clock);
            case "hwhit": if (x != null) Bend(Folk.AtBench(x.Job)); return _realm.StrikePiece(me, at, N(1), N(2), _clock, _hwAngle);
            case "hwtake": { if (N(1) < 0 || N(1) >= _realm.Settlers.Count) return ""; var (said, value) = _realm.TakePiece(me, _realm.Settlers[N(1)], at, _clock); return value > 0 ? said + " " + _realm.Wronged(CrimeKind.Theft, me, _realm.Settlers[N(1)], at, value, Saw()).Say : said; }
            case "hwdone": Bend(Does.Serve); return _realm.FinishPiece(me, at, _clock);
            case "service": { var (say, come) = _realm.Service(me, at); if (come.Count > 0) { ToChapel(come, at, "Goes to the service"); Bend(Does.Serve, 6000); } return say; }
            case "records": Bend(Does.Knead); return _realm.KeepRecords(me, at);
            case "alms": return _realm.GiveAlms(me, N(1) == 1);
            case "atwork": Open(""); Begin(Busy.Craft, _clock, SpellSeconds); return "";
            case "layby": { int n = 0; if (x != null) foreach (var (w, _) in Callings.Of(x.Job)!.Takes) n += _realm.LayBy(me, at, w, me.Has(w)); return n > 0 ? "It lies by the bench." : "You have nothing for it with you."; }
            case "benchtill": return _realm.FillTill(me, at, N(1)) > 0 ? "It is in the till." : "You have not that much.";
            case "benchtillout": return _realm.FillTill(me, at, -(x?.Till ?? 0)) < 0 ? "You take it out again." : "The till is empty.";
            case "seekhand": return !_realm.SeekHand(me, at, N(1)) ? "That cannot be done here." : N(1) == 0 ? "You ask for nobody." : $"Word goes round that there is a day's work here for up to {N(1):N0}. Whoever wants it comes in the morning.";
            case "shopstatus": { bool on = N(1) == 1; int booth = on ? (_realm.Booths.FirstOrDefault(b => b.Keeper == me && b.Stands && b.Plot is { } p && Map.Distance(p, at) <= Realm.AtTheBench)?.Id ?? -1) : -1; return _realm.SetShop(me, at, on, booth) ? (on ? "This place is now a shop." : "Shop status closed.") : "That cannot be done here."; }
            case "clearbench": return x != null && _realm.ClearBench(x) > 0 ? "It is in your pack." : "You cannot carry any more.";
            case "leaveshop": { bool lent = x is { Lent: >= 0 }; if (x != null) _realm.LeaveShop(x); return lent ? "You give it back." : "You leave it to whoever has a use for it."; }
        }
        return null;
    }

    // ---- guilds ----

    bool GuildPage(List<Line> rows, out string title, out string note)
    {
        title = note = ""; if (_realm.PlaceAt(At) is not { } s) return false; var me = Me; var seat = _realm.Places[s.Market.Seat]; title = $"Guilds around {seat.Name}";
        note = "People of one craft keep a chest together when each of them is better off for it. It pays when somebody is sick or has no gear. They do not sell under each other, and they show each other how.";
        foreach (var g in _realm.Guilds.Where(g => !g.Underhand && g.Market == s.Market.Id).OrderByDescending(g => _realm.GuildOf(me) == g).ThenByDescending(g => g.Fellows.Count))
        {
            var c = Callings.Of(g.Job)!; bool mine = _realm.GuildOf(me) == g; int years = (_realm.Day - g.Begun) / World.DaysPerYear;
            bool chartered = g.CharterPlacePlusOne > 0 && _realm.CharterIntact(g);
            string where = g.CharterPlacePlusOne > 0 ? _realm.Places[g.CharterPlacePlusOne - 1].Name : "";
            string charter = chartered
                ? $" Chartered at {where}{(_realm.HasMonopoly(g, g.CharterPlacePlusOne - 1) ? $" (monopoly for {Math.Max(1, g.MonopolyUntilDay - _realm.Day + 1)} more days)" : "")}."
                : g.CharterPlacePlusOne > 0 ? $" Charter at {where} is missing." : "";
            string text = $"{Large(c.Name)}s: {g.Fellows.Count} in it{(years > 0 ? $", for {years} {(years == 1 ? "year" : "years")}" : ", newly begun")}. [color=#e3a857]{g.Chest:N0}[/color] in the chest, and each puts in {g.Due:N0} every thirty days.{(g.Least >= 1 ? $" Nobody sells {Realm.Named(c.Makes[0].W)} for less than {Math.Ceiling(g.Least):0}." : "")}{charter}";
            var knobs = new List<Knob>();
            if (mine)
            {
                text += " You are one of them.";
                knobs.Add(new("draftcharter", "Draft charter", me.Papers.Count < Realm.PapersAtMost && (me.Has(Ware.Hide) > 0 || me.Has(Ware.Cloth) > 0)));
                if (me.Papers.Any(p => p.GuildCharterPlusOne == g.Id + 1) && (s.Leader >= 0 || s.ChestDay > 0))
                    knobs.Add(new("regcharter", $"Register charter, {Realm.CharterFee:N0}", me.Coins >= Realm.CharterFee && !_realm.IsExiled(me, s.Id)));
                if (g.CharterPlacePlusOne == s.Id + 1 && chartered && !_realm.HasMonopoly(g, s.Id) && (s.Leader >= 0 || s.ChestDay > 0))
                    knobs.Add(new("monopoly", $"Petition monopoly, {Realm.MonopolyFee:N0}", me.Coins >= Realm.MonopolyFee && !_realm.IsExiled(me, s.Id)));
                knobs.Add(new("leaveguild", "Leave it", true));
            }
            if (g.CharterPlacePlusOne > 0 && (_realm.LedBy(me) == _realm.Places[g.CharterPlacePlusOne - 1] || !chartered || me.Papers.Any(p => p.GuildCharterPlusOne == g.Id + 1 && p.Id != g.CharterId)))
                knobs.Add(new($"revokecharter:{g.Id}", _realm.LedBy(me) == _realm.Places[g.CharterPlacePlusOne - 1] ? "Revoke charter" : "Dispute charter", true));
            rows.Add(new(text, knobs.ToArray()));
        }
        if (rows.Count == 0) rows.Add(new("No craft here has a guild."));
        if (_realm.GuildOf(me) is { Underhand: true } secret)
        {
            var knobs = new List<Knob>();
            if (me.Coins >= 50) knobs.Add(new("pactput:50", "Put 50 in secret chest", true));
            if (secret.Chest > 0) knobs.Add(new("pactdraw:50", $"Draw {Math.Min(50, secret.Chest):N0}", true));
            knobs.Add(new("leaveguild", "Sever ties", true));
            rows.Add(new($"Underhand fellowship (off the rolls): {secret.Fellows.Count} sworn fellows, [color=#e3a857]{secret.Chest:N0}[/color] in the secret chest. Guard the pact ledger well — laid before a hearing, it convicts.", knobs.ToArray()));
        }
        else if (_realm.GuildOf(me) == null)
        {
            var heldPact = me.Papers.FirstOrDefault(p => p.PactGuildPlusOne > 0);
            if (heldPact != null)
                rows.Add(new($"You hold underhand pact ledger #{heldPact.Id}.", new Knob($"joinpact:{heldPact.Id}", "Set your name to the pact", true)));
            else if (me.Papers.Count < Realm.PapersAtMost && (me.Has(Ware.Hide) > 0 || me.Has(Ware.Cloth) > 0))
                rows.Add(new("Bind an unregistered underhand fellowship off the public rolls (writes a secret pact ledger on hide or cloth).", new Knob("formpact", "Form underhand pact", true)));
        }
        return true;
    }
    /// <summary>What a button on that page does. Null if it is none of these.</summary>
    string? GuildDo(string what, Func<int, int> N)
    {
        switch (what)
        {
            case "leaveguild": return _realm.LeaveGuild(Me) ? "You leave the guild. What you put in stays in the chest." : "";
            case "draftcharter": { var res = _realm.DraftCharter(Me); if (res.Done) { Hold(Palm.Paper); Bend(Does.Serve); } return res.Say; }
            case "regcharter": { if (_realm.PlaceAt(At) is not { } s) return "There is no village here."; var res = _realm.RegisterCharter(Me, s.Id); if (res.Done) { Hold(Palm.Paper); Bend(Does.Serve); } return res.Say; }
            case "monopoly": { if (_realm.PlaceAt(At) is not { } s) return "There is no village here."; var res = _realm.GrantMonopoly(Me, s.Id); if (res.Done) { Hold(PaysWith); Bend(Does.Serve); } return res.Say; }
            case "revokecharter": { var res = _realm.RevokeCharter(Me, N(1)); if (res.Done) { Hold(Palm.Paper); Bend(Does.Serve); } return res.Say; }
            case "formpact": { var partner = Near.Select(n => n.Deals.Me).FirstOrDefault(p => p != Me && _realm.Beside(Me, p) && _realm.GuildOf(p) == null); var (made, _, say) = _realm.FormUnderhandPact(Me, partner); if (made != null) { Hold(Palm.Paper); Bend(Does.Knead); } return say; }
            case "joinpact": { if (Me.Papers.FirstOrDefault(p => p.Id == N(1)) is not { } pact) return "You hold no such pact ledger."; var res = _realm.JoinUnderhandPact(Me, pact); if (res.Done) { Hold(Palm.Paper); Bend(Does.Knead); } return res.Say; }
            case "pactput": { var res = _realm.MoveUnderhandChest(Me, N(1)); if (res.Done) Hold(PaysWith); return res.Say; }
            case "pactdraw": { var res = _realm.MoveUnderhandChest(Me, -N(1)); if (res.Done) Hold(PaysWith); return res.Say; }
            default: return null;
        }
    }

    // ---- against the trolls ----

    bool MusterPage(List<Line> rows, out string title, out string note)
    {
        title = note = ""; if (_realm.PlaceAt(At) is not { } s) return false; var me = Me; title = $"Trolls near {s.Name}"; note = "Nobody is sent. People go when the coin and what they fear outweigh the risk. Each gets what they asked for, and all who were there share what is over and what they find in a camp." + Known(s); if (_realm.RaidOn(s.Id) is { } on) rows.Add(new(Onset(s, on)));
        foreach (var (clan, road, _, at) in _realm.Threats(s.Id))
        {
            var m = _realm.MusterFor(s.Id, clan, road); var c = _realm.Clans[clan]; string key = $"{clan}:{(road ? 1 : 0)}", what = $"{(road ? $"{c.Name}'s {Realm.They(c)} are watching a road" : $"{c.Name}'s camp")}, {Map.Distance(at, s.Centre) / 1000:0.0} km off.";
            if (m == null) { rows.Add(new(what)); continue; }
            bool going = m.With.Contains(me); int others = m.With.Count(w => w != me); var row = new List<Knob>();
            string state = m.Out >= 0 ? $"{m.Party.Count} {(m.Party.Count == 1 ? "goes" : "go")} {(m.Out > _realm.Day - 1 ? "in the morning" : "today")}. They set out from here about {About(Leaves(m))}. Whoever goes along keeps with them, or is there by {By(m)}."
                : m.Asks < 0 ? $"It wants about {m.Wants} people, and there are not that many here who would go for any money." : m.Asks == 0 ? "Enough people would go for nothing, to be rid of them." : $"{(m.Willing == 0 ? "Nobody" : m.Willing)} would go for that. It wants about {m.Wants}, and they would come for [color=#e3a857]{m.Asks:N0}[/color] in all.";
            bool away = _realm.OnTheRoad(m); if (going) row.Add(($"goalong:{key}:{(away ? 2 : 0)}", away ? "Stay behind and break your word" : "Stay behind after all", true));
            rows.Add(new($"{what} There are said to be {_realm.SaidToBe(m)} of them. [color=#e3a857]{m.Purse:N0}[/color] coins lie ready. {state}{(others == 0 ? "" : $" {others} more {(others == 1 ? "stranger has" : "strangers have")} said they will be there.")}{(!going ? "" : others == 0 ? " You have said you will be there." : " So have you.")}", row.ToArray()));
        }
        if (rows.Count == 0) rows.Add(new("Nobody has seen any trolls or robbers within a day's walk."));
        return true;
    }
    /// <summary>What a button on that page does. Null if it is none of these.</summary>
    string? MusterDo(string what, Func<int, int> N, Point at)
    {
        if (what != "goalong") return null; var me = Me; if (_realm.PlaceAt(at) is not { } s) return ""; var m = _realm.MusterFor(s.Id, N(1), N(2) == 1);
        if (m == null) return "It has come to nothing."; bool away = _realm.OnTheRoad(m);
        // The page may be a moment old. Nobody breaks their word without having been told that they would.
        if (N(3) == 0 && away) return "They have just set out, and count on you. To stay behind now is to break your word.";
        _realm.GoAlong(me, m, false); if (_march == m) _march = null; _turned = null; return away ? "They are on the road and were counting on you. It will be remembered." : "They will do without you.";
    }

    /// <summary>What a place knows of their word, seen there or heard of, in a line for the page.</summary>
    string Known(Settlement s)
    {
        int kept = _realm.WordKept(s, Me), broke = _realm.WordBroken(s, Me); if (broke == 0) return ""; static string Times(int n) => n == 1 ? "once" : $"{n} times";
        return $" {s.Name} knows that you said you would be there and stayed away {Times(broke)}{(kept > 0 ? $", and came {Times(kept)}" : "")}. Your word counts for {_realm.WordCounts(s, Me) * 100:0}% of a hand here.";
    }

    /// <summary>The fight they have said they would be at.</summary>
    Muster? _march;
    /// <summary>When whoever goes along has to be there. The coming hour is worked out a little before the half of this one, and with it how the fight ends.</summary>
    static string By(Muster m) => $"{m.Hour - 1}:20";
    static string About(double h) => $"{(int)h}:{(int)(h * 4) % 4 * 15:00}";
    (Muster Go, int Out, double At) _leaves; int _earlyOn = -1;
    /// <summary>When those who go leave the village. The walk is found once for each day they mean to go.</summary>
    double Leaves(Muster m) { if (_leaves.Go != m || _leaves.Out != m.Out) _leaves = (m, m.Out, _realm.LeavesAt(m)); return _leaves.At; }
    /// <summary>Whether they are walking with those who go. How the fight ends is worked out while these are still on the last of the way, so whoever is among them then is there.</summary>
    bool Among(Muster m) => _realm.OnTheRoad(m) && _realm.Day - 1 == Now.Day && Now.Hour + Part >= Leaves(m) && m.Party.Any(i => _frames.Where(i, Part, Now) is { Indoors: false } w && Map.Distance(w.At, At) < 60);
    void TooSoon(Muster m, bool among)
    {
        if (among || !_realm.OnTheRoad(m) || _earlyOn == Now.Day || Now.Hour >= m.Hour - 1 || _marchAt is not { } lair || Map.Distance(lair, At) > 350) return;
        _earlyOn = Now.Day; Say($"The others are not here yet. They mean to be here at {m.Hour}:00: keep off until they come.");
    }
    /// <summary>The way to a fight they have said they would be at: to the village until the others set out, so that they go together, and to the trolls after.</summary>
    (string Way, Point To)? Along()
    {
        if (_march is not { } m || _marchAt is not { } lair) return null; var s = _realm.Places[m.Place];
        // Once it is settled they are at it, until the hour is over.
        if (!_realm.Musters.Contains(m)) return ($"the {Realm.They(_realm.Clans[m.Clan])}, by {By(m)}", lair); bool today = _realm.OnTheRoad(m); double leaves = Leaves(m);
        if (today && Now.Hour + Part >= leaves) return ($"the {Realm.They(_realm.Clans[m.Clan])}, by {By(m)}, or keep with the others", lair);
        return (Map.Distance(At, s.Centre) < s.Streets.Reach + 60 ? today ? $"they set out from here about {About(leaves)}. Go with them" : "they go from here in the morning. Be here" : $"{s.Name}: {(today ? $"they set out about {About(leaves)}" : "they go in the morning")}", s.Centre);
    }
    Point? Lair(Muster m) => _realm.Clans[m.Clan] is var c && m.Road ? c.Lurk?.At : c.Camp;
    /// <summary>Lets the land know that they are where they said they would be, and tells them how it went once the hour of it is on.</summary>
    void March()
    {
        // Whoever has been away, or whose line broke, is still expected where they said they would be.
        if ((_march ??= _realm.Musters.FirstOrDefault(x => x.With.Contains(Me))) is not { } m) return;
        if (TurnedBack(m)) return;
        if (_realm.Musters.Contains(m)) { if (!m.With.Contains(Me)) { _march = null; return; } _marchAt = m.Out >= 0 ? Lair(m) ?? _marchAt : null; bool among = Among(m); _realm.Stands(Me, among && _marchAt is { } goal ? goal : At); TooSoon(m, among); _marchPurse = Me.Coins; _marchShare = null; _marchThere = among || _marchAt is { } lair && Map.Distance(lair, At) < 150; _marchDay = Now.Day; _marchHour = m.Hour; return; }
        // It is settled as soon as the hour of it is worked out, but it has not happened until that hour is over.
        _marchShare ??= Me.Coins - _marchPurse; if (_marchAt != null && Now.Day == _marchDay && Now.Hour <= m.Hour) return; _march = null;
        if (_marchAt == null || _realm.Events.LastOrDefault(e => e.Kind == "battle" && e.Hour == m.Hour + 1 && e.Day >= _marchDay) is not { } tale) { Say("Nobody is going out against them after all."); _marchAt = null; return; }
        Say(tale.Text + (_marchShare > 0 ? $" Your share is {_marchShare:N0} coins." : _marchThere ? " Once the others had what they asked for, nothing was left to share." : " You were not there.")); _marchAt = null;
    }
    /// <summary>Some of those who said they would be there were not, and the rest went home. The call stands, without whoever stayed away. True while that is being told.</summary>
    bool TurnedBack(Muster m)
    {
        if (_turned == null)
        {
            if (_marchAt == null || !_realm.Musters.Contains(m)) return false; string from = $"from {_realm.Places[m.Place].Name} ", whom = m.Road ? $"the {Realm.They(_realm.Clans[m.Clan])} on the road" : $"{_realm.Clans[m.Clan].Name}'s camp";
            _turned = _realm.Events.LastOrDefault(e => e.Kind == "battle" && e.Hour == _marchHour + 1 && e.Day >= _marchDay && e.Text.Contains(from) && e.Text.Contains(whom) && (e.Text.Contains("turn back without a blow") || e.Text.StartsWith("Nobody goes out"))); if (_turned == null || _turned == _toldOf) { _turned = null; return false; }
        }
        if (Now.Day == _marchDay && Now.Hour <= _marchHour) return true;
        bool counted = m.With.Contains(Me); Say(_turned.Text + (counted ? " The call stands, and they still count on you." : " You were not there, and they do not count on you any more.")); _toldOf = _turned; _turned = null; _marchAt = null; if (!counted) _march = null; return true;
    }
    WorldEvent? _turned, _toldOf; int _marchHour;
    Point? _marchAt; long _marchPurse; long? _marchShare; bool _marchThere; int _marchDay;
    /// <summary>Where whoever is away stands: at no fight.</summary>
    internal static readonly Point Nowhere = new(1e6, 1e6);
    /// <summary>They have left the land, so nobody counts on them. Those already on the road do. A line may break, so they are still in time if they come back and are there when it begins; if not, they have broken their word. A place that trolls are coming for counts again without them.</summary>
    public void Forsake() { if (_busy == Busy.Drive) _busy = Busy.None; if (_drives != null) DrivesOn(); _realm.Stands(Me, Nowhere); foreach (var m in _realm.Musters.Where(m => m.With.Contains(Me) && !_realm.OnTheRoad(m)).ToList()) _realm.GoAlong(Me, m, false); foreach (var p in _realm.Places) if (_realm.StandsWith(Me, p.Id)) _realm.StandWith(Me, p.Id, false); _march = null; _turned = null; }

    // ---- stone ----

    /// <summary>What the ground under the player's own building costs, and what it would cost where they stand.</summary>
    void GroundRows(List<Line> rows, Settler me)
    {
        if (_realm.SteadOf(me) is { } st && (st.Rent > 0 || st.Owes >= 1))
            rows.Add(new($"What you have built stands on {st.Cells.Count} squares. {(st.Rent > 0 ? $"The village wants [color=#e3a857]{(st.Rent < 10 ? $"{st.Rent:0.#}" : $"{st.Rent:N0}")}[/color] a day for the ground, since whoever would have built there now walks further." : "No village wants anything for the ground.")}{(st.Owes >= 1 ? $" You owe [color=#c9a227]{st.Owes:N0}[/color]." : "")}{(st.Word.Length > 0 ? $"\n[color=#c9a227]{st.Word}[/color]" : "")}"));
        double here = _realm.GroundRent(At) * 10; if (here > 0) rows.Add(new($"[color=#998c75]Building here would cost about {(here < 10 ? $"{here:0.#}" : $"{here:N0}")} a day in ground rent for every ten squares. Beyond the last house ground is free.[/color]"));
    }
    /// <summary>The households what they built is in the way of: what each says, and a button to make it good.</summary>
    void WayRows(List<Line> rows, Settler me)
    {
        if (_realm.SteadOf(me) is not { } st) return;
        foreach (var h in st.Hinders)
        {
            string name = $"{_realm.Household(_realm.Families[h.Family], true)} of {_realm.Places[h.Place].Name}"; long owed = (long)Math.Ceiling(h.Owed);
            string says = h.Shut ? $"{name} cannot get out for what you have built." : h.Extra >= Realm.FeltFurther ? $"{name} walk {Coin((long)h.Extra)} m further to the well round what you have built. That costs them {(h.ADay < 10 ? $"{h.ADay:0.#}" : $"{h.ADay:N0}")} a day in work not done.{(h.Told ? " They have told the village and will not deal with you." : " They ask you to take it away or pay for the trouble.")}"
                : $"{name} are still owed for the way you blocked{(h.Pulled > 0 ? $" and for pulling down {h.Pulled} {(h.Pulled == 1 ? "square" : "squares")} of it" : "")}.";
            rows.Add(owed >= 1 ? new(says, ("debts", $"Speak of the {owed:N0} you owe", Tells && Here()?.Id == h.Place)) : new(says));
        }
    }
    void StoneRows(List<Line> rows)
    {
        var me = Me; GroundRows(rows, me); WayRows(rows, me); int rough = me.Has(Stuff.Stone); if (rough < 1) return; bool tool = me.HasTool(Ware.Hammer); double left = me.DayLeft(_realm.Day);
        rows.Add(new($"You carry {rough} rough stone. Dressed into blocks it builds walls and chimneys. {(tool ? "A whole day dresses about ten." : "[color=#998c75]You need a hammer for that.[/color]")}", ("dress", "Dress stone for a while", tool && left >= 0.01)));
        if (_realm.DressingOffer(me, At) is { } o) { var p = _realm.Souls[o.Who]; rows.Add(new($"{p.Name} would leave other work today and dress {o.Blocks} of them for [color=#e3a857]{o.Price:N0}[/color].", ("crafts", "Speak to them", true))); }
    }
    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? StoneDo(string what, Func<int, int> N, Point at) => what switch
    {
        "dress" => Bent(Does.Hammer, () => _realm.DressStone(Me).Say),
        _ => null
    };
}
