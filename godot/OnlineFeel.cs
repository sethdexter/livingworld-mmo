using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// What a fight feels like as a guest of a server: breath, springing out of the way, and what is seen and heard of a blow. The server says how
// much breath there is and whether a blow was slipped. The spring itself is shown at once, since waiting for word of it would be too late.
public partial class OnlineMain
{
    Sounds _sounds = null!; double _springAt = -9, _springs, _heldAt = -9, _heldTo, _openedAt = -9; float _breath = 1, _shake, _strode; bool _winded; Vector3 _walkedFrom, _momentum; readonly HashSet<int> _lifting = new(); Label? _combatBar;
    StaticBody3D? _solid; Frame? _solidFor; Point _solidAt;
    void StandInTheWay()
    {
        var me = MyPoint; if (_solidFor == _frame && Map.Distance(me, _solidAt) < 120) return; _solidFor = _frame; _solidAt = me;
        _solid?.QueueFree(); AddChild(_solid = InTheWay(_frame!, me));
    }
    bool Springing => _time < _springAt + Combat.SpringSeconds;

    void BeginFeel()
    {
        AddChild(_sounds = new Sounds { Name = "Sounds" }); BeginFelling(); _hud.AddFeel(Picks); _visit.Aimed += () => _aimed = true; _aimed = true; _walkedFrom = _me.Feet;
        _visit.BodyTold += () => { _breath = _visit.Body.Breath; _openedAt = _time; };
        _combatBar = new Label { Visible = false, HorizontalAlignment = HorizontalAlignment.Center, AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 1f, AnchorBottom = 1f, OffsetLeft = -240, OffsetRight = 240, OffsetTop = -44, OffsetBottom = -16 };
        _hud.AddChild(_combatBar);
    }

    /// <summary>Springs the way the keys point, or else away from the nearest troll, or backwards.</summary>
    void Dodge()
    {
        double part = (_time - _swungAt) / _visit.Body.Seconds; if (_downAt >= 0 || _held || Springing || _visit.Stands.Along.Riding || _time < _reelAt + Combat.Winded || Swinging && part is > 0.5 and < 0.8) return;
        if (_breath < Combat.SpringBreath || _visit.Stands.Limps && _breath < 0.6f) { OutOfBreath(); return; }
        var wish = Wish(); double toward = _me.Facing + Math.PI;
        if (wish != Vector3.Zero) toward = Math.Atan2(-wish.Z, wish.X);
        else if (_visit.About.Values.Where(s => (s.Troll || s.Beast) && s.Does != Does.Fall && Map.Distance(new(s.X, s.Y), MyPoint) < 8).OrderBy(s => Map.Distance(new(s.X, s.Y), MyPoint)).Cast<Seen?>().FirstOrDefault() is { } foe) toward = Math.Atan2(MyPoint.Y - foe.Y, MyPoint.X - foe.X);
        Spring(toward);
    }
    void Spring(double toward) { _springs = toward; _springAt = _time; _swungAt = _heldAt = -9; _breath -= (float)Combat.SpringBreath; _me.Goal = null; _visit.Spring((float)toward); _sounds.Play(Noise.Spring, 0.8f); }
    bool _spent;
    /// <summary>Whether they have run until they can run no more. They walk then, until they have a quarter of their breath again: the server holds them to the same.</summary>
    bool Spent() { if (_me.Seat > 0) return false; if (_breath < 0.02f && !_spent) { _spent = true; OutOfBreath(); } else if (_breath >= (float)Wind.Again) _spent = false; return _spent; }
    void OutOfBreath() { _hud.Spent(); if (!_winded) { _winded = true; _sounds.Play(Noise.Winded, 0.9f); } }

    /// <summary>What has come of a blow, for eye and ear.</summary>
    void Sounded(Blow what)
    {
        switch (what)
        {
            case Blow.Lands: _sounds.Play(Noise.Hit); Shake(0.11f); break;
            case Blow.LandsHard: _sounds.Play(Noise.HeavyHit); Shake(0.24f); if (Opening > 0) _hud.Word("Into the opening"); break;
            case Blow.Slipped: _sounds.Play(Noise.Swish, 1, pitch: 0.55f); Shake(0.06f); _hud.Word("Past you. Strike now"); break;
            case Blow.Struck: _sounds.Play(Noise.Hurt); Shake(0.4f); break;
            case Blow.Caught: _sounds.Play(Noise.Guard); Shake(0.16f); break;
            case Blow.Down: _sounds.Play(Noise.Hurt, 1, pitch: 0.75f); _sounds.Play(Noise.HeavyHit); Shake(0.5f); break;
            case Blow.Bell: _sounds.Play(Noise.Bell, 0.8f); break;
            case Blow.Howls: _sounds.Play(Noise.Howl, 0.35f); break;
            case Blow.Hunted: _sounds.Play(Noise.Howl, 0.9f, 0, 1.1f); _foughtAt = _time + 6; break;
            case Blow.TreeDown: TreeDown(); break;
            case Blow.NoTree: if (_tree is { } none) { _land.Spent(none.Cell); LeaveTree(); } break;
            case Blow.Better: _sounds.Play(Noise.Better, 0.9f); break;
        }
    }
    void Shake(float by) => _shake = Mathf.Min(0.6f, Mathf.Max(_shake, by));
    float Opening => Mathf.Max(0, _visit.Body.Opening - (float)(_time - _openedAt));

