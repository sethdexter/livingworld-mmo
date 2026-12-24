using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Text;
namespace LivingWorld.View;

/// <summary>The panels round the edge of the screen. Nothing is ever drawn over anyone's head.</summary>
public partial class Hud : CanvasLayer
{
    public Action<string>? Command;

    RichTextLabel _top = null!, _news = null!, _facts = null!;
    Label _name = null!, _line = null!, _wait = null!, _flash = null!, _help = null!, _floor = null!;
    PanelContainer _person = null!, _build = null!;
    readonly Dictionary<string, Control> _groups = new();
    string _group = "";
    readonly Dictionary<string, Button> _buttons = new();
    double _flashLeft;
    string _lastTop = "";
    Frame? _clockFrame;
    int _clockMinutes = -1;

    static readonly Color Ink = new(0.86f, 0.8f, 0.68f), Faint = new(0.6f, 0.55f, 0.46f);
    static readonly string[] Seasons = { "Spring", "Summer", "Autumn", "Winter" };

    public override void _Ready()
    {
        var theme = new Theme { DefaultFont = GD.Load<FontFile>("res://fonts/Alegreya.ttf"), DefaultFontSize = 17 };
        StyleBoxFlat Box(Color bg, Color border, int margin)
        {
            var s = new StyleBoxFlat { BgColor = bg, BorderColor = border };
            s.SetBorderWidthAll(1); s.SetCornerRadiusAll(3); s.SetContentMarginAll(margin);
            return s;
        }
        var edge = new Color(0.36f, 0.28f, 0.17f);
        theme.SetStylebox("panel", "PanelContainer", Box(new Color(0.05f, 0.045f, 0.04f, 0.86f), edge, 12));
        theme.SetStylebox("normal", "Button", Box(new Color(0.12f, 0.1f, 0.08f, 0.9f), edge, 6));
        theme.SetStylebox("hover", "Button", Box(new Color(0.2f, 0.16f, 0.11f, 0.95f), new Color(0.6f, 0.46f, 0.26f), 6));
        theme.SetStylebox("pressed", "Button", Box(new Color(0.38f, 0.27f, 0.13f, 0.95f), new Color(0.8f, 0.62f, 0.34f), 6));
        theme.SetStylebox("focus", "Button", new StyleBoxEmpty());
        theme.SetColor("font_color", "Button", Ink);
        theme.SetColor("font_hover_color", "Button", new Color(1, 0.93f, 0.8f));
        theme.SetColor("font_pressed_color", "Button", new Color(1, 0.93f, 0.8f));
        theme.SetFontSize("font_size", "Button", 15);
        theme.SetColor("font_color", "Label", Ink);
        theme.SetColor("default_color", "RichTextLabel", Ink);

        // Darkened corners, drawn under the panels: the eye stays in the middle of the rain.
        var vignette = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = new Shader { Code = "shader_type canvas_item;\nvoid fragment() { float d = length((UV - 0.5) * vec2(1.15, 1.0)); COLOR = vec4(0.02, 0.02, 0.04, smoothstep(0.42, 0.95, d) * 0.55); }" } } };
        vignette.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(vignette);

        var root = new Control { Theme = theme, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        // Top left: the clock, the state of the world, and the controls.
        var left = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        left.AddThemeConstantOverride("separation", 8);
        root.AddChild(left);
        left.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft, Control.LayoutPresetMode.Minsize, 14);

        var status = new VBoxContainer();
        status.AddThemeConstantOverride("separation", 8);
        _top = Rich(430);
        status.AddChild(_top);
        var speeds = new HBoxContainer();
        foreach (var (id, text) in new[] { ("pause", "Pause"), ("speed0", "Real pace"), ("speed1", "Fast"), ("speed2", "Faster"), ("speed3", "Fastest") }) speeds.AddChild(Make(id, text, true));
        status.AddChild(speeds);
        left.AddChild(Panel(status));

        var actions = new GridContainer { Columns = 3 };
        foreach (var (id, text) in new[] { ("walk", "Walk the town"), ("build", "Build"), ("someone", "Follow someone"), ("tactical", "Tactical view"), ("attack", "Skip to next attack"), ("band", "Find a warband"), ("town", "Town"), ("camp", "Troll camp") })
            actions.AddChild(Make(id, text, id is "tactical" or "walk" or "build"));
        left.AddChild(Panel(actions));

        // Bottom left: what people are saying.
        var talk = new VBoxContainer();
        talk.AddChild(new Label { Text = "Word on the road", ThemeTypeVariation = "" });
        _news = Rich(520);
        talk.AddChild(_news);
        var newsPanel = Panel(talk);
        root.AddChild(newsPanel);
        newsPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, 14);
        newsPanel.GrowVertical = Control.GrowDirection.Begin;

        // Top right: the person being followed.
        var who = new VBoxContainer();
        who.AddThemeConstantOverride("separation", 4);
        _name = new Label();
        _name.AddThemeFontSizeOverride("font_size", 25);
        _line = new Label();
        _line.AddThemeColorOverride("font_color", Faint);
        _facts = Rich(360);
        who.AddChild(_name); who.AddChild(_line); who.AddChild(_facts);
        who.AddChild(Make("unfollow", "Stop following", false));
        _person = Panel(who);
        root.AddChild(_person);
        _person.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 14);
        _person.GrowHorizontal = Control.GrowDirection.Begin;
        _person.Visible = false;

        // Right: what there is to build with. Filled in by SetParts once the kit is known.
        _build = new PanelContainer { Visible = false };
        root.AddChild(_build);

        _help = new Label { Text = HelpAbove, HorizontalAlignment = HorizontalAlignment.Right };
        _help.AddThemeColorOverride("font_color", Faint);
        _help.AddThemeFontSizeOverride("font_size", 14);
        root.AddChild(_help);
        _help.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, 14);
        _help.GrowHorizontal = Control.GrowDirection.Begin;
        _help.GrowVertical = Control.GrowDirection.Begin;

        _wait = new Label { Text = "Days pass…", Visible = false };
        _wait.AddThemeFontSizeOverride("font_size", 40);
        root.AddChild(_wait);
        _wait.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center, Control.LayoutPresetMode.Minsize);
        _wait.GrowHorizontal = Control.GrowDirection.Both;

        _flash = new Label { Visible = false };
        _flash.AddThemeFontSizeOverride("font_size", 22);
        root.AddChild(_flash);
        _flash.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop, Control.LayoutPresetMode.Minsize, 70);
        _flash.GrowHorizontal = Control.GrowDirection.Both;
    }

    static PanelContainer Panel(Control inside) { var p = new PanelContainer(); p.AddChild(inside); return p; }

    static RichTextLabel Rich(float width) => new()
    {
        BbcodeEnabled = true, FitContent = true, ScrollActive = false, CustomMinimumSize = new Vector2(width, 0),
        MouseFilter = Control.MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart,
    };

    Button Make(string id, string text, bool toggles)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, ToggleMode = toggles };
        b.Pressed += () => Command?.Invoke(id);
        _buttons[id] = b;
        return b;
    }

    static readonly string[] Floors = { "Ground floor", "First floor", "Second floor", "Third floor", "Fourth floor" };

    /// <summary>Fills the build panel: a row of groups, and under it the pieces of whichever group is open.</summary>
    public void SetParts(IReadOnlyList<BuildPart> parts)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        var title = new Label { Text = "Build" };
        title.AddThemeFontSizeOverride("font_size", 22);
        box.AddChild(title);

        var floors = new HBoxContainer();
        floors.AddChild(Make("floor-", "Down", false));
        _floor = new Label { Text = Floors[0], CustomMinimumSize = new Vector2(118, 0), HorizontalAlignment = HorizontalAlignment.Center };
        floors.AddChild(_floor);
        floors.AddChild(Make("floor+", "Up", false));
        box.AddChild(floors);

        var tabs = new HBoxContainer();
        box.AddChild(tabs);
        foreach (var part in parts)
        {
            if (!_groups.TryGetValue(part.Group, out var grid))
            {
                _groups[part.Group] = grid = new GridContainer { Columns = 2, Visible = false };
                string group = part.Group;
                var tab = new Button { Text = group, FocusMode = Control.FocusModeEnum.None, ToggleMode = true };
                tab.Pressed += () => OpenGroup(group);
                _buttons["group:" + group] = tab;
                tabs.AddChild(tab);
            }
            grid.AddChild(Make("part:" + part.Piece, part.Label, true));
        }
        foreach (var grid in _groups.Values) box.AddChild(grid);

        var hand = new HBoxContainer();
        hand.AddChild(Make("turn", "Turn it", false));
        hand.AddChild(Make("undo", "Take back the last", false));
        box.AddChild(hand);
        _build.AddChild(box);
        _build.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterRight, Control.LayoutPresetMode.Minsize, 14);
        _build.GrowHorizontal = Control.GrowDirection.Begin;
        _build.GrowVertical = Control.GrowDirection.Both;
        if (parts.Count > 0) OpenGroup(parts[0].Group);
    }

    void OpenGroup(string group)
    {
        _group = group;
        foreach (var (name, grid) in _groups)
        {
            grid.Visible = name == group;
            _buttons["group:" + name].SetPressedNoSignal(name == group);
        }
    }

    /// <summary>Shows or hides the build panel, and marks the piece in hand and the floor being built on.</summary>
    public void SetBuild(bool building, BuildPart? inHand, int floor)
    {
        _build.Visible = building;
        if (_floor != null) _floor.Text = Floors[Math.Clamp(floor, 0, Floors.Length - 1)];
        foreach (var (id, button) in _buttons)
            if (id.StartsWith("part:")) button.SetPressedNoSignal(inHand != null && id.AsSpan(5).SequenceEqual(inHand.Piece));
        if (building && inHand != null && inHand.Group != _group) OpenGroup(inHand.Group);
    }

    const string HelpBuilding = "click puts the piece up  ·  right click takes one down  ·  R turns it  ·  PgUp and PgDn change the floor  ·  Ctrl+Z takes back the last piece  ·  WASD walks  ·  B stops building";
    const string HelpAbove = "WASD or arrows move  ·  wheel zooms  ·  Q and E turn  ·  T tactical view  ·  click a person to follow them  ·  Space pauses  ·  1 to 4 set the pace  ·  Tab walk the town  ·  F11 full screen";
    const string HelpOnFoot = "WASD or arrows walk  ·  Shift runs  ·  click the ground to walk there  ·  wheel zooms  ·  Q and E turn  ·  click a person to see who they are  ·  B build  ·  Tab back to the view from above";

    public void SetButtons(int speed, bool paused, bool tactical, bool walking, bool building = false)
    {
        _buttons["walk"].SetPressedNoSignal(walking);
        _buttons["build"].SetPressedNoSignal(building);
        _help.Text = building ? HelpBuilding : walking ? HelpOnFoot : HelpAbove;
        _buttons["pause"].SetPressedNoSignal(paused);
        for (int i = 0; i < 4; i++) _buttons["speed" + i].SetPressedNoSignal(!paused && speed == i);
        _buttons["tactical"].SetPressedNoSignal(tactical);
    }

    public void SetClock(Frame f, double part)
    {
        int minutes = (int)(part * 6) * 10;
        if (ReferenceEquals(f, _clockFrame) && minutes == _clockMinutes) return;
        _clockFrame = f; _clockMinutes = minutes;
        var s = new StringBuilder();
        s.Append($"[font_size=28]Day {f.Day + 1}  ·  {f.Hour:00}:{Math.Min(50, minutes):00}[/font_size]\n");
        s.Append($"[color=#998c75]{Seasons[f.Season]}, year {f.Day / World.DaysPerYear + 1}[/color]\n");
        s.Append($"{f.Population:N0} townsfolk  ·  {f.Trolls:N0} trolls\n");
        s.Append($"North bridge {Bridge(f.NorthHeld)}  ·  East bridge {Bridge(f.EastHeld)}\n");
        s.Append($"[color=#998c75]Bread[/color] {f.Prices[(int)Good.Bread]:0}  [color=#998c75]Timber[/color] {f.Prices[(int)Good.Wood]:0}  [color=#998c75]Ore[/color] {f.Prices[(int)Good.Ore]:0}  [color=#998c75]Tools[/color] {f.Prices[(int)Good.Tool]:0}  [color=#998c75]Cloth[/color] {f.Prices[(int)Good.Cloth]:0}");
        string text = s.ToString();
        if (text != _lastTop) _top.Text = _lastTop = text;
        static string Bridge(bool held) => held ? "[color=#e0744a]held by trolls[/color]" : "open";
    }

    public void SetNews(IReadOnlyList<WorldEvent> events)
    {
        var s = new StringBuilder();
        foreach (var e in events)
        {
            string colour = e.Kind switch { "siege" or "raid" => "#e0744a", "march" => "#e3a857", "bridge" => "#d7c08a", _ => "#dccfae" };
            if (s.Length > 0) s.Append('\n');
            s.Append($"[color=#998c75]Day {e.Day + 1}, {e.Hour:00}:00[/color]  [color={colour}]{e.Text}[/color]");
        }
        _news.Text = s.Length == 0 ? "[color=#998c75]Nothing worth telling yet.[/color]" : s.ToString();
    }

    public void SetPerson((string Name, string Line, string[] Facts)? who, IReadOnlyList<string> diary)
    {
        _person.Visible = who != null;
        if (who is not { } p) return;
        _name.Text = p.Name; _line.Text = p.Line;
        var s = new StringBuilder();
        foreach (var fact in p.Facts) s.Append(fact).Append('\n');
        if (diary.Count > 0)
        {
            s.Append("\n[color=#998c75]Lately[/color]\n");
            foreach (var entry in diary) s.Append("[color=#b9ad93]").Append(entry).Append("[/color]\n");
        }
        _facts.Text = s.ToString().TrimEnd();
    }

    public void SetWaiting(bool waiting) => _wait.Visible = waiting;

    public void Flash(string text) { _flash.Text = text; _flash.Visible = true; _flashLeft = 3; }

    public override void _Process(double delta)
    {
        if (_flashLeft > 0 && (_flashLeft -= delta) <= 0) _flash.Visible = false;
    }
}
