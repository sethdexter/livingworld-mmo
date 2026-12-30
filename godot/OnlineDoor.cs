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
/// The page "Play with others": join somebody's land by its address, or open one of your own to others. While it is up, the land
/// behind it stands still; that land is saved before the player goes anywhere, and is there again when they come back.
/// </summary>
public partial class OnlineDoor : CanvasLayer
{
    public required Theme Look; public required RealmMain Behind;
    /// <summary>Goes straight into the shared land without asking: one open in the same house if there is one, else this computer's own, opened. Kept says the land behind is a saved one.</summary>
    public bool Straight, Kept; double _looked;
    LineEdit _address = null!, _password = null!, _ours = null!; CheckBox _far = null!; static string _tried = ""; Label _says = null!; Button _join = null!, _own = null!; readonly List<Button> _open = new(); bool _waits; Nearby? _nearby; VBoxContainer _found = null!; IReadOnlyList<OpenLand>? _shown;
    static string LastFile => ProjectSettings.GlobalizePath("user://online/last.address");

    public override void _Ready()
    {
        Layer = 50; Behind.ProcessMode = ProcessModeEnum.Disabled;
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.6f), Theme = Look }; dim.SetAnchorsPreset(Control.LayoutPreset.FullRect); AddChild(dim);
        var mid = new CenterContainer(); mid.SetAnchorsPreset(Control.LayoutPreset.FullRect); dim.AddChild(mid);
        var panel = new PanelContainer(); mid.AddChild(panel); var all = new VBoxContainer { CustomMinimumSize = new Vector2(560, 0) }; all.AddThemeConstantOverride("separation", 10); panel.AddChild(all);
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
        bool copied = Carrying.Is(Sharing.CopyOf(Behind.Seed));
        Say(copied ? "Or open a land of your own to others. The copy of this one that you have shared goes on as it was left." : "Or open a land of your own to others. This one is copied first, with you and all you have built in it: what you do there together stays in the copy, and this land waits as it is.", 17, all);
        Say(OnlineMain.HowToReach(), 15, all);
        var ask = new HBoxContainer(); all.AddChild(ask); ask.AddChild(new Label { Text = "Only those who know this password can come in:" }); _ours = Password("nobody is asked", Sharing.Password, ask); _ours.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _far = new CheckBox { Text = FarOff, FocusMode = Control.FocusModeEnum.None }; all.AddChild(_far); _far.Toggled += on => _far.Text = on ? "Let friends in from the internet too: yes" : FarOff;
        Say($"The game then asks your router to let UDP port {Protocol.Port} through to this computer, and to shut it again when you leave. It needs a password. Anybody on the internet could knock there while your land is open.", 15, all);
        _own = Press(copied ? "Open the copy of this land" : "Open this land to others", OpenThis, all);
        // shortcut: only the three last played are listed, make it a page of its own when somebody keeps more.
        foreach (string file in Sharing.Lands.Take(3)) _open.Add(Press(AsLeft(file), () => { if (Guarded()) { Wait(); Sharing.Start(file, null, _far.ButtonPressed); } }, all));
        _open.Add(Press(NewLand, () => { if (Guarded()) { Wait(); Sharing.StartNew(_far.ButtonPressed); } }, all));
        all.AddChild(new HSeparator()); _says = Say("", 17, all); _says.Visible = false;
        if (Sharing.Lands.Append(Sharing.CopyOf(Behind.Seed)).Select(Host.NotesOf).Where(File.Exists).OrderByDescending(File.GetLastWriteTime).FirstOrDefault() is { } notes) Press("Read what players have noted down", () => { if (OS.ShellOpen(notes) != Error.Ok) Tell("The notes are in " + notes); }, all);
        // Started plainly, the one way out of the shared land says what it leads to: a land alone, with its clock in one's own hand.
        if (Plain) Press("A land on your own, to watch and test: pause it, speed it up, follow anybody", () => { var land = Behind; bool kept = Kept; Back(); land.Alone(kept); }, all); else Press("Back", Back, all);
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
    void Still(bool waits) => _open.ForEach(b => b.Disabled = _waits = _own.Disabled = _join.Disabled = waits);
    public const string NewLand = "Start a new land: another island (it grows for sixteen years first, which takes a few minutes)";
    public static string AsLeft(string file) => $"Open the shared land you left on {Sharing.Left(file).ToString("d MMMM, HH:mm", System.Globalization.CultureInfo.InvariantCulture)}";
    const string FarOff = "Let friends in from the internet too: no";
    /// <summary>A land that the whole internet can knock at has a password, or is not opened.</summary>
    bool Guarded() { if (!_far.ButtonPressed || _ours.Text.Trim() != "") return true; Tell("To let friends in from the internet, first set a password, and tell it only to them."); return false; }
    void OpenThis()
    {
        if (!Guarded()) return; string to = Sharing.CopyOf(Behind.Seed); if (Carrying.Is(to)) { Wait(); Sharing.Start(to, null, _far.ButtonPressed); return; }
        if (!Behind.KeepAsItIs(out string land, out string? built)) { Tell(NotSaved); return; }
        string me = OnlineMain.SecretHere(); Wait(); Sharing.Start(to, () => Carrying.Copy(land, built, me, to), _far.ButtonPressed);
    }
    const string NotSaved = "Your own land could not be saved, so it stays open. See the log.";
    void Back() { if (_waits) Sharing.Stop(); Behind.ProcessMode = ProcessModeEnum.Inherit; QueueFree(); }
    void Go(string host, int port, string password)
    {
        if (!Behind.LeaveFor(new OnlineMain { Name = "Online", To = (host, port, password) })) { Tell(NotSaved); Still(false); return; }
        Alone = false;
        QueueFree();
    }

    public override void _ExitTree() => _nearby?.Dispose();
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
        if (Straight && Fresh) { Straight = false; Wait(); Sharing.StartNew(); }
        if (Straight && !_waits)
        {
            if (_nearby?.Lands.Where(l => l.Fits).ToList() is { Count: > 0 } fit) { var l = fit[0]; Straight = false; GD.Print("Straight in: joining a land open in this house."); Go(l.Host, l.Port, _tried); return; }
            if ((_looked += delta) > 2)
            {
                Straight = false; string copy = Sharing.CopyOf(Behind.Seed); string? last = Sharing.Lands.FirstOrDefault(); bool c = Carrying.Is(copy), k = last != null; GD.Print($"Straight in: opening this computer's land (copy kept {c}, shared kept {k}, saved land {Kept}).");
                if (last != null && (!c || Sharing.Left(last) > Sharing.Left(copy))) { Wait(); Sharing.Start(last); } else if (!c && !Kept) { Wait(); Sharing.StartNew(); } else OpenThis();
            }
        }
        if (!_waits) return;
        if (Sharing.Failed is { } why) { Still(false); Tell(why); return; }
        if (Sharing.Open) { _waits = false; Go("127.0.0.1", Protocol.Port, Sharing.Password); return; }
        if (Sharing.Says != "") Tell(Sharing.Says + " You go in as soon as it is ready.");
    }
    public override void _UnhandledInput(InputEvent e) { if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) { if (!Plain) Back(); GetViewport().SetInputAsHandled(); } }
    /// <summary>The game was started plainly, as anybody starts it: then there is only the shared land, and no way from here into a land played alone.</summary>
    public static bool Plain => OS.GetCmdlineUserArgs().Length == 0 || Fresh;
    /// <summary>"Start a new land.cmd": as a plain start, but into a land that has never been. Those that are kept stay as they are.</summary>
    static bool Fresh => OS.GetCmdlineUserArgs() is ["--new-land"];
    /// <summary>They chose, at this door, a land of their own to watch: until they go into a shared land again, leaving a land does not lead back here.</summary>
    public static bool Alone;
}

