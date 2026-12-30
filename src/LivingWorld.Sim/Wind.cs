namespace LivingWorld.Sim;

/// <summary>How long somebody can keep running, whoever they are. It runs out as they run and comes back as they walk or stand.</summary>
public sealed class Wind
{
    /// <summary>The seconds a run lasts from fresh, the seconds until all of it is back, and how much has to be back before they can run again.</summary>
    public const double Lasts = 30, Back = 20, Again = 0.25;
    /// <summary>What is left, from 1 down to nothing.</summary>
    public double Left { get; private set; } = 1;
    /// <summary>They have run until they could not, and have to walk for a while.</summary>
    public bool Spent { get; private set; }
    /// <summary>A moment goes by in which they mean to run or not. Says whether they do.</summary>
    public bool Runs(bool wants, double seconds, double heals = 1)
    {
        if (wants && !Spent) { Left -= seconds / Lasts; if (Left <= 0) { Left = 0; Spent = true; } return true; }
        Left = Math.Min(1, Left + heals * seconds / Back); if (Left >= Again) Spent = false; return false;
    }
}
