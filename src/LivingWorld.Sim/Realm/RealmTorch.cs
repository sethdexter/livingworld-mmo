namespace LivingWorld.Sim;

// A torch is made of a log, burns for some hours, and is held in the left hand. It lights the way, and it shows whoever carries it as
// plainly as by day. The land's own people take one from the household's firewood when they go out in the dark, on the same terms.
//
// shortcut: the years before anybody comes burn no torches.

public sealed partial class Settler
{
    /// <summary>Hours left in the torch they have, and whether it is alight.</summary>
    public double TorchLeft { get; internal set; }
    public bool TorchLit { get; internal set; }
}

public sealed partial class Realm
{
    /// <summary>How long a torch burns, in hours, made of one log.</summary>
    public const double TorchBurns = 6;
    /// <summary>The hours in which people see no further than the dark lets them, and take a light when they go out.</summary>
    public static bool Dark(int hour) => hour is < 7 or >= 19;
    /// <summary>What wants both hands leaves none for a torch.</summary>
    public static bool BothHands(Arm arm) => arm is Arm.Bow or Arm.Longbow or Arm.Maul;

    /// <summary>Lights a torch or puts it out. Returns what to tell them.</summary>
    public string Torch(Settler who, Arm arm)
    {
        if (who.TorchLit) { who.TorchLit = false; who.Touch(); return "You put the torch out, and keep what is left of it."; }
        if (who.LostLimbs > 1) return "You have no left hand to hold a torch.";
        if (BothHands(arm)) return "What you have in hand takes both hands. Put it away first.";
        if (who.TorchLeft <= 0) { if (who.Has(Ware.Log) < 1) return "A torch takes one log, and you have none."; who.Spend(Ware.Log, 1); who.TorchLeft = TorchBurns; }
        who.TorchLit = true; who.Touch(); return "You light a torch. You see by it, and are seen by it from as far as by day.";
    }
    /// <summary>A lit torch burns for so many hours. Returns what to tell them if it is out, or null.</summary>
    public string? Burn(Settler who, double hours, Arm arm, bool rained = false)
    {
        if (!who.TorchLit) return null; who.TorchLeft = Math.Max(0, who.TorchLeft - hours);
        if (who.TorchLeft <= 0) { who.TorchLit = false; who.Touch(); return "Your torch has burnt out."; }
        if (rained) { who.TorchLit = false; who.Touch(); return "The rain puts your torch out."; }
        if (BothHands(arm) || who.LiesAt != null) { who.TorchLit = false; who.Touch(); return "You put the torch out."; }
        return null;
    }
    /// <summary>One of the land's people makes a torch from the household's firewood. False if there is none to spare.</summary>
    public bool TorchFor(int soul)
    {
        if (soul < 0 || soul >= Souls.Count || Souls[soul] is not { Alive: true, Clan: < 0, Family: >= 0 } p || p.Years(Day) < 14) return false;
        var f = Families[p.Family]; if (f.Stock[(int)Ware.Log] < 1) return false; f.Stock[(int)Ware.Log]--; return true;
    }
}
