namespace LivingWorld.Sim;

/// <summary>What one family pays somebody from another to do.</summary>
public enum Chore : byte { Plough, Harvest, Firewood, Nurse, Craft, Weed, Herd, Build }

/// <summary>
/// Work for others by the day, agreed in the morning before anybody sets to their own. A family with more to do than hands, and coin to spare, asks whoever wants least for it.
/// Nobody is given the part: those who keep being asked come to live by it, and are known for what they are mostly asked to do.
/// </summary>
public sealed partial class Realm
{
    readonly record struct Need(Family F, Chore What, double Worth, Croft? Strip, Soul? Sick, Job Trade = Job.None, Holding? By = null);
    public int Hired => HiredFor.Sum() + HiredToWeed + HiredToBuild;
    /// <summary>Days of hired work so far, by kind.</summary>
    public readonly int[] HiredFor = new int[5];
    /// <summary>Days somebody of the land was out with a played person's beasts for pay, since the beginning.</summary>
    public int HiredToHerd;
    /// <summary>Those hired to weed and scare the crows. They are counted by themselves, because older saves know only the five kinds above.</summary>
    public int HiredToWeed;
    /// <summary>Those hired to build on another household's house, counted by themselves for the same reason.</summary>
    public int HiredToBuild;

    void HireOut()
    {
        TitlesDay(); foreach (var f in Families) f.Took = 0;
        foreach (var s in Places)
        {
            if (!s.Living) continue; List<Need>? needs = null;
            foreach (int id in s.Families) if (Families[id] is { Gone: false } f && f.Coins > s.Market.Plain * Eats(f) * 5) { Wants(f, s, needs ??= new()); Promised(f, needs); }
            foreach (var h in _holdings) if (h.Place == s.Id) Wants(h, needs ??= new());
            foreach (int id in s.Families) foreach (int k in Families[id].Members) { var p = Souls[k]; if (p.Hire > 0) p.Hire *= 0.98; if (p.Asked > 0) p.Asked *= 0.98f; }
            bool benches = _benches.Exists(x => x.Place == s.Id && x.Lent < 0 && (x.Most > 0 || x.Word.Length > 0)); if (needs is not { Count: > 0 } && !benches) continue; needs ??= new();
            var own = new Dictionary<int, double>(); foreach (var n in needs) if (n.Strip != null && n.By == null) own[n.F.Id] = n.Worth;
            // Nobody leaves their own corn standing for somebody else's unless it pays better.
            var idle = Able(s).Where(p => p.Calling != Job.Guard && p.Taken != Day && !KeepsFor(p.Id)).Select(p => (P: p, Ask: Math.Max(Asks(p), own.GetValueOrDefault(p.Family)))).OrderBy(x => x.Ask).ToList();
            foreach (var need in needs.OrderBy(n => n.What == Chore.Build).ThenByDescending(n => n.Worth))      // corn, wood and the sick first: a house can wait
            {
                int i = -1; double best = double.MaxValue;
                for (int k = 0; k < idle.Count; k++) if (idle[k].P is var who && who.Family != need.F.Id && (need.By == null || !Shuns(Families[who.Family], need.By.Keeper)) && (need.By != null && PersonOf(need.By.Keeper) is { } boss ? FeelingAbout(who, boss.Id) : Feels(Families[who.Family], need.F)) is var feels && feels > -Friend && idle[k].Ask / Trusted(who, need) * (1 - 0.3 * feels) is var dear && dear < best) { best = dear; i = k; }
                if (i < 0) continue; var (p, ask) = idle[i];
                // They meet somewhere between what the one wants and what it is worth to the other.
                long pay = (long)Math.Ceiling(ask + 0.25 * Math.Max(0, need.Worth - ask)); if (need.Worth < ask || need.F.Coins < pay) continue;
                if (!Serve(p, need, s)) continue; idle.RemoveAt(i); if (need.By == null && need.F.Id >= 0) CallsOn(Head(need.F), Families[p.Family], $"Goes to ask {p.Name} to help", 8); if (need.What == Chore.Weed) HiredToWeed++; else if (need.What == Chore.Herd) HiredToHerd++; else if (need.What == Chore.Build) HiredToBuild++; else HiredFor[(int)need.What]++; if (need.By != null) { need.By.Came++; Know(need.By.Keeper, p.Family); }
                var home = Families[p.Family]; need.F.Coins -= pay; home.Coins += pay; home.Took += pay; p.Hire += 0.02 * pay; p.Asked += 0.02f; p.For = p.LastFor = need.F.Id; p.Taken = Day; if (p.Asked < 0.05f || p.Known == need.What && p.Asked < 0.1f) (p.Known, p.KnownTrade) = (need.What, need.Trade);
            }
            if (benches) HandsCome(s, idle);
        }
    }

