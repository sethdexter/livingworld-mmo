using LivingWorld.Sim;
namespace LivingWorld.Net;

// Following a boar by its tracks, and what a village gives for dead wolves.
sealed partial class Dealings
{
    int _tracked = -1; Point _trailAt;
    /// <summary>Where a beast is just now, if the server has it near anybody.</summary>
    public Func<int, Point?> Roams { get; set; } = _ => null;

    /// <summary>Looks for tracks. True if there are any fresh ones, and then an arrow follows them; where there are none it is a matter of patience and snares.</summary>
    bool Track()
    {
        if (_busy != Busy.None || _realm.Tracks(At, Now.Hour) is not { } c) return false; (_tracked, _trailAt) = (c.Id, c.At); var at = Roams(c.Id) ?? c.At; double way = Math.Atan2(at.Y - At.Y, at.X - At.X); Open("");
        string[] winds = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };
        _word = $"Boar tracks, and fresh. They lead {winds[((int)Math.Round(way / (Math.PI / 4)) + 8) % 8]}. {(InHand == Arm.None ? "Take something in your hand first." : "It will come straight at you: step aside, then strike.")}"; return true;
    }
    /// <summary>Where the trail leads, until they are there or it is lost.</summary>
    Point? Trail()
    {
        if (_tracked < 0) return null; var at = Roams(_tracked) ?? _trailAt; if (Map.Distance(at, At) is >= 14 and <= 900) return at; _tracked = -1; return null;
    }
    string WolfPay() => _realm.PlaceAt(At) is { } here && _realm.ClaimWolves(Me, here.Id) is > 0 and var pay ? $"{here.Name} gives you {pay:N0} coins." : "There is nothing to be had for that now.";
}
