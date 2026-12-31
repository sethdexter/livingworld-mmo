using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>A house marked out and not finished: which plan (one more than its place in <see cref="HousePlan.All"/>, or 0 for none), in whose yard, its middle in metres east and south, and how it is turned.</summary>
public readonly record struct Chalk(byte Plan, int Yard, float X, float Z, byte Turns)
{
    public HousePlan? House => Plan > 0 && Plan <= HousePlan.All.Count ? HousePlan.All[Plan - 1] : null;
    public IEnumerable<Planned> Pieces => House?.At(X, Z, Turns) ?? Array.Empty<Planned>();
}

// Raising a house from a plan, and splitting logs into planks. Both go on for as long as whoever began stays there and has what it takes. What a
// piece costs and where it may stand is as for any piece put up by hand (HostYards.cs).
sealed partial class Dealings
{
    /// <summary>Three blows of a hammer for each piece, and two of an axe for each plank, as when somebody plays alone.</summary>
    const double PieceSeconds = 1.86, SplitSeconds = 1.6; const double SiteReach = 7;
    Chalk _chalk; int _split;
    /// <summary>What is marked out. It is only chalk on the ground, and is forgotten when they leave.</summary>
    public Chalk Marked { get => _chalk; set { if (_busy == Busy.Raise) _busy = Busy.None; _chalk = value; } }
    /// <summary>Whether a piece of a plan stands already in a yard, and puts one up there, or says why not.</summary>
    public Func<Planned, int, bool> Standing = (_, _) => true; public Func<Planned, int, string?> PutUp = (_, _) => null;
    /// <summary>What a piece of the plan still wants, less what has been brought for it. And the outlines by them: what F says there, laying down for them, the page and its buttons.</summary>
    public Func<Planned, int, Makings> Wants = (_, _) => default; public Func<(string Prompt, bool Has)?> Marks = () => null; public Func<string?> LaysHere = () => null; public Func<Sheet?> MarkPage = () => null; public Func<string[], string?> MarkDo = _ => null;
    /// <summary>True where building costs nothing.</summary>
    public bool Free;

    List<Planned> Left() { var left = _chalk.Pieces.Where(p => !Standing(p, _chalk.Yard)).ToList(); if (left.Count == 0) _chalk = default; return left; }
    bool BySite(double reach) => _chalk.House is { } plan && Map.Distance(At, new(_chalk.X, -_chalk.Z)) < Math.Max(reach, plan.Half + 3);
    int Planks(IEnumerable<Planned> all) => all.Sum(p => Wants(p, _chalk.Yard).Planks);

    string? SitePrompt(bool atWork)
    {
        if (!BySite(atWork ? SiteReach : 0)) return null; var left = Left(); if (left.Count == 0 || _chalk.House is not { } plan) return null; string up = $"{plan.Pieces.Count - left.Count} of {plan.Pieces.Count} pieces up";
        return atWork ? up : $"F  go on with {plan.Label.ToLower()}: {up}, {Planks(left)} planks still to go{(Me.Has(Ware.Log) > 0 ? "  ·  U  split your logs into planks" : "")}";
    }
    /// <summary>The piece they go on with: the first of the plan that they have anything at all for. Null where they have nothing it wants.</summary>
    Planned? Next(List<Planned> left) { foreach (var p in left) if (Free || Wants(p, _chalk.Yard) is var w && (w.None || !Host.With(Me, w, p.Piece).None)) return p; return null; }
    string Lacks(List<Planned> left) => $"You carry nothing it wants. {Lots.PartOf(left[0].Piece)!.Label}: {Wants(left[0], _chalk.Yard).Said} still to bring, and {Planks(left)} planks for all of it. Bring as few as you like at a time. So may anybody.{(Me.Has(Ware.Log) > 0 ? " U splits your logs into planks." : "")}";

    void Raise(double now)
    {
        if (!BySite(SiteReach)) return; var left = Left(); if (left.Count == 0) return; // Carrying nothing for it: the outline's page, where somebody can be paid to bring it.
        if (Next(left) == null) { if (Marks() != null) Open("mark"); else _word = Lacks(left); return; } Begin(Busy.Raise, now, PieceSeconds);
    }
    /// <summary>
    /// A piece the builder's hand sets on a house of the land that is going up: on the house of a job it goes where the drawing has it
    /// marked. Null where no such house is, and the piece is for a house of the builder's own.
    /// </summary>
    public string? PutUpFor(string piece, Point spot, int floor, int turns)
    {
        bool Over(House h, double more) => h is { Complete: false, Household: >= 0 } && h.FellOn < 0 && h.Pitch.Covers(spot, more);
        if (Mine().FirstOrDefault(t => _realm.PiecesToday(t) > 0 && Over(_realm.Families[t.Job.Client].Home!, 1.5)) is { } job) { var step = _realm.PutUpFor(job, piece, spot, floor, turns, At); if (step.Moved) Rebuilt = true; return step.Say; }
        return _realm.Houses.Exists(h => Over(h, 1.5)) ? "This house is somebody's, going up. Take a day's work on it first." : null;
    }
    /// <summary>The next piece goes up. They go on to the one after it by themselves.</summary>
    void OnePiece(double now)
    {
        var left = Left(); if (left.Count == 0 || !BySite(SiteReach) || _chalk.House is not { } plan) return; if (Next(left) is not { } piece) { _word = Lacks(left); return; }
        string? said = PutUp(piece, _chalk.Yard); if (!Standing(piece, _chalk.Yard))
        {
            // What they had for it lies there now. They may have something yet for a piece further on.
            if (!Wants(piece, _chalk.Yard).None && Next(left) != null) { _busy = Busy.Raise; _busyUntil = now + PieceSeconds; return; }
            _word = $"{said ?? "It would not go up."} {Planks(left)} planks still to go for the whole house."; return;
        }
        if (left.Count == 1) { _chalk = default; _word = $"{plan.Label} of your own stands. Go in, and make a bed in it."; return; }
        left.Remove(piece); if (Next(left) == null) { _word = Lacks(left); return; } _busy = Busy.Raise; _busyUntil = now + PieceSeconds;
    }

    void Split(double now) { if (_busy != Busy.None) return; if (_realm.WhyNotCleave(Me) is { } no) { _word = no; return; } _split = 0; Begin(Busy.Split, now, SplitSeconds); }
    void OnePlank(double now)
    {
        var did = _realm.Cleave(Me); if (did.Done) _split++; string? no = did.Done ? _realm.WhyNotCleave(Me) : did.Say; if (no == null) { _busy = Busy.Split; _busyUntil = now + SplitSeconds; return; }
        _word = $"{_split} {(_split == 1 ? "plank" : "planks")} split. {no}";
    }
}