public partial class RealmMain
{
    /// <summary>Puts up the page for playing with others.</summary>
    void Together(bool straight = false, bool kept = false) => GetTree().Root.AddChild(new OnlineDoor { Name = "Door", Look = _hud.Look, Behind = this, Straight = straight, Kept = kept });

    public int Seed => _seed;
    /// <summary>Saves this land and stays in it, and says where it is, and what is built by hand in it. False if it could not be saved, or is one that is not kept.</summary>
    public bool KeepAsItIs(out string land, out string? built)
    {
        land = LandFile; built = null; if (!_keeps || _broken || !KeepNow()) return false; _gone = false; _hud.SetWaiting(false);
        if (Godot.FileAccess.FileExists(BuiltFile)) built = Godot.FileAccess.GetFileAsString(BuiltFile); return true;
    }

    /// <summary>Saves this land and goes over to somewhere else. The land is the one that <see cref="Home"/> opens again. False if it could not be saved.</summary>
    public bool LeaveFor(Node3D there)
    {
        if (!KeepNow()) { there.Free(); return false; } if (_keeps) _openNext = LandFile;
        GetTree().Root.CallDeferred(Node.MethodName.AddChild, there); QueueFree(); return true;
    }
    /// <summary>The player's own land, as it was left.</summary>
    public static RealmMain Home(string? word) { _openNext ??= Lands().FirstOrDefault(); return new RealmMain { Name = "Home" + Time.GetTicksMsec(), _told = word }; }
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

