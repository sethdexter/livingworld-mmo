using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>
/// The wider land as a guest of a server. Nothing is worked out here: the server says what stands, who is about and what hour it is,
/// and this draws it, walks the player's own feet and tells the server where they are. Time cannot be stopped or skipped, since
/// everybody shares it. Started with "-- --online" for this computer, or "-- --online address:port".
/// </summary>
public partial class OnlineMain : Node3D
{
    Visit _visit = null!;
    Rig _rig = null!; Houses _houses = null!; Crowd _crowd = null!; Land _land = null!; Player _me = null!;
    Label _top = null!, _said = null!, _wait = null!; LineEdit _speak = null!;
    Frame? _frame; bool _begun; double _time, _stoodAt; string? _shots; Vector2 _lean;
    readonly List<(double At, string Text)> _talk = new(); readonly List<Crowd.Extra> _extras = new();

    /// <summary>Another player between two hearings: drawn a moment late, so that they glide from where they were to where they are.</summary>
    sealed class Mate { public Vector3 Shown; public float Facing, Phase; public Gait Gait; public readonly Queue<(double At, Other Is)> Heard = new(); }
    readonly Dictionary<int, Mate> _mates = new(); int _heard = -1;
    const double Late = 0.2;

    static readonly string[] Seasons = { "Spring", "Summer", "Autumn", "Winter" };
    Point MyPoint => new(_me.Feet.X, -_me.Feet.Z);

