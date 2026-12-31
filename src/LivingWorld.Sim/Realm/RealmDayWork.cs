namespace LivingWorld.Sim;

/// <summary>
/// A day beside a household on its land or at its bench, for a played person. It is wanted by the same reckoning as what a household asks of its
/// neighbours each morning (<see cref="Wants(Family, Settlement, List{Need})"/>), it uses up the same day of theirs as their own work, and what comes of it is the household's.
/// </summary>
public sealed partial class Realm
{
    /// <summary>The spells there are in a day's work.</summary>
    const int Spells = (int)(1 / ASpell);
    /// <summary>What the season asks for on the land, in words.</summary>
    public string FieldWork => Season switch { 0 => "plough and sow", 1 => "weed the corn", _ => "bring in the corn" };

    /// <summary>What somebody at the bench of another can help with: a craft with gear, done where they live, out of stuff they have.</summary>
    static bool HelpsAt(Job trade) => OwnCrafts.FirstOrDefault(c => c.Job == trade) is { Takes.Length: > 0 } c && WildOf(c) == null;

    void DayWork(Family f, Settlement s, double ask, Point door, string name, Action<RealmJob> add)
    {
        if (f.Coins <= s.Market.Plain * Eats(f) * 5) return; var needs = new List<Need>(); Wants(f, s, needs); bool field = false;
        foreach (var n in needs)
        {
            // They meet somewhere between, as among neighbours. Where it is worth less to them than most would ask, that is all they offer, and it is for whoever wants it.
            long pay = (long)Math.Floor(n.Worth < ask ? n.Worth : ask + 0.25 * (n.Worth - ask));
            if (n.Strip != null && !field && NextStrip(f) is { } x)
            {
                field = true; string why = Season switch { 0 => "who have more to sow than hands", 1 => "whose weeds are getting ahead of them", _ => "who have more corn standing than hands" };
                add(new(TaskKind.Field, Profession.Food, s.Id, f.Id, Ware.Grain, Spells, pay, x.At, -1, 3, $"A day to {FieldWork} for {name}, {why}."));
            }
            else if (n.What == Chore.Craft && HelpsAt(n.Trade) && f.GearFor(n.Trade) != null) { var c = Callings.Of(n.Trade)!; add(new(TaskKind.Craft, Profession.Resources, s.Id, f.Id, c.Makes[0].W, Spells, pay, door, (int)n.Trade, 3, $"A day's help for {name}, who are asked for more {Named(c.Makes[0].W)} than their {c.Name} can make.")); }
        }
    }
    /// <summary>What a played person has given their word on is not asked of a neighbour as well.</summary>
    void Promised(Family f, List<Need> needs)
    {
        foreach (var t in _tasks) if (t.State == JobState.Open && t.Job.Client == f.Id && t.Job.Kind is TaskKind.Field or TaskKind.Craft)
            if (needs.FindIndex(n => n.F == f && (t.Job.Kind == TaskKind.Field ? n.Strip != null : n.What == Chore.Craft && (int)n.Trade == t.Job.Target)) is >= 0 and var i) needs.RemoveAt(i);
    }

    /// <summary>Whether the season asks for anything on a strip of theirs that somebody could do today.</summary>
    bool WantsHands(Family f, Croft x) => Season switch { 0 => !x.Tired && (x.Rough > 0 || x.Sown < 1 && f.Stock[(int)Ware.Grain] >= 0.5), 1 => Overgrown(x) > 0, 2 => x.Sown > 0 && x.Reaped < 1, _ => false };
    Croft? NextStrip(Family f) => f.Fields.Find(x => WantsHands(f, x));
    /// <summary>Whether somebody stands on a strip of the household's that there is work on, or where they were sent if there is none left.</summary>
    public bool OnTheirLand(RealmJob j, Point at) => StripAt(at) is { } x && Families[j.Client] is var f && f.Fields.Contains(x) && WantsHands(f, x) || NextStrip(Families[j.Client]) == null && Map.Distance(at, j.At) < Sim.Holding.Near;
    /// <summary>Whether the ground they stand on still has trees and stumps to come out.</summary>
    public bool ToClear(Point at) => Season == 0 && StripAt(at) is { Rough: > 0 };

