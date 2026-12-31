namespace LivingWorld.Sim;

/// <summary>Somebody who has a reason to be somewhere today: where, what for, and the hour they would go.</summary>
public readonly record struct Call(int Who, Point At, string Says, double Hour);

/// <summary>What is settled by the day between two households is also walked: whoever asked, bought or came courting is seen at the other's door.</summary>
public sealed partial class Realm
{
    readonly List<Call> _calls = new();
    /// <summary>The calls that came of the day last worked out.</summary>
    public IReadOnlyList<Call> Calls => _calls;
    /// <summary>Hours from here on are by night.</summary>
    public const double ByNight = 22;

    void CallsOn(Soul? who, Family? at, string says, double hour = 9)
    {
        if (who == null || at == null || at.Id < 0 || at.Gone || who.Family == at.Id || _calls.Exists(c => c.Who == who.Id && c.Says == says)) return;
        _calls.Add(new(who.Id, at.Home?.Pitch.Door ?? at.Tent.At, says, hour));
    }
}