    public static bool Wanted(string[] args) => args.Contains("--online");

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs(); string host = "127.0.0.1"; int port = Protocol.Port;
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == "--online" && !args[i + 1].StartsWith("--")) { var parts = args[i + 1].Split(':'); host = parts[0]; if (parts.Length > 1) port = int.Parse(parts[1]); }
            if (args[i] == "--online-shots") _shots = args[i + 1];
            if (args[i] == "--lean") _lean = args[i + 1] == "east" ? new(1, 0) : new(0, 1);
        }
        var layer = new CanvasLayer(); AddChild(layer);
        var root = new Control { Theme = new Theme { DefaultFont = GD.Load<FontFile>("res://fonts/Alegreya.ttf"), DefaultFontSize = 18 }, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect); layer.AddChild(root);
        Label Text(int size, Control.LayoutPreset where, int margin)
        {
            var l = new Label(); l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", new Color(0.9f, 0.85f, 0.74f)); l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.8f)); root.AddChild(l);
            l.SetAnchorsAndOffsetsPreset(where, Control.LayoutPresetMode.Minsize, margin); l.GrowHorizontal = where == Control.LayoutPreset.Center ? Control.GrowDirection.Both : Control.GrowDirection.End; return l;
        }
        _top = Text(20, Control.LayoutPreset.TopLeft, 14); _wait = Text(28, Control.LayoutPreset.Center, 0); _wait.Text = $"Looking for the land at {host}…";
        _said = Text(18, Control.LayoutPreset.BottomLeft, 60); _said.GrowVertical = Control.GrowDirection.Begin;
        _speak = new LineEdit { PlaceholderText = "Say something to those near you", MaxLength = Protocol.SayAtMost, CustomMinimumSize = new Vector2(420, 0), Visible = false }; root.AddChild(_speak);
        _speak.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, 14);
        _speak.TextSubmitted += text => { if (text.Trim() != "") _visit.Say(text); _speak.Clear(); _speak.Visible = false; _speak.ReleaseFocus(); };

        _visit = new Visit(host, port);
        _visit.Turned += f => { _frame = f; if (_begun) { _houses.Take(f); _land.Take(f); } };
        _visit.Put += at => { if (_begun) _me.Teleport(Main.V(at), _me.Facing); };
        _visit.Said += (who, text) => _talk.Add((_time, who == _visit.Me ? $"You say: {text}" : $"Somebody near you says: {text}"));
        if (_shots != null) RunShots(_shots);
    }

    void Begin()
    {
        AddChild(_rig = new Rig { Name = "Rig", MaxDist = 160, Bounds = new Vector4(-8200, 8200, -8200, 8200) });
        AddChild(_houses = new Houses { Name = "Houses", Wider = true });
        AddChild(_land = new Land { Name = "Land" }); _land.Begin(_visit.Land, _houses.Kit); _land.Blocked = p => _houses.OnPlot(p, 1.5);
        AddChild(_crowd = new Crowd { Name = "Crowd" }); AddChild(_me = new Player { Name = "Player" }); _me.Ladders = _houses.Ladders = new Ladders();
        _houses.Take(_frame!); _land.Take(_frame!); _me.Teleport(Main.V(_visit.At)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid();
        _rig.OnFoot = true; _rig.Jump(_me.Feet + new Vector3(0, 1.1f, 0), 24, 0.5f, false); _wait.Visible = false; _begun = true;
    }

    public override void _Process(double delta)
    {
        _time += delta; _visit.Step(delta);
        if (_visit.Gone is { } why) { _wait.Text = why; _wait.Visible = true; }
        if (_frame == null) return;
        if (!_begun) Begin();

        var before = _me.Feet; var wish = _speak.Visible ? Vector3.Zero : Wish(); bool run = !_speak.Visible && Input.IsKeyPressed(Key.Shift);
        if (_visit.Gone == null) _me.Step((float)delta, wish, run);
        if (Protocol.Deep(_visit.Land, _frame, MyPoint) && !Protocol.Deep(_visit.Land, _frame, new Point(before.X, -before.Z))) { _me.GlobalPosition = before; _me.Goal = null; }
        if (_time >= _stoodAt + 1 / 15.0)
        {
            float went = new Vector2(_me.Feet.X - before.X, _me.Feet.Z - before.Z).Length() / Mathf.Max((float)delta, 0.001f); _stoodAt = _time;
            _visit.Stand(MyPoint, _me.Feet.Y, _me.Facing, _me.Climbing ? Gait.Climb : went > (Player.WalkSpeed + Player.RunSpeed) / 2 ? Gait.Run : went > 0.5f ? Gait.Walk : Gait.Stand);
        }
        Mates((float)delta);

        _rig.Goal = _me.Shown + new Vector3(0, 1.1f, 0); _houses.SetPlayer(_me.Feet);
        double part = Math.Min(_visit.Part, 1); float hour = _frame.Hour + (float)part;
        _crowd.Draw(_frame, part, _time, Mathf.Clamp(_rig.Dist / 90f, 1, 4), -1, _rig.Cam.GlobalPosition, _visit.SecondsPerHour, _me.Feet, null, _extras);
        _rig.SetTime(hour); _rig.Cam.Far = _rig.Dist * 7 + 9000; _houses.SetTime(hour % 24, _rig.Day); _houses.Look(_rig.Cam, (float)delta);
        _land.Look(_rig.Goal, _rig.Dist, _frame.Season, true); _land.Graze(delta);
        Words();
    }

    Vector3 Wish()
    {
        var keys = _lean;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) keys.Y += 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) keys.Y -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) keys.X += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) keys.X -= 1;
        float yaw = _rig.Yaw; return (new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw)) * keys.X + new Vector3(-Mathf.Sin(yaw), 0, -Mathf.Cos(yaw)) * keys.Y).Normalized();
    }

    void Mates(float delta)
    {
        if (_heard != _visit.Heard)
        {
            _heard = _visit.Heard;
            foreach (int gone in _mates.Keys.Where(id => _visit.Others.All(o => o.Id != id)).ToList()) _mates.Remove(gone);
            foreach (var o in _visit.Others) { if (!_mates.TryGetValue(o.Id, out var m)) _mates[o.Id] = m = new Mate { Shown = Spot(o), Facing = o.Facing }; m.Heard.Enqueue((_time, o)); }
        }
        _extras.Clear();
        foreach (var (id, m) in _mates)
        {
            // Between the last thing heard before the moment shown and the first after it.
            double when = _time - Late; while (m.Heard.Count > 1 && m.Heard.ElementAt(1).At <= when) m.Heard.Dequeue();
            var (t0, a) = m.Heard.Peek(); var was = m.Shown;
            if (m.Heard.Count > 1 && when > t0) { var (t1, b) = m.Heard.ElementAt(1); float k = (float)((when - t0) / Math.Max(t1 - t0, 0.001)); m.Shown = Spot(a).Lerp(Spot(b), k); m.Facing = Mathf.LerpAngle(a.Facing, b.Facing, k); m.Gait = b.Gait; }
            else { m.Shown = Spot(a); m.Facing = a.Facing; m.Gait = a.Gait; }
            float went = new Vector2(m.Shown.X - was.X, m.Shown.Z - was.Z).Length();
            var clip = m.Gait switch { Gait.Walk => Clip.Walk, Gait.Run => Clip.Run, Gait.Climb => Clip.Climb, _ => Clip.Idle };
            m.Phase = (m.Phase + (clip switch { Clip.Walk => went / Crowd.WalkStride, Clip.Run => went / Crowd.RunStride, Clip.Climb => Math.Abs(m.Shown.Y - was.Y) / Player.ClimbStride, _ => delta / 4 })) % 1;
            // Numbers for players are kept clear of those of the land's own people, which decide how somebody looks.
            _extras.Add(new Crowd.Extra(1_000_000 + id, Look.Commoner, Job.None, m.Shown, m.Facing, clip, m.Phase));
        }
        static Vector3 Spot(Other o) => new(o.X, o.Up, -o.Y);
    }

    void Words()
    {
        int day = Math.Max(0, _frame!.Day);
        string top = $"Year {day / World.DaysPerYear + 1}  ·  {Seasons[Math.Clamp(_frame.Season, 0, 3)]}, day {day % 30 + 1}  ·  {_frame.Hour:00}:{(int)(Math.Min(_visit.Part, 0.999) * 60):00}\n{(_mates.Count == 0 ? "No other player near" : _mates.Count == 1 ? "One other player near" : $"{_mates.Count} other players near")}  ·  {_visit.Ping} ms\nWASD walks, Shift runs, Q and E turn, the wheel zooms, Enter speaks";
        if (_top.Text != top) _top.Text = top;
        _talk.RemoveAll(t => _time > t.At + 20); string said = string.Join("\n", _talk.TakeLast(8).Select(t => t.Text)); if (_said.Text != said) _said.Text = said;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!_begun) return;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }) _rig.Zoom(1 / 1.12f);
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }) _rig.Zoom(1.12f);
        else if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode is Key.Enter or Key.KpEnter && !_speak.Visible) { _speak.Visible = true; _speak.GrabFocus(); GetViewport().SetInputAsHandled(); }
            else if (key.Keycode == Key.Escape) { _speak.Visible = false; _speak.ReleaseFocus(); }
            else if (key.Keycode == Key.F11) DisplayServer.WindowSetMode(DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
        }
    }

    public override void _ExitTree() => _visit.Dispose();

    /// <summary>For trying it without hands: waits for another player, takes pictures while both walk, says a word, and leaves.</summary>
    async void RunShots(string dir)
    {
        System.IO.Directory.CreateDirectory(dir); var lean = _lean; _lean = Vector2.Zero;
        async Task Wait(double s) { double until = _time + s; while (_time < until) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task Snap(string name) { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(dir, name + ".jpg"), 0.9f); }
        for (int i = 0; i < 240 && (!_begun || _mates.Count == 0) && _visit.Gone == null; i++) await Wait(0.5);
        if (!_begun) { GD.PrintErr("online: never got in: " + _visit.Gone); GetTree().Quit(1); return; }
        await Wait(3); await Snap("1-met"); _visit.Say(lean.X > 0 ? "Well met. Is there work here?" : "Ask at the well."); await Wait(1); _lean = lean; var from = MyPoint; await Wait(2); await Snap("2-walking"); await Wait(2); _lean = Vector2.Zero; await Wait(2); await Snap("3-after");
        GD.Print($"online: begun {_begun}, walked {Map.Distance(from, MyPoint):0.0} m, mates {_mates.Count}, people drawn {(_begun ? _crowd.SeenIds.Count : 0)}, said {_talk.Count}, homes {_frame?.Homes.Length}, bytes in {_visit.BytesIn}, gone {_visit.Gone ?? "no"}");
        GetTree().Quit(_begun && _mates.Count > 0 && _visit.Gone == null ? 0 : 1);
    }
}
