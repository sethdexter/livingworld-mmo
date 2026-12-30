using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>
/// The door of the game: join somebody's land by its address, or open one of those kept here, or a new one. Whoever leaves a land stands here again.
/// </summary>
public partial class OnlineDoor : CanvasLayer
{
    /// <summary>Goes straight into the shared land without asking: one open in the same house if there is one, else this computer's own, opened.</summary>
    public bool Straight; double _looked;
    /// <summary>What has to be said to whoever comes back here, if anything went wrong.</summary>
    public string? Word;
    LineEdit _address = null!, _password = null!, _ours = null!; CheckBox _far = null!; static string _tried = ""; Label _says = null!; Button _join = null!; readonly List<Button> _open = new(); bool _waits; Nearby? _nearby; VBoxContainer _found = null!; IReadOnlyList<OpenLand>? _shown;
    static string LastFile => ProjectSettings.GlobalizePath("user://online/last.address");

    public override void _Ready()
    {
        Layer = 50;
        var dim = new ColorRect { Color = new Color(0.035f, 0.032f, 0.028f), Theme = RealmHud.NewLook() }; dim.SetAnchorsPreset(Control.LayoutPreset.FullRect); AddChild(dim);
        var mid = new CenterContainer(); mid.SetAnchorsPreset(Control.LayoutPreset.FullRect); dim.AddChild(mid);
        var panel = new PanelContainer(); panel.AddThemeStyleboxOverride("panel", RealmHud.Board); mid.AddChild(panel); var all = new VBoxContainer { CustomMinimumSize = new Vector2(560, 0) }; all.AddThemeConstantOverride("separation", 6); panel.AddChild(all);
        Label Say(string text, int size, Container into) { var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(560, 0) }; l.AddThemeFontSizeOverride("font_size", size); into.AddChild(l); return l; }
        Button Press(string text, Action does, Container into) { var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None }; b.Pressed += does; into.AddChild(b); return b; }

        Say("Play with others", 28, all);
        Say("Join a land that somebody has opened. Those open in your own house are listed here by themselves. For any other, ask for its address.", 17, all);
        var row = new HBoxContainer(); all.AddChild(row);
        _address = new LineEdit { PlaceholderText = "192.168.1.20", MaxLength = 200, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Text = File.Exists(LastFile) ? File.ReadAllText(LastFile).Trim() : "" }; row.AddChild(_address);
        LineEdit Password(string hint, string now, Container into) { var e = new LineEdit { PlaceholderText = hint, MaxLength = Protocol.PasswordAtMost, Text = now, CustomMinimumSize = new Vector2(190, 0) }; into.AddChild(e); return e; }
        _password = Password("Password, if it has one", _tried, row); _password.TextSubmitted += _ => Join();
        _address.TextSubmitted += _ => Join(); _join = Press("Join", Join, row);
        _found = new VBoxContainer(); all.AddChild(_found); try { _nearby = new(); } catch (Exception e) { GD.PrintErr(e); }
        all.AddChild(new HSeparator());
        Say("Or open a land here to others, and go in.", 17, all);
        Say(OnlineMain.HowToReach(), 15, all);
        var ask = new HBoxContainer(); all.AddChild(ask); ask.AddChild(new Label { Text = "Only those who know this password can come in:" }); _ours = Password("nobody is asked", Sharing.Password, ask); _ours.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _far = new CheckBox { Text = FarOff, FocusMode = Control.FocusModeEnum.None }; all.AddChild(_far); _far.Toggled += on => _far.Text = on ? "Let friends in from the internet too: yes" : FarOff;
        Say($"The game then asks your router to let UDP port {Protocol.Port} through to this computer, and to shut it again when you leave. It needs a password. Anybody on the internet could knock there while your land is open.", 15, all);
        // shortcut: only the four last played are listed, make it a page of its own when somebody keeps more.
        foreach (string file in Sharing.Lands.Take(4)) _open.Add(Press(AsLeft(file), () => { if (Guarded()) { Wait(); Sharing.Start(file, _far.ButtonPressed); } }, all));
        _open.Add(Press(NewLand, () => { if (Guarded()) { Wait(); Sharing.StartNew(_far.ButtonPressed); } }, all));
        all.AddChild(new HSeparator()); _says = Say("", 17, all); _says.Visible = false; if (Word is { } word) Tell(word);
        if (Sharing.Lands.Select(Host.NotesOf).Where(File.Exists).OrderByDescending(File.GetLastWriteTime).FirstOrDefault() is { } notes) Press("Read what players have noted down", () => { if (OS.ShellOpen(notes) != Error.Ok) Tell("The notes are in " + notes); }, all);
        Press("Leave the game", () => { Sharing.Stop(); GetTree().Quit(); }, all);
        Say(OnlineMain.BuildStamp, 13, all);
    }

    void Tell(string text) { if (_says.Text == text) return; _says.Text = text; _says.Visible = text != ""; }
    void Join()
    {
        if (_waits) return; if (!Address.Read(_address.Text, out string host, out int port)) { Tell("That is not an address. It looks like 192.168.1.20, or 192.168.1.20:24610."); return; }
        try { Directory.CreateDirectory(Path.GetDirectoryName(LastFile)!); File.WriteAllText(LastFile, _address.Text.Trim()); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PrintErr(e); }
        Go(host, port, _tried = _password.Text.Trim());
    }
    void Wait() { Still(true); try { Sharing.Password = _ours.Text; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PrintErr(e); } Tell("The land is being made ready…"); }
    void Still(bool waits) => _open.ForEach(b => b.Disabled = _waits = _join.Disabled = waits);
    public const string NewLand = "Start a new land: another island (it grows for sixteen years first, which takes a few minutes)";
    public static string AsLeft(string file) => $"Open the shared land you left on {Sharing.Left(file).ToString("d MMMM, HH:mm", System.Globalization.CultureInfo.InvariantCulture)}";
    const string FarOff = "Let friends in from the internet too: no";
    /// <summary>A land that the whole internet can knock at has a password, or is not opened.</summary>
    bool Guarded() { if (!_far.ButtonPressed || _ours.Text.Trim() != "") return true; Tell("To let friends in from the internet, first set a password, and tell it only to them."); return false; }
    void Go(string host, int port, string password)
    {
        GetTree().Root.CallDeferred(Node.MethodName.AddChild, new OnlineMain { Name = "Online", To = (host, port, password) }); QueueFree();
    }

    public override void _ExitTree() => _nearby?.Dispose();
    /// <summary>The window is shut just as a land has opened: it is saved first.</summary>
    public override void _Notification(int what) { if (what == NotificationWMCloseRequest) Sharing.Stop(); }
    /// <summary>The lands open in the same house, each with a button of its own.</summary>
    void List()
    {
        if (_nearby == null || _shown == _nearby.Lands) return; _shown = _nearby.Lands; foreach (var old in _found.GetChildren()) { _found.RemoveChild(old); old.QueueFree(); }
        foreach (var l in _shown)
        {
            var b = new Button { Text = $"Join the land at {l.Host}: year {l.Year}, {(l.Here == 0 ? "nobody" : l.Here.ToString("N0"))} there now" + (l.Fits ? "" : " (another version of the game)"), Disabled = !l.Fits || _waits, FocusMode = Control.FocusModeEnum.None };
            b.Pressed += () => { if (!_waits) Go(l.Host, l.Port, _tried = _password.Text.Trim()); }; _found.AddChild(b);
        }
    }

    public override void _Process(double delta)
    {
        _nearby?.Step(delta); List();
        if (Straight && Fresh) { Straight = false; Wait(); Sharing.StartNew(years: OS.GetCmdlineUserArgs() is [_, "--years", var years] ? int.Parse(years) : 16); }
        if (Straight && !_waits)
        {
            if (_nearby?.Lands.Where(l => l.Fits).ToList() is { Count: > 0 } fit) { var l = fit[0]; Straight = false; GD.Print("Straight in: joining a land open in this house."); Go(l.Host, l.Port, _tried); return; }
            if ((_looked += delta) > 2)
            {
                Straight = false; string? last = Sharing.Lands.FirstOrDefault(); GD.Print($"Straight in: opening this computer's land (one kept {last != null})."); Wait();
                if (last != null) Sharing.Start(last); else Sharing.StartNew();
            }
        }
        if (!_waits) return;
        if (Sharing.Failed is { } why) { Still(false); Tell(why); return; }
        if (Sharing.Open) { _waits = false; Go("127.0.0.1", Protocol.Port, Sharing.Password); return; }
        if (Sharing.Says != "") Tell(Sharing.Says + " You go in as soon as it is ready.");
    }
    /// <summary>The game was started plainly, as anybody starts it: then it goes straight into a shared land.</summary>
    public static bool Plain => OS.GetCmdlineUserArgs().Length == 0 || Fresh;
    /// <summary>"Start a new land.cmd", and with "--years 100" "Start a land 100 years in.cmd": as a plain start, but into a land that has never been. Those that are kept stay as they are.</summary>
    static bool Fresh => OS.GetCmdlineUserArgs() is ["--new-land"] or ["--new-land", "--years", _];
}

