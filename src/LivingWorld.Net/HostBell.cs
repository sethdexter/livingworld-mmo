using LivingWorld.Sim;
namespace LivingWorld.Net;

// Whoever is on watch sees goblins coming and rings the bell: it is heard in the village, and guards come from all over it.
public sealed partial class Host
{
    const double Belled = 90, BellCarries = 200;
    readonly Dictionary<int, double> _bells = new();     // village, and until when its guards are roused
    double _lookAt;

    void Lookouts()
    {
        if (_time < _lookAt) return; _lookAt = _time + 1;
        foreach (var r in _roam.Values)
        {
            if (!Realm.IsDark(r.Id) || Realm.PlaceAt(r.At, 80) is not { } s || _bells.GetValueOrDefault(s.Id) > _time) continue;
            if (!Realm.Watched(s) && !_guests.Values.Any(g => g.Brawl.DownAt < 0 && Realm.OnWatch(g.Deals.Me, s, g.At))) continue;
            _bells[s.Id] = _time + Belled;
            foreach (var g in _guests.Values) if (Map.Distance(g.At, s.Centre) < s.Streets.Reach + BellCarries) { Tell(g, Blow.Bell); g.Deals.Say($"The bell rings. The watch at {s.Name} has seen goblins."); }
        }
    }
    bool Roused(Point at) => Realm.PlaceAt(at, 80) is { } s && _bells.GetValueOrDefault(s.Id) > _time;
}
