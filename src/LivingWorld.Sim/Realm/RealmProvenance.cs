namespace LivingWorld.Sim;

// Design §6: materials vary within a category by source, composition and handling. Mixing stock from distinct regions blends quality and weakens signs of origin.
public sealed partial class Settler
{
    Dictionary<Ware, (int SourcePlusOne, float Quality)>? _batches;

    /// <summary>Known batch origin (settlement id + 1, or 0 when mixed/unknown) and condition multiplier (0.75..1.25) for raw or semi-finished stock, retained so a piece begun from the last unit still carries its batch.</summary>
    public (int SourcePlusOne, float Quality)? BatchOf(Ware w) =>
        _batches != null && _batches.TryGetValue(w, out var b) ? b : null;

    internal void SetBatch(Ware w, int sourcePlusOne, float quality) =>
        (_batches ??= new())[w] = (sourcePlusOne, Math.Clamp(quality, 0.75f, 1.25f));

    internal void PruneBatches()
    {
        if (_batches == null || _batches.Count == 0) return;
        foreach (var w in _batches.Keys.ToList()) if (Has(w) <= 0) _batches.Remove(w);
    }
}

public sealed partial class Realm
{
    /// <summary>Skill level required to diagnose subtle stock grain/temper/moisture and recognise regional material provenance (§6).</summary>
    public const int ProvenanceReadLevel = 3;

    /// <summary>Id of the nearest living settlement to a point, or -1 if none exists.</summary>
    public int NearestPlace(Point from)
    {
        int best = -1; double near = double.MaxValue;
        for (int i = 0; i < Places.Count; i++)
        {
            var p = Places[i]; if (!p.Living) continue;
            double d = Map.Distance(p.Centre, from);
            if (d < near) { near = d; best = p.Id; }
        }
        return best;
    }

    /// <summary>The trade that best judges a raw or semi-finished material's grain, temper or fibre.</summary>
    public static Job JudgeTradeFor(Ware w) => w switch
    {
        Ware.Ore or Ware.Iron or Ware.Charcoal => Job.Smith,
        Ware.Log => Job.Woodcutter,
        Ware.Plank => Job.Joiner,
        Ware.Stone => Job.Quarryman,
        Ware.Clay or Ware.Pot => Job.Potter,
        Ware.Hide or Ware.Leather => Job.Tanner,
        Ware.Wool or Ware.Cloth => Job.Weaver,
        Ware.Grain or Ware.Flour => Job.Farmer,
        Ware.Herb => Job.Healer,
        _ => Job.Smith
    };

    /// <summary>Environmental quality (0.75..1.25) of material gathered at <paramref name="from"/> from local geology, elevation, forest density and moisture.</summary>
    public float EnvironmentalQuality(Ware w, Point from)
    {
        int c = Land.At(from);
        if (c < 0) return 1.0f;
        float soil = Land.Soil[c] / 255f, rock = Land.Rock[c] / 255f, trees = Land.Trees[c] / 255f;
        float height = Math.Clamp(Land.Height[c] / 220f, 0f, 1.2f), moist = Land.Moist[c] / 255f;
        var kind = Land.Kind[c];
        bool byWater = kind <= Terrain.Brook || Land.Beside(c).Any(n => Land.Kind[n] <= Terrain.Brook);

        float q = w switch
        {
            // Fell rock and high dry crags yield dense, low-slag ore; bog/marsh iron is brittle and impure.
            Ware.Ore or Ware.Iron => 0.80f + 0.24f * rock + 0.20f * Math.Min(1f, height) - (kind == Terrain.Marsh ? 0.14f : 0f),
            // Mature well-drained woods grow straight, slow-ringed timber; sparse or waterlogged scrub warps.
            Ware.Log or Ware.Plank => 0.78f + 0.28f * trees + 0.16f * soil - (kind == Terrain.Marsh || moist > 0.78f ? 0.12f : 0f),
            // High open rock faces yield sound, even-bedded freestone.
            Ware.Stone => 0.80f + 0.30f * rock + 0.12f * Math.Min(1f, height),
            // Riverbanks and quiet alluvial bends lay down fine, plastic potter's clay.
            Ware.Clay => 0.78f + (byWater ? 0.25f : 0f) + 0.18f * soil - 0.10f * rock,
            // Rich, well-drained loam bears plump, dry grain.
            Ware.Grain or Ware.Flour => 0.78f + 0.38f * soil - (kind == Terrain.Marsh ? 0.10f : 0f),
            _ => 0.85f + 0.25f * soil + 0.10f * rock
        };
        return Math.Clamp(q, 0.75f, 1.25f);
    }

