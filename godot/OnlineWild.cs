using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;
using Looks = LivingWorld.Net.Figure;

// Wolves and boar, as a guest of a server. They come among everybody else who is in sight; here they are drawn and heard.
public partial class OnlineMain
{
    NightEyes? _eyes; Beasts? _beasts; Moves _wild = null!;
    void Wilds() { if (_eyes == null) { _me.AddChild(_eyes = new NightEyes()); _me.AddChild(_beasts = new Beasts()); _wild = _beasts.Moves; } _eyes.Look(_me.Shown, _frame!.Hour + (float)Math.Min(_visit.Part, 1), _land); _beasts!.Draw(); }

    double _foughtAt = -99; float _calm = -1; const float Back = 22;
    /// <summary>In a fight the view draws back and leans toward those who are in it, so that nobody comes from out of sight. Afterwards it is as it was.</summary>
    Vector3 Regards()
    {
        var sum = Vector3.Zero; int n = 0;
        foreach (var s in _visit.About.Values) if ((s.Beast || s.Figure == Looks.TrollWarrior) && s.Does != Does.Fall && Map.Distance(new(s.X, s.Y), MyPoint) is < 22 and var far) { sum += Main.V(new Point(s.X, s.Y)) - Main.V(MyPoint); n++; if (s.Does == Does.Strike && far < 6) _foughtAt = _time; }
        bool fight = n > 0 && _time < _foughtAt + 6; if (fight && _calm < 0 && _rig.GoalDist < Back) { _calm = _rig.GoalDist; _rig.GoalDist = Back; } else if (!fight && _calm >= 0) { if (Math.Abs(_rig.GoalDist - Back) < 0.1f) _rig.GoalDist = _calm; _calm = -1; }
        _leans = _leans.Lerp(fight ? (sum / n * 0.35f).LimitLength(2.6f) : Vector3.Zero, 0.06f); return _leans;
    }
    Vector3 _leans;

    /// <summary>One of them, where and as it is just now.</summary>
    void ShowBeast(Body b, float went, double since)
    {
        if (_beasts == null) return; bool wolf = b.Is.Figure == Looks.Wolf; var breed = b.Is.Figure >= Looks.Goblin ? Breed.Of((Threat)(b.Is.Figure - Looks.Goblin)) : wolf ? Breed.Wolf : Breed.Boar; Clip clip; float phase; double done = b.Is.Through + since / (b.Is.Does == Does.Down ? breed.Down : breed.Swing); int id = b.Is.Seed;
        int model = b.Is.Figure switch { Looks.Wolf => 0, Looks.Boar => 1, Looks.Goblin => 2 + id % 3, Looks.Bear => 5, Looks.Werewolf => 6, _ => 7 + id % 2 }; var moves = _beasts.MovesOf(model);
        switch (b.Is.Does)
        {
            case Does.Strike: double at = done * breed.Swing; (clip, phase) = at < breed.Gathers ? (Clip.Idle, 0.3f) : (Clip.Attack, (float)Math.Min(0.999, (at - breed.Gathers) / (breed.Swing - breed.Gathers))); break;
            case Does.Reel: (clip, phase) = (Clip.Attack, (float)(0.9 - 0.9 * Math.Min(1, (b.Is.Through + since) / Combat.Winded))); break;
            case Does.Down: (clip, phase) = (Clip.Fall, (float)Math.Min(0.999, done * breed.Down / moves.Length(Clip.Fall))); break;
            case Does.Fall: (clip, phase) = (Clip.Fall, (float)Math.Min(0.999, (b.Is.Through + since) / moves.Length(Clip.Fall))); break;
            case Does.Run: (clip, phase) = (Clip.Run, b.Phase = (b.Phase + went / 1.9f) % 1); break;
            case Does.Walk: (clip, phase) = (Clip.Walk, b.Phase = (b.Phase + went / 0.95f) % 1); break;
            default: clip = wolf && _frame!.Hour is >= 9 and < 16 ? Figures.Rest : b.Is.Figure == Looks.Boar && id % 3 != 0 ? Figures.Graze : Clip.Idle; phase = (float)((_time / moves.Length(clip) + id * 0.618) % 1); break;
        }
        float shade = b.Is.Does == Does.Fall ? 0.8f : 0.84f + 0.16f * Pal.Unit(Pal.Hash((uint)id));
        _beasts.Put(model, b.Shown + new Vector3(0, 0.02f, 0), b.Facing, b.Is.Size, clip, phase, model < 2 ? new Color(shade, shade, shade) : new Color(0.45f, 0.34f, 0.25f));
    }

    /// <summary>For trying it without hands: whatever beast is near is fought as somebody does who watches it, aside as it comes and a blow when it has just missed.</summary>
    async Task Hunting(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Till(Func<bool> so, double seconds) { ulong end = Time.GetTicksMsec() + (ulong)(seconds * 1000); while (!so() && Time.GetTicksMsec() < end) await wait(0.01); }
        Seen? Near() => _visit.About.Values.Where(s => s.Beast && s.Does != Does.Fall).OrderBy(s => Map.Distance(new(s.X, s.Y), MyPoint)).Cast<Seen?>().FirstOrDefault();
        // Only the pictures are drawn, since a fight is lost at three frames a second.
        async Task Shoot(string name) { RenderingServer.RenderLoopEnabled = true; await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await snap(name); RenderingServer.RenderLoopEnabled = false; }
        _visit.Do("arm"); await wait(0.5); _rig.Zoom(0.75f); await wait(0.5); RenderingServer.RenderLoopEnabled = false; await Till(() => Near() != null, 25); await wait(1); await Shoot("1-in-sight"); int blows = 0, slips = 0; bool shot = false, struck = false, down = false; _visit.Felt += b => { if (b == Blow.Slipped) slips++; if (b == Blow.Struck) struck = true; if (b == Blow.Down) down = true; };
        for (int n = 0; n < 2; n++)
        {
            string of = n == 0 ? "boar" : "wolves"; ulong end = Time.GetTicksMsec() + 60_000; if (n == 1) { await Till(() => Near() is { Figure: Looks.Wolf }, 30); shot = false; } bool saw = false; double sprung = -9;
            while (Time.GetTicksMsec() < end && !down)
            {
                if (Near() is not { } foe) { if (saw) break; await wait(0.05); continue; } saw = true; var at = new Point(foe.X, foe.Y); double gap = Map.Distance(at, MyPoint), way = Math.Atan2(at.Y - MyPoint.Y, at.X - MyPoint.X); if (gap > 60 && blows > 0) break;
                if (foe.Does == Does.Strike && gap < 4) { if (!shot && (n == 0 || _visit.About.Values.Count(s => s.Beast && s.Does != Does.Fall && Map.Distance(new(s.X, s.Y), MyPoint) < 7) > 1 && _time > _foughtAt - 1 && _calm >= 0)) { shot = true; await Shoot(n == 0 ? "2-it-comes" : "4-they-come"); } if (!Springing && _time > sprung + 1) { sprung = _time; Spring(way + Math.PI - 1.4); } }
                else if (gap < 2.5 && !Swinging && !Springing) { Strike(way); blows++; } else if (n == 0 && gap > 2.3 && !Springing) _me.Goal = Main.V(at); else if (n == 1) _me.Goal = null; await wait(0.02);
            }
            _me.Goal = null; await wait(1.5); await Shoot(n == 0 ? "3-the-boar" : "5-the-wolves"); GD.Print($"wild: {of}: {blows} blows, {slips} slipped, struck {struck}, down {down}, health {_visit.Body.Health}, told '{string.Join(" / ", _told)}'");
        }
    }
}
