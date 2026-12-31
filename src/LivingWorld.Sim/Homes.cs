namespace LivingWorld.Sim;

/// <summary>The numbers behind building by the townsfolk.</summary>
public static class Carpentry
{
    /// <summary>What a builder lays in a day, in planks, and the day's fee.</summary>
    public const double PlanksPerDay = 10;
    public const int Fee = 550;
    /// <summary>Cutting, dressing and laying a block of stone takes as long as this many planks.</summary>
    public const double BlockEffort = 1.5;
    /// <summary>Taking a piece down takes this share of the time it took to put up. Its planks are kept for the next piece.</summary>
    public const double TakingDown = 0.25;
    /// <summary>What a log usually costs, for working out whether a house can be afforded.</summary>
    public const double LogPrice = 125;
    /// <summary>What a household has by it before it thinks of a house, and keeps back for bread when it adds to one.</summary>
    public const long Least = 3000, KeptBack = 2500;
    /// <summary>What the parents and grandparents of the first families put into the house they live in, besides four times what the family has now.</summary>
    public const long HandedDown = 9000;
    /// <summary>The chance each day that a crowded household with the money sends for a builder.</summary>
    public const double SendsFor = 0.04;
    /// <summary>What burns when a house is hit: nearly all the roof, much of what is upstairs and some of the walls below.</summary>
    public const double RoofLost = 0.9, UpstairsLost = 0.6, DownstairsLost = 0.25;
}

/// <summary>
/// A house, standing piece by piece on its plot. It has a drawing, and some or all of the drawing's pieces are up.
/// </summary>
public sealed partial class House
{
    /// <summary>Stages are what the pieces add up to: a quarter of the work each, and the last means it can be lived in.</summary>
    public const int Finished = 4;
    public const double StageWork = 2.5;
    public int Id;
    public int Stage;
    /// <summary>How far through its stage it is, up to <see cref="StageWork"/>.</summary>
    public double Work;
    public int Household = -1;
    /// <summary>Planks of its timber that have spoiled while nobody lived in it. Whoever moves in has them to make good.</summary>
    public double Worn;
    /// <summary>The day it fell into ruin for want of anybody to see to it, or -1. What still stands of it is a start for whoever builds there again.</summary>
    public int FellOn = -1;
    /// <summary>The ground it stands on: where, which way its door looks, and how much room there is.</summary>
    public Pitch Pitch { get; internal set; }
    /// <summary>Planks brought to the plot and not used yet.</summary>
    public int Planks;
    /// <summary>Goes up whenever a piece is put up or taken down.</summary>
    public int Version { get; private set; }
    internal void Touch() => Version++;

    Design _design;
    Laid[]? _plan; int _shell;
    bool[]? _up;                    // null: all of it
    List<Laid>? _old;               // pieces of the last drawing still in the way of this one
    double _begun;                  // work already put into the piece in hand, in planks
    List<int>? _today; int _todayOn;        // what the village's own builders put up on that day, in order: it is seen going up as the day goes

    /// <summary>What it is meant to be. Setting it says it stands so already; see <see cref="Redraw"/> for changing one that stands.</summary>
    public Design Design { get => _design; set { _design = value; _timber = -1; _plan = null; _up = null; _old = null; _today = null; _marked = null; Version++; } }
    /// <summary>True when nothing is left to do, furniture and all.</summary>
    public bool Complete => _up == null && _old == null;
    int _bedsWere = -1;             // the beds it had when it was last drawn again
    /// <summary>The beds there are to sleep in tonight. While a house that stood is being added to, those it had before: the new ones come with the last piece.</summary>
    public int Beds => Complete || _bedsWere < 0 ? _design.Beds : Math.Min(_bedsWere, _design.Beds);

    int _timber = -1;
    /// <summary>All the planks that go into it as it is drawn.</summary>
    public int Timber { get { if (_timber < 0) { _timber = 0; foreach (var p in Plan) _timber += Lots.PartOf(p.Piece)?.Planks ?? 0; } return _timber; } }

    Laid[] Plan => _plan ??= Architect.Draw(_design, out _shell);