public partial class OnlineMain
{
    /// <summary>Where to go, when it was chosen in the game and not on the command line.</summary>
    public (string Host, int Port, string Password)? To;
    Button _away = null!; double _sure = -1; Button _copy = null!; string? _outside; bool _toldOfRouter; readonly string _openHere = Address.Here() is { Length: > 0 } here ? $"Open to others at {here[0]}" : "Open to others, but this computer is on no network";
    string _openAt => _openHere + (Sharing.Router is not { } r ? "" : r.Outside is { } out_ ? $"\nFrom the internet at {out_}" : r.Known ? "\nNot open to the internet" : "\nAsking your router…");
    /// <summary>Says once what has come of asking the router, and offers the address to be sent to friends.</summary>
    void Outside()
    {
        var r = Sharing.Router; string? now = r?.Outside; if (now != _outside) { _outside = now; _copy.Visible = now != null; }
        if (_toldOfRouter || r is not { Known: true }) return; _toldOfRouter = true; _hud.Flash(r.Says + (now != null ? $" They join at {now} with your password." : ""));
    }

    /// <summary>When this game was built and which version it speaks, so that anybody can see whether the newest has arrived.</summary>
    public static readonly string BuildStamp = BuiltOn();
    static string BuiltOn() { string version = "version " + Protocol.Key.Split(' ')[1]; try { return $"Build of {System.IO.File.GetLastWriteTime(OS.GetExecutablePath()):d MMM HH:mm}, {version}"; } catch (Exception) { return version; } }

