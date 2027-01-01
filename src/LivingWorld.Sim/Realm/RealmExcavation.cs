namespace LivingWorld.Sim;

// Design §8: timbered excavations, pit-props, cave-ins, surface subsidence under nearby structures, water flooding and bad air / firedamp.
public sealed class Excavation
{
    public int Id;
    public Point At;
    public int Depth, Props, OwnerPlusOne;
    public bool Flooded, BadAir, Collapsed;
}

public sealed partial class Land
{
    List<Excavation>? _excavations;
    /// <summary>Excavation workings synced onto the map for 3D terrain rendering.</summary>
    public List<Excavation> Excavations => _excavations ??= new();
}

public sealed partial class Realm
{
    public const double ExcavationReach = 3.5, ExcavationApart = 6.0, SubsidenceRadius = 10.0, FloodWetRadius = 18.0;
    public const int MaxExcavationDepth = 5, PropsPlanks = 2, CaveInHarm = 22, FiredampHarm = 28, BadAirChokeHarm = 12;

    List<Excavation>? _excavations;
    int _nextExcavationId;

    public IReadOnlyList<Excavation> Excavations { get { SyncExcavationsLite(); return _excavations ??= new(); } }

    void SyncExcavationsLite()
    {
        var src = _excavations;
        var dst = Land.Excavations;
        if (src == null || src.Count == 0)
        {
            if (dst.Count > 0) dst.Clear();
            return;
        }
        bool same = dst.Count == src.Count;
        for (int i = 0; same && i < src.Count; i++)
        {
            var a = src[i]; var b = dst[i];
            same = a.Id == b.Id && a.Depth == b.Depth && a.Props == b.Props && a.Flooded == b.Flooded && a.BadAir == b.BadAir && a.Collapsed == b.Collapsed && Math.Abs(a.At.X - b.At.X) < 1e-3 && Math.Abs(a.At.Y - b.At.Y) < 1e-3;
        }
        if (same) return;
        dst.Clear();
        foreach (var e in src)
            dst.Add(new Excavation { Id = e.Id, At = e.At, Depth = e.Depth, Props = e.Props, OwnerPlusOne = e.OwnerPlusOne, Flooded = e.Flooded, BadAir = e.BadAir, Collapsed = e.Collapsed });
    }

    public Excavation? ExcavationAt(Point at, double within = ExcavationReach)
    {
        SyncExcavationsLite();
        if (_excavations == null || _excavations.Count == 0) return null;
        Excavation? best = null; double near = within;
        foreach (var e in _excavations)
        {
            double d = Map.Distance(e.At, at);
            if (d <= near) { near = d; best = e; }
        }
        return best;
    }

    bool NearWetGround(Point at, double radius = FloodWetRadius)
    {
        if (Land.Wet(at) || Land.KindAt(at) == Terrain.Marsh) return true;
        for (int r = 3; r <= (int)radius; r += 3)
            for (int k = 0; k < 16; k++)
            {
                double a = k * Math.PI / 8;
                var p = new Point(at.X + r * Math.Cos(a), at.Y + r * Math.Sin(a));
                if (Land.Wet(p) || Land.KindAt(p) == Terrain.Marsh) return true;
            }
        return false;
    }

    bool StormingAt(Point at) => StormOn(at, Day) != null || SkyAt(at, Day * 24.0 + 12).Storm > 0.35;

    int InflictSubsidence(Point at)
    {
        int affected = 0;
        foreach (var w in Works)
        {
            if (w.Standing <= 0 || Map.Distance(w.Place.At, at) > SubsidenceRadius) continue;
            if (w.NeedStone > 0) w.Cracked = Math.Min(w.NeedStone, w.Cracked + 2.5);
            else if (w.NeedPlanks > 0) w.Rotten = Math.Min(w.NeedPlanks, w.Rotten + 3.0);
            w.Version++;
            affected++;
        }
        foreach (var st in _steads)
        {
            bool near = st.Cells.Any(c => Map.Distance(c, at) <= SubsidenceRadius);
            if (!near) continue;
            if (st.Timber <= 0) st.Timber = Math.Max(4, st.Cells.Count * 2);
            st.Worn += 3.0;
            st.Keeper.Touch();
            affected++;
        }
        foreach (var f in Families)
        {
            if (f.Gone || f.Home == null || Map.Distance(f.Home.Pitch.Middle, at) > SubsidenceRadius) continue;
            f.Worn = Math.Min(Math.Max(4, f.Home.Timber), f.Worn + 3.0);
            affected++;
        }
        return affected;
    }