    /// <summary>Every piece standing now, measured from the middle of the plot with the front toward +z, as <see cref="Lot"/> keeps them.</summary>
    public List<Laid> Standing()
    {
        var all = new List<Laid>(Plan.Length);
        for (int i = 0; i < _plan!.Length; i++) if (_up == null || _up[i]) all.Add(_plan[i]);
        if (_old != null) all.AddRange(_old);
        return all;
    }

    /// <summary>The same with the furniture last, and where that begins: what there is to walk round while the house is altered.</summary>
    internal List<Laid> Within(out int shell)
    {
        var plan = Plan; var all = new List<Laid>(); var things = new List<Laid>(); for (int i = 0; i < plan.Length; i++) if (_up == null || _up[i]) (i < _shell ? all : things).Add(plan[i]);
        if (_old != null) foreach (var p in _old) (p.Piece.StartsWith("wall_") || p.Piece.StartsWith("partition_") || p.Piece.StartsWith("floor_") || p.Piece.StartsWith("stairs") || p.Piece.StartsWith("fireplace") ? all : things).Add(p);
        shell = all.Count; all.AddRange(things); return all;
    }

    /// <summary>
    /// Every piece standing, with those the village's own builders put up on this day last, and how many those are. A day's building is
    /// so many pieces: whoever looks on sees them go up one after another through the working day, not all at once.
    /// </summary>
    public List<Laid> Standing(int day, out int today)
    {
        today = 0; if (_today == null || _todayOn != day || _up == null) return Standing();
        var all = new List<Laid>(Plan.Length);
        for (int i = 0; i < _plan!.Length; i++) if (_up[i] && !_today.Contains(i)) all.Add(_plan[i]);
        if (_old != null) all.AddRange(_old);
        foreach (int i in _today) if (i < _plan.Length && _up[i]) { all.Add(_plan[i]); today++; }
        return all;
    }

    /// <summary>
    /// The pieces a day's building would put up next, in order, as far as the planks on the plot go: what is wanted of whoever comes to
    /// build here. Nothing while old work has to come down first.
    /// </summary>
    public List<Laid> Quota(double days = 1, bool whatever = false)
    {
        var all = new List<Laid>(); if (_up == null || _old != null) return all;
        double left = days * Carpentry.PlanksPerDay; int planks = Planks; var plan = Plan;
        for (int i = 0; i < _up.Length && left > 1e-9; i++)
        {
            if (_up[i]) continue; int needs = Lots.PartOf(plan[i].Piece)?.Planks ?? 0; if (!whatever && planks < needs) break;
            left -= Architect.Effort(plan[i].Piece); planks -= needs; all.Add(plan[i]);      // the last of a day is finished, not left half up
        }
        return all;
    }

    int[]? _marked; int _markedOn = -1;
    /// <summary>Keeps what is marked now as the pieces of that day, so that none is put in its stead as they go up.</summary>
    internal void Mark(int day) { if (Left(day).Count > 0) return; var plan = Plan; var left = Quota(1, true); int from = 0; _marked = left.Select(p => { while (_up![from] || plan[from] != p) from++; return from++; }).ToArray(); _markedOn = day; }
    /// <summary>The pieces marked for a day that are not up yet, whether or not there are planks for them.</summary>
    public List<Laid> Marked(int day) => Left(day) is { Count: > 0 } left ? left : Quota(1, true);
    List<Laid> Left(int day) => _marked == null || _markedOn != day || _up == null || _old != null ? new() : _marked.Where(i => !_up[i]).Select(i => Plan[i]).ToList();

    /// <summary>A piece the drawing still wants is put up in its place by hand, its planks already counted.</summary>
    internal bool PutUp(Laid piece, bool lived) { if (_up == null || _old != null) return false; var plan = Plan; int i = Array.FindIndex(plan, p => p == piece); while (i >= 0 && _up[i]) i = Array.FindIndex(plan, i + 1, p => p == piece); if (i < 0) return false; if (i == Array.IndexOf(_up, false)) _begun = 0; _up[i] = true; Settle(lived); return true; }