    /// <summary>What the player is known by at a server of their own.</summary>
    public static string SecretHere() { var args = OS.GetCmdlineUserArgs(); int at = Array.IndexOf(args, "--as"); return new KnownLands(Kept, at >= 0 && at + 1 < args.Length ? args[at + 1] : "first", "127.0.0.1", Protocol.Port).Here(); }

    /// <summary>What to tell others so that they can come.</summary>
    public static string HowToReach()
    {
        var here = Address.Here();
        return (here.Length == 0 ? "This computer is on no network, so nobody else can reach it." : $"Others in the same house join at {here[0]}{(here.Length > 1 ? $" (or {string.Join(", ", here.Skip(1).Take(2))})" : "")}.") + $" Windows may ask whether the game may use the network: allow it, or nobody can come in.";
    }

    /// <summary>The button that leads home again. It asks once more if others would be sent away by it.</summary>
    void AddAway(Control root)
    {
        _away = new Button { Text = OnlineDoor.Plain ? "Leave this land" : "Back to your own land", FocusMode = Control.FocusModeEnum.None, Theme = _hud.Look }; root.AddChild(_away);
        _away.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, 14); _away.GrowHorizontal = _away.GrowVertical = Control.GrowDirection.Begin;
        _away.OffsetTop -= 34; _away.OffsetBottom -= 34;       // above the line that says which key does what
        _copy = new Button { Text = "Copy the address for friends", FocusMode = Control.FocusModeEnum.None, Theme = _hud.Look, Visible = false }; root.AddChild(_copy);
        _copy.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, 14); _copy.GrowHorizontal = _copy.GrowVertical = Control.GrowDirection.Begin; _copy.OffsetTop -= 80; _copy.OffsetBottom -= 80;
        _copy.Pressed += () => { if (_outside is { } at) { DisplayServer.ClipboardSet(at); _hud.Flash($"{at} is copied. Paste it to your friends, and tell them the password."); } };
        _away.Pressed += () => { if (Sharing.Runs && _begun && _time > _sure) { _sure = _time + 6; _hud.Flash("This shuts your land to everybody who is in it. It is saved. Press again to go."); return; } GoHome(); };
    }
    /// <summary>Another land is at this address than the last time. Only the player can know whether their friend has opened another.</summary>
    void AddAnyway()
    {
        var b = new Button { Text = "Join it all the same", FocusMode = Control.FocusModeEnum.None, Theme = _hud.Look }; _wait.GetParent().AddChild(b);
        b.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center); b.GrowHorizontal = Control.GrowDirection.Both; b.OffsetTop += 130; b.OffsetBottom += 130;
        b.Pressed += () => { SetProcess(false); _visit.Dispose(); GetParent().AddChild(new OnlineMain { Name = "Online again", To = To, Anyway = true }); QueueFree(); };
    }
    void GoHome()
    {
        SetProcess(false); _visit.Dispose(); string? word = Sharing.Stop();
        GetTree().Root.CallDeferred(Node.MethodName.AddChild, RealmMain.Home(word)); QueueFree();
    }
    /// <summary>The window is being shut: the land that was opened to others is saved first.</summary>
    public override void _Notification(int what) { if (what == NotificationWMCloseRequest && Sharing.Runs) Sharing.Stop(); else if (what == NotificationWMMouseExit) _pointerIn = false; else if (what == NotificationWMMouseEnter) _pointerIn = true; }
}

