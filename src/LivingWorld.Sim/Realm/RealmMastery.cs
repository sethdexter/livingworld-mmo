namespace LivingWorld.Sim;

/// <summary>
/// Getting better at things by doing them. One scale serves everything somebody can learn: the crafts at a bench, what is done in the wild, and
/// what is fought with. It is the scale the land's own people are measured on, from 0.6 for whoever has only watched others to 1.4 for the best.
/// </summary>
public static class Mastery
{
    public const double Least = 0.6, Most = 1.4;
    public const int Levels = 10;
    /// <summary>What one go at a thing teaches somebody who has never done it. The better they are, the less there is left to learn from it.</summary>
    public const double PerBlow = 0.009, PerSlip = 0.006, PerTree = 0.022, PerFind = 0.02, PerMiss = 0.008;
    static readonly string[] Said = { "a beginner", "clumsy", "learning", "handy", "able", "practised", "skilled", "expert", "a master", "one they tell of" };

    /// <summary>From 1 to <see cref="Levels"/>.</summary>
    public static int Level(double skill) => Math.Clamp(1 + (int)((skill - Least) / (Most - Least) * Levels + 1e-9), 1, Levels);
    /// <summary>How far on to the next level, from 0 to 1.</summary>
    public static double Towards(double skill) { double on = Math.Clamp((skill - Least) / (Most - Least), 0, 1) * Levels; return Level(skill) >= Levels ? 1 : on - Math.Floor(on + 1e-9); }
    public static string InWords(double skill) => Said[Level(skill) - 1];
    internal static double Better(double skill, double by) => Math.Min(Most, skill + by * Math.Max(0, Most - skill) / (Most - Least));

    /// <summary>What part of a weapon's harm lands, how long a blow takes and how much breath it costs, against somebody's third level or so.</summary>
    // Practice never makes a blow heavier: it makes it quicker and cheaper in breath.
    public static double Harm(double skill) => 1;
    public static double Pace(double skill) => 1.05 - 0.25 * (skill - Least);
    public static double Breath(double skill) => 1.1 - 0.5 * (skill - Least);
    /// <summary>How much quicker the axe goes through a tree.</summary>
    public static double Fells(double skill) => 0.9 + 0.75 * (skill - Least);
}

public sealed partial class Settler
{
    internal readonly Dictionary<Arm, double> Arms = new();
    /// <summary>How well they bear exhaustion, on the same scale: it is learnt by working, and the better it is the sooner they are fresh again.</summary>
    public double Endurance { get; internal set; } = Mastery.Least;
    /// <summary>How good they are with a thing to fight with, on the scale of <see cref="Mastery"/>.</summary>
    public double ArmSkill(Arm arm) => Arms.TryGetValue(arm, out double s) ? s : Mastery.Least;
    /// <summary>Everything they have tried, the best first: what it is, and how good they are.</summary>
    public IReadOnlyList<(string What, double Skill)> Learnt() => Arms.Select(a => (Combat.Of(a.Key).Name, a.Value)).Concat(Crafts.Select(c => (c.Key switch { Job.Woodcutter => "felling", Job.Quarryman => "quarrying", Job.Miner => "mining", Job.Hunter => "hunting", Job.Fisher => "fishing", Job.Forager => "gathering", var j => Callings.NameOf(j) + "'s work" }, c.Value))).Concat(Endurance > Mastery.Least ? new[] { ("endurance", Endurance) } : Array.Empty<(string, double)>()).OrderByDescending(x => x.Item2).ToList();

    /// <summary>One go at it. Returns the level it brought them to, or 0 if they are where they were.</summary>
    public int Practise(Arm arm, double by) { if (arm == Arm.None) return 0; double was = ArmSkill(arm), now = Arms[arm] = Mastery.Better(was, by); Touch(); return Mastery.Level(now) > Mastery.Level(was) ? Mastery.Level(now) : 0; }
    public int Practise(Job craft, double by) { double was = CraftSkill(craft), now = Crafts[craft] = Mastery.Better(was, by); Touch(); return Mastery.Level(now) > Mastery.Level(was) ? Mastery.Level(now) : 0; }
}
