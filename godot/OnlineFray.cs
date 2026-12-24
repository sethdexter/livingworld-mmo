using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// Blows, as a guest of a server. This says which way the player strikes and shows what the server says came of it: who is hit, and who falls, is never decided here.
public partial class OnlineMain
{
    /// <summary>One of the land's own who is loose, between two hearings.</summary>
    sealed class Roamer { public Vector3 Shown; public float Facing, Phase; public Mover Is; public double At; }
    readonly Dictionary<int, Roamer> _roamers = new(); readonly HashSet<int> _loose = new(); int _moved;
    double _swungAt = -9, _reelAt = -9, _downAt = -1; Arm _swung; bool _held, _posed, _guarding; Moves? _folk, _trolls;

    static Tool ToolOf(Arm arm) => arm switch { Arm.Spear => Tool.Spear, Arm.SwordAndShield => Tool.Sword, Arm.Maul => Tool.Maul, Arm.Axe => Tool.Axe, Arm.Pick => Tool.Pick, Arm.Hammer => Tool.Hammer, _ => Tool.None };
    static (Clip Clip, float Share) SwingOf(Arm arm) => arm switch { Arm.Spear => (Clip.Thrust, 1), Arm.SwordAndShield => (Clip.Attack, 1), Arm.Pick => (Clip.Mine, 1), Arm.Hammer => (Clip.Hammer, 0.5f), _ => (Clip.Chop, 1) };
    bool Swinging => _time < _swungAt + Combat.Of(_swung).Seconds;
    /// <summary>True while they cannot walk: a blow is on its way, they are down, or in the stocks.</summary>
    bool Rooted => Swinging || _downAt >= 0 || _held;

    void StrikeAt(Vector2 mouse)
    {
        Vector3 from = _rig.Cam.ProjectRayOrigin(mouse), way = _rig.Cam.ProjectRayNormal(mouse), feet = _me.Feet; if (way.Y > -0.001f) { Strike(_me.Facing); return; }
        var hit = from + way * ((feet.Y + 1 - from.Y) / way.Y); float dx = hit.X - feet.X, dz = hit.Z - feet.Z; Strike(dx * dx + dz * dz < 0.04f ? _me.Facing : Mathf.Atan2(-dz, dx));
    }
    void Strike(double toward)
    {
        var arm = _visit.Stands.Arm; if (arm == Arm.None || Rooted || _speak.Visible) return;
        _swung = arm; _swungAt = _time; _me.Goal = null; _me.Face(_me.Feet + new Vector3((float)Math.Cos(toward), 0, (float)-Math.Sin(toward))); _visit.Strike((float)toward);
    }
    void Feel(Blow what)
    {
        switch (what)
        {
            case Blow.Struck: _hud.Wince(0.6f); if (!Swinging) _reelAt = _time; break;
            case Blow.Caught: _hud.Wince(0.2f); break;
            case Blow.Down: _downAt = _time; _swungAt = _reelAt = -9; _me.Goal = null; break;
            case Blow.Held: _held = true; _me.Goal = null; break;
            case Blow.Freed: _held = false; break;
        }
    }

    /// <summary>The player's own body: down, striking, reeling or behind a shield.</summary>
    void Fighting(float delta)
    {
        _folk ??= Moves.Of("human"); var arm = _visit.Stands.Arm; _me.Wounded = _visit.Stands.Limps;
        bool up = arm == Arm.SwordAndShield && _downAt < 0 && !_speak.Visible && !_building && (_shield || _shots == null && (Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsKeyPressed(Key.Ctrl))); if (up != _guarding) { _guarding = up; _visit.Guard(up); } _me.Slow = up;
        bool posed = true;
        if (_downAt >= 0) { double gone = _time - _downAt; _me.Work(Clip.Fall, Mathf.Min(1, (float)(gone / _folk.Length(Clip.Fall)))); _hud.Wince(Mathf.Clamp((float)(gone - 0.6) / 1.4f, 0, 1)); }
        else if (Swinging) { var (clip, share) = SwingOf(_swung); _me.Work(clip, (float)((_time - _swungAt) / Combat.Of(_swung).Seconds) * share); }
        else if (_time < _reelAt + _folk.Length(Clip.Hit)) _me.Work(Clip.Hit, (float)((_time - _reelAt) / _folk.Length(Clip.Hit)));
        else if (up) _me.Work(Clip.Guard, (float)(_time / _folk.Length(Clip.Guard) % 1));
        else { posed = false; if (_posed) _me.Rest(); }
        _posed = posed; if (_visit.Stands.Doing == Busy.None || posed) _me.Held = ToolOf(arm);
    }

