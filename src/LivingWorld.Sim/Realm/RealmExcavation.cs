namespace LivingWorld.Sim;

// Design §8: timbered excavations, pit-props, cave-ins, surface subsidence under nearby structures, water flooding and bad air / firedamp.
public sealed class Excavation
{
    public int Id;
    public Point At;
    public int Depth, Props, OwnerPlusOne;
    public bool Flooded, BadAir, Collapsed;
    /// <summary>Id of a linked excavation connected by a horizontal underground tunnel (0 = none).</summary>
    public int TunnelToId;
}

public sealed partial class Land
{
    List<Excavation>? _excavations;
    /// <summary>Excavation workings synced onto the map for 3D terrain rendering.</summary>
    public List<Excavation> Excavations => _excavations ??= new();
}

public sealed partial class Realm
{
    public const double ExcavationReach = 3.5, ExcavationApart = 6.0, SubsidenceRadius = 10.0, FloodWetRadius = 18.0, TunnelMinDist = 8.0, TunnelMaxDist = 45.0;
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
            same = a.Id == b.Id && a.Depth == b.Depth && a.Props == b.Props && a.Flooded == b.Flooded && a.BadAir == b.BadAir && a.Collapsed == b.Collapsed && a.TunnelToId == b.TunnelToId && Math.Abs(a.At.X - b.At.X) < 1e-3 && Math.Abs(a.At.Y - b.At.Y) < 1e-3;
        }
        if (same) return;
        dst.Clear();
        foreach (var e in src)
            dst.Add(new Excavation { Id = e.Id, At = e.At, Depth = e.Depth, Props = e.Props, OwnerPlusOne = e.OwnerPlusOne, Flooded = e.Flooded, BadAir = e.BadAir, Collapsed = e.Collapsed, TunnelToId = e.TunnelToId });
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
        if (ex.Depth >= 2 && (Land.At(ex.At) is >= 0 and var cell && (Land.Rock[cell] > 70 || Land.Height[cell] > 65) || ex.Depth >= 3))
        {
            bool richVein = Land.At(ex.At) is >= 0 and var c2 && Land.Rock[c2] > 78;
            oreGot = who.Take(Ware.Ore, ex.Depth >= 4 || richVein ? 2 : 1);
            if (oreGot > 0) RecordBatch(who, Ware.Ore, ex.At, oreGot, depthBonus + (richVein ? 0.08f : 0f));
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
        PropagateTunnelHazards(ex);
        who.Touch();
        return new(true, string.Join(" ", notes));
    }

    Excavation? FindExcavation(int id) => id <= 0 || _excavations == null ? null : _excavations.FirstOrDefault(e => e.Id == id);

    void PropagateTunnelHazards(Excavation ex)
    {
        if (ex.TunnelToId <= 0 || FindExcavation(ex.TunnelToId) is not { } partner || partner.Depth < 2 || partner.Collapsed) return;
        bool changed = false;
        if (ex.Flooded && !partner.Flooded) { partner.Flooded = true; changed = true; }
        if (ex.BadAir && !partner.BadAir) { partner.BadAir = true; changed = true; }
        if (partner.Flooded && !ex.Flooded) { ex.Flooded = true; changed = true; }
        if (partner.BadAir && !ex.BadAir) { ex.BadAir = true; changed = true; }
        if (changed) SyncExcavationsLite();
    }

    /// <summary>Reads the landscape and subsurface strata for ore, stone, clay, water seepage and gas risk.</summary>
    public string ProspectGround(Settler who, Point at)
    {
        if (!_settlers.Contains(who)) return "You cannot read the ground here.";
        if (who.DayLeft(Day) < 0.08 || Strength(who, 0.08) <= 0) return "You are too exhausted to prospect.";
        int cell = Land.At(at);
        if (cell < 0) return "There is nothing to read past the edge of the land.";
        double eye = Math.Max(who.CraftSkill(Job.Miner), Math.Max(who.CraftSkill(Job.Quarryman), who.CraftSkill(Job.ClayDigger)));
        bool skilled = Mastery.Level(eye) >= 1;
        int rock = Land.Rock[cell], soil = Land.Soil[cell];
        var kind = Land.KindAt(at);
        string stone = rock > 78 ? "strong freestone and iron-bearing seams beneath" : rock > 55 ? "hard rock not far down" : "mostly loose earth and scree";
        string clay = kind is Terrain.River or Terrain.Brook or Terrain.Marsh || soil > 65 ? " Thick clay lies in the damp bank." : "";
        string risk = skilled
            ? (NearWetGround(at) ? " Water will seep into any deep cut here." : " The ground reads dry enough to sink a shaft.") + (rock > 70 ? " Watch for pockets of firedamp below depth 2." : "")
            : " Deeper hazards are hard to judge without more mining experience.";
        who.Practise(Job.Miner, Mastery.PerFind * 0.5);
        who.Touch();
        return $"You sound the ground: {stone}.{clay}{risk}";
    }

    /// <summary>Links this excavation to the nearest unlinked excavation within 8..45 m (both Depth >= 2, Props >= 2).</summary>
    public Spell DriveTunnel(Settler who, Point at)
    {
        if (!_settlers.Contains(who) || ExcavationAt(at) is not { } ex) return new(false, "There is no excavation here.");
        if (ex.Collapsed || ex.Flooded) return new(false, "Clear and drain this working before driving a tunnel.");
        if (ex.Depth < 2 || ex.Props < 2) return new(false, "A horizontal tunnel needs depth 2 and at least 2 sets of pit-props.");
        if (ex.TunnelToId > 0) return new(false, "This shaft is already linked to another working.");
        bool hasPick = who.HasTool(Ware.Pick) || who.Owns(Arm.Pick), hasSpade = who.HasTool(Ware.Spade);
        if (!hasPick && !hasSpade) return new(false, "You need a pick or a spade to drive a tunnel.");
        if (who.Has(Ware.Plank) < PropsPlanks) return new(false, $"Timbering the tunnel mouth takes {PropsPlanks} planks.");
        var target = _excavations?.Where(e => e.Id != ex.Id && e.TunnelToId == 0 && e.Depth >= 2 && e.Props >= 2 && !e.Collapsed && !e.Flooded)
            .Where(e => Map.Distance(e.At, ex.At) is >= TunnelMinDist and <= TunnelMaxDist)
            .OrderBy(e => Map.Distance(e.At, ex.At)).FirstOrDefault();
        if (target == null) return new(false, $"No other shored working (depth 2+, 2+ props) lies within {TunnelMinDist:0}-{TunnelMaxDist:0} m.");
        var tool = hasPick ? Ware.Pick : Ware.Spade;
        if (who.DayLeft(Day) < 0.3 || Strength(who, 0.35, tool) <= 0) return new(false, "You are too exhausted to drive the tunnel.");
        who.Spend(Ware.Plank, PropsPlanks);
        ex.TunnelToId = target.Id;
        target.TunnelToId = ex.Id;
        PropagateTunnelHazards(ex);
        who.Practise(Job.Miner, Mastery.PerTree * 2);
        SyncExcavationsLite();
        who.Touch();
        return new(true, $"You break through into the neighbouring shaft {Map.Distance(ex.At, target.At):0} m away and timber the passage.");
    }

    /// <summary>Moves a person underground from one linked excavation to its partner, applying gas/firedamp hazards if present.</summary>
    public (bool Done, Point To, string Say) TraverseTunnel(Settler who, Point at)
    {
        if (!_settlers.Contains(who) || ExcavationAt(at) is not { } ex || ex.TunnelToId <= 0)
            return (false, at, "There is no tunnel here to enter.");
        var partner = FindExcavation(ex.TunnelToId);
        if (partner == null) return (false, at, "The far end of this tunnel is lost.");
        if (ex.Collapsed || partner.Collapsed) return (false, at, "The tunnel has caved in and is impassable.");
        if (ex.Flooded || partner.Flooded) return (false, at, "Dark water blocks the tunnel passage.");
        PropagateTunnelHazards(ex);
        if (ex.BadAir || partner.BadAir)
        {
            if (who.TorchLit && !who.ByLantern)
            {
                ex.BadAir = false; partner.BadAir = false; who.TorchLit = false;
                Hurt(who, FiredampHarm); SyncExcavationsLite(); who.Touch();
                return (true, partner.At, "[color=#d08770]Firedamp flashes through the tunnel off your open torch! You stagger out the far shaft, scorched.[/color]");
            }
            Hurt(who, BadAirChokeHarm); who.Touch();
            return (false, at, "[color=#c9a227]Foul gas fills the passage. Vent the shaft before crossing.[/color]");
        }
        return (true, partner.At, "You stoop through the timbered tunnel and climb out the far shaft.");
    }

    /// <summary>Deliberate siege sapping: knocks out or fires pit-props to collapse a working (and linked tunnel) and subside structures above.</summary>
    public Deed SapTunnel(Settler who, Point at, List<int> witnesses)
    {
        if (!_settlers.Contains(who) || ExcavationAt(at) is not { } ex) return new(false, "There is no excavation here to sap.", 0, 0, 0, 0);
        if (ex.Collapsed) return new(false, "The working has already collapsed.", 0, 0, 0, 0);
        if (ex.Props <= 0 && ex.TunnelToId <= 0) return new(false, "There are no pit-props or tunnel timbers here to bring down.", 0, 0, 0, 0);
        bool byTorch = who.TorchLit && !who.ByLantern;
        bool hasTool = who.HasTool(Ware.Crowbar) || who.HasTool(Ware.Axe) || who.Owns(Arm.Axe);
        if (!byTorch && !hasTool) return new(false, "You need a lit torch, crowbar, or axe to bring down the timbers.", 0, 0, 0, 0);

        var partner = FindExcavation(ex.TunnelToId);
        ex.Props = 0; ex.Collapsed = true;
        int affected = InflictSubsidence(ex.At);
        if (partner != null)
        {
            partner.Props = 0; partner.Collapsed = true;
            double dist = Map.Distance(ex.At, partner.At);
            int steps = Math.Max(2, (int)(dist / 6.0));
            for (int i = 1; i <= steps; i++)
            {
                double t = i / (double)steps;
                affected += InflictSubsidence(new Point(ex.At.X + (partner.At.X - ex.At.X) * t, ex.At.Y + (partner.At.Y - ex.At.Y) * t));
            }
        }
        SyncExcavationsLite();
        who.Touch();
        string msg = affected > 0
            ? $"[color=#d08770]The timbers give way! The ground sinks above the sap, cracking walls and straining structures ({affected} hit).[/color]"
            : "The timbers give way and the working caves in.";
        if (affected > 0)
        {
            var victim = _steads.FirstOrDefault(st => st.Keeper != who && st.Cells.Any(c => Map.Distance(c, ex.At) <= SubsidenceRadius || partner != null && Map.Distance(c, partner.At) <= SubsidenceRadius))?.Keeper;
            if (victim != null && victim != who)
                return Wronged(CrimeKind.Arson, who, victim, ex.At, 100 * affected, witnesses);
        }
        return new(true, msg, 0, 0, 0, 0);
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