    /// <summary>What to tell others so that they can come.</summary>
    public static string HowToReach()
    {
        var here = Address.Here();
        return (here.Length == 0 ? "This computer is on no network, so nobody else can reach it." : $"Others in the same house join at {here[0]}{(here.Length > 1 ? $" (or {string.Join(", ", here.Skip(1).Take(2))})" : "")}.") + $" Windows may ask whether the game may use the network: allow it, or nobody can come in.";
    }

    public const string Leave = "Leave this land";
    /// <summary>The button that leads back to the door. It asks once more if others would be sent away by it.</summary>
    void AddAway(Control root)
    {
        _away = new Button { Text = Leave, FocusMode = Control.FocusModeEnum.None, Theme = _hud.Look }; root.AddChild(_away);
        _away.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, 14); _away.GrowHorizontal = _away.GrowVertical = Control.GrowDirection.Begin;
        _away.OffsetTop -= 34; _away.OffsetBottom -= 34;       // above the line that says which key does what
        _copy = new Button { Text = "Copy the address for friends", FocusMode = Control.FocusModeEnum.None, Theme = _hud.Look, Visible = false }; root.AddChild(_copy);
        _copy.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, 14); _copy.GrowHorizontal = _copy.GrowVertical = Control.GrowDirection.Begin; _copy.OffsetTop -= 80; _copy.OffsetBottom -= 80;
        _copy.Pressed += () => { if (_outside is { } at) { DisplayServer.ClipboardSet(at); _hud.Flash($"{at} is copied. Paste it to your friends, and tell them the password."); } };
        _away.Pressed += () => { if (Sharing.Runs && _begun && _time > _sure) { _sure = _time + 6; _hud.Flash("This shuts your land to everybody who is in it. It is saved. Press again to go."); return; } ToTheDoor(); };
    }
    /// <summary>Another land is at this address than the last time. Only the player can know whether their friend has opened another.</summary>
    void AddAnyway()
    {
        var b = new Button { Text = "Join it all the same", FocusMode = Control.FocusModeEnum.None, Theme = _hud.Look }; _wait.GetParent().AddChild(b);
        b.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center); b.GrowHorizontal = Control.GrowDirection.Both; b.OffsetTop += 130; b.OffsetBottom += 130;
        b.Pressed += () => { SetProcess(false); _visit.Dispose(); GetParent().AddChild(new OnlineMain { Name = "Online again", To = To, Anyway = true }); QueueFree(); };
    }
    void ToTheDoor()
    {
        SetProcess(false); _visit.Dispose(); string? word = Sharing.Stop();
        GetTree().Root.CallDeferred(Node.MethodName.AddChild, new OnlineDoor { Name = "Door", Word = word }); QueueFree();
    }
    /// <summary>The window is being shut: the land that was opened to others is saved first.</summary>
    public override void _Notification(int what) { if (what == NotificationWMCloseRequest && Sharing.Runs) Sharing.Stop(); else if (what == NotificationWMMouseExit) _pointerIn = false; else if (what == NotificationWMMouseEnter) _pointerIn = true; }
}

