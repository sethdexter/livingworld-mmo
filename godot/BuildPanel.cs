using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>The builder's choice of pieces: the kinds along the top, the pieces of the kind chosen below.</summary>
public partial class BuildPanel : PanelContainer
{
    public event Action<string>? Chosen, Planned;
    /// <summary>Pressed to take in hand the piece somebody wants of whoever builds here today.</summary>
    public event Action? Made;
    /// <summary>Pressed for what else can be made, lit, mended or locked where the builder stands.</summary>
    public event Action? Here;
    readonly Button _wanted = new() { Visible = false, FocusMode = FocusModeEnum.None, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(420, 0) };
    /// <summary>What is wanted here today, as the button that takes one in hand, or nothing.</summary>
    public void Wanted(string? what) { _wanted.Visible = what != null; if (what != null && _wanted.Text != what) _wanted.Text = what; }
    readonly HFlowContainer _plans = new() { CustomMinimumSize = new Vector2(420, 0), Visible = false };
    readonly Label _planHead = new() { Text = "Build from a plan", Visible = false }, _pieceHead = new() { Text = "Build" };
    readonly HFlowContainer _groups = new() { CustomMinimumSize = new Vector2(420, 0) };
    readonly GridContainer _pieces = new() { Columns = 2 };
    readonly Label _says = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(420, 0) };
    IReadOnlyList<BuildPart> _parts = Array.Empty<BuildPart>();
    string _group = "", _inHand = "";

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", RealmHud.Tray); SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight, LayoutPresetMode.Minsize, 14);
        GrowHorizontal = GrowDirection.Begin;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        _wanted.Pressed += () => Made?.Invoke(); box.AddChild(_wanted);
        box.AddChild(_planHead);
        box.AddChild(_plans);
        box.AddChild(_pieceHead);
        box.AddChild(_groups);
        box.AddChild(_pieces);
        box.AddChild(_says);
        var here = new Button { Text = "Here: doors, fire, chests, shrines and ground", FocusMode = FocusModeEnum.None }; here.Pressed += () => Here?.Invoke(); box.AddChild(here);
        AddChild(box);
    }

    public void Fill(IReadOnlyList<BuildPart> parts)
    {
        _parts = parts;
        foreach (var c in _groups.GetChildren()) c.QueueFree();
        foreach (string g in parts.Select(p => p.Group).Distinct())
        {
            var b = new Button { Text = g, ToggleMode = true, FocusMode = FocusModeEnum.None };
            b.AddThemeFontSizeOverride("font_size", 13);
            b.Pressed += () => Show(g);
            _groups.AddChild(b);
        }
        if (parts.Count > 0) { _inHand = parts[0].Piece; Show(parts[0].Group); }
    }

    /// <summary>The houses there is a plan for. Only one thing is in hand at a time: a plan or a piece.</summary>
    public void Plans(IReadOnlyList<HousePlan> all)
    {
        _plans.Visible = _planHead.Visible = true; _pieceHead.Text = "Or piece by piece";
        foreach (var plan in all)
        {
            var b = new Button { Text = $"{plan.Label}  ({plan.Planks} planks)", ToggleMode = true, FocusMode = FocusModeEnum.None }; b.AddThemeFontSizeOverride("font_size", 15); _plans.AddChild(b); string id = plan.Id;
            b.Pressed += () => { Planned?.Invoke(id); _inHand = ""; Show(_group); foreach (var o in _plans.GetChildren()) if (o is Button ob) ob.ButtonPressed = ob == b; };
        }
        Chosen += _ => { foreach (var o in _plans.GetChildren()) if (o is Button ob) ob.ButtonPressed = false; };
    }

    /// <summary>Takes a plan in hand, as its button does.</summary>
    public void Press(string plan) { Planned?.Invoke(plan); _inHand = ""; }

    /// <summary>Takes a piece in hand as if it had been picked from the list.</summary>
    public void Take(string piece) { if (_parts.FirstOrDefault(p => p.Piece == piece) is not { } part) return; _inHand = piece; Show(part.Group); Chosen?.Invoke(piece); }

    void Show(string group)
    {
        _group = group;
        foreach (var c in _groups.GetChildren()) if (c is Button b) b.ButtonPressed = b.Text == group;
        foreach (var c in _pieces.GetChildren()) c.QueueFree();
        foreach (var part in _parts.Where(p => p.Group == group))
        {
            string cost = part.Planks + part.Blocks == 0 ? "" : $"  ({(part.Planks > 0 ? $"{part.Planks}p" : "")}{(part.Planks > 0 && part.Blocks > 0 ? " " : "")}{(part.Blocks > 0 ? $"{part.Blocks}b" : "")})";
            var b = new Button { Text = part.Label + cost, ToggleMode = true, ButtonPressed = part.Piece == _inHand, FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left };
            b.AddThemeFontSizeOverride("font_size", 13);
            string piece = part.Piece;
            b.Pressed += () => { _inHand = piece; Chosen?.Invoke(piece); foreach (var o in _pieces.GetChildren()) if (o is Button ob) ob.ButtonPressed = ob == b; };
            _pieces.AddChild(b);
        }
    }

    public void Say(string text) => _says.Text = text;
}
