namespace LivingWorld.Sim;

public sealed partial class Settler
{
    /// <summary>The day something they had built last fell in for want of planks, or -1.</summary>
    public int HomeFellOn { get; internal set; } = -1;
}

public sealed partial class Stead
{
    /// <summary>The planks in everything that stands here, if whoever built has said (<see cref="Realm.TimberIn"/>). Nought while nobody has: then nothing of it weathers.</summary>
    public int Timber { get; internal set; }
    /// <summary>Planks' worth of it that weather has spoiled and nobody has made good yet.</summary>
    public double Worn { get; internal set; }
    /// <summary>The day it fell in for want of planks, or -1, and the share of its timber that was rotten then. Both are forgotten once what was left has been cleared away.</summary>
    public int FellOn { get; internal set; } = -1; internal double Rotted;
}

// What somebody played has built by hand weathers as the villagers' houses do, by the same share of its timber a year, and wants planks now
// and then. Left alone the roof comes to let the weather in, and then it shuts the room less: more logs on a winter night, a deeper cold
// without them, a chest easier come at. Nothing is asked of a building whose timber nobody has told the land.
public sealed partial class Realm
{
    /// <summary>The planks in what has been built by hand, as <see cref="SetBuilt"/> wants them: what every piece that stands took.</summary>
    public static int TimberIn(IEnumerable<Lot> lots) { int n = 0; foreach (var lot in lots) foreach (var p in lot.Pieces) n += Lots.PartOf(p.Piece)?.Planks ?? 0; return n; }

    /// <summary>How badly a roof lets the weather in, 0 to 1, by the share of the building's timber that is spoiled. A year's weather does nothing yet; eight or nine years unseen to and it is no roof.</summary>
    static double Leaking(double worn, double timber) => timber > 0 ? Math.Clamp((worn / timber - 0.04) / 0.3, 0, 1) : 0;
    /// <summary>How badly the roof of what somebody has built lets the weather in, 0 to 1.</summary>
    public double Leaks(Settler keeper) => SteadOf(keeper) is { } st ? Leaking(st.Worn, st.Timber) : 0;

    /// <summary>Takes the timber of a building as the builder now says it is; a caller that does not say leaves it as it was. What is taken down takes its share of the rot with it; what is put up is sound.</summary>
    void SetTimber(Stead st, int? timber)
    {
        if (timber is not { } said) return; int now = Math.Max(0, said); if (now == st.Timber) return;
        if (now < st.Timber) st.Worn *= now / (double)st.Timber; st.Timber = now; st.Keeper.Touch();
    }
    /// <summary>
    /// A day of weather on what stands by somebody's own hand. With as much of its timber gone as ruins any building nobody mends
    /// (<see cref="FallsIn"/>), it falls in.
    /// </summary>
    void SteadsWeather()
    {
        foreach (var st in _steads)
        {
            if (st.Timber <= 0 || st.Cells.Count == 0) continue; st.Worn += st.Timber * RotsAYear / World.DaysPerYear;
            if (st.Worn >= st.Timber * FallsIn) FallIn(st);
        }
    }
    /// <summary>
    /// What nobody set a plank in for years comes down, every square of it, the way squares come down that people pull down: whoever shows the
    /// building takes its pieces off (<see cref="PulledDown"/>) and says so (<see cref="ClearedAway"/>). Of the planks left lying then, the
    /// rotten share is gone. What stood inside stands in the open.
    /// </summary>
    void FallIn(Stead st)
    {
        var down = st.Cells.ToList(); st.Rotted = Math.Clamp(st.Worn / st.Timber, 0, 1); st.FellOn = Day; foreach (var c in down) st.Down.Add(c); st.Cells.Clear(); st.Worn = 0; st.Timber = 0; st.Keeper.HomeFellOn = Day; HandChanged(down); st.Keeper.Touch();
        var s = Nearest(down[0]); Tell("building", Map.Distance(s.Centre, down[0]) < 400 ? $"A house by {s.Name} that nobody had seen to for years has fallen in." : "A house out in the wilds that nobody had seen to for years has fallen in.");
    }
    /// <summary>True from the day what they built fell in for want of planks until what is left has been cleared away.</summary>
    public bool FellIn(Settler who) => SteadOf(who) is { FellOn: >= 0 };
    /// <summary>The days until what they built falls in if nobody sets a plank. Null where nothing of theirs weathers.</summary>
    public double? DaysToFallIn(Settler keeper) => SteadOf(keeper) is { Timber: > 0, Cells.Count: > 0 } st ? Math.Max(0, (st.Timber * FallsIn - st.Worn) / (st.Timber * RotsAYear / World.DaysPerYear)) : null;
    /// <summary>Where a house fell in, the rotten share of the planks left lying on its squares today is good for nothing.</summary>
    void RotLying(Stead st)
    {
        if (st.FellOn < 0) return; var on = new HashSet<Point>(st.Down.Select(Stead.Square));
        foreach (var s in _spills) if (s.Of == st.Keeper && s.Day == Day && !s.Free && s.Coins == 0 && s.Arms.Count == 0 && on.Contains(Stead.Square(s.At))) s.Goods[(int)Ware.Plank] = (int)Math.Floor(s.Goods[(int)Ware.Plank] * (1 - st.Rotted));
        _spills.RemoveAll(s => s.Of == st.Keeper && s.Empty); st.FellOn = -1; st.Rotted = 0;
    }