/// <summary>For trying the page without hands ("--together folder"): opens a land to others from the page, goes in, comes back, and says what it saw. With "--join address" it joins there instead (or, with "found", the first one listed), and with "--closes" it shuts the window while the land is open. "--new" starts a new land though others are kept.</summary>
public partial class DoorRun : Node
{
    public required string Dir; public string? Join; public bool Closes, Far, New; public string Password = "";
    public override async void _Ready()
    {
        Dir = Path.GetFullPath(Dir); Directory.CreateDirectory(Dir); bool well = true;
        async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
        async Task Snap(string name) { if (DisplayServer.GetName() == "headless") return; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(Dir, name + ".jpg"), 0.9f); }
        async Task<T?> Until<T>(Func<T?> what, double s) where T : class { for (ulong end = Time.GetTicksMsec() + (ulong)(s * 1000); Time.GetTicksMsec() < end;) { if (what() is { } got) return got; await Wait(0.2); } return null; }
        T? Find<T>(Node from, Func<T, bool>? fits = null) where T : Node => from.GetChildren().Select(c => c is T t && !c.IsQueuedForDeletion() && (fits == null || fits(t)) ? t : Find(c, fits)).FirstOrDefault(c => c != null);
        void Check(bool ok, string what) { well &= ok; GD.Print($"together: {(ok ? "ok  " : "FAIL")} {what}"); }
        Button? Knob(string text) => Find<Button>(GetTree().Root, b => b.Text == text && b.IsVisibleInTree());
        void Hit(string text) { var b = Knob(text); Check(b != null, $"the button \"{text}\" is there"); b?.EmitSignal(BaseButton.SignalName.Pressed); }