    /// <summary>The next piece goes up whole under somebody's own hands, if its planks are on the plot.</summary>
    internal bool PutUpNext(bool lived)
    {
        if (Next() is not { Down: false } next) return false; int planks = Lots.PartOf(next.Piece)?.Planks ?? 0; if (Planks < planks) return false;
        _up![Array.IndexOf(_up, false)] = true; Planks -= planks; _begun = 0; Settle(lived); return true;
    }

    /// <summary>Starts from bare ground on a drawing.</summary>
    public void Begin(Design d) { Design = d; _up = new bool[Plan.Length]; Stage = 0; Work = 0; }

    /// <summary>Changes the drawing of a house that stands. What both drawings share stays up; the rest comes down first.</summary>
    public void Redraw(Design d)
    {
        var standing = Standing(); int beds = Beds;
        Design = d; _bedsWere = beds; _up = new bool[Plan.Length]; _old = new();
        var at = new Dictionary<(string, float, float, float, int), int>();
        for (int i = 0; i < _plan!.Length; i++) at[Key(_plan[i])] = i;
        foreach (var p in standing) if (at.TryGetValue(Key(p), out int i)) _up[i] = true; else _old.Add(p);
        if (_old.Count == 0) _old = null;
        // A drawing that asks for nothing the house has not got is done as it stands: a bench that finds no room changes nothing.
        if (_old == null && Array.IndexOf(_up, false) < 0) { _up = null; _plan = null; }
        static (string, float, float, float, int) Key(in Laid p) => (p.Piece, p.X, p.Y, p.Z, p.Turn);
    }

    /// <summary>Puts it part way up, as if builders had been at it for a while.</summary>
    internal void RaisedTo(double share)
    {
        Begin(_design);
        double goal = share * ShellEffort(all: true), done = 0;
        for (int i = 0; i < _shell && done < goal; i++) { _up![i] = true; done += Architect.Effort(_plan![i].Piece); }
        Settle(true);
    }

    /// <summary>
    /// The roof comes down, and with it the floors upstairs and what stood inside: walls, the floor on the ground, stairs and chimney stand
    /// as they were. Only what stood can stay standing. Returns how many pieces fell.
    /// </summary>
    internal int Unroof()
    {
        int stood = Standing().Count; var plan = Plan; var up = _up ?? Array.ConvertAll(plan, _ => true);
        for (int i = 0; i < plan.Length; i++) up[i] = up[i] && i < _shell && !(Lots.PartOf(plan[i].Piece)?.Role is Role.Roof or Role.Ridge || Lots.PartOf(plan[i].Piece)?.Role == Role.Floor && plan[i].Y > 1);
        _up = up; _old = null; _begun = 0; Stage = 0; Work = 0; Settle(true); return stood - Standing().Count;
    }

    /// <summary>
    /// Somebody takes it apart for its timber, from the top down, as far as their day goes and no more planks than they asked for;
    /// one piece at least if any stands. Returns the planks that were in what came down.
    /// </summary>
    internal int TakeDown(double days, int most)
    {
        if (_up == null) return 0;
        double left = days * Carpentry.PlanksPerDay; int planks = 0, down = 0;
        for (int i = _up.Length - 1; i >= 0 && planks < most; i--)
        {
            if (!_up[i]) continue;
            double need = Architect.Effort(Plan[i].Piece) * Carpentry.TakingDown; if (need > left && down > 0) break;
            left -= need; _up[i] = false; down++; planks += Lots.PartOf(Plan[i].Piece)?.Planks ?? 0;
        }
        if (down > 0) { _old = null; _begun = 0; Settle(true); }
        return planks;
    }

    /// <summary>What is left of it comes down: nothing stands on the plot any more.</summary>
    internal void Crumble() { Array.Fill(_up ??= new bool[Plan.Length], false); _old = null; _begun = 0; Planks = 0; Stage = 0; Work = 0; Settle(true); }

    /// <summary>True once nothing stands of it and the ground it stood on is anybody's again.</summary>
    public bool Gone { get; internal set; }

