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
/// everybody shares it. What there is to do with people comes as pages the server
/// writes. Started with "-- --online" for this computer, or "-- --online address:port"; "--as name" plays as somebody else from the same computer.
/// </summary>
public partial class OnlineMain : Node3D
{
    Visit _visit = null!;
    Rig _rig = null!; Houses _houses = null!; Crowd _crowd = null!; Land _land = null!; Player _me = null!;
    RealmHud _hud = null!; Label _said = null!, _wait = null!; LineEdit _speak = null!;
    Frame? _frame; bool _begun; double _time, _stoodAt; string? _shots; Vector2 _lean; bool _shield;
    readonly List<(double At, string Text)> _talk = new(); readonly List<Crowd.Extra> _extras = new();

    /// <summary>Another player between two hearings: drawn a moment late, so that they glide from where they were to where they are.</summary>
    sealed class Mate { public Vector3 Shown; public float Facing, Phase; public Gait Gait; public Other Is; public Train? Train; public readonly Queue<(double At, Other Is)> Heard = new(); }
    readonly Dictionary<int, Mate> _mates = new(); int _heard = -1;
    const double Late = 0.2;

    static readonly string[] Seasons = { "Spring", "Summer", "Autumn", "Winter" };
    Point MyPoint => new(_me.Feet.X, -_me.Feet.Z);