    /// <summary>Every frame, before the player's own body moves. While they spring it goes that way and no other.</summary>
    void Feeling(float delta, ref Vector3 wish, ref bool run)
    {
        if (_time - _heldAt < 0.35 && !Rooted && !Springing) Strike(_heldTo);
        if (Springing) { wish = new Vector3((float)Math.Cos(_springs), 0, -(float)Math.Sin(_springs)); run = true; _me.Swifter = (float)(Combat.SpringPace / Player.RunSpeed) - 1; _me.Slow = false; _momentum = wish; }
        else if (!Rooted && _me.Seat <= 0)
        {
            bool armed = _visit.Stands.Arm != Arm.None;
            // Weighty inertia with a weapon drawn; snappy otherwise.
            if (armed) { _momentum = _momentum.Lerp(wish, 1f - Mathf.Exp(-5.5f * delta)); wish = _momentum; }
            else _momentum = wish;
            // All living things push off each other; tighter/firmer with a weapon drawn.
            var push = Vector3.Zero;
            var me = _me.Feet;
            float humanMin = armed ? 0.95f : 0.7f, bigMin = armed ? 1.4f : 1.1f, cap = armed ? 1.1f : 0.85f;
            foreach (var s in _visit.About.Values)
            {
                if (s.Does is Does.Fall or Does.Sleep) continue;
                float dx = me.X - s.X, dz = me.Z - (-s.Y);
                float min = s.Troll || s.Beast ? bigMin : humanMin;
                float d2 = dx * dx + dz * dz;
                if (d2 < min * min && d2 > 0.0001f)
                {
                    float d = Mathf.Sqrt(d2);
                    float nx = dx / d, nz = dz / d;
                    push += new Vector3(nx, 0, nz) * ((min - d) / min);
                    // Hard body-block: strip the inward component so fighters slide around, never through, each other.
                    float into = wish.X * nx + wish.Z * nz;
                    if (into < 0) wish -= new Vector3(nx, 0, nz) * into;
                }
            }
            if (push != Vector3.Zero) wish += push.LimitLength(cap);
        }
        else _momentum = wish;
        if (_breath > 0.45f) _winded = false;
        // A troll gives itself away as it lifts its club.
        foreach (var s in _visit.About.Values) if (s.Troll || s.Beast) { if (s.Does == Does.Strike) { if (_lifting.Add(s.Id)) _sounds.Play(s.Figure == LivingWorld.Net.Figure.Wolf ? Noise.Snarl : s.Beast ? Noise.Grunt : Noise.Growl, 0.9f, (float)Map.Distance(new(s.X, s.Y), MyPoint)); } else _lifting.Remove(s.Id); }
        _lifting.RemoveWhere(id => !_visit.About.ContainsKey(id));
        float went = _walkedFrom.DistanceTo(_me.Feet); _walkedFrom = _me.Feet; if (went < 3 && _me.Seat <= 0) _strode += went; if (_strode > 1.05f) { _strode = 0; _sounds.Play(Noise.Step, _sneak ? 0.15f : 0.55f); }
        _shake = _shake < 0.002f ? 0 : _shake * Mathf.Exp(-9 * delta); _rig.Cam.HOffset = _shake * Mathf.Sin((float)_time * 71) * _rig.Dist / 24; _rig.Cam.VOffset = _shake * Mathf.Sin((float)_time * 89 + 1) * _rig.Dist / 24;
        _hud.Body(_visit.Body.Health, _visit.Stands.Limps, _breath, _visit.Stands.Arm != Arm.None || _breath < 0.99f, Opening / (float)Combat.OpeningSeconds);
        if (_combatBar != null)
        {
            bool armed = _visit.Stands.Arm != Arm.None && _downAt < 0 && !_held && !_speak.Visible;
            _combatBar.Visible = armed;
            if (armed)
            {
                string step = _time < _comboUntil ? $" ({_combo + 1}/3)" : "";
                string breath = _breath < _visit.Body.Costs * 0.5f ? " [winded]" : "";
                _combatBar.Text = $"[LMB] Strike{step}   ·   [RMB] Guard{(_guarding ? " *" : "")}   ·   [Space] Dodge{breath}";
            }
        }
    }