    /// <summary>How much of the work of putting it up still stands, from nothing to all of it.</summary>
    public double StandingShare => _up == null ? 1 : ShellEffort(all: true) is > 0 and var all ? 1 - ShellEffort(all: false) / all : 0;

    double ShellEffort(bool all)
    {
        double sum = 0; var plan = Plan;
        for (int i = 0; i < _shell; i++) if (all || _up != null && !_up[i]) sum += Architect.Effort(plan[i].Piece);
        return sum;
    }

    /// <summary>Builders' days until it can be lived in.</summary>
    public double DaysLeft => Math.Max(0, ShellEffort(all: false) - _begun) / Carpentry.PlanksPerDay;

    /// <summary>The next piece to deal with: one to take down, or one to put up. Null when all is done.</summary>
    internal (string Piece, bool Down)? Next()
    {
        if (_old is { Count: > 0 }) return (_old[^1].Piece, true);
        int i = _up == null ? -1 : Array.IndexOf(_up, false);
        return i < 0 ? null : (Plan[i].Piece, false);
    }

    /// <summary>True while the next thing to do is to take a piece of the old drawing down, which wants hands and no planks.</summary>
    public bool TakesDownNext => _old is { Count: > 0 };

    /// <summary>Works on it for some days, as far as the planks on the plot last. Returns the days used. Said with the day, what goes up is kept as that day's work.</summary>
    public double Build(double days, bool lived, int day = -1)
    {
        double left = days * Carpentry.PlanksPerDay, start = left; bool changed = false;
        if (_up != null && Next() == null) { Settle(lived); return 0; }       // nothing was left to do: one kept from before such a drawing counted as done
        while (left > 1e-9 && Next() is { } next)
        {
            var part = Lots.PartOf(next.Piece); int planks = part?.Planks ?? 0;
            if (!next.Down && Planks < planks) break;
            double need = Architect.Effort(next.Piece) * (next.Down ? Carpentry.TakingDown : 1) - _begun;
            if (need > left) { _begun += left; left = 0; break; }
            left -= need; _begun = 0; changed = true;
            if (next.Down) { _old!.RemoveAt(_old.Count - 1); Planks += planks; if (_old.Count == 0) _old = null; }
            else
            {
                int at = Array.IndexOf(_up!, false); _up![at] = true; Planks -= planks;
                if (day >= 0) { if (_today == null || _todayOn != day) { _today = new(); _todayOn = day; } _today.Add(at); }
            }
        }
        if (changed) Settle(lived);
        return (start - left) / Carpentry.PlanksPerDay;
    }

    /// <summary>Planks the next so many days of work would use beyond what is on the plot.</summary>
    public int PlanksWanted(double days)
    {
        if (_up == null) return 0;
        double left = days * Carpentry.PlanksPerDay + _begun; int need = 0;
        if (_old != null) foreach (var p in _old) { left -= Architect.Effort(p.Piece) * Carpentry.TakingDown; need -= Lots.PartOf(p.Piece)?.Planks ?? 0; }
        for (int i = 0; i < _up.Length && left > 0; i++)
            if (!_up[i]) { left -= Architect.Effort(Plan[i].Piece); need += Lots.PartOf(_plan![i].Piece)?.Planks ?? 0; }
        return Math.Max(0, need - Planks);
    }

    /// <summary>Works out the stage from the pieces, and forgets what a complete house does not need to remember.</summary>
    void Settle(bool mayEnd)
    {
        Version++;
        if (_up != null)
        {
            double share = 1 - ShellEffort(all: false) / ShellEffort(all: true);
            // One that is lived in stays so while it is added to.
            if (Stage < Finished)
            {
                Stage = share >= 1 - 1e-9 ? Finished : Math.Min(Finished - 1, (int)(share * Finished));
                Work = Stage == Finished ? 0 : (share * Finished - Stage) * StageWork;
            }
            if (Array.IndexOf(_up, false) < 0) _up = null;
        }
        if (_up == null && _old == null) _plan = null;       // it can be drawn again whenever somebody looks
    }