        async Task<OnlineDoor?> Door() { var d = await Until(() => Find<OnlineDoor>(GetTree().Root), 60); await Wait(1); return d; }
        Check(await Door() != null, "the door is there"); int lands = Sharing.Lands.Count; await Snap("1-door");
        Find<LineEdit>(Find<OnlineDoor>(GetTree().Root)!)!.Text = "my friend"; Hit("Join"); await Wait(0.5); await Snap("3-not-an-address"); Check(Find<OnlineMain>(GetTree().Root) == null, "words that are no address lead nowhere");
        if (Join != null)
        {
            if (Join == "found") { var row = await Until(() => Find<Button>(GetTree().Root, b => b.Text.StartsWith("Join the land at")), 15); Check(row != null, $"an open land is listed: {row?.Text}"); await Snap("2-found"); if (row != null) Hit(row.Text); }
            else { Find<LineEdit>(Find<OnlineDoor>(GetTree().Root)!)!.Text = Join; Hit("Join"); }
            if (Password != "")
            {
                // The first time without it. Whoever is turned away goes back to the door, and tries again with it.
                var shut = await Until(() => Find<OnlineMain>(GetTree().Root, o => o.Away != null), 60); Check(shut?.Away?.Contains("asks for a password") == true, $"turned away: {shut?.Away}"); await Snap("3-turned-away"); Hit(OnlineMain.Leave);
                await Door(); Find<LineEdit>(Find<OnlineDoor>(GetTree().Root)!, e => e.PlaceholderText.StartsWith("Password"))!.Text = Password; await Wait(3); await Snap("3-with-it");
                Hit(Join == "found" ? Find<Button>(GetTree().Root, b => b.Text.StartsWith("Join the land at"))?.Text ?? "Join" : "Join");
            }
            await Until(() => Find<OnlineMain>(GetTree().Root, o => o.In || o.Away != null), 60);
            if (Knob("Join it all the same") != null) { await Wait(0.5); await Snap("3-another-land"); Hit("Join it all the same"); }
            var guest = await Until(() => Find<OnlineMain>(GetTree().Root, o => o.In), 60); Check(guest != null && !Sharing.Runs, $"joined at {Join}"); await Wait(3); await Snap("4-joined");
            Hit(OnlineMain.Leave); Check(await Door() != null, "back at the door at one press"); GetTree().Quit(well ? 0 : 1); return;
        }
        if (Password != "") Find<LineEdit>(Find<OnlineDoor>(GetTree().Root)!, e => e.PlaceholderText == "nobody is asked")!.Text = Password;
        if (Far)
        {
            Find<CheckBox>(Find<OnlineDoor>(GetTree().Root)!)!.ButtonPressed = true; string was_ = Password; var ours = Find<LineEdit>(Find<OnlineDoor>(GetTree().Root)!, e => e.PlaceholderText == "nobody is asked")!; ours.Text = "";
            Hit(OnlineDoor.NewLand); await Wait(0.5); await Snap("3-wants-a-password"); Check(!Sharing.Runs, "without a password it is not opened to the internet"); ours.Text = was_;
        }
        Hit(!New && Sharing.Lands.FirstOrDefault() is { } last ? OnlineDoor.AsLeft(last) : OnlineDoor.NewLand); await Wait(4); await Snap("4-made-ready");
        var there = await Until(() => Find<OnlineMain>(GetTree().Root, o => o.In), 420); Check(there != null, "the player is in the shared land"); await Wait(3); await Snap("5-shared");
        if (Password != "") { using var stranger = new Visit("127.0.0.1"); for (int i = 0; i < 100 && stranger.Gone == null && stranger.Now == null; i++) { stranger.Step(0.1); await Wait(0.1); } Check(stranger.Gone?.Contains("password") == true, $"a stranger without it hears: {stranger.Gone}"); }
        if (Far) { await Until(() => Sharing.Router is { Known: true } r ? r : null, 15); await Wait(0.5); await Snap("5-from-the-internet"); Check(Sharing.Router?.Outside != null, $"friends join at {Sharing.Router?.Outside}: {Sharing.Router?.Says}"); Hit("Copy the address for friends"); await Wait(0.5); await Snap("5-copied"); }
        if (there != null && Closes) { GD.Print($"together: the window is shut at {DateTime.Now:HH:mm:ss}"); GetTree().Root.PropagateNotification((int)NotificationWMCloseRequest); Check(!Sharing.Runs, "shutting the window shuts the server"); GetTree().Quit(well ? 0 : 1); return; }
        if (there != null) { Hit(OnlineMain.Leave); await Wait(1); Check(IsInstanceValid(there) && Sharing.Open, "one press only warns"); await Snap("6-sure"); Hit(OnlineMain.Leave); }
        Check(await Door() != null && !Sharing.Runs, "back at the door, with the server shut"); Check(Sharing.Lands.Count == lands + (New || lands == 0 ? 1 : 0), $"the shared land is saved: {string.Join(", ", Sharing.Lands.Select(Path.GetFileName))}"); await Snap("7-door");
        GetTree().Quit(well ? 0 : 1);
    }
}
public partial class OnlineMain { public string? Away => _visit.Gone; public bool In => _begun && _visit.Gone == null; }
