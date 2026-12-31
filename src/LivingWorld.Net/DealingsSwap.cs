using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>One kind of goods in the trade box: how many there are to put down, how many are, and what the other side says one is worth to them. A kind of which there is none to put down is something they would like all the same.</summary>
public readonly record struct Good(Ware What, int Have, int Put, string Worth);
/// <summary>Something in the box that is neither goods nor coins, and is either agreed to or not: a day's work, a bed, an arm made to order.</summary>
public readonly record struct Pledge(string Id, string Name, string Worth, bool Yours, bool Put);
/// <summary>
/// The box in which everybody trades with everybody: what the player puts down on one side, what they would have for it on the other, and
/// whether both agree. It is the same for a household, a stall and another player. The window that shows it knows nothing of the rules; it
/// sends back "put:ware:count", "lift:ware:count", "want:pledge", "coins:count" (less than nothing to be given them), "even", "clear" and "shake:stamp".
/// </summary>
/// <param name="TheirPurse">What coins they have, or less than nothing if that is not to be known.</param>
/// <param name="Take">Whether the player may take up what is on the other side, as from a household. Another player puts down their own.</param>
/// <param name="Even">Whether coins would make it even.</param>
/// <param name="Named">Whether everything is had at the price that is named, as from a village at its well: the coins follow what is picked, and there are no goods.</param>
/// <param name="Can">Whether the player can agree to it as it lies.</param>
/// <param name="Stamp">What was agreed to: whoever shakes hands does so on what they saw, not on what it has become since.</param>
public sealed record Box(Good[] Yours, Good[] Theirs, long Purse, long Coins, long TheirPurse, long TheirCoins, bool Take, string Says, bool Even, bool Can, bool Shook, bool TheyShook, int Stamp, Pledge[] Pledges, bool Named = false, bool InKind = false)
{
    /// <summary>The box for a household.</summary>
    public static Box With(Realm r, Settler me, int family, Swap swap, Point? at, int worker = -1, Point? site = null)
    {
        // What is no longer to be had is taken out of it.
        var terms = r.Terms(me, family, at, site);
        terms.RemoveAll(t => t.Worker >= 0 ? t.Worker != worker : t.About switch
        {
            Talk.Beds => worker < 0 || r.Families[family].Members.Any(i => r.Souls[i].Calling == Job.Innkeeper) && r.Souls[worker].Calling != Job.Innkeeper,
            Talk.All when t.Id == "evening" => worker < 0 || r.Souls[worker].Calling != Job.Innkeeper,
            Talk.Benches => worker < 0 || !t.Id.StartsWith("shop.") && !t.Id.EndsWith($".{(int)r.Souls[worker].Calling}"),
            Talk.Guilds => worker < 0 || r.Families[family].Guild?.Job != r.Souls[worker].Calling,
            _ => false
        });
        swap.Terms.RemoveAll(id => !terms.Exists(t => t.Id == id));
        return With(me, r.Trading(me, family), r.Families[family].Coins, swap, r.Weigh(me, family, swap, terms), terms);
    }
    /// <summary>The box for a whole village and one matter, as anybody there tells of it: <see cref="Realm.Said"/>.</summary>
    public static Box With(Realm r, Settler me, List<Term> terms, Swap swap) { swap.Terms.RemoveAll(id => !terms.Exists(t => t.Id == id)); return With(me, new(), -1, swap, r.Weigh(me, terms, swap), terms, true); }
    /// <summary>The box for somebody else's stall.</summary>
    public static Box With(Realm r, Settler me, Booth stall, Swap swap) => With(me, r.DealingAt(me, stall), -1, swap, r.Weigh(me, stall, swap), new());
    static Box With(Settler me, List<Bargain> all, long purse, Swap swap, Weighed made, List<Term> terms, bool named = false)
    {
        var yours = named ? Array.Empty<Good>() : Enum.GetValues<Ware>().Where(w => (int)w < swap.Gives.Length && me.Has(w) > 0).Select(w => { var b = all.Find(b => b.What == w && !b.Sells); return new Good(w, me.Has(w), swap.Gives[(int)w], b.Count > 0 ? $"{b.Price} each, up to {b.Count}" : "no use to them"); })
            .Concat(all.Where(b => !b.Sells && me.Has(b.What) == 0).Select(b => new Good(b.What, 0, 0, $"{b.Price}"))).OrderBy(g => g.Have == 0).ThenBy(g => g.Worth.StartsWith("no use")).ToArray();
        var theirs = all.Where(b => b.Sells).Select(b => new Good(b.What, b.Count, swap.Gets[(int)b.What], $"{b.Price} each")).ToArray();
        string says = named && swap.Empty ? terms.Count == 0 ? "There is nothing to be had today." : "Pick what you would agree to." : swap.Empty ? "Put down what you would give, and choose what you would have for it." : made.No ?? (swap.Gift ? "You ask for nothing in return. They will gladly take it." : made.Wanting > 0 ? $"They want {made.Wanting:N0} coins' worth more for it." : made.Wanting == 0 ? "They agree to that." : $"They gladly agree: it is {-made.Wanting:N0} coins more than they ask.");
        return new(yours, theirs, me.Coins, Math.Max(0, swap.Coins), purse, Math.Max(0, -swap.Coins), !named, says, !named && !swap.Empty && !swap.Gift && made.Wanting != 0, !swap.Empty && made.Fair, false, !swap.Empty && made.Fair, StampOf(swap, null, made.Wanting), terms.Select(t => new Pledge(t.Id, t.Name, t.No != null ? $"{t.Worth}. {t.No}" : t.Worth, t.Yours, swap.Terms.Contains(t.Id))).ToArray(), named);
    }
    internal static int StampOf(Swap mine, Swap? theirs, long wanting) { var h = new HashCode(); foreach (var s in new[] { mine, theirs }) if (s != null) { foreach (int n in s.Gives) h.Add(n); foreach (int n in s.Gets) h.Add(n); h.Add(s.Coins); foreach (var t in s.Terms) h.Add(t); } h.Add(wanting); return h.ToHashCode(); }