    /// <summary>
    /// Records provenance and batch quality when <paramref name="added"/> units of <paramref name="w"/> gathered at <paramref name="from"/> enter <paramref name="who"/>'s stock.
    /// Mixing batches from distinct regions blends quality by count and clears distinctive regional origin (<c>SourcePlusOne = 0</c>).
    /// </summary>
    public void RecordBatch(Settler who, Ware w, Point from, int added, float qualityBonus = 0f)
    {
        if (!_settlers.Contains(who) || added <= 0) return;
        who.PruneBatches();
        int total = who.Has(w);
        if (total <= 0) return;
        int prior = Math.Max(0, total - added);
        int newSource = NearestPlace(from) + 1;
        float newQuality = Math.Clamp(EnvironmentalQuality(w, from) + qualityBonus, 0.75f, 1.25f);

        if (prior > 0 && who.BatchOf(w) is { } existing)
        {
            float blended = (existing.Quality * prior + newQuality * added) / (prior + added);
            int source = existing.SourcePlusOne == newSource ? newSource : 0;
            who.SetBatch(w, source, blended);
        }
        else
        {
            who.SetBatch(w, newSource, newQuality);
        }
        who.Touch();
    }

    /// <summary>Carries a material batch's provenance and internal quality into a finished <see cref="Mark"/>.</summary>
    public void ApplyBatchToMark(Settler who, Ware primaryStock, Mark mark)
    {
        if (mark == null) return;
        if (who.BatchOf(primaryStock) is not { } batch) return;
        mark.Source = batch.SourcePlusOne > 0 ? batch.SourcePlusOne - 1 : -1;
        // High-grade stock forgives slight internal stress; poor/impure stock introduces hidden flaws.
        float delta = (1.0f - batch.Quality) * 0.45f;
        mark.Flaw = Math.Clamp(mark.Flaw + delta, 0f, 1f);
        if (batch.Quality < 0.86f) mark.Bend = Math.Clamp(mark.Bend + (0.86f - batch.Quality) * 0.4f, 0f, 1f);
    }

    /// <summary>Stamps provenance and stock condition onto a newly forged or shaped weapon held by <paramref name="who"/>.</summary>
    public void StampCraftedProvenance(Settler who, Arm arm, Ware? primaryStock = null)
    {
        if (arm == Arm.None || who.MarkOf(arm) is not { } mark) return;
        var stock = primaryStock ?? (arm is Arm.Bow or Arm.Longbow ? Ware.Plank : who.BatchOf(Ware.Ore) != null ? Ware.Ore : Ware.Iron);
        ApplyBatchToMark(who, stock, mark);
        who.Touch();
    }

    /// <summary>
    /// Inspects raw or semi-finished stock carried by <paramref name="who"/>.
    /// An experienced eye (<c>Level &gt;= 3</c>) diagnoses fine grain/purity and recognises regional origin when unmixed; novices notice only coarse surface defects.
    /// </summary>
    public string InspectBatch(Settler who, Ware w)
    {
        int count = who.Has(w);
        if (count <= 0) return $"You carry no {Named(w)}.";
        var job = JudgeTradeFor(w);
        int level = Math.Max(Mastery.Level(who.CraftSkill(job)), w is Ware.Log or Ware.Plank ? Mastery.Level(who.CraftSkill(Job.Joiner)) : w is Ware.Ore or Ware.Iron ? Mastery.Level(who.CraftSkill(Job.Miner)) : 1);
        bool expert = level >= ProvenanceReadLevel;
        var batch = who.BatchOf(w) ?? (0, 1.0f);
        float q = batch.Quality;

        if (!expert)
        {
            string surface = q < 0.88f
                ? w switch
                {
                    Ware.Log or Ware.Plank => "Even to an unpractised eye it looks damp, knotty and prone to warp.",
                    Ware.Ore or Ware.Iron => "Even to an unpractised eye it looks slaggy, dull and brittle.",
                    Ware.Clay => "It feels gritty and uneven in the palm.",
                    _ => "It looks rough and uneven on the surface."
                }
                : "To your eye it looks sound enough on the outside, though only a practised hand could read its grain or where it came from.";
            return $"Your {Counted(count, w)}: {surface}";
        }

        string condition = w switch
        {
            Ware.Log or Ware.Plank => q >= 1.08f ? "close-ringed, dry and straight in the grain" : q >= 0.93f ? "fairly seasoned timber of ordinary grain" : "damp, cross-grained timber that wants warping under load",
            Ware.Ore or Ware.Iron => q >= 1.08f ? "clean, dense ore with very little slag" : q >= 0.93f ? "sound workable ore of middling purity" : "impure, sulphurous stock that risks hidden brittleness",
            Ware.Stone => q >= 1.08f ? "tight, even-bedded freestone without hairline seams" : q >= 0.93f ? "honest quarry stone" : "shaly, weather-split stone",
            Ware.Clay => q >= 1.08f ? "fat, smooth riverbank clay that will throw clean and fire tight" : q >= 0.93f ? "workable loam clay" : "lean, sandy clay prone to cracking in the kiln",
            _ => q >= 1.08f ? "clean, prime-grade stock" : q >= 0.93f ? "sound everyday stock" : "poor, uneven stock"
        };

        string provenance = batch.SourcePlusOne > 0 && batch.SourcePlusOne - 1 < Places.Count
            ? $"By its colour and grain you recognise stock from the {Places[batch.SourcePlusOne - 1].Name} country."
            : _batchesNote(who, w);

        return $"Your {Counted(count, w)}: {condition}. {provenance}";

        static string _batchesNote(Settler s, Ware ware) =>
            s.BatchOf(ware) != null
                ? "The batch is mixed from more than one source; its distinctive signs of origin are blurred."
                : "Nothing on it tells where it was gathered.";
    }
}
