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

    RichTextLabel _top = null!, _news = null!, _facts = null!, _pack = null!, _tradeWood = null!, _tradeOre = null!, _price = null!;
    Label _name = null!, _line = null!, _wait = null!, _flash = null!, _help = null!, _floor = null!, _prompt = null!;
    PanelContainer _person = null!, _build = null!, _packPanel = null!, _trade = null!;
    string _lastPack = "", _lastPrice = "";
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

        // A blow taken shows as a wince of red over everything but the panels, and being struck down as the dark closing in.
        _hurt = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Color = new Color(0.32f, 0.03f, 0.02f, 0), Visible = false };
        _hurt.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_hurt);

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
        foreach (var (id, text) in new[] { ("walk", "Walk the town"), ("build", "Build"), ("someone", "Follow someone"), ("tactical", "Tactical view"), ("attack", "Skip to next attack"), ("day", "Skip a day"), ("month", "Skip a month"), ("year", "Skip a year"), ("band", "Find a warband"), ("town", "Town"), ("gate", "East gate"), ("woods", "Woods"), ("quarry", "Quarry"), ("camp", "Troll camp") })
            actions.AddChild(Make(id, text, id is "tactical" or "walk" or "build"));
        left.AddChild(Panel(actions));

        // Under them, while on foot: what the player carries, owns and has learnt.
        _pack = Rich(430);
        _packPanel = Panel(_pack);
        _packPanel.Visible = false;
        left.AddChild(_packPanel);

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

        // Top right, in the same place: the stallholders at the market stall the player has stopped at.
        var stall = new VBoxContainer();
        stall.AddThemeConstantOverride("separation", 6);
        var stallTitle = new Label { Text = "At the market" };
        stallTitle.AddThemeFontSizeOverride("font_size", 22);
        stall.AddChild(stallTitle);
        _tradeWood = Rich(400);
        stall.AddChild(_tradeWood);
        var wood = new GridContainer { Columns = 2 };
        foreach (string id in new[] { "trade:sell:Log:1", "trade:sell:Log:all", "trade:sell:Plank:1", "trade:sell:Plank:all", "trade:buy:Log:1", "trade:buy:Log:5" }) wood.AddChild(Make(id, "", false));
        stall.AddChild(wood);
        _tradeOre = Rich(400);
        stall.AddChild(_tradeOre);
        var ore = new GridContainer { Columns = 2 };
        foreach (string id in new[] { "trade:sell:Ore:1", "trade:sell:Ore:all" }) ore.AddChild(Make(id, "", false));
        stall.AddChild(ore);
        var note = new Label { Text = "The town takes a sixteenth of every sale. Nobody here deals in rough stone or blocks." };
        note.AddThemeColorOverride("font_color", Faint);
        note.AddThemeFontSizeOverride("font_size", 14);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        note.CustomMinimumSize = new Vector2(400, 0);
        stall.AddChild(note);
        stall.AddChild(Make("own:goods", "Grain, bread, tools and cloth", false));
        stall.AddChild(Make("trade:close", "Leave the stall", false));
        _trade = Panel(stall);
        root.AddChild(_trade);
        _trade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 14);
        _trade.GrowHorizontal = Control.GrowDirection.Begin;
        _trade.Visible = false;

        // Right: what there is to build with. Filled in by SetParts once the kit is known.
        _build = new PanelContainer { Visible = false };
        root.AddChild(_build);

        // Bottom middle: what the F key would do just here. At the edge of the screen, never over the thing itself.
        _prompt = new Label { Visible = false, HorizontalAlignment = HorizontalAlignment.Center };
        _prompt.AddThemeFontSizeOverride("font_size", 21);
        _prompt.AddThemeColorOverride("font_outline_color", new Color(0.03f, 0.03f, 0.03f));
        _prompt.AddThemeConstantOverride("outline_size", 6);
        root.AddChild(_prompt);
        _prompt.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.Minsize, 64);
        _prompt.GrowHorizontal = Control.GrowDirection.Both;
        _prompt.GrowVertical = Control.GrowDirection.Begin;

        AddTown(root);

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

        // The groups wrap onto as many rows as they need: there are more of them than fit side by side.
        var tabs = new HFlowContainer { CustomMinimumSize = new Vector2(300, 0) };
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
        _price = Rich(250);
        box.AddChild(_price);
        box.AddChild(Make("free", "Build for free", true));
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
    const string HelpAbove = "WASD or arrows move  ·  wheel zooms  ·  Q and E turn  ·  T tactical view  ·  click a person to follow them  ·  Space pauses  ·  1 to 4 set the pace  ·  Tab step down where you are looking  ·  F11 full screen";
    const string HelpOnFoot = "WASD or arrows walk  ·  Shift runs  ·  click the ground to walk there  ·  wheel zooms  ·  Q and E turn  ·  F work or trade  ·  J jobs, trade and gear  ·  B build  ·  G take up arms  ·  click a person to see who they are  ·  Tab back to the view from above";
    const string HelpArmed = "click or V strikes toward the pointer  ·  you stand still while a blow is on its way  ·  hold right mouse or Ctrl to raise a shield  ·  step back out of a club's reach  ·  G changes what is in hand  ·  WASD walks  ·  Shift runs";

    /// <summary>What the player has in hand to fight with. It is told in the pack panel, and changes the help.</summary>
    public Weapon InHand { get => _inHand; set { _inHand = value; _lastPack = ""; } }
    Weapon _inHand = Combat.Of(Arm.None);
    ColorRect _hurt = null!;
    float _hurtLeft;

    /// <summary>A wince of red, from 0 to 1, that fades by itself. Call it every frame to hold the dark.</summary>
    public void Wince(float strength)
    {
        _hurtLeft = Mathf.Max(_hurtLeft, Mathf.Clamp(strength, 0, 1));
        _hurt.Visible = true;
    }

    public void SetButtons(int speed, bool paused, bool tactical, bool walking, bool building = false)
    {
        _buttons["walk"].SetPressedNoSignal(walking);
        _buttons["build"].SetPressedNoSignal(building);
        _help.Text = building ? HelpBuilding : walking ? _inHand.Arm != Arm.None ? HelpArmed : HelpOnFoot : HelpAbove;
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

    // ---- the settler's pack, work and trade ----

    /// <summary>Shows what the player carries, owns and has learnt, or hides it with null.</summary>
    public void SetPack(Settler? s)
    {
        _packPanel.Visible = s != null;
        if (s == null) return;
        var t = new StringBuilder();
        t.Append($"[font_size=20]Pack[/font_size]  [color=#998c75]{s.Weight} of {Labour.CarryLimit} kg[/color]\n");
        string[] names = { "Logs", "Planks", "Stone", "Blocks", "Ore", "Grain", "Bread", "Tools", "Cloth" };
        for (int i = 0; i < Labour.Kinds; i++) t.Append(i > 0 ? "  " : "").Append($"[color=#998c75]{names[i]}[/color] {s.Carries[i]}");
        t.Append($"\n{s.Coins:N0} coins");
        for (int c = 0; c < Labour.Callings; c++) t.Append($"  ·  [color=#998c75]{Labour.CallingNames[c]}[/color] {s.Level((Calling)c)}");
        // Nothing is drawn over anyone's head, the player's included: how they are is told here.
        string state = s.Health >= 100 ? "whole" : s.Limps ? "[color=#e0744a]badly hurt: no running until it mends[/color]" : "[color=#e3a857]hurt[/color]";
        t.Append($"\n[color=#998c75]Health[/color] {s.Health} of 100  ·  {state}");
        t.Append(_inHand.Arm == Arm.None ? "\n[color=#998c75]In hand[/color] nothing  ·  G takes up arms"
            : $"\n[color=#998c75]In hand[/color] {_inHand.Name}  ·  [color=#b9ad93]{_inHand.Brings}[/color]");
        string text = t.ToString();
        if (text != _lastPack) _pack.Text = _lastPack = text;
    }

    /// <summary>Says what the F key would do where the player stands, or nothing with null.</summary>
    public void SetPrompt(string? text)
    {
        _prompt.Visible = text != null;
        if (text != null && _prompt.Text != text) _prompt.Text = text;
    }

    public bool Trading => _trade.Visible;
    public void HideTrade() => _trade.Visible = false;

    /// <summary>Opens the stall panel, or brings it up to date after a sale.</summary>
    /// <param name="wood">The stallholder here who deals in timber today, if there is one.</param>
    /// <param name="ore">And the one who deals in ore.</param>
    public void SetTrade(Offer? wood, Offer? ore, Settler s)
    {
        _trade.Visible = true;
        _person.Visible = false;
        _tradeWood.Text = Keeper(wood, "timber", "a log");
        _tradeOre.Text = Keeper(ore, "ore", "a lump");
        Selling(wood, Stuff.Log, "a log");
        Selling(wood, Stuff.Plank, "two planks");
        Selling(ore, Stuff.Ore, "a lump of ore");
        foreach (int n in new[] { 1, 5 })
        {
            var buy = _buttons[$"trade:buy:Log:{n}"];
            int can = wood is { } w ? (int)Math.Min(Math.Min(w.Stock, s.RoomFor(Stuff.Log)), w.Price > 0 ? s.Coins / w.Price : 0) : 0;
            buy.Text = wood is { } x ? $"Buy {(n == 1 ? "a log" : n + " logs")} for {(long)x.Price * n:N0}" : "Buy a log";
            buy.Disabled = can < n;
        }

        static string Keeper(Offer? offer, string good, string one) => offer is not { } o
            ? $"[color=#998c75]Nobody near this stall sells {good} today.[/color]"
            : $"[font_size=20]{o.Name}[/font_size]  [color=#998c75]{o.Job.ToString().ToLower()}[/color]\nSells {good} at {o.Price:N0} {one} and has {o.Stock}. "
              + (o.Room <= 0 ? "Has no room for more today." : o.Purse < o.Price ? "Has no coin to buy with today." : $"Will take {o.Room} more.");

        void Selling(Offer? offer, Stuff what, string one)
        {
            Button single = _buttons[$"trade:sell:{what}:1"], every = _buttons[$"trade:sell:{what}:all"];
            int bundle = World.Bundle(what), each = offer is { } o ? World.PaysFor(what, o.Price) : 0;
            int can = offer is { } x && each > 0 ? (int)Math.Min(Math.Min(s.Has(what) / bundle, x.Room), x.Purse / each) : 0;
            single.Text = each > 0 ? $"Sell {one} for {Net(each):N0}" : $"Sell {one}";
            single.Disabled = can < 1;
            every.Text = can > 1 ? $"Sell {Labour.Count(what, can * bundle)} for {Net((long)each * can):N0}" : $"Sell all your {Labour.Many[(int)what]}";
            every.Disabled = can < 2;
        }
        static long Net(long cost) => cost - cost / 16;
    }

    /// <summary>In the build panel: what the piece in hand takes, and whether the pack has it.</summary>
    public void SetPrice(BuildPart? part, Settler s, bool free)
    {
        if (_price == null) return;
        _buttons["free"].SetPressedNoSignal(free);
        string text;
        if (free) text = "[color=#998c75]Building is free: nothing is used up.[/color]";
        else if (part == null) text = "";
        else
        {
            string takes = part.Planks > 0 && part.Blocks > 0 ? $"{Labour.Count(Stuff.Plank, part.Planks)} and {Labour.Count(Stuff.Block, part.Blocks)}"
                : part.Planks > 0 ? Labour.Count(Stuff.Plank, part.Planks) : part.Blocks > 0 ? Labour.Count(Stuff.Block, part.Blocks) : "nothing";
            string colour = s.CanPutUp(part) ? "#dccfae" : "#e0744a";
            text = $"{part.Label} takes [color={colour}]{takes}[/color].\n[color=#998c75]You carry[/color] {Labour.Count(Stuff.Plank, s.Has(Stuff.Plank))} [color=#998c75]and[/color] {Labour.Count(Stuff.Block, s.Has(Stuff.Block))}.";
        }
        if (text != _lastPrice) _price.Text = _lastPrice = text;
    }

    public void Flash(string text) { _flash.Text = text; _flash.Visible = true; _flashLeft = 3; }

    public override void _Process(double delta)
    {
        if (_flashLeft > 0 && (_flashLeft -= delta) <= 0) _flash.Visible = false;
        if (_hurt.Visible)
        {
            _hurt.Color = _hurt.Color with { A = _hurtLeft * 0.8f };
            _hurtLeft -= (float)delta * 1.6f;
            if (_hurtLeft <= 0) { _hurtLeft = 0; _hurt.Visible = false; }
        }
    }
}
