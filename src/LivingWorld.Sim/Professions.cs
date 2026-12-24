namespace LivingWorld.Sim;

/// <summary>What a character is for: their class. Eleven groups of medieval trades. How they fight is a separate matter, and belongs to their gear.</summary>
public enum Profession { Transportation, Infrastructure, Information, Communication, Food, Hospitality, Resources, Textiles, Medical, Making, Commerce }

/// <summary>The numbers behind professions, all in one place so they are easy to change.</summary>
public static class Professions
{
    public const int Count = 11;
    public static readonly string[] Names = { "Transportation", "Infrastructure", "Information", "Communication", "Food", "Hospitality", "Resources", "Textiles and leather", "Medical", "Making", "Commerce and law" };

    /// <summary>The professions the hire board has work for so far. The rest wait for the systems their work needs.</summary>
    public static bool HasWork(Profession p) => p is Profession.Transportation or Profession.Infrastructure or Profession.Communication or Profession.Resources or Profession.Medical or Profession.Food or Profession.Making or Profession.Textiles;

    /// <summary>Jobs come in three grades. Anyone may do the first. The others are for those who have made it their profession, from these levels up.</summary>
    public const int Grades = 3;
    static readonly int[] NeedsLevel = { 1, 2, 4 }, Worth = { 10, 30, 80 };
    public static int LevelFor(int grade) => NeedsLevel[Math.Clamp(grade, 1, Grades) - 1];
    /// <summary>Experience for a finished job. It comes from serving others and from nothing else: chopping alone in the woods teaches the hand, not the trade.</summary>
    public static int ExperienceFor(int grade) => Worth[Math.Clamp(grade, 1, Grades) - 1];

    /// <summary>40 experience for the second level, 160 for the third, 360 for the fourth: the same climb as practice.</summary>
    public static int LevelOf(int experience) => Labour.LevelOf(experience);
    public static int ExperienceForLevel(int level) => Labour.PracticeFor(level);

    /// <summary>How many jobs someone may have in hand at once: one more at the third level and again at the fifth.</summary>
    public static int JobsAtOnce(int level) => Math.Clamp(1 + (level - 1) / 2, 1, 3);

    /// <summary>Taking up a different profession costs this many days of learning. The first one is free.</summary>
    public const int DaysToChange = 3;
    /// <summary>How long a household will not hire someone who let it down.</summary>
    public const int GrudgeDays = 20;
}

/// <summary>What a career looks like when it is written down.</summary>
public sealed record CareerRecord(int Main, int[] Experience, int Done, int Failed, int LearningDays);

/// <summary>Someone's working life: the profession they have taken up, what they have learnt by serving others, and how reliable they have been.</summary>
public sealed class Career
{
    readonly int[] _experience = new int[Professions.Count];
    readonly Dictionary<int, int> _grudges = new();     // household, and the day it is over

    /// <summary>The one profession they are committed to, or null for someone who has not chosen.</summary>
    public Profession? Main { get; private set; }
    /// <summary>The day a change of profession is complete. Until then they work as anyone without a profession would.</summary>
    public int LearningUntil { get; private set; }
    public int Done { get; internal set; }
    public int Failed { get; internal set; }

    public int Experience(Profession p) => _experience[(int)p];
    public int Level(Profession p) => Professions.LevelOf(_experience[(int)p]);
    public bool Practises(Profession p, int day) => Main == p && day >= LearningUntil;
    /// <summary>The level they work at today: that of their profession if this is it, and the first for everyone else.</summary>
    public int WorksAt(Profession p, int day) => Practises(p, day) ? Level(p) : 1;
    public int JobsAtOnce(int day) => Main is { } m ? Professions.JobsAtOnce(WorksAt(m, day)) : 1;

    /// <summary>Takes up a profession. What was learnt in the last one is kept for a return to it.</summary>
    internal bool TakeUp(Profession p, int day)
    {
        if (!Enum.IsDefined(p) || Main == p) return false;
        LearningUntil = Main == null ? day : day + Professions.DaysToChange;
        Main = p;
        return true;
    }

    /// <summary>True if it brought a new level.</summary>
    internal bool Gain(Profession p, int experience)
    {
        int before = Level(p);
        _experience[(int)p] = (int)Math.Min(Labour.MostPractice, (long)_experience[(int)p] + experience);
        return Level(p) > before;
    }

    internal void LetDown(int household, int day) => _grudges[household] = day + Professions.GrudgeDays;
    public bool RefusedBy(int household, int day) => _grudges.TryGetValue(household, out int until) && day < until;

    public CareerRecord Record(int day) => new(Main is { } m ? (int)m : -1, _experience.ToArray(), Done, Failed, Math.Max(0, LearningUntil - day));

    /// <summary>Reads back a career. It may come from an older or a damaged file, so nothing in it is taken on trust.</summary>
    public void Restore(CareerRecord? kept, int day)
    {
        if (kept == null) return;
        Main = kept.Main >= 0 && kept.Main < Professions.Count ? (Profession)kept.Main : null;
        for (int i = 0; i < Professions.Count; i++) _experience[i] = Math.Clamp(i < (kept.Experience?.Length ?? 0) ? kept.Experience![i] : 0, 0, Labour.MostPractice);
        Done = Math.Max(0, kept.Done); Failed = Math.Max(0, kept.Failed);
        LearningUntil = day + Math.Clamp(kept.LearningDays, 0, Professions.DaysToChange);
    }
}

public sealed partial class Settler
{
    public Career Career { get; } = new();
    /// <summary>Kilograms of other people's goods they are carrying for a job.</summary>
    public int LoadWeight { get; private set; }
    internal void Shoulder(int kilograms) { LoadWeight = Math.Max(0, LoadWeight + kilograms); Version++; }
    internal void Touch() => Version++;
}