    /// <summary>Fire: some of the pieces are gone, those higher up more often. Whatever an unfinished change had left standing goes too.</summary>
    public void Burn(Func<double, bool> lost)
    {
        var plan = Plan; _up ??= Enumerable.Repeat(true, plan.Length).ToArray();
        _old = null; _begun = 0;
        for (int i = 0; i < plan.Length; i++)
        {
            var role = Lots.PartOf(plan[i].Piece)!.Role;
            if (lost(role is Role.Roof or Role.Ridge or Role.Gable ? Carpentry.RoofLost : plan[i].Y > 1 ? Carpentry.UpstairsLost : role is Role.Chimney || i < _shell && plan[i].Piece == "fireplace_stone" ? 0 : Carpentry.DownstairsLost)) _up[i] = false;
        }
        _up[Array.FindIndex(plan, p => Lots.PartOf(p.Piece)!.Role == Role.Roof)] = false;
        Stage = 0; Settle(false);
    }
}

public sealed partial class World
{
    readonly List<int> _ruins = new();           // plots somebody began or lost, and nobody owns now

    Needs NeedsOf(Household h, long purse)
    {
        var head = People[h.Members[0]];
        var trade = Job.None;
        foreach (int id in h.Members) if (People[id].Job is Job.Smith or Job.Baker or Job.Healer or Job.Carter or Job.Builder or Job.Woodcutter or Job.Miner) { trade = People[id].Job; break; }
        return new Needs(head.Seed, h.Members.Count, trade, purse);
    }

    void FindHouse(Household h)
    {
        if (h.House >= 0) return;
        if (_freeHouses.Count > 0) { MoveIn(h, Houses[_freeHouses[^1]]); return; }
        if (h.Coins < Carpentry.Least || _sites.Any(s => s.Household == h.Id)) return;
        // A plot somebody gave up is half the work done already.
        if (_ruins.Count > 0)
        {
            int at = _rng.Next(_ruins.Count); var ruin = Houses[_ruins[at]];
            _ruins.RemoveAt(at); ruin.Household = h.Id; _sites.Add(ruin);
            return;
        }
        // They go on earning while it goes up, so they plan on somewhat more than they have.
        var needs = NeedsOf(h, h.Coins + h.Coins / 2 + 3000);
        if (ChooseSite(h, needs) is not { } pitch) return;
        var site = new House { Id = Houses.Count, Household = h.Id, Pitch = pitch };
        Ground.Settle(pitch);
        site.Begin(Architect.For(needs, pitch));
        Houses.Add(site); _sites.Add(site);
    }

    /// <summary>
    /// Where a household would put its house. They look about near people they know and near where they work, and
    /// weigh the walk to market, the walk to work, a wall shared with a neighbour, company and a good path at the door as their own nature has it.
    /// </summary>
    Pitch? ChooseSite(Household h, in Needs needs)
    {
        var near = new List<Point>();
        foreach (int id in h.Members)
        {
            var p = People[id];
            foreach (var m in p.Memories) if (m.Kind == MemoryKind.Friend && m.Who >= 0 && People[m.Who] is { Alive: true, Side: Side.Town } f && Households[f.Household].House >= 0) near.Add(HomeOf(f));
        }
        var head = People[h.Members[0]];
        int gate = head.Job switch { Job.Farmer => 4, Job.Woodcutter or Job.Carter => 2, Job.Miner => 0, _ => -1 };
        return Ground.Look(ref _rng, head.Nature, near, gate, Architect.FrontFor(needs), 2 + _rng.Next(3));
    }

    /// <summary>A household with more people than beds, and the money, adds to its house. It lives there meanwhile.</summary>
    void Outgrown(Household h)
    {
        var house = Houses[h.House];
        if (!house.Complete || house.Stage != House.Finished || (h.Members.Count + 1) / 2 <= house.Design.Beds || h.Coins < Carpentry.KeptBack * 2 || !_rng.Chance(Carpentry.SendsFor)) return;
        if (Architect.Larger(house.Design, NeedsOf(h, h.Coins - Carpentry.KeptBack), house.Pitch) is not { } larger) return;
        house.Redraw(larger); _sites.Add(house);
        Remark(h, "sends for a builder to make room for the family");
    }
    void Remark(Household h, string what) => Note(People[h.Members[0]], what);

