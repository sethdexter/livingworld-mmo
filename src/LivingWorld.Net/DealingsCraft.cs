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
                // Somebody else at the bench: what lies there for them, what is in the till, and what a day is worth to you.
                var mine = c.Takes.Where(t => me.Has(t.W) > 0).ToList(); if (mine.Count > 0) rows.Add(new($"What lies by the bench is there for whoever works at it.", ("layby", $"Lay your {string.Join(" and ", mine.Select(t => Realm.Named(t.W)))} by the bench", true)));
                long wants = _realm.HandAsks(x); string work = c.Takes.Length == 0 ? "" : _realm.WorkLaidBy(x) < 0.05 ? " Nothing lies by the bench for them to work with." : $" There is work for about {Math.Max(1, _realm.WorkLaidBy(x)):0} {(_realm.WorkLaidBy(x) < 1.5 ? "day" : "days")} by the bench.";
                rows.Add(new($"In the till for wages: [color=#e3a857]{x.Till:N0}[/color].", ("benchtill:100", "Put in 100", me.Coins >= 100), ("benchtill:1000", "Put in 1,000", me.Coins >= 1000), ("benchtillout", "Take it out", x.Till > 0)));
                rows.Add(x.Most > 0 ? new($"You give up to [color=#e3a857]{x.Most:N0}[/color] for a day's help here.{work}{(x.Word.Length > 0 ? $"\n{x.Word}" : "")}", ($"seekhand:{x.Most + Math.Max(1, x.Most / 5)}", "Offer more", true), ($"seekhand:{x.Most - Math.Max(1, x.Most / 5)}", "Offer less", x.Most > 1), ("seekhand:0", "Ask for nobody", true))
                    : new($"Nobody works here but you. The readiest in the village would want about [color=#e3a857]{wants:N0}[/color] for a day.{work}", ($"seekhand:{wants + Math.Max(1, wants / 5)}", $"Offer up to {wants + Math.Max(1, wants / 5):N0} a day", true)));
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
            case "layby": { int n = 0; if (x != null) foreach (var (w, _) in Callings.Of(x.Job)!.Takes) n += _realm.LayBy(me, at, w, me.Has(w)); return n > 0 ? "It lies by the bench." : "You have nothing for it with you."; }
            case "benchtill": return _realm.FillTill(me, at, N(1)) > 0 ? "It is in the till." : "You have not that much.";
            case "benchtillout": return _realm.FillTill(me, at, -(x?.Till ?? 0)) < 0 ? "You take it out again." : "The till is empty.";
            case "seekhand": return !_realm.SeekHand(me, at, N(1)) ? "That cannot be done here." : N(1) == 0 ? "You ask for nobody." : $"Word goes round that there is a day's work here for up to {N(1):N0}. Whoever wants it comes in the morning.";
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
        title = note = ""; if (_realm.PlaceAt(At) is not { } s) return false; var me = Me; title = $"Trolls near {s.Name}"; note = "Nobody is sent. People go when the coin and what they fear outweigh the risk. Each gets what they asked for, and all who were there share what is over and what they find in a camp." + Known(s);
        foreach (var (clan, road, _, at) in _realm.Threats(s.Id))
        {
            var m = _realm.MusterFor(s.Id, clan, road); var c = _realm.Clans[clan]; string key = $"{clan}:{(road ? 1 : 0)}", what = $"{(road ? $"{c.Name}'s trolls are watching a road" : $"{c.Name}'s camp")}, {Map.Distance(at, s.Centre) / 1000:0.0} km off.";
            if (m == null) { rows.Add(new(what, ($"callout:{key}:0", "Ask who would go", true), ($"callout:{key}:500", "Put up 500", me.Coins >= 500))); continue; }
            long mine = m.Gifts.Where(g => g.Who == me).Sum(g => g.Coins); bool going = m.With.Contains(me); int others = m.With.Count(w => w != me); var row = new List<Knob>();
            string state = m.Out >= 0 ? $"{m.Party.Count} {(m.Party.Count == 1 ? "goes" : "go")} {(m.Out > _realm.Day - 1 ? "in the morning" : "today")}. Whoever goes with them has to be there by {By(m)}."
                : m.Asks < 0 ? $"It wants about {m.Wants} people, and there are not that many here who would go for any money." : m.Asks == 0 ? "Enough people would go for nothing, to be rid of them." : $"{(m.Willing == 0 ? "Nobody" : m.Willing)} would go for that. It wants about {m.Wants}, and they would come for [color=#e3a857]{m.Asks:N0}[/color] in all.";
            if (m.Out < 0) { long lacks = Math.Max(0, m.Asks - m.Purse); if (lacks > 0) row.Add(($"callout:{key}:{lacks}", $"Put up the {lacks:N0} it lacks", me.Coins >= lacks)); row.Add(($"callout:{key}:500", "Put up 500", me.Coins >= 500)); if (mine > 0) row.Add(($"takeback:{key}", $"Take back your {mine:N0}", true)); }
            bool away = _realm.OnTheRoad(m); row.Add(($"goalong:{key}:{(going ? away ? 2 : 0 : 1)}", going ? away ? "Stay behind and break your word" : "Stay behind after all" : "Go with them", true));
            rows.Add(new($"{what} There are said to be {_realm.SaidToBe(m)} of them. [color=#e3a857]{m.Purse:N0}[/color] coins lie ready. {state}{(others == 0 ? "" : $" {others} more {(others == 1 ? "stranger has" : "strangers have")} said they will be there.")}{(going ? " So have you." : "")}", row.ToArray()));
        }
        if (rows.Count == 0) rows.Add(new("Nobody has seen any trolls within a day's walk."));
        return true;
    }
    /// <summary>What a button on that page does. Null if it is none of these.</summary>
    string? MusterDo(string what, Func<int, int> N, Point at)
    {
        if (what is not ("callout" or "takeback" or "goalong")) return null; var me = Me; if (_realm.PlaceAt(at) is not { } s) return ""; var m = _realm.MusterFor(s.Id, N(1), N(2) == 1);
        switch (what)
        {
            case "callout": return _realm.CallOut(me, at, N(1), N(2) == 1, N(3)) == null ? "Nobody will hear of it." : N(3) > 0 ? $"{N(3):N0} coins are put up. People will sleep on it." : "The word goes round.";
            case "goalong": if (m == null) return "It has come to nothing."; bool goes = N(3) == 1, away = _realm.OnTheRoad(m);
                // The page may be a moment old. Nobody breaks their word without having been told that they would.
                if (N(3) == 0 && away) return "They have just set out, and count on you. To stay behind now is to break your word."; _realm.GoAlong(me, m, goes); if (goes) _march = m; else if (_march == m) _march = null; _turned = null;
                return goes ? _realm.WordCounts(s, me) < 0.99 ? "They have not forgotten, and count on you for less than on another. The arrow shows the way on the day." : "They count on you. The arrow shows the way on the day." : away ? "They are on the road and were counting on you. It will be remembered." : "They will do without you.";
            default: return m != null && _realm.TakeBack(me, m) ? "You have your coin back." : "It is too late for that.";
        }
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
    Point? Lair(Muster m) => _realm.Clans[m.Clan] is var c && m.Road ? c.Lurk?.At : c.Camp;
    /// <summary>Lets the land know that they are where they said they would be, and tells them how it went once the hour of it is on.</summary>
    void March()
    {
        // Whoever has been away, or whose line broke, is still expected where they said they would be.
        if ((_march ??= _realm.Musters.FirstOrDefault(x => x.With.Contains(Me))) is not { } m) return;
        if (TurnedBack(m)) return;
        if (_realm.Musters.Contains(m)) { if (!m.With.Contains(Me)) { _march = null; return; } _realm.Stands(Me, At); _marchAt = m.Out >= 0 ? Lair(m) ?? _marchAt : null; _marchPurse = Me.Coins; _marchShare = null; _marchThere = _marchAt is { } lair && Map.Distance(lair, At) < 150; _marchDay = Now.Day; _marchHour = m.Hour; return; }
        // It is settled as soon as the hour of it is worked out, but it has not happened until that hour is over.
        _marchShare ??= Me.Coins - _marchPurse; if (_marchAt != null && Now.Day == _marchDay && Now.Hour <= m.Hour) return; _march = null;
        if (_marchAt == null || _realm.Events.LastOrDefault(e => e.Kind == "battle" && e.Hour == m.Hour + 1 && e.Day >= _marchDay) is not { } tale) { Say("Nobody is going out against the trolls after all."); _marchAt = null; return; }
        Say(tale.Text + (_marchShare > 0 ? $" Your share is {_marchShare:N0} coins." : _marchThere ? " Once the others had what they asked for, nothing was left to share." : " You were not there.")); _marchAt = null;
    }
    /// <summary>Some of those who said they would be there were not, and the rest went home. The call stands, without whoever stayed away. True while that is being told.</summary>
    bool TurnedBack(Muster m)
    {
        if (_turned == null)
        {
            if (_marchAt == null || !_realm.Musters.Contains(m)) return false; string from = $"from {_realm.Places[m.Place].Name} ", whom = m.Road ? "the trolls on the road" : $"{_realm.Clans[m.Clan].Name}'s camp";
            _turned = _realm.Events.LastOrDefault(e => e.Kind == "battle" && e.Hour == _marchHour + 1 && e.Day >= _marchDay && e.Text.Contains(from) && e.Text.Contains(whom) && (e.Text.Contains("turn back without a blow") || e.Text.StartsWith("Nobody goes out"))); if (_turned == null || _turned == _toldOf) { _turned = null; return false; }
        }
        if (Now.Day == _marchDay && Now.Hour <= _marchHour) return true;
        bool counted = m.With.Contains(Me); Say(_turned.Text + (counted ? " The call stands, and they still count on you." : " You were not there, and they do not count on you any more.")); _toldOf = _turned; _turned = null; _marchAt = null; if (!counted) _march = null; return true;
    }
    WorldEvent? _turned, _toldOf; int _marchHour;
    Point? _marchAt; long _marchPurse; long? _marchShare; bool _marchThere; int _marchDay;
    /// <summary>Where whoever is away stands: at no fight.</summary>
    internal static readonly Point Nowhere = new(1e6, 1e6);
    /// <summary>They have left the land, so nobody counts on them. Those already on the road do. A line may break, so they are still in time if they come back and are there when it begins; if not, they have broken their word.</summary>
    public void Forsake() { _realm.Stands(Me, Nowhere); foreach (var m in _realm.Musters.Where(m => m.With.Contains(Me) && !_realm.OnTheRoad(m)).ToList()) _realm.GoAlong(Me, m, false); _march = null; _turned = null; }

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
            string name = $"The {_realm.NameOf(_realm.Families[h.Family])} family of {_realm.Places[h.Place].Name}"; long owed = (long)Math.Ceiling(h.Owed);
            string says = h.Shut ? $"{name} cannot get out for what you have built." : h.Extra >= Realm.FeltFurther ? $"{name} walk {Coin((long)h.Extra)} m further to the well round what you have built. That costs them {(h.ADay < 10 ? $"{h.ADay:0.#}" : $"{h.ADay:N0}")} a day in work not done.{(h.Told ? " They have told the village and will not deal with you." : " They ask you to take it away or pay for the trouble.")}"
                : $"{name} are still owed for the way you blocked{(h.Pulled > 0 ? $" and for pulling down {h.Pulled} {(h.Pulled == 1 ? "square" : "squares")} of it" : "")}.";
            rows.Add(owed >= 1 ? new(says, ($"makegood:{h.Family}", $"Pay them {Math.Min(owed, Math.Max(me.Coins, 1)):N0}", me.Coins > 0)) : new(says));
        }
    }
    void StoneRows(List<Line> rows)
    {
        var me = Me; GroundRows(rows, me); WayRows(rows, me); int rough = me.Has(Stuff.Stone); if (rough < 1) return; bool tool = me.Has(Ware.Tool) > 0; double left = me.DayLeft(_realm.Day);
        rows.Add(new($"You carry {rough} rough stone. Dressed into blocks it builds walls and chimneys. {(tool ? "A whole day dresses about ten." : "[color=#998c75]You need a tool for that.[/color]")}", ("dress", "Dress stone for a while", tool && left >= 0.01)));
        if (_realm.DressingOffer(me, At) is { } o) { var p = _realm.Souls[o.Who]; rows.Add(new($"{p.Name} would leave other work today and dress {o.Blocks} of them for [color=#e3a857]{o.Price:N0}[/color].", ("havedressed", "Have it done", me.Coins >= o.Price))); }
    }
    /// <summary>What a button for that does. Null if it is none of these.</summary>
    string? StoneDo(string what, Func<int, int> N, Point at) => what switch
    {
        "makegood" => _realm.MakeGood(Me, N(1)) is > 0 and var paid ? $"You pay them {paid:N0}." : "There is nothing to pay.",
        "dress" => _realm.DressStone(Me).Say,
        "havedressed" => _realm.HaveDressed(Me, at) is > 0 and var n ? $"They sit down to it. You have {n} more blocks." : "Nobody has the time for it today.",
        _ => null
    };
}
