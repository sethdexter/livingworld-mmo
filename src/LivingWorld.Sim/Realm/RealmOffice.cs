namespace LivingWorld.Sim;

// The guards of a place are the place's, and not anybody's own: they are paid out of its chest and answer to whoever leads it, whoever that is
// just then. When the households turn to somebody else the guards stay and answer to them. Whoever leads takes them on and lets them go; where
// nobody leads, or a villager does, it goes by what the place has to fear.

public sealed partial class Settlement
{
    int _guardsWanted, _escort;
    /// <summary>How many paid guards whoever leads has said there shall be, or -1 while it goes by what the place needs.</summary>
    public int GuardsWanted { get => _guardsWanted - 1; internal set => _guardsWanted = value + 1; }
    /// <summary>The guard who goes from door to door beside whoever gathers the tax, on the day it was last gathered, or -1.</summary>
    public int Escort { get => _escort - 1; internal set => _escort = value + 1; }
}

public sealed partial class Realm
{
    /// <summary>A leader hires a guard only with their pay for so many days in the chest: until the next tax comes in.</summary>
    public const int GuardDays = 7;
    List<Soul> GuardsOf(Settlement s) => s.Families.SelectMany(i => Families[i].Members).Select(i => Souls[i]).Where(p => p.Alive && p.Calling == Job.Guard).ToList();
    double GuardAsks(Settlement s, Soul p) => Asks(p) * (0.8 + s.Dread * p.Nature.Careful + 0.4 * (1 - p.Nature.Restless));
    bool FreeToGuard(Soul p) => SparedToGuard(p) && !(p.Years(Day) > 45 || p.Calling == Job.Farmer && Season != 3);
    bool SparedToGuard(Soul p) => !(p.Played || p.Calling is Job.Guard or Job.Merchant || KeepsFor(p.Id));
    void TakesOn(Settlement s, Soul p, double asks)
    {
        if (GuardsOf(s).Count == 0) Tell("guard", $"{p.Name} takes {s.Name}'s coin, {Math.Ceiling(asks)} a day, and stands watch{(s.Leader >= 0 ? $" for {Souls[s.Leader].Name}" : "")}."); s.Market.Hands[(int)p.Calling]--; p.Calling = p.Spare = Job.Guard; p.SinceDay = Day; p.Pay = (long)Math.Ceiling(asks);
    }
    void LetsGo(Settlement s, Soul p) { if (p.Armed) { p.Armed = false; s.Racked++; } p.Calling = p.Spare = Job.None; p.ThinkDay = 0; p.Pay = 0; }

    /// <summary>Whom a guard works for, as they would say it themselves. Null for anybody who is no guard of a place.</summary>
    public string? WorksFor(int soul)
    {
        if (soul < 0 || soul >= Souls.Count || Souls[soul] is not { Alive: true, Calling: Job.Guard, Family: >= 0 } p) return null; var s = Places[Families[p.Family].Place];
        return p.Pay == 0 ? $"Stands the watch for the households of {s.Name}, unpaid, until the next one's turn." : s.Leader == p.Id ? $"Guards {s.Name}, and leads it." : $"Is paid {p.Pay:N0} a day out of the chest of {s.Name}, and answers to {(s.Leader >= 0 ? $"{(Keeping(s) is >= 0 and var k ? $"{Souls[k].Name}, who keeps it for {Souls[s.Leader].Name}" : $"{Souls[s.Leader].Name}, who leads it")}" : "its households, as nobody leads it")}.";
    }
    /// <summary>What somebody would want by the day to guard the place this player leads. Null if they could not be asked.</summary>
    public long? GuardPay(Settler who, int soul) => CanOrder(who, soul) && Souls[soul] is var p && Able(LedBy(who)!).Contains(p) && FreeToGuard(p) ? (long)Math.Ceiling(GuardAsks(LedBy(who)!, p)) : null;
    /// <summary>A played person who leads takes somebody on as a guard, for the place and out of its chest.</summary>
    public string HireGuard(Settler who, int soul)
    {
        if (GuardPay(who, soul) is not { } asks) return "They cannot be spared for it."; var s = LedBy(who)!; var p = Souls[soul]; if (s.Treasury < asks * GuardDays) return $"{s.Name} has not {GuardDays} days' pay for them in its chest."; if (FeelingAbout(p, who.Soul) < -0.1) return $"{p.Name}: \u201cFor you? No.\u201d";
        TakesOn(s, p, asks); s.GuardsWanted = GuardsOf(s).Count(g => g.Pay > 0); return $"{p.Name}: \u201cThen I stand watch for {s.Name}, and answer to you while you lead it.\u201d";
    }
    public bool CanLetGo(Settler who, int soul) => CanOrder(who, soul) && Souls[soul] is { Calling: Job.Guard, Pay: > 0 };
    public string LetGuardGo(Settler who, int soul)
    {
        if (!CanLetGo(who, soul)) return "They are not yours to send away."; var s = LedBy(who)!; LetsGo(s, Souls[soul]); s.GuardsWanted = GuardsOf(s).Count(g => g.Pay > 0); return $"{Souls[soul].Name} puts down what they were given and goes home.";
    }
}