    /// <summary>Why they cannot see to their building's timber here and now. Null if they can.</summary>
    public string? WhyNotPatch(Settler who, Point at)
    {
        if (!_settlers.Contains(who) || SteadOf(who) is not { Timber: > 0 } st || OwnSquare(who, at) == null) return "Stand on what you have built to see to it.";
        if (st.Worn < 1) return "Nothing of it wants a plank yet."; if (!who.HasTool(Ware.Hammer)) return "You need a hammer for it."; if (who.Has(Ware.Plank) < 1) return "It wants planks, and you have none with you.";
        if (who.DayLeft(Day) < 0.01) return "You are exhausted."; return null;
    }
    /// <summary>
    /// A spell on their own building with planks and a tool: spoiled timber comes out and sound planks go in, at a builder's pace, as many
    /// as the spell, the pack and the damage allow. Returns the planks set.
    /// </summary>
    public int PatchUp(Settler who, Point at)
    {
        if (WhyNotPatch(who, at) != null || SteadOf(who) is not { } st) return 0; double hand = Strength(who, tool: Ware.Hammer); if (hand <= 0) return 0;
        int n = Math.Min(Math.Min(who.Has(Ware.Plank), (int)Math.Floor(st.Worn)), Math.Max(1, (int)Math.Round(Carpentry.PlanksPerDay * hand))); who.Spend(Ware.Plank, n); st.Worn = Math.Max(0, st.Worn - n); who.Touch(); return n;
    }

    /// <summary>The planks at hand for work on their building at a spot: in the pack, and in their chests a few steps off.</summary>
    public int PlanksBy(Settler who, Point at) => who.Has(Ware.Plank) + _chests.Where(c => c.Keeper == who && Map.Distance(c.At, at) < LogsWithin).Sum(c => c.Has(Ware.Plank));
    /// <summary>
    /// Whoever in the village would put their own work down today and see to the timber of a building somebody stands on, with the keeper's
    /// planks: the one who asks least for each plank set, at their own day's asking and their own pace as a builder. Null where nothing
    /// wants a plank, there are no planks at hand, no village is near, or nobody will.
    /// </summary>
    public (int Who, int Planks, long Price)? PatchOffer(Settler who, Point at)
    {
        if (!_settlers.Contains(who) || SteadOf(who) is not { Timber: > 0, Worn: >= 1 } st || OwnSquare(who, at) == null || PlaceAt(at) is not { } s || Shuns(s, who)) return null;
        int most = Math.Min(PlanksBy(who, at), (int)Math.Floor(st.Worn)); if (most < 1) return null; (int, int, long)? best = null; double least = double.MaxValue;
        foreach (var p in Able(s))
        {
            var f = Families[p.Family]; if (p.Taken == Day || p.Calling == Job.Guard || Shuns(f, who) || KeepsFor(p.Id) || Marches(p.Id)) continue;
            double pace = Carpentry.PlanksPerDay * Math.Max(0.45, p.SkillAt(Job.Builder)) * Tooled(f, Job.Builder), each = Asks(p) / pace; if (each >= least) continue;
            int n = Math.Min(most, (int)pace); if (n < 1) continue; least = each; best = (p.Id, n, Math.Max(1, (long)Math.Ceiling(each * n)));
        }
        return best;
    }
    /// <summary>They put their own work down for the day and set the planks, out of the keeper's pack first and then the chests by. Returns how many.</summary>
    public int HavePatched(Settler who, Point at)
    {
        if (PatchOffer(who, at) is not { } o || who.Coins < o.Price || SteadOf(who) is not { } st) return 0; var p = Souls[o.Who]; var f = Families[p.Family];
        who.Pay(-o.Price); f.Coins += o.Price; f.Took += o.Price; p.Hire += 0.02 * o.Price; p.Taken = Day; p.For = -1; p.Doing = Doing.Build; p.Acting = Job.Builder; p.At = at; p.AtHome = false; WearTool(f, Job.Builder); Learn(p, Job.Builder); Know(who, f.Id);
        int left = o.Planks - Math.Min(o.Planks, who.Has(Ware.Plank)); who.Spend(Ware.Plank, o.Planks - left);
        foreach (var c in _chests) { if (left == 0) break; if (c.Keeper != who || Map.Distance(c.At, at) >= LogsWithin) continue; int n = Math.Min(left, c.Has(Ware.Plank)); c.Books.Stock[(int)Ware.Plank] -= n; left -= n; }
        st.Worn = Math.Max(0, st.Worn - o.Planks); who.Touch(); return o.Planks;
    }
}
