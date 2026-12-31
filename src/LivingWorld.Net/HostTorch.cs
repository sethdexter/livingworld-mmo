using LivingWorld.Sim;
namespace LivingWorld.Net;

// Torches: those of the players burn down, and the land's people take one when they go out after dark. The rules are Realm's (RealmTorch.cs).
public sealed partial class Host
{
    /// <summary>Those of the land who have a torch with them tonight, and which night that is.</summary>
    readonly HashSet<int> _torches = new(); long _torchNight = -1; double _torchBurnt;
    void Torches(double delta)
    {
        _torchBurnt += delta / _o.SecondsPerHour; if (!Monitor.TryEnter(_gate)) return;
        try
        {
            foreach (var g in _guests.Values) if (Realm.Burn(g.Deals.Me, _torchBurnt, g.Brawl.Arm, g.Deals.Me.TorchLit && _frames.RainedOn(g.At, _now.Day, _now.Hour + _part)) is { } said) g.Deals.Say(said); _torchBurnt = 0;
            if (!Realm.Dark(_now.Hour)) { _torches.Clear(); return; }
            long night = (_now.Day * 24L + _now.Hour + 5) / 24; if (night != _torchNight) { _torchNight = night; _torches.Clear(); }
            for (int i = 0; i < _now.Count; i++) { ref readonly var w = ref _now.Walkers[i]; if (Lights(in w) && !_torches.Contains(w.Id) && w.At(_part, out var at, out _, out bool moving) && (moving || w.Look == Look.Guard) && !_frames.RainedOn(at, _now.Day, _now.Hour + _part) && Realm.TorchFor(w.Id)) _torches.Add(w.Id); else if (_torches.Contains(w.Id) && w.At(_part, out at, out _, out _) && _frames.RainedOn(at, _now.Day, _now.Hour + _part)) _torches.Remove(w.Id); }
        }
        finally { Monitor.Exit(_gate); }
    }
    /// <summary>Who takes a light: not the trolls or children, nor whoever goes hooded and would not be seen. A wagon has its own lantern.</summary>
    static bool Lights(in Walker w) => w.Look is not (Look.Troll or Look.TrollWarrior or Look.Child or Look.Carter) && !w.Hooded;
    /// <summary>A torch is held up while somebody stands or goes, and laid by while they work, sit or sleep.</summary>
    static bool HeldUp(Does does) => does is Does.Stand or Does.Walk or Does.Stagger or Does.Run or Does.Talk or Does.Creep or Does.Sneak or Does.Guard or Does.Strike or Does.Reel or Does.Chop or Does.Mine or Does.Hammer or Does.Fork;
}