    /// <summary>
    /// Starts or deepens an excavation at <paramref name="at"/> (`Depth` 1..5). Requires pick or spade and 0.3 day's work.
    /// Enforces §8 timber shoring/cave-in + subsidence, wet/storm water flooding, and deep firedamp / bad air hazards.
    /// </summary>
    public Spell DigExcavation(Settler who, Point at)
    {
        if (!_settlers.Contains(who)) return new(false, "You cannot dig here.");
        bool hasPick = who.HasTool(Ware.Pick) || who.Owns(Arm.Pick), hasSpade = who.HasTool(Ware.Spade);
        if (!hasPick && !hasSpade) return new(false, "You need a pick or a spade to excavate the ground.");
        if (Land.Wet(at)) return new(false, "You cannot sink a shaft directly in open water.");

        var ex = ExcavationAt(at, ExcavationApart);
        if (ex != null && Map.Distance(ex.At, at) > ExcavationReach)
            return new(false, "Another excavation lies a few paces off; step to its lip to work it.");

        if (ex != null)
        {
            if (ex.Collapsed) return new(false, "The working has caved in. Clear the fallen rock and earth before digging deeper.");
            if (ex.Flooded) return new(false, "Dark water stands in the trench. Bail the working dry before cutting further.");
            if (ex.BadAir)
            {
                if (who.TorchLit && !who.ByLantern)
                {
                    ex.BadAir = false;
                    who.TorchLit = false;
                    Hurt(who, FiredampHarm);
                    SyncExcavationsLite();
                    who.Touch();
                    return new(true, "[color=#d08770]Your open torch catches a pocket of firedamp! Flame flashes through the shaft, scorching you and burning off the gas.[/color]");
                }
                Hurt(who, BadAirChokeHarm);
                who.Touch();
                return new(false, who.TorchLit && who.ByLantern
                    ? "[color=#c9a227]The flame inside your horn lantern gutters blue in foul air, and your chest tightens. Vent the shaft before working further.[/color]"
                    : "[color=#c9a227]Heavy, foul air chokes your lungs down in the cut. Vent the shaft before digging further.[/color]");
            }
            if (ex.Depth >= MaxExcavationDepth) return new(false, "This shaft is as deep as hand tools and pit-props can carry it.");
        }

        var tool = hasPick ? Ware.Pick : Ware.Spade;
        if (who.DayLeft(Day) < 0.25 || Strength(who, 0.3, tool) <= 0)
            return new(false, "You are too exhausted for heavy excavation.");

        if (ex == null)
        {
            ex = new Excavation
            {
                Id = ++_nextExcavationId,
                At = at,
                Depth = 1,
                Props = 0,
                OwnerPlusOne = _settlers.IndexOf(who) + 1
            };
            (_excavations ??= new()).Add(ex);
        }
        else
        {
            ex.Depth++;
        }

        var notes = new List<string>();

        // §8 Structural support check: digging past Props + 1 risks a cave-in (guaranteed at Depth >= Props + 3, seeded deterministic risk at Props + 2).
        int unsupported = ex.Depth - ex.Props;
        bool cavesIn = unsupported >= 3 || unsupported == 2 && World.Own(Options.Seed + ex.Id * 17, ex.Depth + Day, 811) < 0.65;
        if (cavesIn)
        {
            ex.Collapsed = true;
            Hurt(who, CaveInHarm);
            int subsided = InflictSubsidence(ex.At);
            SyncExcavationsLite();
            who.Touch();
            string subText = subsided > 0 ? " The ground settles above the void, cracking walls and straining timbers nearby!" : "";
            return new(true, $"[color=#d08770]The unshored earth gives way! Rock and turf thunder down into the cut, bruising you badly.{subText}[/color]");
        }

        // Yield stone and deeper ore seams, recording §6 provenance and depth quality bonus.
        float depthBonus = ex.Depth >= 3 ? 0.10f : ex.Depth == 2 ? 0.05f : 0f;
        int stoneGot = who.Take(Ware.Stone, ex.Depth >= 2 ? 2 : 1);
        if (stoneGot > 0) RecordBatch(who, Ware.Stone, ex.At, stoneGot, depthBonus);
        int oreGot = 0;
        if (ex.Depth >= 2 && (Land.At(ex.At) is >= 0 and var cell && Land.Rock[cell] > 70 || ex.Depth >= 3))
        {
            oreGot = who.Take(Ware.Ore, ex.Depth >= 4 ? 2 : 1);
            if (oreGot > 0) RecordBatch(who, Ware.Ore, ex.At, oreGot, depthBonus);
        }
        who.Practise(ex.Depth >= 2 ? Job.Miner : Job.Quarryman, Mastery.PerTree);

        string yieldText = oreGot > 0 && stoneGot > 0 ? $"{Counted(stoneGot, Ware.Stone)} and {Counted(oreGot, Ware.Ore)}"
            : oreGot > 0 ? Counted(oreGot, Ware.Ore)
            : stoneGot > 0 ? Counted(stoneGot, Ware.Stone)
            : "spoil (your pack could hold no more)";
        notes.Add($"You cut the excavation to depth {ex.Depth}, bringing up {yieldText}.");

        // §8 Water seepage & storm flooding at depth >= 2.
        if (ex.Depth >= 2 && (NearWetGround(ex.At) || StormingAt(ex.At)))
        {
            ex.Flooded = true;
            notes.Add("[color=#c9a227]Cold water seeps rapidly through the strata and floods the floor of the cut.[/color]");
        }

        // §8 Underground gas accumulation at depth >= 3.
        if (ex.Depth >= 3)
        {
            if (who.TorchLit && !who.ByLantern)
            {
                who.TorchLit = false;
                Hurt(who, FiredampHarm);
                notes.Add("[color=#d08770]A seam of firedamp ignites off your open torch, scorching you in a sudden flash![/color]");
            }
            else
            {
                ex.BadAir = true;
                notes.Add(who.TorchLit && who.ByLantern
                    ? "[color=#c9a227]Foul gas gathers in the deep cut; behind the horn pane your lantern flame turns a warning blue.[/color]"
                    : "[color=#c9a227]Stale, choking gas gathers at the bottom of the deep shaft.[/color]");
            }
        }

        SyncExcavationsLite();
        who.Touch();
        return new(true, string.Join(" ", notes));
    }

