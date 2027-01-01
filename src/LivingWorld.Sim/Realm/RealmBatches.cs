namespace LivingWorld.Sim;

/// <summary>
/// Provenance and physical condition of a material batch (ore, timber, clay, hide, grain).
/// Mixing batches from different origins dilutes provenance and blends impurities.
/// </summary>
public sealed class Batch
{
    public int Id;
    public Ware What;
    /// <summary>Settlement or region id where the batch originated, or -1 if mixed/unknown.</summary>
    public int Source = -1;
    /// <summary>Internal impurity or structural weakness, 0 to 1.</summary>
    public float Impurity;
    /// <summary>Moisture/exposure level, 0 (dry) to 1 (waterlogged/decayed).</summary>
    public float Moisture;
    public int Day;
}

public sealed partial class Realm
{
    readonly List<Batch> _batches = new();
    int _batchIds;
    public IReadOnlyList<Batch> Batches => _batches;

    /// <summary>Records a newly extracted or gathered batch with local provenance and condition.</summary>
    public Batch RecordBatch(Ware what, int source, float impurity = 0, float moisture = 0)
    {
        var b = new Batch
        {
            Id = ++_batchIds,
            What = what,
            Source = source,
            Impurity = Math.Clamp(impurity, 0, 1),
            Moisture = Math.Clamp(moisture, 0, 1),
            Day = Day
        };
        _batches.Add(b);
        return b;
    }

    /// <summary>Combines two batches of the same ware; differing origins clear provenance to -1.</summary>
    public Batch CombineBatches(Batch a, Batch b)
    {
        var outBatch = new Batch
        {
            Id = ++_batchIds,
            What = a.What,
            Source = a.Source == b.Source ? a.Source : -1,
            Impurity = Math.Clamp((a.Impurity + b.Impurity) * 0.5f, 0, 1),
            Moisture = Math.Clamp((a.Moisture + b.Moisture) * 0.5f, 0, 1),
            Day = Day
        };
        _batches.Add(outBatch);
        return outBatch;
    }

    /// <summary>What a character can tell by inspecting a batch: moisture is obvious, origin/impurity need skill.</summary>
    public string InspectBatch(Settler who, Batch b)
    {
        string damp = b.Moisture < 0.25f ? "dry and sound" : b.Moisture < 0.6f ? "slightly damp" : "wet and weathered";
        Job skillJob = b.What switch { Ware.Ore or Ware.Iron => Job.Smith, Ware.Log or Ware.Plank => Job.Joiner, Ware.Clay or Ware.Pot => Job.Potter, _ => Job.Forager };
        bool knows = Mastery.Level(who.CraftSkill(skillJob)) >= ReadsAFault;
        if (!knows) return $"{Named(b.What)}: {damp}. You cannot judge its deeper quality or origin.";
        string origin = b.Source >= 0 && b.Source < Places.Count ? $" It looks like {Places[b.Source].Name} stock." : " Its origin is mixed or lost.";
        string pure = b.Impurity < 0.15f ? " Clean and even." : b.Impurity < 0.45f ? " Some flaws run through it." : " Heavy impurities; likely to fail under stress.";
        return $"{Named(b.What)}: {damp}.{origin}{pure}";
    }
}