    /// <summary>Does to a swap what the window sent back, as far as there is so much to put down or take up. False if it is none of its words, or makes no sense.</summary>
    public static bool Lay(string what, Box box, Swap swap)
    {
        var w = what.Split(':'); if (box.Named && w[0] is not ("want" or "clear")) return false; long N(int i) => w.Length > i && long.TryParse(w[i], System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out long n) ? n : long.MinValue;
        switch (w[0])
        {
            case "clear" when w.Length == 1: swap.Clear(); return true;
            case "put" or "lift" when w.Length == 3 && N(2) >= 0:
                bool puts = w[0] == "put"; if (!puts && !box.Take) return false; foreach (var g in puts ? box.Yours : box.Theirs) if ((long)g.What == N(1)) { (puts ? swap.Gives : swap.Gets)[(int)g.What] = (int)Math.Min(N(2), g.Have); return true; } return false;
            case "want" when w.Length == 2: if (!Array.Exists(box.Pledges, p => p.Id == w[1])) return false; if (!swap.Terms.Remove(w[1])) swap.Terms.Add(w[1]); return true;
            case "coins" when w.Length == 2 && N(1) != long.MinValue: swap.Coins = Math.Clamp(N(1), box.Take ? box.TheirPurse >= 0 ? -box.TheirPurse : -1_000_000_000 : 0, box.Purse); return true;
            default: return false;
        }
    }
}

// The trade box on a server. What a household or a stall makes of a swap is the land's own rule (RealmSwap.cs); two players have to agree with each other.
sealed partial class Dealings
{
    readonly Swap _swap = new(); bool _shook, _called; int _shookOn;
    /// <summary>True if the other one has changed something in the box they share, so that this player should see it at once.</summary>
    public bool Stale;

    /// <summary>The other player whose box this one is looking at.</summary>
    Dealings? With => _page.StartsWith("hand:") && int.TryParse(_page.AsSpan(5), out int id) ? Near.FirstOrDefault(n => n.Id == id).Deals : null;
    /// <summary>That player, if they are looking at the same box.</summary>
    Dealings? Partner => With is { } them && them.With == this ? them : null;

    void Unlay() { if (Partner is { } p) { p._shook = false; p.Stale = true; } _swap.Clear(); _shook = _called = false; }