    // ---- building ----

    const int BuilderFee = Carpentry.Fee, HomesUnderWay = 60;
    /// <summary>A builder takes the next plot whose owner can pay, or works on the town wall for wages.</summary>
    void Build(Person p, double effort)
    {
        for (int tries = 0; tries < 4 && _sites.Count > 0 && effort > 0.05; tries++)
        {
            var site = tries == 0 && p.BuildSite >= 0 && _sites.Contains(Houses[p.BuildSite]) ? Houses[p.BuildSite] : _sites[_rng.Next(_sites.Count)];
            if (site.Household >= 0 && Households[site.Household].Members.Count == 0) site.Household = -1;
            if (site.Household < 0) { Finish(site); continue; }         // owner gone: the plot is left as it stands
            var owner = Households[site.Household];
            double days = Math.Min(effort, owner.Coins / (double)BuilderFee);
            int logs = (site.PlanksWanted(days) + Labour.PlanksPerLog - 1) / Labour.PlanksPerLog;
            if (owner.Coins < BuilderFee * effort + logs * AveragePrice[(int)Good.Wood]) continue;
            if (logs > 0) site.Planks += Buy(p, owner, Good.Wood, logs) * Labour.PlanksPerLog;
            days = Math.Min(days, owner.Coins / (double)BuilderFee);          // wood can cost more than the going rate
            string piece = site.Next() is { } next ? Lots.PartOf(next.Piece)?.Label.ToLowerInvariant() ?? "" : "";
            bool moved = site.Stage < House.Finished;
            double used = site.Build(days, !moved);
            if (used <= 0 && !site.Complete) continue;
            long fee = Math.Min(owner.Coins, (long)(BuilderFee * used));
            owner.Coins -= fee; PayWithTax(p, fee);
            effort -= used;
            Note(p, $"works on {People[owner.Members[0]].Name}'s house: {piece}");
            Settled(site, moved);
        }
        if (effort > 0.05 && Treasury > 1_500_000L * _startPeople / 10_000)
        {
            long wage = (long)(350 * Math.Min(1, effort));
            Treasury -= wage; PayWithTax(p, wage);
            _wallWork += effort;
            Note(p, "works on the town wall");
        }
    }

    /// <summary>Builder's days put into a house by a settler.</summary>
    void Raise(House site, double days)
    {
        bool moved = site.Stage < House.Finished;
        site.Build(days, !moved);
        Settled(site, moved);
    }

    /// <summary>The family moves in once the shell is up. The builders stay until the beds are in too.</summary>
    void Settled(House site, bool wasShell)
    {
        if (site.Complete) Finish(site);
        else if (wasShell && site.Stage == House.Finished && site.Household >= 0)
        {
            var owner = Households[site.Household];
            if (owner.House < 0) owner.House = site.Id; else if (owner.House != site.Id) Finish(site);
        }
    }

    void Finish(House site)
    {
        _sites.Remove(site);
        bool ready = site.Stage == House.Finished;
        if (site.Household >= 0)
        {
            var owner = Households[site.Household];
            if (owner.House < 0 && ready) { owner.House = site.Id; return; }
            if (owner.House == site.Id) return;
            site.Household = -1;
        }
        if (ready) { if (!_freeHouses.Contains(site.Id)) _freeHouses.Add(site.Id); }
        else if (!_ruins.Contains(site.Id)) _ruins.Add(site.Id);
    }

    void DamageHouses(int count)
    {
        for (int i = 0; i < count; i++)
        {
            var h = Houses[_rng.Next(Houses.Count)];
            if (h.Stage != House.Finished) continue;
            h.Burn(_rng.Chance);
            _freeHouses.Remove(h.Id);
            if (h.Household >= 0) Households[h.Household].House = -1;
            if (!_sites.Contains(h)) _sites.Add(h);
        }
    }
}