    /// <summary>
    /// How much a day of theirs is worth beside anybody else's: by how good they are at it, by how often people have seen them do it
    /// lately, and more to a family they have already worked for. This is what makes a day's favour into somebody's living.
    /// </summary>
    static double Trusted(Soul p, Need need) => p.SkillAt(need.What switch { Chore.Firewood => Job.Woodcutter, Chore.Nurse => Job.Healer, Chore.Build => Job.Builder, Chore.Craft => need.Trade, _ => Job.Farmer })
        * (1 + (p.Known == need.What && p.KnownTrade == need.Trade ? Math.Min(0.6, 3 * p.Asked) : 0)) * (p.LastFor == need.F.Id ? 1.25 : 1);

    void Wants(Family f, Settlement s, List<Need> into)
    {
        var m = s.Market; double corn = m.Price[(int)Ware.Grain]; int farmers = 0; foreach (int i in f.Members) if (Souls[i].Calling == Job.Farmer && !Souls[i].Sick) farmers++;
        // More land than hands: what is not sown or cut in time is lost.
        if (Season is 0 or 2 && f.Fields.Count > 0)
        {
            double left = 0; Croft? next = null; foreach (var x in f.Fields) { double part = Season == 0 ? x.Tired ? 0 : 1 - x.Sown : x.Sown > 0 ? 1 - x.Reaped : 0; if (part <= 0.02) continue; left += part * x.Size * (Season == 0 ? Croft.SowDays : Croft.ReapDays) + x.Rough; next = x; }
            double time = (Season == 0 ? 30 : 90) - DayOfYear; if (next != null && left > time * Math.Max(0.3, farmers) * 0.8)
            {
                double each = YieldOfFull(next) / next.Size * corn; int most = (int)Math.Min(3, Math.Ceiling(left / Math.Max(1, time) - farmers)); double worth = Season == 0 ? each / Croft.SowDays * 0.5 : each / Croft.ReapDays;
                for (int n = 0; n < Math.Max(1, most); n++) into.Add(new(f, Season == 0 ? Chore.Plough : Chore.Harvest, worth, next, null));
            }
        }
        // More weeds than the family can keep down. What they choke is not much on any one day, so this is asked for only when corn is dear beside a day's pay.
        if (Season == 1 && f.Fields.Count > 0)
        {
            double behind = 0; Croft? worst = null; foreach (var x in f.Fields) { double lag = Overgrown(x); if (lag <= 0) continue; behind += lag * x.Size; if (worst == null || lag > Overgrown(worst)) worst = x; }
            if (worst != null && behind > 1.5 * farmers) for (int n = 0; n < Math.Min(3, Math.Ceiling(behind - farmers)); n++) into.Add(new(f, Chore.Weed, YieldOfFull(worst) / worst.Size * worst.Sown * 0.25 / 3 * corn * 0.8, worst, null));
        }
        if (f.Stock[(int)Ware.Log] < 1.5 && s.Lie.WoodCell >= 0) into.Add(new(f, Chore.Firewood, 5 * m.Price[(int)Ware.Log] * (1 + 3 * f.Cold), null, null));
        // More is asked for than the workshop can make: a helper, as long as there is stuff to work with. They learn the trade by it.
        foreach (int i in f.Members)
        {
            if (Souls[i].Calling is not (not (Job.None or Job.Forager or Job.Farmer or Job.Merchant or Job.Guard or Job.Grocer or Job.Priest or Job.Healer or Job.Coachman) and var trade) || Callings.Of(trade) is not { } c) continue;
            var (made, n) = c.Makes[0]; double runs = trade == Job.Potter ? KilnRoom(f, c) : 3; foreach (var (w, k) in c.Takes) runs = Math.Min(runs, f.Stock[(int)w] / k);
            double lack = m.Unmet[(int)made]; if (runs < 1.8 || lack < 0.15 * n) continue;
            double worth = 0; foreach (var (w, k) in c.Makes) worth += k * m.Price[(int)w]; foreach (var (w, k) in c.Takes) worth -= k * m.Price[(int)w];
            into.Add(new(f, Chore.Craft, worth * 0.6 * Math.Min(1, lack / n), null, null, trade)); break;
        }
        // A house going up with its timber by it: the same day's building, at the same pay, as a played person is offered, unless one of them has given their word on it.
        if (f.Home is { Complete: false, Planks: > 0 } && f.Coins > m.Plain * Eats(f) * 20 && !_tasks.Exists(t => t.State == JobState.Open && t.Job is { Kind: TaskKind.Build, Target: < 0 } j && j.Client == f.Id)) into.Add(new(f, Chore.Build, m.Price[(int)Ware.Building] * 0.9, null, null));
        // Somebody lies sick and everybody else is out at work.
        foreach (int i in f.Members) if (Souls[i] is { Sick: true } p) { if (!f.Members.Exists(k => k != i && Souls[k].Grown(Day) && Souls[k].AtHome && !Souls[k].Sick)) into.Add(new(f, Chore.Nurse, m.DaysPay * (0.3 + 0.7 * (1 - p.Health)) * Math.Min(2, f.Coins / (Comfort * m.DaysPay)), null, p)); break; }
    }
    /// <summary>How many weedings a strip is behind by now, of the three that corn wants.</summary>
    double Overgrown(Croft x) => x.Sown <= 0 ? 0 : Math.Max(0, Math.Min(3, DayOfYear * 0.1 - 2.9) - x.Tended);
    double YieldOfFull(Croft x) => Croft.Yields * x.Size * x.Soil * (0.5 + 0.55 * x.Heart);

