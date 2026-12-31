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
    (string Host, int Port) _sought; RealmHud _hud = null!; Label _said = null!, _wait = null!; ColorRect _dark = null!; LineEdit _speak = null!, _note = null!; bool _guide;
    Frame? _frame; double _goneAt = -1; bool _begun; double _time, _stoodAt; string? _shots; Vector2 _lean; bool _shield;
    readonly List<(double At, string Text)> _talk = new(); readonly List<Crowd.Extra> _extras = new();

    static readonly string[] Seasons = { "Spring", "Summer", "Autumn", "Winter" };
    Point MyPoint => new(_me.Feet.X, -_me.Feet.Z);

    public static bool Wanted(string[] args) => args.Contains("--online");

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs(); string host = "127.0.0.1", name = "first", password = ""; int port = Protocol.Port;
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == "--online" && !args[i + 1].StartsWith("--")) { if (!Address.Read(args[i + 1], out host, out port)) { GD.PrintErr($"{args[i + 1]} is not an address."); host = "127.0.0.1"; port = Protocol.Port; } }
            if (args[i] == "--password") password = args[i + 1];
            if (args[i] == "--as") name = args[i + 1];
            if (args[i] == "--online-shots") _shots = args[i + 1];
            if (args[i] == "--lean") _lean = args[i + 1] == "east" ? new(1, 0) : new(0, 1);
        }
        if (To is { } to) (host, port, password) = to;
        AddChild(_hud = new RealmHud { Visible = false }); _hud.Command = id => { if (_guide && id == "folk:close") Guide(false); else if (id == "layfield") LayingOut(true); else { if (id.StartsWith("seek:")) Sought(); _visit.Do(id == "folk:close" ? "close" : id); } };
        var layer = new CanvasLayer(); AddChild(layer);
        var look = RealmHud.NewLook(); look.DefaultFontSize = 18; var root = new Control { Theme = look, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect); layer.AddChild(root);
        // It lies under every page, so that how they sleep can be read with their eyes shut.
        var under = new CanvasLayer { Layer = 0 }; AddChild(under); under.AddChild(_dark = new ColorRect { Color = new Color(0.035f, 0.032f, 0.028f), MouseFilter = Control.MouseFilterEnum.Ignore }); _dark.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Label Text(int size, Control.LayoutPreset where, int margin)
        {
            var l = new Label(); l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", new Color(0.9f, 0.85f, 0.74f)); l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.8f)); root.AddChild(l);
            l.SetAnchorsAndOffsetsPreset(where, Control.LayoutPresetMode.Minsize, margin); l.GrowHorizontal = where == Control.LayoutPreset.Center ? Control.GrowDirection.Both : Control.GrowDirection.End; return l;
        }
        _wait = Text(28, Control.LayoutPreset.Center, 0); _sought = (host, port); _wait.Text = $"Looking for the land at {host}…"; _wait.AutowrapMode = TextServer.AutowrapMode.WordSmart; _wait.HorizontalAlignment = HorizontalAlignment.Center;
        _wait.CustomMinimumSize = new Vector2(820, 0); _wait.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center); _wait.GrowVertical = Control.GrowDirection.Both;
        _said = Text(18, Control.LayoutPreset.BottomLeft, 60); _said.GrowVertical = Control.GrowDirection.Begin;
        _speak = new LineEdit { PlaceholderText = "Say it.  /w whispers,  /y yells", MaxLength = Protocol.SayAtMost, CustomMinimumSize = new Vector2(420, 0), Visible = false }; root.AddChild(_speak);
        _speak.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, 14);
        _speak.TextSubmitted += text => { if (text.Trim() != "") _visit.Say(text); _speak.Clear(); _speak.Visible = false; _speak.ReleaseFocus(); };

        _note = new LineEdit { PlaceholderText = "A note on the game for whoever opened this land: what broke, or what made no sense. Enter sends it", MaxLength = Protocol.NoteAtMost, CustomMinimumSize = new Vector2(900, 0), Visible = false }; root.AddChild(_note);
        _note.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.Minsize); _note.GrowHorizontal = Control.GrowDirection.Both; _note.Position -= new Vector2(0, 150); _note.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = new Color(0.05f, 0.045f, 0.04f, 0.96f), ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 8, ContentMarginBottom = 8 });
        _note.TextSubmitted += text => { if (text.Trim() != "") _visit.Note(text); _note.Clear(); _note.Visible = false; _note.ReleaseFocus(); };

        if (_shots == null) AddAway(root);

        _lands = new(Kept, name, host, port); _visit = new Visit(host, port, password: password, who: key => _lands.For(key, Anyway));
        _visit.Turned += f => { bool again = _frame is { } was && was.Day == f.Day && was.Hour == f.Hour, tilled = again && !ReferenceEquals(_frame!.Commons, f.Commons); _frame = f; if (_begun) { _houses.Take(f); if (!again) _land.Take(f); else if (tilled) _land.Fields(f); } };
        _visit.Put += at => { if (!_begun) return; if (_downAt >= 0) { _downAt = -1; _me.Rest(); } if (_held && _roped && _me.Feet.DistanceTo(Main.V(at, _me.Feet.Y)) < 4) { _ledTo = Main.V(at); return; } _ledTo = null; _me.Teleport(Main.V(at), _me.Facing); };
        _visit.Said += (who, text) => { if (who > 0) _spoke = who; _talk.Add((_time, text)); };
        _visit.Spoke += Bubble;
        _visit.Paged += page => { if (page == null && _guide) return; if (page != null && _opened && _visit.Bag?.Open != null) { _hud.SetOpen(page); return; } _guide = false; if (page != null) OpenBag(false); if (page != null && _longOpen) { _longOpen = false; _hud.Aims(null, ""); } _hud.SetSheet(page); }; _visit.Told += text => { _hud.Flash(text); _told.Add(text); };
        _visit.Felt += Feel; _visit.Saw += Hears; _visit.Lost += Loses; _visit.Site += Answered;
        if (_shots != null) RunShots(_shots);
    }

    /// <summary>Whether they are typing something, so that no letter of it is taken for a key.</summary>
    bool Typing => _speak.Visible || _note.Visible;
    static string GuideSeen => System.IO.Path.Combine(Kept, "guide-seen");
    /// <summary>Shows how to play, or puts it away. The first time anybody comes into a shared land it is there by itself.</summary>
    void Guide(bool shows) { if (shows) OpenBag(false); _guide = shows; if (shows) { _visit.Do("close"); _hud.SetGuide(); } else _hud.SetSheet(null); }
    void GuideAtFirst()
    {
        if (_shots != null || System.IO.File.Exists(GuideSeen)) return; Guide(true);
        try { System.IO.Directory.CreateDirectory(Kept); System.IO.File.WriteAllText(GuideSeen, ""); } catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { GD.PrintErr(e); }
    }
    /// <summary>Where it is kept which lands the player has been to, and what each knows them by.</summary>
    static string Kept => ProjectSettings.GlobalizePath("user://online");
    KnownLands _lands = null!;
    /// <summary>Whether to go in although another land was at this address the last time.</summary>
    public bool Anyway;

    void Begin()
    {
        if (_visit.ServerKey is { } key) _lands.LetIn(key);
        AddChild(_rig = new Rig { Name = "Rig" });
        AddChild(_houses = new Houses { Name = "Houses" });
        AddChild(_land = new Land { Name = "Land" }); _land.Begin(_visit.Land, _houses.Kit); _land.Blocked = p => _houses.OnPlot(p, 1.5);
        AddChild(_crowd = new Crowd { Name = "Crowd" }); AddChild(_me = new Player { Name = "Player" }); _me.Ladders = _houses.Ladders = new Ladders();
        _houses.Take(_frame!); _land.Take(_frame!); _me.Wet = v => Protocol.Deep(_visit.Land, _frame!, new(v.X, -v.Z)); _me.Teleport(Main.V(_visit.At)); _houses.SetPlayer(_me.Feet); _houses.MakeSolid();
        BeginBuild(); BeginFeel(); _rig.Jump(_me.Feet + new Vector3(0, 1.1f, 0), 24, 0.5f, false); _wait.Visible = _dark.Visible = false; _hud.Visible = true; _begun = true; GuideAtFirst();
    }

    public override void _Process(double delta)
    {
        _time += delta; _visit.Step(delta);
        if (_visit.Gone is { } why)
        {
            _wait.Text = _visit.Dropped ? why + " Trying to get back…" : why; _wait.Visible = true; Input.MouseMode = Input.MouseModeEnum.Visible; if (_goneAt < 0) { _goneAt = _time; if (_visit.Another && _shots == null) AddAnyway(); }
            // Everything is asked for afresh: much may have happened meanwhile.
            if (_visit.Dropped && _shots == null && _time > _goneAt + 2) { SetProcess(false); GetParent().AddChild(new OnlineMain { Name = "Online again", To = To, Anyway = Anyway }); QueueFree(); return; }
        }
        // It goes on trying for a while, since a land may still be growing. Whoever waits is told meanwhile what may be wrong.
        else if (!_begun && _visit.ServerKey == null && _time > 8) _wait.Text = "Still looking. " + Address.NoAnswer(_sought.Host, _sought.Port);
        if (_frame == null) return;
        if (!_begun) Begin(); if (_shots == null) Outside();

        if (Typing || Rooted) _runOn = false;
        var before = _me.Feet; var wish = Typing || Rooted && !Crawling ? Vector3.Zero : Wish(); bool run = !Typing && Keys.Down(Keys.Run) || _blunders;
        if (_walkHeld) { if (!Input.IsMouseButtonPressed(MouseButton.Left) || _visit.Stands.Arm != Arm.None || Rooted || _building || _field) _walkHeld = false; else if (Keys.Ground(_rig.Cam, GetViewport().GetMousePosition(), _me.Feet.Y) is { } on && on.DistanceTo(_me.Feet) is > 0.6f and < 400) WalkAfter(on); }
        Busying(wish); Fighting((float)delta); _me.Road = _land.Road(_me.Feet); _me.Swifter = _visit.Stands.Swifter; if (_visit.Stands.Along.Cart) run = false; if (_crouch || _sneak) { _me.Swifter = Math.Max(-0.9f, (1 + _me.Swifter) * (float)Protocol.SlyPace * 0.9f - 1); run = false; } if (Crawling) { _me.Swifter = -0.9f; run = false; } if (run && Spent()) run = false; _me.Seat = _visit.Stands.Along.Riding ? Saddle : _visit.Stands.Doing == Busy.Drive ? 0.001f : 0;
        StandInTheWay(); Felling((float)delta, ref wish, ref run); Feeling((float)delta, ref wish, ref run); if (_visit.Gone == null) _me.Step((float)delta, wish, run, Springing ? null : Aim(), Springing);
        if (Protocol.Deep(_visit.Land, _frame, MyPoint) && !Protocol.Deep(_visit.Land, _frame, new Point(before.X, -before.Z))) { _me.GlobalPosition = before; if (_me.Sent == null) _me.Goal = null; }
        if (_time >= _stoodAt + 1 / 15.0)
        {
            float went = _pace = new Vector2(_me.Feet.X - before.X, _me.Feet.Z - before.Z).Length() / Mathf.Max((float)delta, 0.001f); _stoodAt = _time;
            _visit.Stand(MyPoint, _me.Feet.Y, _me.Facing, _me.Climbing ? Gait.Climb : _crouch ? _sneak ? Gait.Creep : Gait.Crouch : _sneak ? Gait.Sneak : (_me.Seat > 0 || _me.Carts ? went > 5.85f : run && went > 0.5f) ? Gait.Run : went > 0.5f ? Gait.Walk : Gait.Stand);
        }
        if (_levelled != (_frame, _built.Raised)) { _levelled = (_frame, _built.Raised); Rise.Level(_houses.Grounds().Concat(_built.Grounds()), _frame.Crossings); } Rise.Look(_rig.Goal);
        Everybody((float)delta); _train = Follow(_train, (float)delta, _me.Feet, before, _poseAlong ?? _visit.Stands.Along, _me.Facing); PoseWagons((float)delta); LayOut(); Teams((float)delta);

        // From behind the shoulder the mouse is the view itself, as in any third person game: it is held, and Alt lets it go to press something.
        // A swing, a blow taken or work in hand does not let it go: only a page, typing or building does.
        var held = _rig.Shoulder && _visit.Page == null && !_longOpen && !_bagOpen && !Typing && !_building && !_field && _shots == null && GetWindow().HasFocus() && !Input.IsKeyPressed(Key.Alt) ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible; if (Input.MouseMode != held) Input.MouseMode = held;
        if (PointerLeads && !Typing && !_building && !_field && _points && GetViewport().GuiGetHoveredControl() == null) _rig.Steer(GetViewport().GetMousePosition().X / GetViewport().GetVisibleRect().Size.X * 2 - 1, (float)delta);
        Building((float)delta); Fielding(); _rig.Goal = _me.Shown + new Vector3(0, 1.1f, 0) + Regards() + BesideTheBag(); if (_tour is { } there) _rig.Goal = there; _houses.SetPlayer(_me.Feet);
        double part = Math.Min(_visit.Part, 1); float hour = _frame.Hour + (float)part;
        _crowd.Draw(_frame, part, _time, Mathf.Clamp(_rig.Dist / 90f, 1, 4), -1, _rig.Eye, _visit.SecondsPerHour, _tour ?? _me.Feet, null, _extras); Seated();
        Skies(hour, (float)delta); Hearing((float)delta, hour); _rig.SetTime(hour); _rig.Cam.Far = _rig.Dist * 7 + 9000; _houses.SetTime(hour % 24, _rig.Day); _houses.Lift = _rig.Lift; Doorways(); _houses.Look(_rig.Cam, (float)delta);
        _land.Low = _rig.Pitch < 34; _land.Look(_rig.Goal, _rig.Dist, _frame.Season, true); _land.Sees(_me.Feet, _rig.Dist); _land.Graze((_frame.Day * 24.0 + hour) * _visit.SecondsPerHour);
        Words();
    }

    /// <summary>Puts them on their bench in the wagon as it is drawn now.</summary>
    void Seated()
    {
        // At the reins the feet are where the horse is and lead the wagon; the body is drawn up on the box behind.
        if (_visit.Stands.Doing == Busy.Drive) { if (_crowd.BenchBy(_me.Feet, _visit.Stands.Bench, 12) is { } box) _me.Aside = new Vector3(box.At.X - _me.Feet.X, box.At.Y - Rise.At(box.At), box.At.Z - _me.Feet.Z); return; }
        if (_visit.Stands.Doing != Busy.Ride || _alights || _tree != null || _crowd.BenchBy(_me.Feet, _visit.Stands.Bench, float.MaxValue) is not { } bench) return;       // however far it got while this screen hung: the server has them in it
        var feet = new Vector3(bench.At.X, 0, bench.At.Z); _me.Aside = Vector3.Up * (bench.At.Y - Rise.At(bench.At)); _me.Teleport(feet, bench.Facing);       // feet are kept on the flat; the drawing lifts them onto the hill
    }

    readonly List<string> _told = new(); double _busySince = -1; bool _alights, _drove; Yard? _wagons;
    /// <summary>Shows them at what the server says they are busy with. A step away ends it, here at once and there a moment later.</summary>
    void Busying(Vector3 wish)
    {
        var doing = _visit.Stands.Doing; if (doing != Busy.Drive || !_drove) _me.Aside = Vector3.Zero;
        // Asleep, the eyes are shut: the screen goes dim, and only the words at the bottom say how to get up.
        if (_dark.Visible != (doing == Busy.Lie)) { _dark.Color = new Color(0.035f, 0.032f, 0.028f, 0.6f); _dark.Visible = doing == Busy.Lie; }
        if (_tree != null) return;
        // In a wagon they sit on its bench and go where it goes. A step gets them down. Where that is, is seen to once the wagon is drawn (Seated).
        if (doing == Busy.Ride)
        {
            if (wish != Vector3.Zero) { if (!_alights) { _alights = true; _visit.Do("alight"); } }
        }
        else _alights = false;
        if (doing == Busy.Drive) { if (_busySince != -1) { _busySince = -1; _me.Held = Tool.None; } if (!_drove && _crowd.BenchBy(_me.Feet, 0, 12) is { } points) _me.Face(_me.Feet + new Vector3(Mathf.Cos(points.Facing), 0, -Mathf.Sin(points.Facing)) * 5); _drove = true; _me.Work(Clip.Drive, (float)(_time / 3 % 1)); return; } if (_drove) { _drove = false; _me.Rest(); }
        if (doing == Busy.None) { if (_busySince != -1) { _busySince = -1; _me.Rest(); _me.Held = Tool.None; } return; }
        if (_busySince == -1) { _busySince = _time; _hammered = 0; _me.Goal = null; _me.Held = doing switch { Busy.Fell or Busy.Clear or Busy.Split => Tool.Axe, Busy.Raise => Tool.Hammer, Busy.Fish or Busy.Hunt => Tool.Spear, Busy.Craft => HeldAt(_visit.Stands.Hands), _ => Tool.None }; }
        if (wish != Vector3.Zero || _me.Goal != null) { _busySince = -2; _me.Rest(); _me.Held = Tool.None; }
        if (_busySince >= 0 && Hammering(doing, _time - _busySince)) return;
        if (_busySince >= 0 && WorkAt(doing is Busy.Craft or Busy.Sit && _visit.Stands.Hands is not Does.Stand and var hands ? hands : Folk.At(doing), _time - _busySince) is var (clip, phase) && clip != Clip.Idle) _me.Work(clip, phase); else if (_busySince >= 0) _me.Rest();
        // Asleep, in a seat or at a bar, the body is drawn where the server has it: in the bed, on the bench, along the tent.
        if (doing is Busy.Lie or Busy.Sit && _busySince >= 0 && _visit.Stands is var s && s.Lies != default)
        {
            var to = Main.V(s.Lies) - _me.Feet; to.Y = 0; if (to.Length() < 4) _me.Aside = to + Vector3.Up * (s.LiesUp - _me.Feet.Y);
            _me.Face(_me.Feet + new Vector3(Mathf.Cos(s.LiesFacing), 0, -Mathf.Sin(s.LiesFacing)));
        }
    }
    /// <summary>Of how they stand, only what wants seeing to: hunger, thirst and wounds. The rest is on the bag page.</summary>
    static string? Needs(string purse) => string.Join("  ·  ", purse.Split("  ·  ").Where(p => p.StartsWith("hungry") || p.StartsWith("thirsty") || p.StartsWith("parched") || p.StartsWith("hurt") || p.StartsWith("badly"))) is { Length: > 0 } needs ? needs : null;
    void PointTheWay()
    {
        var s = _visit.Stands; _me.Hooded = s.Hooded || _poseHood; (_me.Worn, _me.Seed) = (WornBy(s.Looks, s.Seed), s.Seed); _lit = s.Torch && _downAt < 0 && !_held && s.Doing != Busy.Lie; _me.Lit = _lit && !s.Lantern; if (_poseArmour < 0) { _me.Armour = s.Armour; _me.Limbs = s.Limbs; } string prompt = Prompted(s.Prompt); _hud.SetPrompt(prompt == "" ? null : prompt); _hud.SetPurse(Needs(s.Purse)); _hud.Sleep(s.Doing == Busy.Lie ? s.Sleep : null); if (_bagOpen) _hud.Bag(_visit.Bag, MyPoint); var (at, what) = Heading(); if (what == "") { _hud.SetWay(null); return; }
        var to = Main.V(at) - _me.Feet; to.Y = 0; float yaw = _rig.Yaw, far = to.Length(), right = to.X * Mathf.Cos(yaw) - to.Z * Mathf.Sin(yaw), ahead = -to.X * Mathf.Sin(yaw) - to.Z * Mathf.Cos(yaw);
        _hud.SetWay($"{(far < 1000 ? $"{far:0} m" : $"{far / 1000:0.0} km")}  ·  {what}", Mathf.Atan2(right, ahead));
    }

    Vector3 Wish()
    {
        return Keys.Wish(_rig.Yaw, _lean + Keys.Lean(), ref _runOn);
    }
    /// <summary>Running on down a long road with no key held, and walking after the pointer while the button is held.</summary>
    bool _runOn, _walkHeld; float _dragged;
    /// <summary>With a weapon out the body is turned to the pointer, whatever way the feet go.</summary>
    (Frame?, int) _levelled;
    float? Aim() => _visit.Stands.Doing is not (Busy.Lie or Busy.Sit) && (_visit.Stands.Arm != Arm.None || PointerLeads) && (_shots == null || _points) && !Typing && !_building && !_field && !_bagOpen ? _rig.Shoulder ? Keys.Along(_rig.Cam, Pointer(GetViewport().GetMousePosition()), _me.Feet) : Keys.Toward(_rig.Cam, GetViewport().GetMousePosition(), _me.Feet) : null;
    /// <summary>
    /// From behind the shoulder the pointer leads, weapon or none: the figure looks along it and the view comes round after it. Not while a
    /// page is open or something holds them where they are.
    /// </summary>
    bool PointerLeads => _rig.Shoulder && _visit.Page == null && !_longOpen && !_bagOpen && _visit.Stands.Doing == Busy.None && !Rooted && !_atTree && !_visit.Stands.Along.Riding;
    /// <summary>Whether the pointer is over the game's own window, and, for a run without hands, whether it is to lead there as it does for a player.</summary>
    bool _pointerIn = true, _points;
    /// <summary>Where the pointer counts as being: the middle of the screen while the mouse is held as the view.</summary>
    Vector2 Pointer(Vector2 at) => Input.MouseMode == Input.MouseModeEnum.Captured ? GetViewport().GetVisibleRect().Size / 2 : at;

    const float Saddle = 0.82f; Train? _train; Thing[]? _laid; int _laidOn; readonly Dictionary<int, KitBatch> _gear = new(); readonly List<Train> _heaps = new();
    /// <summary>The beasts, the horse and the cart that go along with somebody. Nothing is made for those who have none.</summary>
    Train? Follow(Train? train, float delta, Vector3 feet, Vector3 was, Along a, float facing)
    {
        if (train == null)
        {
            if (a == default) return null; AddChild(train = new Train());
            // A cart that stood there is the one they take: it goes on from how it stood and does not swing round at once.
            if (a.Cart) { Thing? stood = null; float least = 8; foreach (var t in _stoodCarts) { float far = new Vector3(t.X, feet.Y, -t.Y).DistanceTo(feet); if (far < least) { least = far; stood = t; } } if (stood is { } on) { float way = Mathf.DegToRad(on.Grain); train.Go(delta, new Vector3(on.X, feet.Y, -on.Y) + Trailing.Way(way) * (a.ByHand ? 2.85f : 5.65f), default, 0, true, a.Horse && !a.ByHorse, a.ByHorse, false, way, a.ByHand, a.Load); } }
        }
        train.Go(delta, feet, feet - was, a.Led, a.Cart, a.Horse && !a.ByHorse, a.ByHorse, a.Riding, facing, a.ByHand, a.Load, a.Bare); return train;
    }
    /// <summary>The players' workshops, as far as they are built, their heaps, and their chests, beds, hearths and bars.</summary>
    readonly List<OmniLight3D> _fireLights = new(); readonly List<(Train Train, Thing Is)> _teams = new(); List<Thing> _stoodCarts = new();
    /// <summary>Beasts that wait before a cart breathe and shift where they stand.</summary>
    void Teams(float delta) { foreach (var (train, t) in _teams) { float way = Mathf.DegToRad(t.Grain); train.Go(delta, new Vector3(t.X, 0, -t.Y) + Trailing.Way(way) * 5.65f, default, 0, true, false, t.Built > 2.5f, false, way, false, t.Logs); } }
    void LayOut()
    {
        if (_laid == _visit.Things && _laidOn == Rise.Version) return; _laidOn = Rise.Version; _stoodCarts = (_laid ?? Array.Empty<Thing>()).Concat(_visit.Things).Where(t => t.Own == Own.Cart).Distinct().ToList(); _laid = _visit.Things; _crowd.Stood.Clear(); foreach (var n in _lies) n.QueueFree(); _lies.Clear(); foreach (var batch in _gear.Values) batch.Clear(); int heaps = 0, teams = 0;
        foreach (var t in _laid)
        {
            var at = new Vector3(t.X, 0, -t.Y);
            if (t.Craft == Job.None && t.Own == Own.None) { if (heaps == _heaps.Count) { var heap = new Train(); AddChild(heap); _heaps.Add(heap); } _heaps[heaps++].Heap((at, t.Grain, t.Logs)); continue; }
            if (t.Own == Own.Lying) { LiesAbout(t, at); continue; }
            // A passenger wagon that stands idle: the vehicle itself, unhitched, pointing the way it was drawn up.
            if (t.Own == Own.Wagon) { var kind = Vehicle.Named("coach_open"); var stood = new Hauled(); float way = Mathf.DegToRad(t.Grain); stood.Go(kind, at, way, kind.Pull); int part = 0, parts = 0; stood.Draw(kind, (_, _) => parts++); int up = t.Built >= 1 ? parts : 1 + (int)(t.Built * parts); stood.Draw(kind, (mesh, xf) => { if (part++ < up) (_wagons ??= new Yard(this)).Put(mesh, stood.OnGround * xf); }); if (t.Built >= 1) _crowd.Stood.Add(stood); continue; }      // half built, the body lies there and the wheels come one by one
            // Somebody's cart that stands where it was set down, with something on it if it is loaded.
            // With a beast still before it, it is drawn as it is when somebody leads it, standing.
            if (t.Own == Own.Cart && t.Built > 1.5f) { if (teams == _teams.Count) { var waits = new Train(); AddChild(waits); _teams.Add((waits, default)); } _teams[teams] = (_teams[teams].Train, t); _teams[teams++].Train.Visible = true; continue; }
            if (t.Own == Own.Cart) { var kind = Vehicle.Named("cart"); var stood = new Hauled(); float way = Mathf.DegToRad(t.Grain); stood.Go(kind, at + Trailing.Way(way) * kind.Pull, way, kind.Pull); void Draws(Mesh mesh, Transform3D xf) => (_wagons ??= new Yard(this)).Put(mesh, stood.OnGround * xf); stood.Draw(kind, Draws); Train.Loaded(t.Logs, stood.Body, Draws); continue; }
            // A bag that somebody took off, slumped where it was laid.
            if (t.Own is >= Own.Pouch and < Own.Sign) { float turn = Mathf.DegToRad(t.Grain); bool full = t.Logs > 0; void Lay(string thing, float aside, float up) { var put = Item(thing, Rise.Up(at + new Vector3(Mathf.Cos(turn), 0, -Mathf.Sin(turn)) * aside + Vector3.Up * (FloorAt(at) + up)), turn, 1.1f); AddChild(put); _lies.Add(put); } if (t.Own == Own.Pouch) Lay("pouch", 0, 0.18f); else if (t.Own == Own.Pack) Lay(full ? "backpack_full" : "backpack", 0, 0.34f); else { string one = full ? "satchel_full" : "satchel"; Lay(one, 0, 0.33f); if (t.Own == Own.Saddlebags) Lay(one, 0.34f, 0.33f); } continue; }
            int piece = t.Own == Own.Sign ? _houses.Kit.Pieces.FindIndex(p => p.Name == "signpost") : t.Own != Own.None ? _houses.Kit.Pieces.FindIndex(p => p.Name == Thing.Kit[(int)t.Own]) : Callings.Of(t.Craft) is { } c ? _houses.Kit.Pieces.FindIndex(p => p.Name == c.Bench) : -1; if (piece < 0) continue;
            if (t.Own is not (Own.None or Own.Fire or Own.Ashes or Own.Tent or Own.Dug or Own.Scales or Own.Lying or Own.Sign)) at.Y = Houses.Footing;       // the things of a home stand on its floor, a footing above the ground
            if (!_gear.TryGetValue(piece, out var batch)) _gear[piece] = batch = new KitBatch(this, _houses.Kit.Pieces[piece].Mesh);
            // A tent somebody pitched stands as a family's does (Land.Props): on the ground, opening the way it was turned.
            if (t.Own == Own.Tent) { batch.Put(new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(t.Grain) + Mathf.Pi / 2), at), 1, 2 + 32, Kit.AllBuilt, 2); continue; }
            // The things of a home stand as they were turned.
            batch.Put(new Transform3D(t.Own != Own.None ? new Basis(Vector3.Up, Mathf.DegToRad(t.Grain)) : Basis.Identity, at), 0.5f, 1, t.Built >= 1 ? Kit.AllBuilt : t.Built, 1);
            if (t.Craft != Job.None && HearthOf(t.Craft) is { } hearth && _houses.Kit.Pieces.FindIndex(p => p.Name == hearth) is >= 0 and var h) { if (!_gear.TryGetValue(h, out var fires)) _gear[h] = fires = new KitBatch(this, _houses.Kit.Pieces[h].Mesh); fires.Put(new Transform3D(Basis.Identity, at + Behind), 0.5f, 1, t.Built >= 1 ? Kit.AllBuilt : t.Built, 1); }
        }
        while (teams < _teams.Count) { _teams[teams].Train.QueueFree(); _teams.RemoveAt(teams); } while (heaps < _heaps.Count) _heaps[heaps++].Heap(null); foreach (var batch in _gear.Values) batch.Upload(); _wagons?.Upload(); LayPieces();
        var lit = _laid.Where(t => t.Own == Own.Fire || t.Own == Own.Hearth && t.Logs > 0).Take(6).ToList();       // a hearth burns while there are logs in it        // light from the fires in sight
        while (_fireLights.Count < lit.Count) { var l = new OmniLight3D { OmniRange = 9, LightColor = new Color(1f, 0.58f, 0.26f), OmniAttenuation = 1.3f, LightEnergy = 2.2f, ShadowEnabled = false }; AddChild(l); _fireLights.Add(l); }
        for (int i = 0; i < _fireLights.Count; i++) { _fireLights[i].Visible = i < lit.Count; if (i < lit.Count) { float turn = Mathf.DegToRad(lit[i].Grain); _fireLights[i].Position = Rise.Up(new Vector3(lit[i].X, 0.9f, -lit[i].Y) - (lit[i].Own == Own.Hearth ? new Vector3(Mathf.Sin(turn), 0, Mathf.Cos(turn)) * 1.2f : Vector3.Zero)); } }
    }

    readonly List<Node3D> _lies = new();
    /// <summary>How high the floor of a house lies above the ground there, for what is laid down indoors. Nought out of doors.</summary>
    float FloorAt(Vector3 at)
    {
        at.Y = 0; var ray = PhysicsRayQueryParameters3D.Create(at + Vector3.Up * 0.8f, at); ray.CollisionMask = Kit.WallLayer | Kit.StepLayer; return GetWorld3D().DirectSpaceState.IntersectRay(ray) is { Count: > 0 } met ? Mathf.Max(0, ((Vector3)met["position"]).Y) : 0;
    }
    /// <summary>What was dropped or laid down lies there, each thing as what it is: some eight of them close about the spot, and a bundle for whatever is not told of.</summary>
    void LiesAbout(Thing t, Vector3 at)
    {
        at.Y = FloorAt(at);
        var all = new List<(string Thing, float Turned, float Up)>(); bool Bit(int of, int i) => (of >> i & 1) != 0;
        foreach (var arm in Enum.GetValues<Arm>()) if (arm != Arm.None && Bit(t.Logs, (int)arm)) { all.Add((Things.NameOf(arm), 0.4f + (int)arm, 0.05f)); if (arm == Arm.SwordAndShield) all.Add(("shield", 0, 0)); }
        if ((t.Logs >> 19 & 3) is > 0 and var clad) all.Add((clad == 1 ? "jack" : clad == 2 ? "mail" : "plates", 1, 0)); if (Bit(t.Logs, 18)) all.Add(("bundle", 2, 0)); if (Bit(t.Logs, 17)) all.Add(("arrows", 0.8f, 0)); if (Bit(t.Grain, 26)) all.Add(("coins", 0, 0)); if (Bit(t.Grain, 27)) all.Add(("paper", 2.2f, 0)); if (Bit(t.Logs, 16)) all.Add(("key", 1, 0)); if (Bit(t.Grain, 28)) all.Add(("block", 0.3f, 0));
        for (int i = 0; i < 26; i++) if (Bit(t.Grain, i)) all.Add((Things.NameOf((Ware)i), i * 1.7f, 0)); foreach (int bits in new[] { 21, 26 }) if ((t.Logs >> bits & 31) is > 0 and var past && Things.NameOf((Ware)(past + 31)) is var one && Things.Known(one)) all.Add((one, past * 1.7f, 0)); if (all.Count == 0) all.Add(("bundle", 0, 0)); if (all.Count > 9) { all.RemoveRange(8, all.Count - 8); all.Add(("loot_small", 0, 0)); }
        for (int i = 0; i < all.Count; i++)
        {
            var (thing, turned, up) = all[i]; float round = i * 2.4f, off = all.Count == 1 ? 0 : 0.22f + 0.2f * Mathf.Sqrt(i); var put = Item(thing, Rise.Up(at + new Vector3(Mathf.Cos(round) * off, 0.01f + up, Mathf.Sin(round) * off)), turned);
            // Poles and shields stand in the art, and are laid down here.
            if (thing == "spear") put.Basis = new Basis(Vector3.Up, turned) * new Basis(Vector3.Right, Mathf.Pi / 2); else if (thing == "shield") { put.Basis = new Basis(Vector3.Back, Mathf.Pi / 2); put.Position += Vector3.Up * 0.0f; } AddChild(put); _lies.Add(put);
        }
    }

    void Words()
    {
        int day = Math.Max(0, _frame!.Day);
        Aiming(); PointTheWay();
        string top = $"[font_size=16][color=#e8dfc8]{_frame.Hour:00}:{(int)(Math.Min(_visit.Part, 0.999) * 6)}0[/color][/font_size]"; if (_hud.Peek || _guide) top += $"[font_size=16][color=#e8dfc8]  ·  {Seasons[Math.Clamp(_frame.Season, 0, 3)]}, day {day % 30 + 1}, year {day / World.DaysPerYear + 1}[/color][/font_size]\n[font_size=13][color=#b8b09a]{(Sharing.Runs ? _openAt : $"{_visit.Ping} ms")}  ·  {BuildStamp}[/color][/font_size]";
        _hud.SetStatus(top);
        _talk.RemoveAll(t => _time > t.At + 20); Bubbles();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!_begun || FieldInput(e) || !Typing && BuildInput(e)) return;
        if (e is InputEventMouseMotion look && Input.MouseMode == Input.MouseModeEnum.Captured) { _rig.Yaw -= look.Relative.X * 0.004f; _rig.Look(look.Relative.Y * 0.15f); }
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click && _visit.Stands.Arm != Arm.None) { _runOn = false; StrikeAt(Pointer(click.Position)); }
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } walk && !Rooted && _visit.Gone == null && Input.MouseMode != Input.MouseModeEnum.Captured) { if (Keys.Ground(_rig.Cam, Pointer(walk.Position), _me.Feet.Y) is { } hit && hit.DistanceTo(_me.Feet) < 400) { WalkTo(hit); _walkHeld = true; _runOn = false; } }
        else if (e is InputEventMouseMotion drag && (drag.ButtonMask & MouseButtonMask.Middle) != 0) { _dragged += drag.Relative.Length(); _rig.Yaw -= drag.Relative.X * 0.006f; _rig.Tilt(drag.Relative.Y * 0.2f); }
        // The middle button held and moved turns the view; clicked, they walk on (and run with Shift held) until a walking key is touched.
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Middle } mid) { if (mid.Pressed) _dragged = 0; else if (_dragged < 6 && !Typing) { _runOn = !_runOn && !Rooted; _me.Goal = null; } }
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }) _rig.Zoom(1 / 1.12f);
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }) _rig.Zoom(1.12f);
        else if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode is Key.Enter or Key.KpEnter && !Typing) { _speak.Visible = true; _speak.GrabFocus(); GetViewport().SetInputAsHandled(); }
            else if (key.Keycode == Key.Escape) { if (_speak.Visible) { _speak.Visible = false; _speak.ReleaseFocus(); } else if (_note.Visible) { _note.Visible = false; _note.ReleaseFocus(); } else if (_bagOpen) OpenBag(false); else if (_longOpen) LongRun(false); else if (_guide) Guide(false); else _visit.Do("close"); }
            else if (key.Keycode == Key.F1) Guide(!_guide);
            else if (key.Keycode == Key.F2 && !Typing) { _note.Visible = true; _note.GrabFocus(); GetViewport().SetInputAsHandled(); }
            else if (key.Keycode == Key.C) { _crouch = !_crouch; _hud.Flash(_crouch ? "You crouch. In the dark you are seen from less far." : "You stand up straight."); }
            else if (key.Keycode == Keys.Softly) { _sneak = !_sneak; _hud.Flash(_sneak ? "You sneak. What you do is heard from less far." : "You walk as anybody does."); }
            else if (key.Keycode == Key.T && !Typing) _visit.Do("torch");
            else if (key.Keycode == Key.Z && !key.CtrlPressed && !Typing) _visit.Do("lie");
            else if (key.Keycode == Key.F) { if (_opened) OpenBag(false); else if (_visit.Stands.Prompt == Belongings.ByTheCart && _visit.Page == null) OpenBag(!_bagOpen); else if (!AtTree()) _visit.Do("use"); } else if (key.Keycode == Key.N && !Typing) _visit.Do("knock"); else if (key.Keycode == Key.J) _visit.Do("mine"); else if (key.Keycode == Key.H) _visit.Do("hunt"); else if (key.Keycode == Key.P) _visit.Do("gather"); else if (key.Keycode == Key.U) _visit.Do("split"); else if (key.Keycode == Key.I && !Typing) OpenBag(!_bagOpen); else if (key.Keycode == Key.Y && !Typing) LongRun(!_longOpen); else if (key.Keycode == Key.Tab && !Typing) _hud.Peek = !_hud.Peek; else if (key.Keycode == Key.O) NextAim(); else if (key.Keycode == Key.L) _visit.Do("land"); else if (key.Keycode == Key.K) _visit.Do("shop"); else if (key.Keycode == Key.X) _visit.Do("horse"); else if (key.Keycode == Key.G) _visit.Do("arm"); else if (key.Keycode == Key.V) { _runOn = false; StrikeAt(GetViewport().GetMousePosition()); } else if (key.Keycode is Key.Quoteleft or Key.Numlock && !Typing) { _runOn = !_runOn && !Rooted; _me.Goal = null; } else if (key.Keycode == Key.Space && !Typing) Dodge(); else if (key.Keycode == Key.F9) { _sounds.On = !_sounds.On; _hud.Flash(_sounds.On ? "Sound is on." : "Sound is off."); } else if (key.Keycode == Key.F10) { _sounds.Music = !_sounds.Music; _hud.Flash(_sounds.Music ? "Music is on." : "Music is off."); }
            else if (key.Keycode == Key.F11) DisplayServer.WindowSetMode(DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
        }
    }

    public override void _ExitTree() { Input.MouseMode = Input.MouseModeEnum.Visible; _visit.Dispose(); }

    /// <summary>For trying it without hands: waits for another player, takes pictures while both walk, says a word, and leaves.</summary>
    async void RunShots(string dir)
    {
        dir = System.IO.Path.GetFullPath(dir); System.IO.Directory.CreateDirectory(dir); var lean = _lean; _lean = Vector2.Zero;
        async Task Wait(double s) { double until = _time + s; while (_time < until) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        // Without a graphics card one drawn frame takes a second or more, so nothing is drawn but the pictures themselves. A scenario that switches drawing on itself keeps its own timing.
        RenderingServer.RenderLoopEnabled = false;
        async Task Snap(string name)
        {
            if (DisplayServer.GetName() == "headless") return; bool dark = !RenderingServer.RenderLoopEnabled;
            if (dark) { RenderingServer.RenderLoopEnabled = true; await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(dir, name + ".jpg"), 0.9f);
            if (dark) RenderingServer.RenderLoopEnabled = false;
        }
        if (OS.GetCmdlineUserArgs().Contains("--bag")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await Bagging(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--seen")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Seeing(Wait, Snap, OS.GetCmdlineUserArgs().Contains("--shows")); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--handwork")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Handworking(Wait, Snap, OS.GetCmdlineUserArgs().Contains("--watch")); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--nap")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Napping(Wait, Snap, OS.GetCmdlineUserArgs().Contains("--watch")); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--walks")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Walking(OS.GetCmdlineUserArgs().Contains("--blind")); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--rests")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Resting(Snap, OS.GetCmdlineUserArgs().Contains("--watch")); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--torches")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await ByTorchlight(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--rule")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await Ruling(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--snow")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await InTheSnow(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--fences")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await ByTheFence(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--market")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await AtTheMarket(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--kit")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await OverTheKit(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--water")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await ByTheWater(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--woods")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await InTheWoods(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--saddle")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await InTheSaddle(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--company")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await Company(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--rides")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await Riding(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--wagons")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await Hauling(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--island")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Touring(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--weather")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await Weathers(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--fields")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await ByTheFields(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--taps")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(6); _rig.Zoom(0.3f); _rig.Zoom(1.3f); await Wait(3); GD.PrintErr($"taps: {_frame!.Hour}h, in sight: {string.Join(" ", _visit.About.Values.Select(q => q.Does).GroupBy(d => d).Select(g => $"{g.Key} {g.Count()}"))}; heard '{string.Join(" / ", _told.TakeLast(2))}'"); await Snap("1-evening-in-the-inn"); _rig.Yaw += Mathf.Pi; await Wait(4); await Snap("2-the-other-side-of-the-room"); _rig.Yaw += Mathf.Pi / 2; await Wait(4); await Snap("3-from-the-third-side"); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--sounds")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Listening(Wait, Snap, dir); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--roughs")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Roughing(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--money")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Paying(Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--camps")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Camping(Wait, Snap, OS.GetCmdlineUserArgs().Contains("--shows")); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--builds")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Building(Wait, Snap); await Pointing(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--things")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await AllThings(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--dark")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await DarkThings(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--folk")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await AmongFolk(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--poses")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await Posing(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--blunder")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Blunder(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--old-timber")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await OldTimber(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--assault")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Assault(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--chest")) { while (!_begun && _visit.Gone == null) await Wait(0.5); if (OS.GetCmdlineUserArgs().Contains("--tell")) await Telling(Wait, Snap); else if (OS.GetCmdlineUserArgs().Contains("--bounty")) await Bounty(Wait, Snap); else if (OS.GetCmdlineUserArgs().Contains("--peace")) await Peace(Wait, Snap); else if (OS.GetCmdlineUserArgs().Contains("--evening")) await Evening(Wait, Snap); else if (OS.GetCmdlineUserArgs().Contains("--door")) await Doorstep(Wait, Snap); else await Coffer(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--wayward")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wayward(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--hired")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(8); await Hired(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--breath")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(9); await Breathless(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--raising")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await Raising(Wait, Snap, OS.GetCmdlineUserArgs().Contains("--hut") ? "hut" : "house"); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--hands")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Handling(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--outline")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Outlining(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--cart")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Carting(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--spilled")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Spilled(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--aims")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await Aimless(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--plot")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await Plotting(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--axe")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(3); await Axing(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--craft")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(1); await Crafting(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--stall")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(1); await Stalling(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--daywork")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await DayWorking(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--ask")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(1); await Asking(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--robbers")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(1); await Robbing(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--bell")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(1); await Belling(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--wild")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(2); await Hunting(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--hoods")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(9); await Hoods(Wait, Snap); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--guide")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Wait(1); Guide(true); await Wait(1); await Snap("1-guide"); Guide(false); _note.Visible = true; _note.Text = "I could not find the well."; await Wait(0.5); await Snap("2-note"); _note.EmitSignal(LineEdit.SignalName.TextSubmitted, _note.Text); await Wait(1.5); await Snap("3-noted"); GD.PrintErr($"guide: told '{string.Join(" / ", _told)}'"); GetTree().Quit(0); return; }
        if (OS.GetCmdlineUserArgs().Contains("--gift")) { while (!_begun && _visit.Gone == null) await Wait(0.5); await Gift(Wait, Snap); GetTree().Quit(0); return; }
        for (int i = 0; i < 240 && (!_begun || Friend == null && !OS.GetCmdlineUserArgs().Contains("--trolls")) && _visit.Gone == null; i++) { if (_begun) { _visit.Say("Is anybody there?"); if (i % 8 == 7) _me.Goal = Main.V(_frame!.Places.OrderByDescending(p => p.People).First().Centre); } await Wait(0.6); } _me.Goal = null; _visit.Say("Here."); await Wait(0.6);
        if (!_begun) { GD.PrintErr("online: never got in: " + _visit.Gone); GetTree().Quit(1); return; }
        await Wait(1); if (OS.GetCmdlineUserArgs().Contains("--trolls")) { await Errand(Wait, Snap); GetTree().Quit(0); return; } await Wait(2); await Snap("1-met"); if (OS.GetCmdlineUserArgs().Contains("--duel")) { await Bout(Wait, Snap, lean.X > 0); return; } if (OS.GetCmdlineUserArgs().Contains("--raise")) { await Raise(Wait, Snap, lean.X > 0); return; } _visit.Say(lean.X > 0 ? "Well met. Is there work here?" : "Ask anybody."); await Wait(1); _lean = lean; var from = MyPoint; await Wait(2); await Snap("2-walking"); await Wait(2); _lean = Vector2.Zero; await Wait(2); await Snap("3-after");
        await Errand(Wait, Snap);
        GD.Print($"online: begun {_begun}, walked {Map.Distance(from, MyPoint):0.0} m, friend {Friend != null}, in sight {_folkSeen.Count}, said {_talk.Count}, homes {_frame?.Homes.Length}, bytes in {_visit.BytesIn}, gone {_visit.Gone ?? "no"}");
        GetTree().Quit(_begun && Friend != null && _visit.Gone == null ? 0 : 1);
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

    /// <summary>For trying it without hands, with a server started with --free-building yes and short hours: fences a house in and waits for what its people say and do.</summary>
    async Task Wayward(Func<double, Task> wait, Func<string, Task> snap)
    {
        ulong until = Time.GetTicksMsec() + 110_000; await wait(1); var tried = new HashSet<Point>(); int Stands() => _visit.Built.Values.Sum(b => b.Lot.Pieces.Count); bool Said(string what) => _told.Any(t => t.Contains(what)); bool Objects() => Said("shut the") || Said("further to the well");
        while (Time.GetTicksMsec() < until && !Objects())
        {
            var home = _frame!.Homes.Where(h => h.Design.Drawn && !tried.Contains(h.Place.At)).Select(h => h.Place.At).OrderBy(p => Map.Distance(p, MyPoint)).First(); tried.Add(home); int had = Stands(); double cx = Math.Floor(home.X / 2) * 2 + 1, cy = Math.Floor(home.Y / 2) * 2 + 1;
            foreach (var p in Round(MyPoint, home)) { _me.Goal = Main.V(p); for (int i = 0; i < 10 && Map.Distance(p, MyPoint) > 0.6 && _me.Goal != null; i++) await wait(0.05); } _me.Goal = null; if (Map.Distance(home, MyPoint) > 8) continue;
            for (int far = 3; far <= 4 && !Objects(); far++) for (int y = -far; y <= far && !Objects(); y++) for (int x = -far; x <= far && !Objects(); x++) if (Math.Max(Math.Abs(x), Math.Abs(y)) == far) { var q = new Point(cx + 2 * x, cy + 2 * y); if (Map.Distance(q, MyPoint) >= 13) continue; if (Math.Abs(x) == far) { _visit.PutUp(_visit.Who, "wall_timber", (float)q.X + Math.Sign(x), (float)-q.Y, 0, 0); await wait(0.12); } if (Math.Abs(y) == far) { _visit.PutUp(_visit.Who, "wall_timber", (float)q.X, (float)-q.Y - Math.Sign(y), 0, 0); await wait(0.12); } }
            await wait(0.5); GD.PrintErr($"wayward: {tried.Count} houses, {Stands() - had} walls up, told '{_told.LastOrDefault()}'");
        }
        await snap("1-laid"); int up = Stands(); await wait(3); _visit.Do("mine"); await wait(1); await snap("2-they-ask"); _visit.Do("close"); while (Time.GetTicksMsec() < until + 45_000 && !Said("pulled down")) await wait(0.3); await wait(0.3); await snap("3-pulled-down"); _visit.Do("mine"); await wait(0.8); await snap("4-you");
        GD.PrintErr($"wayward: {up} walls, {Stands()} left, told '{string.Join(" / ", _told)}', page '{string.Join(" | ", _visit.Page?.Lines.Select(l => l.Text) ?? Array.Empty<string>())}'");
    }

    /// <summary>Picks the first thing of a kind in the box that is open and agrees to it. Gives what it was.</summary>
    async Task<bool> FindWorker(Func<double, Task> wait, string label)
    {
        if (_visit.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Can && k.Label == label).Id is not { } find) return false;
        _visit.Do(find); await wait(0.6);
        var to = _visit.Stands.To;
        foreach (var p in Round(MyPoint, to).Append(to))
        {
            _me.Goal = Main.V(p);
            for (int i = 0; i < 30 && Map.Distance(p, MyPoint) > 0.6 && !SomebodyToAsk; i++) await wait(0.1);
        }
        _me.Goal = null; _visit.Do("use"); await wait(0.6);
        return _visit.Page?.Box != null;
    }

    async Task<string?> Agree(Func<double, Task> wait, string kind)
    {
        if (kind is "guestbed." or "cheer.")
        {
            string page = kind == "guestbed." ? "lodge:" : "evening:";
            if (_visit.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Id.StartsWith(page)).Id is not { } speak) return null;
            _visit.Do(speak); await wait(0.7);
        }
        if (_visit.Page?.Box?.Pledges.Where(p => p.Id.StartsWith(kind)).Select(p => p.Id).FirstOrDefault() is not { } id) return null;
        _visit.Do($"want:{id}"); await wait(0.7); if (kind == "dress.") { _visit.Do("even"); await wait(0.5); } if (_visit.Page?.Box is { Can: true } box) _visit.Do($"shake:{box.Stamp}"); await wait(0.7); return id;
    }

    /// <summary>For trying it without hands: walks up to whoever is nearest, whoever they are, and trades with them.</summary>
    async Task Gift(Func<double, Task> wait, Func<string, Task> snap)
    {
        ulong until = Time.GetTicksMsec() + 90_000; int frames = Engine.GetFramesDrawn(), tries = 0; await wait(1);       // by the clock on the wall: a slow machine draws few frames, and each counts for little
        while (Time.GetTicksMsec() < until && _visit.Page?.Box == null)
        {
            tries++;
            if (_visit.Page != null) { _visit.Do("close"); await wait(0.4); }
            if (_visit.Stands.Prompt.Contains("speak to")) { _me.Goal = null; await snap("1-prompt"); _visit.Do("use"); await wait(0.5); continue; }
var to = _visit.About.Values.Where(q => q.Does is not (Does.Walk or Does.Run) && !_frame!.Counters.Any(c => Map.Distance(c.At, new(q.X, q.Y)) < 9)).Select(q => new Point(q.X, q.Y)).OrderBy(q => Map.Distance(q, MyPoint)).Skip(tries % 3).Cast<Point?>().FirstOrDefault(); if (to == null) { await wait(0.3); continue; }
            foreach (var p in Round(MyPoint, to.Value).Append(to.Value)) { _me.Goal = Main.V(p); for (int i = 0; i < 12 && Map.Distance(p, MyPoint) > 0.6 && _me.Goal != null && Map.Distance(MyPoint, to.Value) > 1.4; i++) await wait(0.1); } _me.Goal = null; await wait(0.3);
        }
        await snap("2-box"); var box = _visit.Page?.Box; GD.PrintErr($"gift: {tries} tries, {Engine.GetFramesDrawn() - frames} frames, page {_visit.Page?.Title}, purse {_visit.Stands.Purse}, box {box}"); if (box == null) return;
        // With a household: one of what they have, and coins for it. With another player: something of one's own, and wait for them.
        if (box.Take) { if (box.Theirs.Length > 0) _visit.Do($"lift:{(int)box.Theirs[0].What}:2"); if (box.Pledges.Length > 0) _visit.Do($"want:{box.Pledges[0].Id}"); await wait(0.8); await snap("3-wanted"); _visit.Do("even"); } else { if (box.Yours.Length > 0) _visit.Do($"put:{(int)box.Yours[0].What}:1"); _visit.Do(_visit.Me % 2 == 0 ? "coins:25" : "coins:0"); await wait(8); }
        await wait(0.8); await snap("4-even"); if (_visit.Page?.Box is { Can: true } last) _visit.Do($"shake:{last.Stamp}"); await wait(0.3); await snap("5-agreed"); await wait(1.5); await snap("6-done"); GD.PrintErr($"gift: told '{string.Join(" / ", _told)}', purse {_visit.Stands.Purse}");
    }

    bool _blunders;
    /// <summary>Runs into, along, round and through the houses near by for a while, as nobody would who looks where they go. The server should never have to put them back.</summary>
    async Task Blunder(Func<double, Task> wait, Func<string, Task> snap)
    {
        GD.PrintErr("blunder: begins"); var dice = new Random(_visit.Me); int puts = 0, inside = 0, goals = 0; double went = 0; _visit.Put += at => { puts++; GD.PrintErr($"blunder: put back to {at.X:0.00} {at.Y:0.00}, feet {_me.Feet.Y:0.00}"); }; double until = _time + 45; var was = MyPoint; _blunders = true; int which = -1;
        while (_time < until)
        {
            var near = _frame!.Homes.Where(h => h.Design.Drawn).OrderBy(h => Map.Distance(h.Place.At, MyPoint)).Take(8).ToArray(); if (goals % 7 == 0) which = Array.IndexOf(_frame.Homes, near[dice.Next(near.Length)]); var home = _frame.Homes[which]; var at = home.Place.At; double turn = home.Place.Facing + Math.PI / 2, c = Math.Cos(turn), s = Math.Sin(turn); Vector3 On(double x, double z) => Main.V(new Point(at.X + x * c + z * s, at.Y + x * s - z * c));
            bool Inside() { var d = _me.Feet - Main.V(at); double lx = d.X * c - d.Z * s, lz = d.X * s + d.Z * c; return lx > home.Design.Left * 2 && lx < (home.Design.Left + home.Design.Wide) * 2 && lz is > 0 and < 4; } goals++;
            // Now and then up to the front door and in, or else anywhere at all about the house.
            if (dice.Next(3) > 0 && Architect.Draw(home.Design, out _).FirstOrDefault(p => p.Piece.Contains("_door") && Lots.FloorOf(p) == 0) is { Piece: not null } door) foreach (var (off, secs) in new[] { (2.2, 2.0), (0.3, 0.6), (-1.4, 0.6), (dice.NextDouble() * -2, 0.5), (dice.NextDouble() * -3, 0.5), (0.0, 0.7), (2.0, 0.6) }) { _me.Goal = On(door.X + (off < -1 ? dice.NextDouble() * 3 - 1.5 : 0), door.Z + off); for (double t = 0; t < secs && _me.Goal != null; t += 0.1) await wait(0.1); if (off == -1.4 && Inside()) { inside++; if (inside == 3 && DisplayServer.GetName() != "headless") await snap("in-a-house"); } }
            else { _me.Goal = On(dice.NextDouble() * 12 - 6, dice.NextDouble() * 12 - 6); for (double t = 0; t < 2.5 && _me.Goal != null; t += 0.1) await wait(0.1); }
            went += Map.Distance(was, MyPoint); was = MyPoint;
        }
        GD.PrintErr($"blunder: {goals} goals, {inside} times inside, {went:0} m, put back {puts} times");
    }

    /// <summary>Asks whoever is near about trolls near by, and says to those who mean to drive them off that this one comes too.</summary>
    async Task Trolls(Func<double, Task> wait, Func<string, Task> snap)
    {
        bool Offered(string start, out string id) { id = _visit.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Can && k.Id.StartsWith(start)).Id ?? ""; return id != ""; }
        if (!await AskAbout(wait) || !Offered("muster", out var trolls)) return; _visit.Do(trolls); await wait(0.7);
        await Agree(wait, "call."); await Agree(wait, "go."); await wait(5); await snap("5b-trolls");
    }

    /// <summary>For looking at hoods: put down among people in winter, sews one and puts it up, from close by, with a spear in hand, and from further off.</summary>
    async Task Hoods(Func<double, Task> wait, Func<string, Task> snap)
    {
        _visit.Do("carried"); await wait(0.5); _visit.Do("makehood"); await wait(0.5); _visit.Do("close"); _rig.Zoom(0.3f); await wait(2); await snap("1-down");
        _visit.Do("carried"); await wait(0.5); _visit.Do("hood"); await wait(0.5); _visit.Do("close"); await wait(1.5); await snap("2-up"); GD.PrintErr($"hoods: up {_visit.Stands.Hooded}, {_visit.Stands.Purse}");
        _visit.Do("arm"); await wait(1.5); await snap("3-armed"); _rig.Zoom(2.5f); await wait(2); await snap("4-further");
    }

    /// <summary>For trying it without hands: put down in a village with rough stone, land and a fine to pay, has the stone dressed, pays, and asks for somebody to work the land.</summary>
    async Task Hired(Func<double, Task> wait, Func<string, Task> snap)
    {
        async Task Speaks(string open, string page, string kind, string name)
        {
            bool Offers(string id) => _visit.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == id && k.Can)) == true;
            // What is owed is spoken of with whoever is near: a household that shuns its debtor says so at the door, anybody else when asked what is wanted.
            _visit.Do("close"); await wait(0.3); if (open == "use") await NearSomebody(wait); _visit.Do(open); await wait(0.8); if (open == "use" && !Offers(page) && Offers("jobs")) { _visit.Do("jobs"); await wait(0.8); }
            if (_visit.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id == page && k.Can)) != true) { GD.PrintErr($"hired: no {page} on {_visit.Page?.Title}: {string.Join(" | ", _visit.Page?.Lines.Select(l => l.Text) ?? Array.Empty<string>())}"); return; }
            _visit.Do(page); await wait(0.8); if (_visit.Page?.Box?.Pledges.FirstOrDefault(p => p.Id.StartsWith(kind)).Id is { } id) _visit.Do("want:" + id); await wait(0.8); await snap(name);
            if (_visit.Page?.Box is { Can: true } box) _visit.Do($"shake:{box.Stamp}"); await wait(1); GD.PrintErr($"hired: {name}, told '{_told.LastOrDefault()}', {_visit.Stands.Purse}");
        }
        await Speaks("use", "debts", "fine.", "1-fine");
        _visit.Do("close"); _visit.Do("mine"); await wait(0.8);
        if (await FindWorker(wait, "Find the mason")) { await snap("2-stone"); await Agree(wait, "dress."); }
        await Speaks("land", "hands", "fieldhand.", "3-hands");
    }

    /// <summary>
    /// Goes to the middle of the nearest village, asks whoever is there what is wanted, and takes what the village itself wants done, or else has the way
    /// shown to whoever wants the best paid work. Two who do it at once hear of the same.
    /// </summary>
    async Task Errand(Func<double, Task> wait, Func<string, Task> snap)
    {
        var well = _frame!.Works.Where(w => w.Plan == "well").OrderBy(w => Map.Distance(w.Place.At, MyPoint)).FirstOrDefault().Place.At; double from = Map.Distance(well, MyPoint); 
        var way = Round(MyPoint, well); int lost = 0; foreach (var p in way) { if (lost > 3) break; _me.Goal = Main.V(p); for (int i = 0; i < 30 && Map.Distance(p, MyPoint) > 0.5 && _me.Goal != null; i++) await wait(0.1); if (Map.Distance(p, MyPoint) > 1) lost++; }
        _me.Goal = null; await wait(0.5); string byWell = _visit.Stands.Prompt; bool asked = await AskAbout(wait); string prompt = _visit.Stands.Prompt;
        await snap("4-page"); string? job = await Agree(wait, "job."); string? shown = null; await wait(1);
        if (job == null && _visit.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Can && k.Id.StartsWith("seek:")) is { Id: not null } seek) { shown = seek.Label; _hud.Command!(seek.Id); await wait(1); }
        await snap("5-taken"); GD.Print($"online: well {from:0} m off, now {Map.Distance(well, MyPoint):0}, by it '{byWell}', asked {asked} at '{prompt}', page '{_visit.Page?.Title}', agreed '{job}', pressed '{shown}', told '{string.Join(" / ", _told)}', way '{_visit.Stands.Way}', purse '{_visit.Stands.Purse}'");
        await Trolls(wait, snap); if (OS.GetCmdlineUserArgs().Contains("--trolls")) return;
        _visit.Do("mine"); await wait(0.7); await snap("6-you"); _visit.Do("land"); await wait(0.7); await snap("7-land"); _visit.Do("shop"); await wait(0.7);
        // Farther and farther from the well, until there is room to begin a workshop.
        for (int i = 0; i < 8 && _visit.Page?.Lines.Any(l => l.Knobs.Any(k => k.Id.StartsWith("beginshop:"))) != true; i++) { double a = i * 2.4 + _visit.Me, r = 14 + i * 3; foreach (var p in Round(MyPoint, new(well.X + r * Math.Cos(a), well.Y + r * Math.Sin(a)))) { _me.Goal = Main.V(p); for (int k = 0; k < 20 && Map.Distance(p, MyPoint) > 0.6 && _me.Goal != null; k++) await wait(0.05); } await wait(1.1); }
        if (_visit.Page?.Lines.SelectMany(l => l.Knobs).FirstOrDefault(k => k.Can && k.Id.StartsWith("beginshop:")) is { Id: not null } begin) _visit.Do(begin.Id); await wait(1.5); await snap("8-workshop"); _visit.Do("close"); _visit.Do("use"); await wait(1.5); await snap("9-at-it");
        GD.Print($"online: things in sight {_visit.Things.Length}, busy {_visit.Stands.Doing}, prompt '{_visit.Stands.Prompt}', told '{string.Join(" / ", _told)}'");
    }
}