    Box BoxWith(Dealings them)
    {
        var p = Partner; var none = new Swap(); var theirs = p?._swap ?? none;
        var goods = Enum.GetValues<Ware>().Where(w => (int)w < _swap.Gives.Length); foreach (var w in goods) _swap.Gives[(int)w] = Math.Min(_swap.Gives[(int)w], Me.Has(w)); _swap.Coins = Math.Clamp(_swap.Coins, 0, Me.Coins);
        // Whoever has agreed did so to what lay there then. If any of it has gone since, by whatever way, they have not agreed to what is left.
        int stamp = Box.StampOf(_swap, theirs, 0); if (_shook && stamp != _shookOn) _shook = false; if (p is { _shook: true } && Box.StampOf(theirs, _swap, 0) != p._shookOn) { p._shook = false; p.Stale = true; }
        bool nothing = _swap.Empty && theirs.Empty;
        string says = nothing ? "Put down what you would give. They put down theirs." : _shook ? "You have agreed. It is up to them now." : p?._shook == true ? "They agree to that. It is up to you now." : p == null ? "They have not turned to you yet." : "You both have to agree.";
        return new(goods.Where(w => Me.Has(w) > 0).Select(w => new Good(w, Me.Has(w), _swap.Gives[(int)w], "")).ToArray(), goods.Where(w => theirs.Gives[(int)w] > 0).Select(w => new Good(w, theirs.Gives[(int)w], theirs.Gives[(int)w], "")).ToArray(),
            Me.Coins, _swap.Coins, -1, theirs.Coins, false, says, false, !nothing && !_shook && p != null, _shook, p?._shook == true, stamp, Array.Empty<Pledge>());
    }

