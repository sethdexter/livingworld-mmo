namespace LivingWorld.Sim;

/// <summary>How long somebody can keep running or working hard, whoever they are. It runs out as they do and comes back as they walk or stand.</summary>
public sealed class Wind
{
    /// <summary>The seconds a run lasts from fresh, the seconds until all of it is back, and how much has to be back before they can run again.</summary>
    public const double Lasts = 10, Back = 20, Again = 0.25;
    /// <summary>What is left, from 1 down to nothing.</summary>
    public double Left { get; private set; } = 1;
    /// <summary>They have run until they could not, and have to walk for a while.</summary>
    public bool Spent { get; private set; }
    /// <summary>Something else takes so much of it at once.</summary>
    public void Takes(double much) { Left = Math.Max(0, Left - much); if (Left <= 0) Spent = true; }
    /// <summary>A moment goes by in which they mean to run or not. Says whether they do. <paramref name="effort"/> is how much of it the work in hand takes in a second.</summary>
    public bool Runs(bool wants, double seconds, double heals = 1, double effort = 0)
    {
        if (wants && !Spent) { Left -= seconds / Lasts; if (Left <= 0) { Left = 0; Spent = true; } return true; }
        if (effort > 0 && !Spent) { Takes(effort * seconds); return false; }
        Left = Math.Min(1, Left + heals * seconds / Back); if (Left >= Again) Spent = false; return false;
    }
}