    public static bool Wanted(string[] args) => args.Contains("--online");

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs(); string host = "127.0.0.1", name = "first"; int port = Protocol.Port;
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == "--online" && !args[i + 1].StartsWith("--")) { var parts = args[i + 1].Split(':'); host = parts[0]; if (parts.Length > 1) port = int.Parse(parts[1]); }
            if (args[i] == "--as") name = args[i + 1];
            if (args[i] == "--online-shots") _shots = args[i + 1];
            if (args[i] == "--lean") _lean = args[i + 1] == "east" ? new(1, 0) : new(0, 1);
        }
        AddChild(_hud = new RealmHud { Visible = false }); _hud.BeOnline(); _hud.Command = id => _visit.Do(id == "folk:close" ? "close" : id);
        var layer = new CanvasLayer(); AddChild(layer);
        var root = new Control { Theme = new Theme { DefaultFont = GD.Load<FontFile>("res://fonts/Alegreya.ttf"), DefaultFontSize = 18 }, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect); layer.AddChild(root);
        Label Text(int size, Control.LayoutPreset where, int margin)
        {
            var l = new Label(); l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", new Color(0.9f, 0.85f, 0.74f)); l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.8f)); root.AddChild(l);
            l.SetAnchorsAndOffsetsPreset(where, Control.LayoutPresetMode.Minsize, margin); l.GrowHorizontal = where == Control.LayoutPreset.Center ? Control.GrowDirection.Both : Control.GrowDirection.End; return l;
        }
        _wait = Text(28, Control.LayoutPreset.Center, 0); _wait.Text = $"Looking for the land at {host}…";
        _said = Text(18, Control.LayoutPreset.BottomLeft, 60); _said.GrowVertical = Control.GrowDirection.Begin;
        _speak = new LineEdit { PlaceholderText = "Say something to those near you", MaxLength = Protocol.SayAtMost, CustomMinimumSize = new Vector2(420, 0), Visible = false }; root.AddChild(_speak);
        _speak.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, 14);
        _speak.TextSubmitted += text => { if (text.Trim() != "") _visit.Say(text); _speak.Clear(); _speak.Visible = false; _speak.ReleaseFocus(); };

        string at = host is "127.0.0.1" or "localhost" ? "" : Named(name, host, port) + ".server";       // nobody stands between two programs on one computer
        _visit = new Visit(host, port, Secret(name, host, port), at != "" && System.IO.File.Exists(at) ? System.IO.File.ReadAllBytes(at) : null); _keepServer = at;
        _visit.Turned += f => { _frame = f; if (_begun) { _houses.Take(f); _land.Take(f); } };
        _visit.Put += at => { if (!_begun) return; if (_downAt >= 0) { _downAt = -1; _me.Rest(); } _me.Teleport(Main.V(at), _me.Facing); };
        _visit.Said += (who, text) => _talk.Add((_time, who == _visit.Me ? $"You say: {text}" : $"Somebody near you says: {text}"));
        _visit.Paged += _hud.SetSheet; _visit.Told += text => { _hud.Flash(text); _told.Add(text); };
        _visit.Felt += Feel; _visit.Site += Answered;
        if (_shots != null) RunShots(_shots);
    }

    static string Named(string name, string host, int port) => ProjectSettings.GlobalizePath("user://online/" + string.Concat($"{name}@{host}_{port}".Select(c => char.IsLetterOrDigit(c) || c is '@' or '.' or '-' ? c : '_')));
    /// <summary>Where the key of this server is to be kept once it has let us in, so that no other can pass for it the next time.</summary>
    string _keepServer = "";
    /// <summary>What the server knows this player by. One for each server, so that none of them can pass itself off as us at another.</summary>
    static string Secret(string name, string host, int port)
    {
        string file = Named(name, host, port) + ".secret";
        if (System.IO.File.Exists(file) && System.IO.File.ReadAllText(file).Trim() is { Length: >= 16 and < 64 } had) return had;
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!); string made = Visit.NewSecret(); System.IO.File.WriteAllText(file, made); return made;
    }

    void Begin()
    {
        if (_keepServer != "" && _visit.ServerKey is { } key && !System.IO.File.Exists(_keepServer)) System.IO.File.WriteAllBytes(_keepServer, key);
        AddChild(_rig = new Rig { Name = "Rig", MaxDist = 160, Bounds = new Vector4(-8200, 8200, -8200, 8200) });
        AddChild(_houses = new Houses { Name = "Houses", Wider = true });
        AddChild(_land = new Land { Name = "Land" }); _land.Begin(_visit.Land, _houses.Kit); _land.Blocked = p => _houses.OnPlot(p, 1.5);
        AddChild(_crowd = new Crowd { Name = "Crowd" }); AddChild(_me = new Player { Name = "Player" }); _me.Ladders = _houses.Ladders = new Ladders();
        _houses.Take(_frame!); _land.Take(_frame!); _me.Teleport(Main.V(_visit.At)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid();
        BeginBuild(); _rig.OnFoot = true; _rig.Jump(_me.Feet + new Vector3(0, 1.1f, 0), 24, 0.5f, false); _wait.Visible = false; _hud.Visible = true; _begun = true;
    }

    public override void _Process(double delta)
    {
        _time += delta; _visit.Step(delta);
        if (_visit.Gone is { } why) { _wait.Text = why; _wait.Visible = true; }
        if (_frame == null) return;
        if (!_begun) Begin();

        var before = _me.Feet; var wish = _speak.Visible || Rooted ? Vector3.Zero : Wish(); bool run = !_speak.Visible && Input.IsKeyPressed(Key.Shift);
        Busying(wish); Fighting((float)delta); _me.Swifter = _visit.Stands.Swifter; _me.Seat = _visit.Stands.Along.Riding ? Saddle : 0;
        if (_visit.Gone == null) _me.Step((float)delta, wish, run);
        if (Protocol.Deep(_visit.Land, _frame, MyPoint) && !Protocol.Deep(_visit.Land, _frame, new Point(before.X, -before.Z))) { _me.GlobalPosition = before; _me.Goal = null; }
        if (_time >= _stoodAt + 1 / 15.0)
        {
            float went = new Vector2(_me.Feet.X - before.X, _me.Feet.Z - before.Z).Length() / Mathf.Max((float)delta, 0.001f); _stoodAt = _time;
            _visit.Stand(MyPoint, _me.Feet.Y, _me.Facing, _me.Climbing ? Gait.Climb : went > (Player.WalkSpeed + Player.RunSpeed) / 2 ? Gait.Run : went > 0.5f ? Gait.Walk : Gait.Stand);
        }
        Mates((float)delta); _train = Follow(_train, (float)delta, _me.Feet, before, _visit.Stands.Along, _me.Facing); LayOut();

        Building((float)delta); _rig.Goal = _me.Shown + new Vector3(0, 1.1f, 0); _houses.SetPlayer(_me.Feet);
        double part = Math.Min(_visit.Part, 1); float hour = _frame.Hour + (float)part;
        _crowd.Draw(_frame, part, _time, Mathf.Clamp(_rig.Dist / 90f, 1, 4), -1, _rig.Cam.GlobalPosition, _visit.SecondsPerHour, _me.Feet, _loose, _extras);
        _rig.SetTime(hour); _rig.Cam.Far = _rig.Dist * 7 + 9000; _houses.SetTime(hour % 24, _rig.Day); _houses.Look(_rig.Cam, (float)delta);
        _land.Look(_rig.Goal, _rig.Dist, _frame.Season, true); _land.Graze(delta);
        Words();
    }

    readonly List<string> _told = new(); double _busySince = -1;
    /// <summary>Shows them at what the server says they are busy with. A step away ends it, here at once and there a moment later.</summary>
    void Busying(Vector3 wish)
    {
        var doing = _visit.Stands.Doing;
        if (doing == Busy.None) { if (_busySince != -1) { _busySince = -1; _me.Rest(); _me.Held = Tool.None; } return; }
        if (_busySince == -1) { _busySince = _time; _me.Goal = null; _me.Held = doing switch { Busy.Fell or Busy.Clear => Tool.Axe, Busy.Fish or Busy.Hunt => Tool.Spear, _ => Tool.None }; }
        if (wish != Vector3.Zero || _me.Goal != null) { _busySince = -2; _me.Rest(); _me.Held = Tool.None; }
        if (_busySince >= 0 && At(doing, _time - _busySince) is var (clip, phase) && clip != Clip.Idle) _me.Work(clip, phase); else if (_busySince >= 0) _me.Rest();
    }
    /// <summary>How somebody looks so far into a piece of work: mostly still over the water, with a quick stab now and then.</summary>
    static (Clip Clip, float Phase) At(Busy doing, double gone) => doing switch
    {
        Busy.Fell => (Clip.Chop, (float)(gone / Labour.StrokeSeconds % 1)), Busy.Clear => (Clip.Chop, (float)(gone / 1.5 % 1)), Busy.Gather or Busy.Till => (Clip.Fork, (float)(gone / 1.6 % 1)), Busy.Mind or Busy.Craft => (Clip.Knead, (float)(gone / 1.5 % 1)),
        _ => gone % 3.2 > 2.4 ? (Clip.Thrust, (float)((gone % 3.2 - 2.4) / 0.8)) : (Clip.Idle, (float)(gone / 4 % 1)),
    };

    void PointTheWay()
    {
        var s = _visit.Stands; _hud.SetPrompt(s.Prompt == "" ? null : s.Prompt); _hud.SetPurse(s.Purse == "" ? null : s.Purse); if (s.Way == "") { _hud.SetWay(null); return; }
        var to = Main.V(s.To) - _me.Feet; to.Y = 0; float yaw = _rig.Yaw, far = to.Length(), right = to.X * Mathf.Cos(yaw) - to.Z * Mathf.Sin(yaw), ahead = -to.X * Mathf.Sin(yaw) - to.Z * Mathf.Cos(yaw);
        _hud.SetWay($"{(far < 1000 ? $"{far:0} m" : $"{far / 1000:0.0} km")}  ·  {s.Way}", Mathf.Atan2(right, ahead));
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

    const float Saddle = 0.82f; Train? _train; Thing[]? _laid; readonly Dictionary<int, KitBatch> _gear = new(); readonly List<Train> _heaps = new();
    /// <summary>The beasts, the horse and the cart that go along with somebody. Nothing is made for those who have none.</summary>
    Train? Follow(Train? train, float delta, Vector3 feet, Vector3 was, Along a, float facing)
    {
        if (train == null) { if (a == default) return null; AddChild(train = new Train()); }
        train.Go(delta, feet, feet - was, a.Led, a.Cart, a.Horse && !a.ByHorse, a.ByHorse, a.Riding, facing); return train;
    }
    /// <summary>The players' workshops, as far as they are built, and their heaps.</summary>
    void LayOut()
    {
        if (_laid == _visit.Things) return; _laid = _visit.Things; foreach (var batch in _gear.Values) batch.Clear(); int heaps = 0;
        foreach (var t in _laid)
        {
            var at = new Vector3(t.X, 0, -t.Y);
            if (t.Craft == Job.None) { if (heaps == _heaps.Count) { var heap = new Train(); AddChild(heap); _heaps.Add(heap); } _heaps[heaps++].Heap((at, t.Grain, t.Logs)); continue; }
            int piece = Callings.Of(t.Craft) is { } c ? _houses.Kit.Pieces.FindIndex(p => p.Name == c.Bench) : -1; if (piece < 0) continue;
            if (!_gear.TryGetValue(piece, out var batch)) _gear[piece] = batch = new KitBatch(this, _houses.Kit.Pieces[piece].Mesh); batch.Put(new Transform3D(Basis.Identity, at), 0.5f, 1, t.Built >= 1 ? Kit.AllBuilt : t.Built, 1);
        }
        while (heaps < _heaps.Count) _heaps[heaps++].Heap(null); foreach (var batch in _gear.Values) batch.Upload();
    }

    void Mates(float delta)
    {
        if (_heard != _visit.Heard)
        {
            _heard = _visit.Heard;
            foreach (int gone in _mates.Keys.Where(id => _visit.Others.All(o => o.Id != id)).ToList()) { _mates[gone].Train?.QueueFree(); _mates.Remove(gone); }
            foreach (var o in _visit.Others) { if (!_mates.TryGetValue(o.Id, out var m)) _mates[o.Id] = m = new Mate { Shown = Spot(o), Facing = o.Facing }; m.Is = o; m.Heard.Enqueue((_time, o)); }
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
            if (m.Is.Doing != Busy.None) (clip, m.Phase) = At(m.Is.Doing, _time); else if (m.Is.Along.Riding && clip is Clip.Walk or Clip.Run) clip = Clip.Idle;
            m.Train = Follow(m.Train, delta, m.Shown, was, m.Is.Along, m.Facing);
            // Numbers for players are kept clear of those of the land's own people, which decide how somebody looks.
            var arms = m.Is.Doing is Busy.Fell or Busy.Clear ? Arm.Axe : m.Is.Doing is Busy.Fish or Busy.Hunt ? Arm.Spear : m.Is.Arm;
            if (Blows(m.Is.Act, m.Is.Arm, m.Is.Through + (_time - m.Heard.Last().At) / (m.Is.Act == Act.Strike ? Math.Max(0.1, Combat.Of(m.Is.Arm).Seconds) : 1), false) is { } blow) (clip, m.Phase) = blow;
            _extras.Add(new Crowd.Extra(1_000_000 + id, Look.Commoner, Job.None, m.Shown + new Vector3(0, m.Is.Along.Riding ? Saddle : 0, 0), m.Facing, clip, m.Phase, Arms: arms));
        }
        Roused(delta);
        static Vector3 Spot(Other o) => new(o.X, o.Up, -o.Y);
    }

    void Words()
    {
        int day = Math.Max(0, _frame!.Day);
        PointTheWay();
        string top = $"[font_size=26]Year {day / World.DaysPerYear + 1}  ·  {Seasons[Math.Clamp(_frame.Season, 0, 3)]}, day {day % 30 + 1}  ·  {_frame.Hour:00}:{(int)(Math.Min(_visit.Part, 0.999) * 60):00}[/font_size]\n{(_mates.Count == 0 ? "No other player near" : _mates.Count == 1 ? "One other player near" : $"{_mates.Count} other players near")}  ·  {_visit.Ping} ms";
        _hud.SetStatus(top);
        _talk.RemoveAll(t => _time > t.At + 20); string said = string.Join("\n", _talk.TakeLast(8).Select(t => t.Text)); if (_said.Text != said) _said.Text = said;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!_begun || !_speak.Visible && BuildInput(e)) return;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click && _visit.Stands.Arm != Arm.None) StrikeAt(click.Position);
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }) _rig.Zoom(1 / 1.12f);
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }) _rig.Zoom(1.12f);
        else if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode is Key.Enter or Key.KpEnter && !_speak.Visible) { _speak.Visible = true; _speak.GrabFocus(); GetViewport().SetInputAsHandled(); }
            else if (key.Keycode == Key.Escape) { if (_speak.Visible) { _speak.Visible = false; _speak.ReleaseFocus(); } else _visit.Do("close"); }
            else if (key.Keycode == Key.F) _visit.Do("use"); else if (key.Keycode == Key.J) _visit.Do("mine"); else if (key.Keycode == Key.H) _visit.Do("hunt"); else if (key.Keycode == Key.C) _visit.Do("gather"); else if (key.Keycode == Key.L) _visit.Do("land"); else if (key.Keycode == Key.K) _visit.Do("shop"); else if (key.Keycode == Key.X) _visit.Do("horse"); else if (key.Keycode == Key.G) _visit.Do("arm"); else if (key.Keycode == Key.V) Strike(_me.Facing);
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
        await Wait(1); if (OS.GetCmdlineUserArgs().Contains("--trolls")) { await Errand(Wait, Snap); GetTree().Quit(0); return; } await Wait(2); await Snap("1-met"); if (OS.GetCmdlineUserArgs().Contains("--duel")) { await Bout(Wait, Snap, lean.X > 0); return; } if (OS.GetCmdlineUserArgs().Contains("--raise")) { await Raise(Wait, Snap, lean.X > 0); return; } _visit.Say(lean.X > 0 ? "Well met. Is there work here?" : "Ask at the well."); await Wait(1); _lean = lean; var from = MyPoint; await Wait(2); await Snap("2-walking"); await Wait(2); _lean = Vector2.Zero; await Wait(2); await Snap("3-after");
        await Errand(Wait, Snap);
        GD.Print($"online: begun {_begun}, walked {Map.Distance(from, MyPoint):0.0} m, mates {_mates.Count}, people drawn {(_begun ? _crowd.SeenIds.Count : 0)}, said {_talk.Count}, homes {_frame?.Homes.Length}, bytes in {_visit.BytesIn}, gone {_visit.Gone ?? "no"}");
        GetTree().Quit(_begun && _mates.Count > 0 && _visit.Gone == null ? 0 : 1);
    }

    /// <summary>A way round the houses, a metre at a time, to within five metres of somewhere near. Only for trying things out: players find their own.</summary>
    List<Point> Round(Point from, Point to)
    {
        (int X, int Y) Cell(Point p) => ((int)Math.Round(p.X), (int)Math.Round(p.Y)); var start = Cell(from); var came = new Dictionary<(int X, int Y), (int X, int Y)> { [start] = start }; var next = new Queue<(int X, int Y)>(); next.Enqueue(start);
        while (next.TryDequeue(out var c) && came.Count < 20_000)
        {
            if (Map.Distance(new(c.X, c.Y), to) < 5) { var way = new List<Point>(); for (; c != start; c = came[c]) way.Insert(0, new(c.X, c.Y)); return way; }
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { var n = (c.X + dx, c.Y + dy); if (!came.ContainsKey(n) && Free(c, n) && !Protocol.Deep(_visit.Land, _frame!, new(n.Item1, n.Item2))) { came[n] = c; next.Enqueue(n); } }
        }
        return new();
        // Room for somebody's shoulders between one step and the next.
        bool Free((int X, int Y) a, (int X, int Y) b)
        {
            float x = (b.Y - a.Y) * 0.45f, z = (b.X - a.X) * 0.45f; var space = GetWorld3D().DirectSpaceState;
            foreach (float side in new[] { -1f, 0, 1 }) { var q = PhysicsRayQueryParameters3D.Create(new(a.X + x * side, 1.2f, -a.Y + z * side), new(b.X + (b.X - a.X) * 0.4f + x * side, 1.2f, -b.Y - (b.Y - a.Y) * 0.4f + z * side)); q.CollisionMask = Kit.WallLayer; if (space.IntersectRay(q).Count > 0) return false; }
            return true;
        }
    }

    /// <summary>Asks at the well about trolls near by, and says to those who mean to drive them off that this one comes too.</summary>
    async Task Trolls(Func<double, Task> wait, Func<string, Task> snap)
    {
        bool Offered(string start, out string id) { id = _visit.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Can && k.Id.StartsWith(start)).Id ?? ""; return id != ""; }
        _visit.Do("close"); await wait(0.3); _visit.Do("use"); await wait(0.7); if (!Offered("muster", out var trolls)) return; _visit.Do(trolls); await wait(0.7);
        if (Offered("callout:", out var call)) { _visit.Do(call); await wait(0.7); } if (Offered("goalong:", out var along)) { _visit.Do(along); await wait(6); } await snap("5b-trolls");
    }

    /// <summary>Goes to the nearest well, asks for work there, and takes the best paid job on the page. Two who do it at once are after the same one.</summary>
    async Task Errand(Func<double, Task> wait, Func<string, Task> snap)
    {
        var well = _frame!.Works.Where(w => w.Plan == "well").OrderBy(w => Map.Distance(w.Place.At, MyPoint)).FirstOrDefault().Place.At; double from = Map.Distance(well, MyPoint); 
        var way = Round(MyPoint, well); int lost = 0; foreach (var p in way) { if (lost > 3) break; _me.Goal = Main.V(p); for (int i = 0; i < 30 && Map.Distance(p, MyPoint) > 0.5 && _me.Goal != null; i++) await wait(0.1); if (Map.Distance(p, MyPoint) > 1) lost++; }
        _me.Goal = null; await wait(0.5); string prompt = _visit.Stands.Prompt; _visit.Do("use"); await wait(0.7);
        if (_visit.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == "jobs")) == true) { _visit.Do("jobs"); await wait(0.7); }
        await snap("4-page"); var job = _visit.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Can && k.Id.StartsWith("take:")); if (job is { Id: not null } j) { _visit.Do(j.Id); await wait(1); }
        await snap("5-taken"); GD.Print($"online: well {from:0} m off, now {Map.Distance(well, MyPoint):0}, prompt '{prompt}', page '{_visit.Page?.Title}', pressed '{job?.Id}', told '{string.Join(" / ", _told)}', way '{_visit.Stands.Way}', purse '{_visit.Stands.Purse}'");
        await Trolls(wait, snap); if (OS.GetCmdlineUserArgs().Contains("--trolls")) return;
        _visit.Do("mine"); await wait(0.7); await snap("6-you"); _visit.Do("land"); await wait(0.7); await snap("7-land"); _visit.Do("shop"); await wait(0.7);
        // Farther and farther from the well, until there is room to begin a workshop.
        for (int i = 0; i < 8 && _visit.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id.StartsWith("beginshop:"))) != true; i++) { double a = i * 2.4 + _visit.Me, r = 14 + i * 3; foreach (var p in Round(MyPoint, new(well.X + r * Math.Cos(a), well.Y + r * Math.Sin(a)))) { _me.Goal = Main.V(p); for (int k = 0; k < 20 && Map.Distance(p, MyPoint) > 0.6 && _me.Goal != null; k++) await wait(0.05); } await wait(1.1); }
        if (_visit.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Can && k.Id.StartsWith("beginshop:")) is { Id: not null } begin) _visit.Do(begin.Id); await wait(1.5); await snap("8-workshop"); _visit.Do("close"); _visit.Do("use"); await wait(1.5); await snap("9-at-it");
        GD.Print($"online: things in sight {_visit.Things.Length}, busy {_visit.Stands.Doing}, prompt '{_visit.Stands.Prompt}', told '{string.Join(" / ", _told)}'");
    }
}