    JobStep WorkBeside(Undertaking t, Point at)
    {
        static JobStep No(string say) => new(false, false, 0, 0, false, say);
        var j = t.Job; var who = t.Who; var f = Families[j.Client]; var s = Places[j.Place]; var c = j.Kind == TaskKind.Craft ? Callings.Of((Job)j.Target)! : null;
        if (c == null ? !OnTheirLand(j, at) : Map.Distance(at, j.At) > HireBoard.Near) return No("Not here.");
        double can = c == null ? 0 : c.Takes.Min(x => f.Stock[(int)x.W] / x.N);
        if (c is { Job: Job.Potter }) can = Math.Min(can, KilnRoom(f, c));
        if (f.Gone || (c == null ? NextStrip(f) == null : can < 0.05 || Geared(f, c) == 0)) return NoMore(t);
        if (who.DayLeft(Day) < ASpell - 0.01) return No("You are exhausted. Rest a while, or sleep.");
        if (c == null) Tills(who, f, StripAt(at)!); else WorksWith(who, f, s.Market, c, can);
        if (++t.Did >= j.Count) return Finish(t); who.Touch(); string left = $"{t.Did} of {j.Count} parts of the day done.";
        // With one strip done they are shown to the next.
        if (c == null && NextStrip(f) is { } next && !OnTheirLand(j, at)) { t.Job = j with { At = next.At }; left += " That strip is seen to. The arrow shows the next."; }
        return new(true, false, 0, 0, false, left);
    }
    /// <summary>There is nothing left to do of it: they are paid for what they did, and the rest goes back.</summary>
    JobStep NoMore(Undertaking t)
    {
        long paid = t.Held * t.Did / t.Job.Count; t.Held -= paid; t.Who.Pay(paid); int goods = t.Goods * t.Did / t.Job.Count; if (goods > 0) { Give(t.Who, t.Job.At, t.Job.Wages, goods); t.Goods -= goods; } Back(t); t.State = t.Did > 0 ? JobState.Done : JobState.Off; if (t.Did > 0) { t.Who.Career.Done++; Know(t.Who, t.Job.Client); } t.Who.Touch();
        return new(true, true, paid, 0, false, t.Did > 0 ? $"There is no more to do here. {(t.Job.Measure > 0 ? Counted(goods, t.Job.Wages) : $"{paid} coins")} for what you did." : "They have seen to it themselves. You are free of it.");
    }

    /// <summary>A spell on a strip of theirs, with what oxen their field can spare.</summary>
    void Tills(Settler who, Family f, Croft x)
    {
        double hand = Strength(who); if (x.Rough > 0 && Season == 0) { Grub(x, hand, f); return; }
        if (Season == 1) { x.Tended += hand / x.Size; return; }
        if (Season == 0)
        {
            double team = Yoked(x.In, f, ASpell), pace = PloughPace(team) / (Croft.SowDays * x.Size), sown = Seeds(f, x, Math.Min(1 - x.Sown, hand * pace)); x.Sown = Math.Min(1, x.Sown + sown + 1e-9);
            Drew(x.In, f, -1, team * sown / pace); return;
        }
        double part = Math.Min(1 - x.Reaped, hand / (Croft.ReapDays * x.Size)), grain = part * YieldOf(x); x.Reaped = Math.Min(1, x.Reaped + part + 1e-9); f.Stock[(int)Ware.Grain] += (float)grain; Places[f.Place].Market.MadeToday[(int)Ware.Grain] += grain;
    }
    /// <summary>A spell at their bench, out of their stuff. Whoever helps learns the craft by it as at a bench of their own.</summary>
    void WorksWith(Settler who, Family f, Market m, Livelihood c, double can)
    {
        double skill = who.CraftSkill(c.Job), done = Math.Min(can, Strength(who) * skill * Geared(f, c) * (c.Job == Job.Miller && !Mill(f) ? 0.25 : 1));
        foreach (var (w, n) in c.Takes) { f.Stock[(int)w] = (float)Math.Max(0, f.Stock[(int)w] - n * done); m.UsedToday[(int)w] += n * done; }
        foreach (var (w, n) in c.Makes) { f.Stock[(int)w] += (float)(n * done); m.MadeToday[(int)w] += n * done; }
        if (f.GearFor(c.Job) is { } gear) { gear.Worn += ASpell / GearLasts; gear.UsedOn = Day; } who.Crafts[c.Job] = skill + 0.0035 * ASpell * Math.Max(0, 1.4 - skill);
    }
}