    /// <summary>What the window of the trade box sends back. Null if it is none of its words. It is not among the buttons a page offers, so nothing in it is believed.</summary>
    bool SwapDo(string what)
    {
        if (what.Split(':')[0] is not ("put" or "lift" or "want" or "coins" or "even" or "clear" or "shake")) return false;
        if (Write()?.Box is not { } box) { _word = "You are too far away."; return true; }
        if (Topic(_page) is not Talk.All and var about)
        {
            if (!what.StartsWith("shake:")) { Box.Lay(what, box, _swap); return true; } if (!box.Can) return true; if (what != $"shake:{box.Stamp}") { _word = "That has changed. Look at it once more."; return true; }
            var all = VillageTerms(Here()!, about); var picked = all.Where(t => _swap.Terms.Contains(t.Id)).ToList(); _word = _realm.Trade(Me, all, _swap) ?? Agreed(picked); _swap.Clear(); return true;
        }
        var parts = _page.Split(':'); int id = int.Parse(parts[1]); var site = parts[0] == "person" && id == _orderedFrom ? _site : null; var them = With; var stall = parts[0] == "booth" ? _realm.Booths[id] : null; int family = parts[0] == "person" ? _realm.Souls[id].Family : id;
        if (what.StartsWith("shake:"))
        {
            if (!box.Can) return true; if (what != $"shake:{box.Stamp}") { _word = "That has changed. Look at it once more."; return true; }
            if (them != null)
            {
                if (Partner is not { } p) return true; p.BoxWith(this); BoxWith(p); if (!p._shook) { _shook = true; _shookOn = box.Stamp; p.Stale = true; return true; }
                if (_realm.Trade(Me, _swap, p.Me, p._swap) is { } not) { _word = not; p.Say(not); _shook = p._shook = false; p.Stale = true; return true; }
                string mine = List(_swap.Gives, _swap.Coins), theirs = List(p._swap.Gives, p._swap.Coins); _word = Told(mine, theirs); p.Say(Told(theirs, mine)); Hold(Gives(_swap)); p.Hold(Gives(p._swap)); p._swap.Clear(); _swap.Clear(); _shook = p._shook = false; p.Stale = true; return true;
            }
            string gave = List(_swap.Gives, _swap.Coins), got = List(_swap.Gets, -_swap.Coins); var also = _realm.Terms(Me, stall != null ? -1 : family, At, site).Where(t => _swap.Terms.Contains(t.Id)).ToList(); string? no = stall != null ? _realm.Trade(Me, stall, _swap) : _realm.Trade(Me, family, _swap, At, site);
            _word = no ?? string.Join("\n", new[] { gave + got == "" ? "" : Told(gave, got), Agreed(also) }.Where(x => x != "")); if (no == null) { if (also.Any(t => t.About == Talk.Crafts)) { _site = null; _orderedFrom = -1; } Hold(Gives(_swap)); _swap.Clear(); } return true;
        }
        if (what == "even")
        {
            if (them != null) return true; _swap.Coins += (stall != null ? _realm.Weigh(Me, stall, _swap) : _realm.Weigh(Me, family, _swap, _realm.Terms(Me, family, At, site))).Wanting; _swap.Coins = Math.Clamp(_swap.Coins, box.TheirPurse >= 0 ? -box.TheirPurse : _swap.Coins, Me.Coins); return true;
        }
        if (!Box.Lay(what, box, _swap)) return true;
        if (them != null) { _shook = false; if (Partner is { } p) { p._shook = false; p.Stale = true; } else if (!_called && !_swap.Empty) { _called = true; them.Say("Somebody holds something out to you. F turns to them."); } }
        return true;
    }
    /// <summary>What is said of what was agreed to, and what the arrow should point to now.</summary>
    string Agreed(List<Term> terms)
    {
        if (terms.Exists(t => t.Job != null)) { _heading = Mine().LastOrDefault() ?? _heading; _toDoor = -1; }
        foreach (var t in terms) if (t.Id.StartsWith("go.") && t.Id.Split('.') is { Length: 3 } w && _realm.PlaceAt(At) is { } s && _realm.MusterFor(s.Id, int.Parse(w[1]), w[2] == "1") is { } m) { _march = m; _turned = null; }
        return string.Join("\n", terms.Select(t => t.Said).Distinct());
    }
    /// <summary>The matter a page is about, if it is one the whole village is spoken to on.</summary>
    static Talk Topic(string page) => page.Split(':')[0] switch { "jobs" => Talk.Work, "beds" => Talk.Beds, "horses" => Talk.Horses, "oxen" => Talk.Oxen, "benches" => Talk.Benches, "hands" => Talk.Hands, "guild" => Talk.Guilds, "muster" => Talk.March, "strip" => Talk.Land, "debts" => Talk.Debts, "lodge" => Talk.Lodging, "evening" => Talk.Cheer, _ => Talk.All };
    /// <summary>The village they are in, or the one by which they stand: whoever fits a lock or ploughs beside somebody comes out that far.</summary>
    Settlement? Here() => _realm.PlaceAt(At) ?? _realm.PlaceAt(At, 400);
    /// <summary>What the village around them has to say on a matter. Null if there is none.</summary>
    Box? Village(Talk about) => Here() is { } s ? Box.With(_realm, Me, VillageTerms(s, about), _swap) : null;
    List<Term> VillageTerms(Settlement s, Talk about)
    {
        var terms = _realm.Said(Me, s.Id, about, At);
        terms.RemoveAll(t => t.Worker >= 0 || t.About is Talk.Beds or Talk.Benches or Talk.Guilds or Talk.Crafts);
        return terms;
    }
    /// <summary>A page that is nothing but that.</summary>
    Sheet? Asked(Talk about, string title, string note)
    {
        if (Here() is not { } s) return null;
        if (about == Talk.Benches)
            return new(title + s.Name, "Speak to the craft worker at their post.", _realm.BenchesToHire(Me, At)
                .Concat(_realm.GearHere(Me, At)).Take(16).Select(b => new Line($"{_realm.NameOf(_realm.Families[b.Family])} family, {Callings.Of(b.Job)!.KitName}", new Knob($"seek:{b.Family}", "Find their house", true))).ToArray());
        if (about == Talk.Hands)
        {
            var terms = _realm.Said(Me, s.Id, about, At);
            var rows = terms.Where(t => t.Worker >= 0).Select(t => new Line($"{t.Name}, {t.Worth}", new Knob($"find:{t.Worker}", "Find them at work", true))).ToArray();
            terms.RemoveAll(t => t.Worker >= 0);
            return new(title + s.Name, note, rows, terms.Count == 0 ? null : Box.With(_realm, Me, terms, _swap));
        }
        return new(title + s.Name, note, Array.Empty<Line>(), Village(about));
    }
    /// <summary>What is seen in the hand of whoever has just traded: money, or goods.</summary>
    Palm Gives(Swap s) => s.Coins != 0 ? PaysWith : Palm.Goods;
    static string Told(string gave, string got) => gave == "" ? $"You are given {got}." : got == "" ? $"You hand over {gave}." : $"You give {gave} for {got}.";
    static string List(int[] goods, long coins)
    {
        var all = new List<string>(); for (int w = 0; w < goods.Length; w++) if (goods[w] > 0) all.Add($"{Realm.Counted(goods[w], (Ware)w)}"); if (coins > 0) all.Add($"{coins:N0} coins");
        return all.Count > 1 ? string.Join(", ", all.SkipLast(1)) + " and " + all[^1] : all.FirstOrDefault() ?? "";
    }
}
