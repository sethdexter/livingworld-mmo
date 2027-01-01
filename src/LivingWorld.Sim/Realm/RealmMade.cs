namespace LivingWorld.Sim;

/// <summary>What a made thing carries with it wherever it goes: who made it, where and when, what is wrong inside it, and whose it is.</summary>
public sealed class Mark
{
    public Arm Arm; public string Maker = ""; public int Place = -1, Day;
    /// <summary>What is wrong inside it, 0 to 1. Nothing shows it but use, or an eye that knows the work.</summary>
    public float Flaw;
    /// <summary>Visible geometry or surface bend, 0 to 1. Anyone can see it; it does not prove internal weakness.</summary>
    public float Bend;
    /// <summary>Where the material came from (settlement id), or -1 if unknown.</summary>
    public int Source = -1;
    /// <summary>Whose it is by right. Taking it without their leave does not change that.</summary>
    public Settler? Owner;
}

public sealed partial class Settler
{
    Mark?[]? _marks;   // a land kept from before has none: what was owned then has no history
    public Mark? MarkOf(Arm arm) => Upkeep.Of(arm) is { } g && _marks != null && (int)g < _marks.Length ? _marks[(int)g] : null;
    internal void SetMark(Arm arm, Mark? m) { if (Upkeep.Of(arm) is not { } g) return; _marks ??= new Mark?[Upkeep.Kinds]; if (_marks.Length < Upkeep.Kinds) Array.Resize(ref _marks, Upkeep.Kinds); _marks[(int)g] = m; }
    internal Mark? Unmark(Arm arm) { var m = MarkOf(arm); SetMark(arm, null); return m; }
}

// A thing made to order is one thing, not a count: it keeps its maker's name, a fault the maker's hand left in it, and whose it is,
// through every chest, every fall and every theft. Nothing shows the fault but use, or somebody who knows the work looking it over.
public sealed partial class Realm
{
    /// <summary>A thing with so much skill in it is read rightly by whoever looks it over.</summary>
    public const int ReadsAFault = 2;
    /// <summary>How much sooner a thing with a fault through it wears: three times as fast at the worst.</summary>
    public const float FaultWears = 2;

    internal static Mark? Pull(List<Mark> marks, Arm arm) { int i = marks.FindIndex(m => m.Arm == arm); if (i < 0) return null; var m = marks[i]; marks.RemoveAt(i); return m; }
    internal static List<Mark?> AlignMarks(List<(Arm Arm, float Condition, int Mends)> arms, List<Mark> marks, ref List<Mark?>? aligned)
    {
        if (aligned == null) { aligned = new(arms.Count); foreach (var a in arms) aligned.Add(Pull(marks, a.Arm)); }
        else while (aligned.Count < arms.Count) aligned.Add(Pull(marks, arms[aligned.Count].Arm));
        return aligned;
    }
    internal static void AddArm(List<(Arm Arm, float Condition, int Mends)> arms, List<Mark> marks, ref List<Mark?>? aligned, (Arm Arm, float Condition, int Mends) a, Mark? m)
    {
        AlignMarks(arms, marks, ref aligned).Add(m); arms.Add(a); if (m != null) marks.Add(m);
    }
    internal static Mark? TakeArmAt(List<(Arm Arm, float Condition, int Mends)> arms, List<Mark> marks, ref List<Mark?>? aligned, int i)
    {
        var list = AlignMarks(arms, marks, ref aligned); var m = list[i]; list.RemoveAt(i); arms.RemoveAt(i); if (m != null) marks.Remove(m); return m;
    }

    /// <summary>The mark a maker leaves: the surer the hand, the less can be wrong with it. No two days' work is quite alike.</summary>
    Mark Made(Soul maker, Family f, Arm arm, Settler whom)
    {
        var rng = new Rng((ulong)(uint)(maker.Seed * 31 + Day * 7 + (int)arm));
        float rough = (float)Math.Clamp(1.15 - maker.SkillAt(maker.Calling), 0, 1);
        return new()
        {
            Arm = arm, Maker = maker.Name, Place = f.Place, Source = f.Place, Day = Day, Owner = whom,
            Flaw = (float)Math.Clamp(rough * rng.Unit(), 0, 1),
            Bend = (float)Math.Clamp(rough * rng.Unit(), 0, 1),
        };
    }

    /// <summary>What somebody makes of a thing of theirs, turning it over: how worn, whose work, whose by right, and as much of what is inside it as they have the eye for.</summary>
    public string LooksOver(Settler who, Arm arm)
    {
        if (arm == Arm.None || !who.Owns(arm) || Upkeep.Of(arm) is not { } g) return "You have no such thing.";
        float c = who.Condition(g); var m = who.MarkOf(arm); string name = Combat.Of(arm).Name;
        string worn = c >= 80 ? "as good as new" : c >= Upkeep.Dull ? "worn, and sound in the hand" : "dull, and wants mending";
        string by = m == null ? "Nobody remembers who made it." : $"{m.Maker} of {Places[m.Place].Name} made it in year {m.Day / World.DaysPerYear + 1}.";
        string whose = m?.Owner is { } o && o != who ? $" [color=#d08770]It is known as {PersonOf(o)?.Name ?? "a stranger"}'s, not yours.[/color]" : "";
        string seen = m == null ? "" : m.Bend < 0.2 ? "" : m.Bend < 0.5 ? " The shape sits slightly off true." : " The work is visibly rough and crooked.";
        bool knows = Mastery.Level(who.ArmSkill(arm)) >= ReadsAFault;
        string origin = m != null && knows && m.Source >= 0 && m.Source != m.Place ? $" The stock reads like {Places[m.Source].Name} material." : "";
        string inside = m == null ? "" : !knows ? " What it is like inside you cannot tell: use will show it, or somebody who knows such things."
            : m.Flaw < 0.15 ? " It rings true. You find no fault in it." : m.Flaw < 0.4 ? " The temper is uneven: it will dull sooner than it should." : " [color=#d08770]There is a fault in it that the polish hides. It will not last.[/color]";
        return $"Your {name}: {worn}. {by}{whose}{seen}{origin}{inside}";
    }
}