    /// <summary>Sets timber pit-props (`Props++`) using 2 planks to support deeper excavation against cave-ins and surface subsidence.</summary>
    public Spell ShoreExcavation(Settler who, Point at)
    {
        if (!_settlers.Contains(who) || ExcavationAt(at) is not { } ex)
            return new(false, "There is no excavation here to shore up.");
        if (ex.Collapsed) return new(false, "Clear the collapsed rock before setting fresh pit-props.");
        if (ex.Props >= ex.Depth + 1) return new(false, "The walls are already stoutly timbered for this depth.");
        if (who.Has(Ware.Plank) < PropsPlanks) return new(false, $"Shoring the cut takes {PropsPlanks} planks.");
        if (who.DayLeft(Day) < 0.1 || Strength(who, 0.15, Ware.Hammer) <= 0)
            return new(false, "You are too exhausted to wedge timbers.");

        who.Spend(Ware.Plank, PropsPlanks);
        ex.Props++;
        SyncExcavationsLite();
        who.Touch();
        return new(true, $"You wedge posts and a crossbeam tight against the earth ({ex.Props} {(ex.Props == 1 ? "set" : "sets")} of pit-props).");
    }

    /// <summary>Bails water from a flooded excavation; faster and less tiring with a pot/bucket in hand.</summary>
    public Spell BailExcavation(Settler who, Point at)
    {
        if (!_settlers.Contains(who) || ExcavationAt(at) is not { } ex)
            return new(false, "There is no excavation here.");
        if (!ex.Flooded) return new(false, "The working is already dry.");
        bool hasPot = who.Has(Ware.Pot) > 0;
        double work = hasPot ? 0.12 : 0.25;
        if (who.DayLeft(Day) < work - 0.02 || Strength(who, work) <= 0)
            return new(false, "You are too exhausted to bail the water out.");

        ex.Flooded = false;
        SyncExcavationsLite();
        who.Touch();
        return new(true, hasPot ? "With a pot you haul and pitch the standing water clear of the trench." : "With cupped hands and a scrape-trough you slowly drain the water out.");
    }

    /// <summary>Clears bad air from a deep shaft safely (unless carrying an open lit torch, which flashes firedamp!).</summary>
    public Spell VentExcavation(Settler who, Point at)
    {
        if (!_settlers.Contains(who) || ExcavationAt(at) is not { } ex)
            return new(false, "There is no excavation here.");
        if (!ex.BadAir) return new(false, "The air in the cut is already clear.");
        if (who.TorchLit && !who.ByLantern)
        {
            ex.BadAir = false;
            who.TorchLit = false;
            Hurt(who, FiredampHarm);
            SyncExcavationsLite();
            who.Touch();
            return new(true, "[color=#d08770]As you lean over the shaft with an open torch, firedamp flashes up in your face![/color]");
        }
        if (who.DayLeft(Day) < 0.08 || Strength(who, 0.1) <= 0)
            return new(false, "You are too exhausted to fan the shaft clear.");

        ex.BadAir = false;
        SyncExcavationsLite();
        who.Touch();
        return new(true, "You beat a cloth and work a draught down the timbering until the foul gas disperses.");
    }

    /// <summary>Digs out fallen rock and earth after a cave-in so the excavation can be worked again.</summary>
    public Spell ClearCollapse(Settler who, Point at)
    {
        if (!_settlers.Contains(who) || ExcavationAt(at) is not { } ex)
            return new(false, "There is no excavation here.");
        if (!ex.Collapsed) return new(false, "Nothing has caved in here.");
        bool hasTool = who.HasTool(Ware.Spade) || who.HasTool(Ware.Pick) || who.Owns(Arm.Pick);
        if (!hasTool) return new(false, "You need a spade or a pick to clear the fallen rock.");
        var tool = who.HasTool(Ware.Spade) ? Ware.Spade : Ware.Pick;
        if (who.DayLeft(Day) < 0.2 || Strength(who, 0.25, tool) <= 0)
            return new(false, "You are too exhausted to haul out the collapse.");

        ex.Collapsed = false;
        int salvaged = who.Take(Ware.Stone, 1);
        if (salvaged > 0) RecordBatch(who, Ware.Stone, ex.At, salvaged);
        SyncExcavationsLite();
        who.Touch();
        return new(true, "You heave the fallen rubble out of the cut and open the working again.");
    }
}