    /// <summary>For trying it without hands: walks up to the other player and strikes until one of them is down. The first strikes harder; the second holds up what shield they have.</summary>
    async System.Threading.Tasks.Task Bout(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap, bool first)
    {
        _visit.Do("arm"); await wait(1); GD.Print($"duel: in hand {_visit.Stands.Arm}"); await snap("a-armed"); int struck = 0, felt = 0; bool down = false; _visit.Felt += b => { if (b == Blow.Struck) felt++; if (b == Blow.Down) down = true; };
        for (int i = 0; i < 900 && !down && _mates.Values.FirstOrDefault() is { } m && m.Is.Act != Act.Down; i++)
        {
            var other = new Point(m.Shown.X, -m.Shown.Z); double far = Map.Distance(other, MyPoint);
            if (far > 1.9) { if (first && i % 10 == 0) { var way = Round(MyPoint, other); _me.Goal = far < 6 || way.Count == 0 ? m.Shown : Main.V(way[Math.Min(way.Count - 1, 3)]); } }
            else { _me.Goal = null; if (!Swinging && (first || i % 25 == 0)) { Strike(Math.Atan2(other.Y - MyPoint.Y, other.X - MyPoint.X)); if (++struck is 2 or 4) { await wait(0.35); await snap($"b-blow-{struck}"); } } }
            await wait(0.05);
        }
        await wait(0.7); await snap("c-down"); await wait(4); await snap("d-after");
        if (!down) { for (int i = 0; i < 60 && !_visit.Stands.Prompt.Contains("take"); i++) { if (_visit.Things.Where(t => t.Craft == Job.None).OrderBy(t => Map.Distance(new(t.X, t.Y), MyPoint)).FirstOrDefault() is { Grain: > 0 } heap) _me.Goal = Main.V(new Point(heap.X, heap.Y)); await wait(0.1); } _me.Goal = null; string prompt = _visit.Stands.Prompt; _visit.Do("use"); await wait(1); await snap("e-taken"); GD.Print($"duel: prompt '{prompt}'"); }
        GD.Print($"duel: struck {struck}, felt {felt}, down {down}, told '{string.Join(" / ", _told)}', purse '{_visit.Stands.Purse}', gone {_visit.Gone ?? "no"}"); GetTree().Quit(0);
    }

    /// <summary>How somebody looks so far into a blow, a stagger, a fall or behind a shield. Null if they are only standing or going somewhere.</summary>
    (Clip, float)? Blows(Act act, Arm arm, double through, bool troll)
    {
        var moves = troll ? _trolls ??= Moves.Of("troll") : _folk ??= Moves.Of("human"); float Done(Clip c) => (float)Math.Clamp(through / moves.Length(c), 0, 1);
        switch (act)
        {
            case Act.Strike when troll: return (Clip.Attack, (float)Math.Clamp(through, 0, 1));
            case Act.Strike: var (clip, share) = SwingOf(arm); return (clip, (float)Math.Clamp(through, 0, 1) * share);
            case Act.Reel: return (Clip.Hit, Done(Clip.Hit)); case Act.Guard: return (Clip.Guard, (float)(_time / moves.Length(Clip.Guard) % 1));
            case Act.Down when troll: return (Clip.Knockdown, (float)Math.Clamp(through, 0, 1)); case Act.Down: return (Clip.Fall, Done(Clip.Fall)); default: return null;
        }
    }

    /// <summary>Trolls that have left their band, those who fight beside somebody, and guards who are after somebody.</summary>
    void Roused(float delta)
    {
        if (_moved != _visit.Moved)
        {
            _moved = _visit.Moved; _loose.Clear(); foreach (var m in _visit.Movers) { _loose.Add(m.Id); if (!_roamers.TryGetValue(m.Id, out var r)) _roamers[m.Id] = r = new Roamer { Shown = new(m.X, 0.02f, -m.Y), Facing = m.Facing }; r.Is = m; r.At = _time; }
            foreach (int gone in _roamers.Keys.Where(id => !_loose.Contains(id)).ToList()) _roamers.Remove(gone);
        }
        foreach (var (id, r) in _roamers)
        {
            var was = r.Shown; float ease = 1 - Mathf.Exp(-12 * delta); r.Shown = r.Shown.Lerp(new Vector3(r.Is.X, 0.02f, -r.Is.Y), ease); r.Facing = Mathf.LerpAngle(r.Facing, r.Is.Facing, ease); bool troll = r.Is.Look is Look.Troll or Look.TrollWarrior; float went = was.DistanceTo(r.Shown);
            // A swing goes on between two hearings at the pace of whatever is swung.
            double since = _time - r.At, through = r.Is.Through + (r.Is.Act == Act.Strike ? since / (troll ? Combat.TrollSwing : Math.Max(0.1, Combat.Of(r.Is.Arm).Seconds)) : r.Is.Act == Act.Down ? since / Combat.TrollDown : since); Clip clip; float phase;
            if (Blows(r.Is.Act, r.Is.Arm, through, troll) is { } blow) (clip, phase) = blow;
            else if (went > 0.2f * delta) { clip = r.Is.Act == Act.Run && !troll ? Clip.Run : Clip.Walk; r.Phase = (r.Phase + went / (troll ? Crowd.StrideOf(id) : clip == Clip.Run ? Crowd.RunStride : Crowd.WalkStride)) % 1; phase = r.Phase; }
            else { clip = Clip.Idle; phase = (float)((_time / (troll ? _trolls ??= Moves.Of("troll") : _folk!).Length(Clip.Idle) + id * 0.618034) % 1); }
            _extras.Add(new Crowd.Extra(id, r.Is.Look, r.Is.Job, r.Shown, r.Facing, clip, phase));
        }
    }
}