    /// <summary>For trying it without hands: stands by somebody who strikes at them, springs as the axe comes down, strikes back into the opening, and goes on until out of breath.</summary>
    async System.Threading.Tasks.Task Breathless(Func<double, System.Threading.Tasks.Task> wait, Func<string, System.Threading.Tasks.Task> snap)
    {
        // Drawn in software a frame takes longer than an opening lasts, so only what is looked at is drawn.
        var takes = snap; snap = async name => { RenderingServer.RenderLoopEnabled = true; await takes(name); RenderingServer.RenderLoopEnabled = false; }; RenderingServer.RenderLoopEnabled = false;
        var felt = new List<Blow>(); _visit.Felt += felt.Add; _visit.Do("arm"); await wait(1); _rig.Zoom(0.45f); await wait(1); await snap("1-armed"); int springs = 0, puts = 0, blows = 0; bool shot = false; _visit.Put += _ => puts++; Seen? Foe() => _visit.About.Values.OrderBy(s => Map.Distance(new(s.X, s.Y), MyPoint)).Cast<Seen?>().FirstOrDefault();
        ulong until = Time.GetTicksMsec() + 70_000; double seen = -1;
        while (Time.GetTicksMsec() < until && blows < 3)
        {
            if (Foe() is not { } foe) { await wait(0.2); continue; } var at = new Point(foe.X, foe.Y); double far = Map.Distance(at, MyPoint), toward = Math.Atan2(at.Y - MyPoint.Y, at.X - MyPoint.X);
            if (Opening > 0 && !Springing) { if (!shot) { shot = true; await snap("3-opening"); } if (far > 1.7) _me.Goal = Main.V(at); else { _me.Goal = null; if (!Swinging) { Strike(toward); blows++; await wait(0.4); await snap($"4-into-it-{blows}"); } } }
            else if (foe.Does == Does.Strike && far < 2.4) { if (seen < 0) seen = _time; if (foe.Through > 0.2 && !Springing) { Spring(toward + Math.PI / 2); springs++; if (springs == 1) { await wait(0.12); await snap("2-springs"); } } }
            else { seen = -1; if (far > 1.7 && !Springing) _me.Goal = Main.V(at); else _me.Goal = null; }
            await wait(0.02);
        }
        _me.Goal = null; for (int i = 0; i < 4; i++) { Dodge(); await wait(0.45); } await snap("5-out-of-breath"); GD.Print($"breath: {Engine.GetFramesPerSecond()} frames a second, {springs} springs, {blows} blows into openings, put back {puts}, felt {string.Join(" ", felt.GroupBy(b => b).Select(g => $"{g.Key} {g.Count()}"))}, health {_visit.Body.Health}");
    }

    /// <summary>The stalls and wells about somebody, as something to run into.</summary>
    static StaticBody3D InTheWay(Frame frame, Point me)
    {
        var solid = new StaticBody3D { CollisionLayer = Kit.WallLayer, CollisionMask = 0 };
        void Put(Point at, double facing, Vector3 size)
        {
            // Not on top of the player: if one goes up round them they can step out of it.
            if (Map.Distance(at, me) is < 1.9 or > 300) return;
            solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Transform = new Transform3D(new Basis(Vector3.Up, (float)facing + Mathf.Pi / 2), Main.V(at, size.Y / 2)) });
        }
        foreach (var c in frame.Counters) Put(c.At, c.Facing, new Vector3(2.3f, 2.2f, 1.6f));
        foreach (var w in frame.Works) if (w.Plan == "well" && w.Standing > 0) Put(w.Place.At, w.Place.Facing, new Vector3(1.7f, 2, 1.7f)); else if (w.Plan == "notice_board" && w.Standing > 0) Put(w.Place.At, w.Place.Facing, new Vector3(1.8f, 2.2f, 0.4f));
        // A palisade stops whoever is on foot once its stakes stand breast high, and so do the posts of its gates; the gateway between them is open.
        // It is laid in short lengths, so that the one length somebody is standing in when it goes up can be left out and they can step clear;
        // leaning on it from outside leaves nothing out.
        foreach (var run in frame.Wall)
        {
            if (run.Raised < 0.35f) continue; double length = Map.Distance(run.A, run.B); if (length < 0.05 || FromRun(me, run.A, run.B) > 300) continue;
            int parts = Math.Max(1, (int)Math.Ceiling(length / 2.4)); float way = (float)Math.Atan2(run.B.Y - run.A.Y, run.B.X - run.A.X), high = 3.2f * run.Raised;
            for (int k = 0; k < parts; k++)
            {
                var mid = Map.Between(run.A, run.B, (k + 0.5) / parts); if (FromRun(me, Map.Between(run.A, run.B, (double)k / parts), Map.Between(run.A, run.B, (k + 1.0) / parts)) < 0.66) continue;
                solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3((float)(length / parts) + 0.05f, high, 0.62f) }, Transform = new Transform3D(new Basis(Vector3.Up, way), Main.V(mid, high / 2)) });
            }
        }
        foreach (var gate in frame.Gates)
            foreach (float side in new[] { -2.75f, 2.75f })
            {
                var post = new Point(gate.At.X - side * Math.Sin(gate.Facing), gate.At.Y + side * Math.Cos(gate.Facing)); if (Map.Distance(post, me) is < 0.75 or > 300) continue;
                solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.6f, 4.6f, 0.6f) }, Transform = new Transform3D(new Basis(Vector3.Up, (float)gate.Facing), Main.V(post, 2.3f)) });
            }
        return solid;

        static double FromRun(Point p, Point a, Point b) { double dx = b.X - a.X, dy = b.Y - a.Y, t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / Math.Max(1e-9, dx * dx + dy * dy), 0, 1); return Map.Distance(p, new Point(a.X + t * dx, a.Y + t * dy)); }
    }
}
