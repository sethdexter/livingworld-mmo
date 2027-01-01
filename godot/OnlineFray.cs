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
    double _swungAt = -9, _reelAt = -9, _downAt = -1, _comboUntil = -9; int _combo; Arm _swung; bool _held, _posed, _guarding; Moves? _folk;

    static Tool ToolOf(Arm arm) => arm switch { Arm.Spear => Tool.Spear, Arm.SwordAndShield => Tool.Sword, Arm.Maul => Tool.Maul, Arm.Axe => Tool.Axe, Arm.Pick => Tool.Pick, Arm.Hammer => Tool.Hammer, _ => Tool.None };
    static (Clip Clip, float Share) SwingOf(Arm arm) => arm switch { Arm.Spear => (Clip.Thrust, 1), Arm.SwordAndShield => (Clip.Attack, 1), Arm.Pick => (Clip.Mine, 1), Arm.Hammer => (Clip.Hammer, 0.5f), Arm.Bow or Arm.Longbow => (Clip.Draw, 1), Arm.Dagger => (Clip.Thrust, 1), _ => (Clip.Chop, 1) };
    bool Swinging => _time < _swungAt + _visit.Body.Seconds;
    /// <summary>True while they cannot walk: a blow is on its way, they are down, or in the stocks.</summary>
    bool Rooted => Swinging || _downAt >= 0 || _held;
    /// <summary>Whoever still lies there after the dark of an ordinary fall was struck down by a player and left alive: they can drag themselves along.</summary>
    bool _crouch, _sneak; float _creep; Vector2 _creptAt; float _poseBow = -2; int _poseArmour = -1; bool _roped;
    bool Crawling => _downAt >= 0 && !_held && _time - _downAt > Duel.Dark + 1;

    void StrikeAt(Vector2 mouse)
    {
        if (_rig.Shoulder) { Strike(Keys.Along(_rig.Cam, mouse, _me.Feet) ?? _me.Facing); return; }      // from behind the shoulder a blow goes where they look
        Vector3 from = _rig.Cam.ProjectRayOrigin(mouse), way = _rig.Cam.ProjectRayNormal(mouse), feet = _me.Feet; if (Rise.Hit(from, way, feet.Y + 1) is not { } hit) { Strike(_me.Facing); return; }
        float dx = hit.X - feet.X, dz = hit.Z - feet.Z; Strike(dx * dx + dz * dz < 0.04f ? _me.Facing : Mathf.Atan2(-dz, dx));
    }
    void Strike(double toward)
    {
        var arm = _visit.Stands.Arm; if (arm == Arm.None || _downAt >= 0 || _held || _speak.Visible || _visit.Stands.Doing == Busy.Lie) return;
        // With an empty quiver nothing is drawn or flies: the server is still asked, and says why.
        if (arm is Arm.Bow or Arm.Longbow && _visit.Stands.Arrows == 0) { _visit.Strike((float)toward); return; }
        // One asked for a moment too soon follows as soon as it can, and without the breath for it there is none.
        if (Swinging || Springing || _breath < _visit.Body.Costs * 0.5f) { if (_heldAt < 0 || _time - _heldAt > 0.35) _heldAt = _time; _heldTo = toward; if (!Swinging && !Springing) OutOfBreath(); return; }
        _heldAt = -9; _breath = Mathf.Max(0, _breath - _visit.Body.Costs);
        _combo = arm == _swung && _time < _comboUntil ? (_combo + 1) % 3 : 0; _comboUntil = _time + _visit.Body.Seconds + 0.9;
        float basePitch = arm == Arm.Maul ? 0.7f : arm is Arm.Axe or Arm.Pick ? 0.85f : 1.1f;
        _sounds.Play(Noise.Swish, _combo == 2 ? 0.85f : 0.7f, pitch: basePitch + _combo * 0.08f);
        _swung = arm; _swungAt = _time; _me.Goal = null; _me.Face(_me.Feet + new Vector3((float)Math.Cos(toward), 0, (float)-Math.Sin(toward))); _visit.Strike((float)toward);
    }
    void Feel(Blow what)
    {
        if (_begun) Sounded(what);
        switch (what)
        {
            case Blow.Struck: _hud.Wince(0.6f); if (!Swinging) _reelAt = _time; break;
            case Blow.Caught: _hud.Wince(0.2f); break;
            case Blow.Down: _downAt = _time; _swungAt = _reelAt = _comboUntil = -9; _combo = 0; _me.Goal = null; break;
            case Blow.Held: _held = true; _roped = false; if (_me != null) _me.Goal = null; break;
            case Blow.Roped: _roped = true; break;
            case Blow.Freed: _held = false; if (_downAt >= 0) { _downAt = -1; _me.Rest(); } break;      // also said on coming back after the line broke, when they lay there
        }
    }

    Vector3? _ledTo; float _ledPhase;
    /// <summary>A guard has them on the rope: they walk to where the server says they are by now, with their hands tied. False while they are not being moved.</summary>
    bool Led(float delta)
    {
        if (_ledTo is not { } to) return false; var here = _me.Feet; var way = new Vector2(to.X - here.X, to.Z - here.Z); float far = way.Length(); if (far < 0.02f) { _ledTo = null; return false; }
        float step = Mathf.Min(far, delta * (float)LivingWorld.Sim.Map.WalksASecond * (far > 0.6f ? 1.5f : 1)); way *= step / far; var next = new Vector3(here.X + way.X, 0, here.Z + way.Y);
        _me.Teleport(next, Mathf.LerpAngle(_me.Facing, Mathf.Atan2(-way.Y, way.X), Mathf.Min(1, delta * 8))); _ledPhase = (_ledPhase + step / (Crowd.WalkStride * 0.75f)) % 1; _me.Work(Clip.BoundWalk, _ledPhase); return true;
    }

    /// <summary>The player's own body: down, striking, reeling or behind a shield.</summary>
    void Fighting(float delta)
    {
        _folk ??= Moves.Of("human"); var arm = _visit.Stands.Arm; _me.Wounded = _visit.Stands.Limps; _me.Drunk = _visit.Stands.Drunk; _me.Health = _visit.Body.Health; _me.Pulls = _visit.Stands.Along.ByHand; _me.Carts = _visit.Stands.Along.Cart;
        bool up = arm != Arm.None && _downAt < 0 && !_held && !_speak.Visible && !_building && (_shield || _shots == null && (Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsKeyPressed(Key.Ctrl))); if (up != _guarding) { _guarding = up; _visit.Guard(up); } _me.Slow = up;
        if (_poseBow >= -1) { if (_poseBow >= 0) _me.Work(Clip.Draw, _poseBow); else _me.Rest(); return; }   // only the picture run sets it
        bool posed = true;
        if (_downAt >= 0) { double gone = _time - _downAt; _me.Work(Clip.Fall, Mathf.Min(1, (float)(gone / _folk.Length(Clip.Fall)))); _hud.Wince(Mathf.Clamp((float)(gone - 0.6) / 1.4f, 0, 1) * (Crawling ? 0.45f : 1)); }
        else if (Swinging) { var (clip, share) = SwingOf(_swung); _me.Work(clip, (float)((_time - _swungAt) / _visit.Body.Seconds) * share); }
        else if (_time < _reelAt + _folk.Length(Clip.Hit)) _me.Work(Clip.Hit, (float)((_time - _reelAt) / _folk.Length(Clip.Hit)));
        else if (up) _me.Work(Clip.Guard, (float)(_time / _folk.Length(Clip.Guard) % 1));
        else if (_held && Led(delta)) { }
        else if (_held) { var bound = _roped ? Clip.Bound : Clip.Stocks; _me.Work(bound, (float)(_time / _folk.Length(bound) % 1)); }
        else if (_visit.Stands.Shows != Palm.Nothing) _me.Work(Clip.Serve, 0.5f);
        else if (AtTheBench()) { }
        else if (_crouch || _sneak) { var here = new Vector2(_me.Feet.X, _me.Feet.Z); _creep = (_creep + here.DistanceTo(_creptAt) / 0.9f) % 1; _creptAt = here; _me.Work(_crouch ? Clip.Creep : Clip.Sneak, _creep); }
        else { posed = false; if (_posed) _me.Rest(); }
        _posed = posed; if (_visit.Stands.Doing == Busy.None || posed) _me.Held = _handsShown ? HeldAt(_visit.Stands.Hands) : ToolOf(arm);
    }

    /// <summary>For trying it without hands: goes up to somebody of the land with an axe and strikes, a guard if told to, and stays to see what comes of it.</summary>
    async System.Threading.Tasks.Task Assault(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap)
    {
        await wait(1); if (_visit.Stands.Arm == Arm.None) _visit.Do("arm"); await wait(1); ulong until = Time.GetTicksMsec() + 100_000; int blows = 0; bool Struck() => _told.Any(t => t.Contains("You have struck")); ulong ran = 0;
        bool guards = OS.GetCmdlineUserArgs().Contains("--guards"), rob = OS.GetCmdlineUserArgs().Contains("--rob"), stall = OS.GetCmdlineUserArgs().Contains("--stall");
        IEnumerable<Seen> Folks() => _visit.About.Values.Where(q => (guards ? q.Figure == LivingWorld.Net.Figure.Guard : q.Figure is not (LivingWorld.Net.Figure.Girl or LivingWorld.Net.Figure.Boy or LivingWorld.Net.Figure.Guard)) && q.Does != Does.Fall && !q.Troll && (!rob || q.Does != Does.Run && _frame!.Counters.Any(c => Map.Distance(c.At, new(q.X, q.Y)) < (stall ? 2 : 6)) == stall)).OrderBy(q => Map.Distance(new(q.X, q.Y), MyPoint));
        while (Time.GetTicksMsec() < until && !Struck())
        {
            if (Folks().Cast<Seen?>().FirstOrDefault() is not { } to) { await wait(0.3); continue; } var at = new Point(to.X, to.Y); double far = Map.Distance(at, MyPoint);
            if (far > (stall ? 3.4 : 1.7)) { var way = Round(MyPoint, at); _me.Goal = Main.V(way.Count == 0 || far < 6 ? at : way[0]); await wait(0.1); continue; }
            _me.Goal = null;
            if (rob)
            {
                // A purse demanded instead of a blow. Whoever is spoken to may not be the one walked up to.
                if (_visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Can && k.Id.StartsWith("rob:")).Cast<Knob?>().FirstOrDefault() is { } ask) { await snap("1-before"); _visit.Do(ask.Id); await wait(1); break; }
                if (_visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Can && k.Id.StartsWith("person:")).Cast<Knob?>().FirstOrDefault() is { } keeps) { await snap("0-stall"); _visit.Do(keeps.Id); }
                else if (_visit.Page != null) _visit.Do("close"); else if (_visit.Stands.Prompt.Contains(stall ? "look over the stall" : "speak to")) _visit.Do("use"); await wait(0.6); continue;
            }
            if (blows == 0) await snap("1-before"); if (!Swinging) { Strike(Math.Atan2(at.Y - MyPoint.Y, at.X - MyPoint.X)); blows++; } await wait(0.1);
        }
        await snap("2-struck"); bool down = false; _visit.Felt += b => { if (b == Blow.Down) down = true; }; int shot = 0;
        // They stay where they are and strike whoever is nearest, until somebody has had enough.
        for (ran = Time.GetTicksMsec(); Time.GetTicksMsec() < ran + 40_000 && !down; await wait(0.1))
        {
            if (!rob && Folks().Cast<Seen?>().FirstOrDefault() is { } near && Map.Distance(new(near.X, near.Y), MyPoint) < 2 && !Swinging) Strike(Math.Atan2(near.Y - MyPoint.Y, near.X - MyPoint.X));
            if (shot < 8 && Time.GetTicksMsec() > ran + 800 + (ulong)shot * 1800) await snap($"3-after-{++shot}");
        }
        await wait(0.6); await snap("4-end"); await wait(5); await snap("5-later");
        GD.Print($"chest: assault, {blows} blows, running {Folks().Count(q => q.Does == Does.Run)}, told '{string.Join(" / ", _told)}'");
    }

    /// <summary>For trying it without hands: walks up to the other player and strikes until one of them is down. The first strikes harder; the second holds up what shield they have.</summary>
    async System.Threading.Tasks.Task Bout(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap, bool first)
    {
        _visit.Do("arm"); await wait(1); GD.Print($"duel: in hand {_visit.Stands.Arm}"); await snap("a-armed"); int struck = 0, felt = 0; bool down = false; _visit.Felt += b => { if (b == Blow.Struck) felt++; if (b == Blow.Down) down = true; };
        for (int i = 0; i < 900 && !down && Friend is { } m && m.Is.Does != Does.Fall; i++)
        {
            var other = new Point(m.Shown.X, -m.Shown.Z); double far = Map.Distance(other, MyPoint);
            if (far > 1.9) { if (first && i % 10 == 0) { var way = Round(MyPoint, other); _me.Goal = far < 6 || way.Count == 0 ? m.Shown : Main.V(way[Math.Min(way.Count - 1, 3)]); } }
            else { _me.Goal = null; if (!Swinging && (first || i % 25 == 0)) { Strike(Math.Atan2(other.Y - MyPoint.Y, other.X - MyPoint.X)); if (++struck is 2 or 4) { await wait(0.35); await snap($"b-blow-{struck}"); } } }
            await wait(0.05);
        }
        await wait(0.7); await snap("c-down"); await wait(4); await snap("d-after");
        // With --finish the winner ends it: the blow in the making, the body, and what the one who died is shown.
        if (OS.GetCmdlineUserArgs().Contains("--finish"))
        {
            async System.Threading.Tasks.Task<bool> Till(Func<bool> so, double within) { for (double end = _time + within; _time < end && !so();) await wait(0.05); return so(); }
            string? Page() => _visit.Page?.Lines.SelectMany(l => l.Knobs).Where(k => k.Id.StartsWith("finish:")).Select(k => k.Id).FirstOrDefault();
            if (down) { await Till(() => Friend?.Is.Does == Does.Chop, 40); await snap("e-stood-over"); await Till(() => _visit.Page?.Title == "You have died", 20); await wait(1); await snap("f-you-have-died"); _visit.Do("close"); await wait(1); await snap("g-the-next-life"); }
            else { _me.Goal = null; for (int i = 0; i < 20 && Page() == null; i++) { _visit.Do("use"); await Till(() => Page() != null, 1); } await snap("e-over-them"); if (Page() is { } end) _visit.Do(end); await wait(1.2); await snap("f-finishing"); await Till(() => _told.Any(t => t.Contains("They are dead")), 10); _visit.Do("close"); await wait(1); await snap("g-the-body"); await wait(6); }
            GD.Print($"finish: down {down}, told '{string.Join(" / ", _told)}'"); GetTree().Quit(0); return;
        }
        if (!down) { for (int i = 0; i < 60 && !_visit.Stands.Prompt.Contains("take"); i++) { if (_visit.Things.Where(t => t.Craft == Job.None && t.Own == Own.None).OrderBy(t => Map.Distance(new(t.X, t.Y), MyPoint)).FirstOrDefault() is { Grain: > 0 } heap) _me.Goal = Main.V(new Point(heap.X, heap.Y)); await wait(0.1); } _me.Goal = null; string prompt = _visit.Stands.Prompt; _visit.Do("use"); await wait(1); await snap("e-taken"); GD.Print($"duel: prompt '{prompt}'"); }
        GD.Print($"duel: struck {struck}, felt {felt}, down {down}, told '{string.Join(" / ", _told)}', purse '{_visit.Stands.Purse}', gone {_visit.Gone ?? "no"}"); GetTree().Quit(0);
    }

    /// <summary>For looking at it without hands: going low, and standing bound, close up.</summary>
    async System.Threading.Tasks.Task Posing(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap)
    {
        // Only the pictures are drawn: it needs --fixed-fps, and must go if the game gets GPU particles.
        async System.Threading.Tasks.Task Shoot(string name) => await snap(name);
        RenderingServer.RenderLoopEnabled = false; _rig.Zoom(0.3f); _me.Face(_me.Feet + new Vector3(Mathf.Sin(_rig.Yaw), 0, Mathf.Cos(_rig.Yaw)) * 4);
        if (OS.GetCmdlineUserArgs().Contains("--paper")) { _visit.Say("/write I owe nothing"); await wait(1.2); await Shoot("8-paper-held-out"); await wait(5); await Shoot("9-paper-put-away"); return; }
        for (int worn = 1; worn <= 3; worn++) { _poseArmour = _me.Armour = worn; await wait(0.5); await Shoot($"0-armour-{worn}"); } _poseArmour = -1; _crouch = true; _me.Goal = _me.Feet + new Vector3(-12, 0, 8); await wait(5); await Shoot("1-going-low"); await wait(0.4); await Shoot("2-going-low"); _crouch = false; _sneak = true; await wait(1.5); await Shoot("2-sneaking-upright"); await wait(0.5); await Shoot("2-sneaking-upright-2"); _sneak = false;
        _me.Goal = null; _crouch = false; _held = _roped = true; await wait(1.5); await Shoot("3-bound"); _held = _roped = false; await wait(1); await Shoot("4-standing");
        _poseBow = -1; await wait(0.6); await Shoot("5-bow-at-the-side"); _poseBow = 0.55f; await wait(0.6); await Shoot("6-bow-drawn"); _poseBow = 0.62f; await wait(0.15); await Shoot("7-arrow-loosed"); _poseBow = -2;
    }
}
