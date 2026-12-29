using LivingWorld.Net;
using System.Linq;
namespace LivingWorld.View;

// Doors as everybody sees them: what the server says stands open, who is walking through, and the creak of the hinge.
public partial class OnlineMain
{
    int _doorsSeen;
    void Doorways()
    {
        _houses.DoorOpen ??= _visit.DoorOpen; _houses.Passers.Clear(); foreach (var b in _folkSeen.Values) if (b.Placed && b.Clip is Clip.Walk or Clip.Run or Clip.Carry) _houses.Passers.Add(b.Shown);
        if (_doorsSeen == _visit.DoorsMoved) return; _doorsSeen = _visit.DoorsMoved; if (_visit.DoorMoved is { } at && LivingWorld.Sim.Map.Distance(at, MyPoint) < 25) _sounds.Play(Noise.Creak, 0.6f);
    }
}