    /// <summary>A day of it. False if there turns out to be nothing to do.</summary>
    bool Serve(Soul p, Need need, Settlement s)
    {
        var f = need.F; var home = Families[p.Family]; p.For = -1; p.Doing = Doing.Work; p.AtHome = false;
        switch (need.What)
        {
            case Chore.Plough or Chore.Harvest:
                double left = Hand(p, home, Job.Farmer, false); Croft? last = null;
                foreach (var x in f.Fields)
                {
                    if (left < 0.05) break; double part, pace;
                    if (need.What == Chore.Plough) { if (x.Tired || x.Sown >= 1) continue; if (x.Rough > 0 && (left = Grub(x, left, f)) <= 0.05) { last = x; break; } if (need.By != null && Season != 0) { if (left < Hand(p, home, Job.Farmer, false)) last = x; continue; } double team = need.By == null ? Yoked(x.In, f, left) : Math.Min(FullTeam, Math.Max(0, Strong(home) - home.Drawn) + Yoked(x.In, f, left, need.By.LentOn == Day ? need.By.Lent : 0)); pace = PloughPace(team) * Tired(Map.Distance(x.At, s.Centre), 1) / (Croft.SowDays * x.Size); part = Seeds(f, x, Math.Min(1 - x.Sown, left * pace)); if (part < 1e-4) continue; Drew(x.In, f, p.Id, team * part / pace); x.Sown = Math.Min(1, x.Sown + part + 1e-9); }
                    else { if (x.Sown <= 0 || x.Reaped >= 1) continue; pace = Tired(Map.Distance(x.At, s.Centre), 1.5) / (Croft.ReapDays * x.Size); part = Math.Min(1 - x.Reaped, left * pace); double grain = part * YieldOf(x); x.Reaped = Math.Min(1, x.Reaped + part + 1e-9); f.Stock[(int)Ware.Grain] += (float)grain; s.Market.MadeToday[(int)Ware.Grain] += grain; }
                    left -= part / pace; last = x;
                }
                if (last == null) { p.Doing = Doing.Rest; p.AtHome = true; return false; }
                s.Market.WorkedToday++; p.Acting = Job.Farmer; p.At = On(last, p.Id + Day); Learn(p, Job.Farmer); return true;
            case Chore.Weed:
                double hand = Hand(p, home, Job.Farmer, false); Croft? weeded = null;
                foreach (var x in f.Fields.OrderByDescending(Overgrown).ToList()) { if (hand < 0.05 || Overgrown(x) <= 0) break; double part = Math.Min(1.5, hand / x.Size); x.Tended += part; hand -= part * x.Size; weeded = x; }
                if (weeded == null) { p.Doing = Doing.Rest; p.AtHome = true; return false; }
                s.Market.WorkedToday++; p.Acting = Job.Farmer; p.At = On(weeded, p.Id + Day); Learn(p, Job.Farmer); return true;
            case Chore.Herd:
                // Somebody of the village out on the grass with a played person's beasts for the day: the wool and the milk are the owner's, and nothing strays.
                if (need.By is not { } hold || Pasture(hold.Place) is not { } grass || hold.Beasts - hold.Minded < 1) { p.Doing = Doing.Rest; p.AtHome = true; return false; }
                double kept = Math.Min(Minds * Math.Max(0.5, Hand(p, home, Job.Herder, false)), hold.Beasts - hold.Minded), wool = kept * Fleece(s) / Minds, cheese = kept * Milk(s) / Minds * s.Fat * (Season == 3 ? 0.4 : 1.2); hold.Minded += kept;
                hold.Books.Stock[(int)Ware.Wool] += (float)wool; hold.Books.Stock[(int)Ware.Cheese] += (float)cheese; s.Market.MadeToday[(int)Ware.Wool] += wool; s.Market.MadeToday[(int)Ware.Cheese] += cheese;
                s.Market.WorkedToday++; p.Acting = Job.Herder; p.At = grass; Learn(p, Job.Herder); return true;
            case Chore.Firewood:
                float had = home.Stock[(int)Ware.Log]; if (!Fell(p, home, s, 6)) { p.Doing = Doing.Rest; p.AtHome = true; return false; }
                float got = home.Stock[(int)Ware.Log] - had; home.Stock[(int)Ware.Log] = had; f.Stock[(int)Ware.Log] += got; return true;
            case Chore.Build:
                if (f.Home is not { Complete: false } house || house.Build(Hand(p, home, Job.Builder, false), Roofed(f), Day) < 0.05) { p.Doing = Doing.Rest; p.AtHome = true; return false; }
                s.Market.WorkedToday++; p.Doing = Doing.Build; p.Acting = Job.Builder; p.At = house.Pitch.On(3 * (Own(p.Id, Day, 4) - 0.5), Pitch.Front + 1); Learn(p, Job.Builder); return true;
            case Chore.Craft: if (Toil(p, f, s, need.Trade)) return true; p.Doing = Doing.Rest; p.AtHome = true; return false;
            default:
                need.Sick!.Health = Math.Min(1, need.Sick.Health + 0.06); if (_rng.Chance(0.12)) need.Sick.Sick = false;
                p.Acting = Job.Healer; p.At = HomeOf(f); Learn(p, Job.Healer); return true;
        }
    }