/// <summary>For trying the page without hands ("--together folder"): opens a land to others from the page, goes in, comes home, and says what it saw. With "--join address" it joins there instead (or, with "found", the first one listed), and with "--closes" it shuts the window while the land is open. "--own" opens the land played alone, with a house in it; "--new" starts a new land though others are kept.</summary>
public partial class DoorRun : Node
{
    public required string Dir; public string? Join; public bool Closes, Own, Far, New; public string Password = "";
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

        var home = await Until(() => Find<RealmMain>(GetTree().Root), 60); await Wait(2); if (Own && !Carrying.Is(Sharing.CopyOf(home!.Seed))) { home.TryHouse(); await Wait(3); } string was = home!.Where; int lands = Sharing.Lands.Count; await Snap("1-own-land"); string home_ = Own ? home.Has : "";
        Hit("Play with others"); await Wait(1); await Snap("2-page");
        Find<LineEdit>(Find<OnlineDoor>(GetTree().Root)!)!.Text = "my friend"; Hit("Join"); await Wait(0.5); await Snap("3-not-an-address"); Check(Find<OnlineMain>(GetTree().Root) == null, "words that are no address lead nowhere");
        if (Join != null)
        {
            if (Join == "found") { var row = await Until(() => Find<Button>(GetTree().Root, b => b.Text.StartsWith("Join the land at")), 15); Check(row != null, $"an open land is listed: {row?.Text}"); await Snap("2-found"); if (row != null) Hit(row.Text); }
            else { Find<LineEdit>(Find<OnlineDoor>(GetTree().Root)!)!.Text = Join; Hit("Join"); }
            if (Password != "")
            {
                // The first time without it. Whoever is turned away goes home, and tries again with it.
                var shut = await Until(() => Find<OnlineMain>(GetTree().Root, o => o.Away != null), 60); Check(shut?.Away?.Contains("asks for a password") == true, $"turned away: {shut?.Away}"); await Snap("3-turned-away"); Hit("Back to your own land");
                await Until(() => Find<RealmMain>(GetTree().Root), 60); await Wait(2); Hit("Play with others"); await Wait(1); Find<LineEdit>(Find<OnlineDoor>(GetTree().Root)!, e => e.PlaceholderText.StartsWith("Password"))!.Text = Password; await Wait(3); await Snap("3-with-it");
                Hit(Join == "found" ? Find<Button>(GetTree().Root, b => b.Text.StartsWith("Join the land at"))?.Text ?? "Join" : "Join");
            }
            await Until(() => Find<OnlineMain>(GetTree().Root, o => o.In || o.Away != null), 60);
            if (Knob("Join it all the same") != null) { await Wait(0.5); await Snap("3-another-land"); Hit("Join it all the same"); }
            var guest = await Until(() => Find<OnlineMain>(GetTree().Root, o => o.In), 60); Check(guest != null && !Sharing.Runs, $"joined at {Join}"); await Wait(3); await Snap("4-joined");
            Hit("Back to your own land"); Check(await Until(() => Find<RealmMain>(GetTree().Root), 60) is { } own && own.Where == was, "home again at one press"); GetTree().Quit(well ? 0 : 1); return;
        }
        Check(home.Where == was, "the land behind stands still"); if (Own && Password != "") Find<LineEdit>(Find<OnlineDoor>(GetTree().Root)!, e => e.PlaceholderText == "nobody is asked")!.Text = Password;
        if (Far)
        {
            Find<CheckBox>(Find<OnlineDoor>(GetTree().Root)!)!.ButtonPressed = true; string was_ = Password; var ours = Find<LineEdit>(Find<OnlineDoor>(GetTree().Root)!, e => e.PlaceholderText == "nobody is asked")!; ours.Text = "";
            Hit(Own ? "Open this land to others" : OnlineDoor.NewLand); await Wait(0.5); await Snap("3-wants-a-password"); Check(!Sharing.Runs, "without a password it is not opened to the internet"); ours.Text = was_;
        }
        if (Own) Hit(Carrying.Is(Sharing.CopyOf(home.Seed)) ? "Open the copy of this land" : "Open this land to others"); else Hit(!New && Sharing.Lands.FirstOrDefault() is { } last ? OnlineDoor.AsLeft(last) : OnlineDoor.NewLand); await Wait(Own ? 0.3 : 4); await Snap("4-made-ready");
        var there = await Until(() => Find<OnlineMain>(GetTree().Root, o => o.In), 420); Check(there != null, "the player is in the shared land"); await Wait(3); await Snap("5-shared"); if (Own) GD.Print($"together: {there?.Has}, alone {home_}, password {(Sharing.Password == Password ? "as set" : "WRONG")}");
        if (Password != "") { using var stranger = new Visit("127.0.0.1"); for (int i = 0; i < 100 && stranger.Gone == null && stranger.Now == null; i++) { stranger.Step(0.1); await Wait(0.1); } Check(stranger.Gone?.Contains("password") == true, $"a stranger without it hears: {stranger.Gone}"); }
        if (Far) { await Until(() => Sharing.Router is { Known: true } r ? r : null, 15); await Wait(0.5); await Snap("5-from-the-internet"); Check(Sharing.Router?.Outside != null, $"friends join at {Sharing.Router?.Outside}: {Sharing.Router?.Says}"); Hit("Copy the address for friends"); await Wait(0.5); await Snap("5-copied"); }
        if (there != null && Closes) { GD.Print($"together: the window is shut at {DateTime.Now:HH:mm:ss}"); GetTree().Root.PropagateNotification((int)NotificationWMCloseRequest); Check(!Sharing.Runs, "shutting the window shuts the server"); GetTree().Quit(well ? 0 : 1); return; }
        if (there != null) { Hit("Back to your own land"); await Wait(1); Check(IsInstanceValid(there) && Sharing.Open, "one press only warns"); await Snap("6-sure"); Hit("Back to your own land"); }
        var back = await Until(() => Find<RealmMain>(GetTree().Root), 60); await Wait(2); Check(back != null && !Sharing.Runs, "home again, with the server shut"); Check(Own ? Carrying.Is(Sharing.CopyOf(back!.Seed)) : Sharing.Lands.Count == lands + (New || lands == 0 ? 1 : 0), $"the shared land is saved: {string.Join(", ", Sharing.Lands.Select(Path.GetFileName))}"); GD.Print($"together: left at {was}, home at {back?.Where}"); await Snap("7-home");
        GetTree().Quit(well ? 0 : 1);
    }
}
public partial class RealmMain
{
    public string Has => $"{_self?.Coins} coins, {_built.Lots.All.Sum(l => l.Pieces.Count)} pieces, at {MyPoint.X:0} {MyPoint.Y:0}";
    /// <summary>Goes on foot and has a whole house of their own near by, to see whether it comes along.</summary>
    public void TryHouse()
    {
        Do("walk"); if (_self == null || _frame.Homes.Where(h => h.Design.Drawn).Select(h => (Home?)h).FirstOrDefault() is not { } like) return; var pieces = Architect.Draw(like.Design, out _);
        for (int off = 20; off < 300; off += 4)
        {
            int x = (int)(MyPoint.X + off) / 2 * 2, z = -(int)MyPoint.Y / 2 * 2; if (Enumerable.Range(-3, 6).Any(i => Enumerable.Range(-3, 6).Any(j => _realm.WhyNotBuild(_self, new(x + i * 2 + 1, -(z + j * 2 + 1))) != null))) continue;
            var lots = new Lots(); var lot = new Lot { X = x, Z = z }; lot.Pieces.AddRange(pieces); lots.All.Add(lot); DirAccess.MakeDirRecursiveAbsolute("user://lands"); using (var f = Godot.FileAccess.Open(BuiltFile, Godot.FileAccess.ModeFlags.Write)) f.StoreString(lots.Save());
            _builtFor = int.MinValue; _me.Teleport(new Vector3(x, 0, z + 8)); return;
        }
    }
    public string Where => $"seed {_seed}, day {_frame.Day}, {_frame.Hour}:00"; }
public partial class OnlineMain { public string Has => $"{_visit.Stands.Purse}, {_visit.Built.Values.Sum(b => b.Lot.Pieces.Count)} pieces, at {MyPoint.X:0} {MyPoint.Y:0}"; public string? Away => _visit.Gone; public bool In => _begun && _visit.Gone == null; }