    /// <summary>The house going up that somebody is at work by, and the pieces that went up on it in the day just lived through, in order.</summary>
    internal (House? House, List<Laid>? Pieces) GoesUpToday(Point at)
    {
        foreach (var h in Houses.Where(h => !h.Complete && Map.Distance(h.Pitch.Door, at) < 6).OrderBy(h => Map.Distance(h.Pitch.Door, at))) { var all = h.Standing(Day - 1, out int n); if (n > 0) return (h, all.GetRange(all.Count - n, n)); }
        return default;
    }
    /// <summary>Where somebody stands to put a piece up: out of doors by the wall nearest to it. Null if there is no room on any side.</summary>
    internal Point? Beside(House h, Laid piece, int who)
    {
        var plot = h.Pitch; double along = 1.2 * (Own(who, 5, 41) - 0.5); double x = piece.X, z = piece.Z;
        foreach (var (_, q) in new[] { (x - plot.X0, plot.On(plot.X0 - 0.9, z + along)), (plot.X1 - x, plot.On(plot.X1 + 0.9, z + along)), (z - plot.Z0, plot.On(x + along, plot.Z0 - 0.9)), (plot.Z1 - z, plot.On(x + along, plot.Z1 + 0.9)) }.OrderBy(s => s.Item1))
            if (!Land.Wet(q) && PlaceAt(q, 40) is var s && (s == null || s.Streets.Open(q) && !s.Streets.OnPlot(q, 0.3))) return q;
        return null;
    }

    /// <summary>What people call somebody who lives by the day, or null if they do not.</summary>
    public string? Byname(Soul p) => p.Asked < 0.12f || p.Calling is not (Job.None or Job.Forager) && p.Asked < 0.35f ? null : p.Known switch { Chore.Plough => "ploughman", Chore.Harvest => "harvest hand", Chore.Firewood => "wood carrier", Chore.Nurse => "nurse", Chore.Weed => "field hand", Chore.Herd => "herder", Chore.Build => "builder's hand", _ => (Callings.Of(p.KnownTrade)?.Name ?? "workshop") + "'s hand" };

    // ---- market days ----

    /// <summary>
    /// Whether a family that lives away from the market walks there today. They go when they run short or have enough to sell, sooner
    /// on a day when they expect others there, and so each market comes to have its day without anybody naming one.
    /// </summary>
    bool GoesToMarket(Family f, Settlement s, Market m, double eats)
    {
        if (s.Id == m.Seat) return true;
        int since = Day - f.Marketed; double larder = Larder(f) / eats, busy = m.Crowd[Day % 7] / Math.Max(0.01, m.Crowd.Average());
        double urge = 0.16 * since + 0.5 * Math.Clamp(1.5 - larder / 3, 0, 1) + 0.45 * Math.Clamp(busy - 1, -0.6, 1.2) + 0.2 * Own(f.Id, Day, 77);
        return urge > 0.9;
    }
    /// <summary>The day of the week when most come in from outside, or the first if none do.</summary>
    public static int MarketDay(Market m) { int best = 0; for (int i = 1; i < 7; i++) if (m.Crowd[i] > m.Crowd[best]) best = i; return best; }
}
