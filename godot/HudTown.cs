using Godot;
using System;
using System.Collections.Generic;
using System.Text;
namespace LivingWorld.View;

/// <summary>A line of the town panel: some words, and what can be done about them.</summary>
public sealed record TownRow(string Text, params (string Id, string Label, bool Can)[] Buttons);

// The panel for everything the player settles with the town in words: papers on the notice board, jobs in hand, a
// trade, their gear, a workroom, a shop. MainTown.cs says what is on it; this part only draws it.
public partial class Hud
{
    PanelContainer _town = null!, _way = null!;
    Label _townTitle = null!, _wayText = null!;
    RichTextLabel _townNote = null!;
    HFlowContainer _townTabs = null!;
    VBoxContainer _townRows = null!;
    ScrollContainer _townScroll = null!;
    WayMark _wayMark = null!;
    string _townWas = "";
    const float TownWide = 470, TownTall = 560;

    void AddTown(Control root)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        _townTitle = new Label();
        _townTitle.AddThemeFontSizeOverride("font_size", 22);
        box.AddChild(_townTitle);
        _townTabs = new HFlowContainer { CustomMinimumSize = new Vector2(TownWide, 0) };
        box.AddChild(_townTabs);
        _townNote = Rich(TownWide);
        box.AddChild(_townNote);
        _townRows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _townRows.AddThemeConstantOverride("separation", 10);
        _townScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(TownWide, 0) };
        _townScroll.AddChild(_townRows);
        // As tall as what is on it, up to a point; after that it scrolls.
        _townRows.Resized += () =>
        {
            float tall = Mathf.Min(_townRows.Size.Y, TownTall);
            if (Mathf.Abs(_townScroll.CustomMinimumSize.Y - tall) > 0.5f) { _townScroll.CustomMinimumSize = new Vector2(TownWide, tall); _town.CallDeferred(Control.MethodName.ResetSize); }
        };
        box.AddChild(_townScroll);
        var close = new Button { Text = "Close", FocusMode = Control.FocusModeEnum.None };
        close.Pressed += () => Command?.Invoke("own:close");
        box.AddChild(close);
        _town = Panel(box);
        root.AddChild(_town);
        _town.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 14);
        _town.GrowHorizontal = Control.GrowDirection.Begin;
        _town.Visible = false;

        // Top middle: which way the job in hand lies, and how far. At the edge of the screen, never over the place itself.
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 10);
        _wayMark = new WayMark { CustomMinimumSize = new Vector2(24, 24), MouseFilter = Control.MouseFilterEnum.Ignore };
        line.AddChild(_wayMark);
        _wayText = new Label();
        line.AddChild(_wayText);
        _way = Panel(line);
        _way.MouseFilter = Control.MouseFilterEnum.Ignore;
        root.AddChild(_way);
        _way.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop, Control.LayoutPresetMode.Minsize, 14);
        _way.GrowHorizontal = Control.GrowDirection.Both;
        _way.Visible = false;
    }

    public bool TownOpen => _town.Visible;
    public void HideTown() { _town.Visible = false; _townWas = ""; }

    /// <summary>Shows a page, or brings the open one up to date. Nothing is rebuilt if it says the same as before, so a button is never pulled from under the mouse.</summary>
    public void SetTown(string title, string note, IReadOnlyList<(string Id, string Label, bool Open)> tabs, IReadOnlyList<TownRow> rows)
    {
        _person.Visible = false; _trade.Visible = false;
        var sum = new StringBuilder(title).Append('|').Append(note);
        foreach (var t in tabs) sum.Append('|').Append(t.Id).Append(t.Open);
        foreach (var r in rows) { sum.Append('\n').Append(r.Text); foreach (var b in r.Buttons) sum.Append('|').Append(b.Id).Append(b.Label).Append(b.Can); }
        string now = sum.ToString();
        if (now == _townWas && _town.Visible) return;
        bool turned = _townTitle.Text != title;
        _townWas = now;
        _townTitle.Text = title;
        _townNote.Text = note; _townNote.Visible = note != "";
        Clear(_townTabs); Clear(_townRows);
        _townTabs.Visible = tabs.Count > 0;
        foreach (var t in tabs) { var b = TownButton(t.Id, t.Label, true); b.ToggleMode = true; b.SetPressedNoSignal(t.Open); _townTabs.AddChild(b); }
        foreach (var r in rows)
        {
            var one = new VBoxContainer();
            one.AddThemeConstantOverride("separation", 4);
            var text = Rich(TownWide - 14); text.Text = r.Text;
            one.AddChild(text);
            if (r.Buttons.Length > 0)
            {
                var row = new HFlowContainer { CustomMinimumSize = new Vector2(TownWide - 14, 0) };
                foreach (var (id, label, can) in r.Buttons) row.AddChild(TownButton(id, label, can));
                one.AddChild(row);
            }
            _townRows.AddChild(one);
        }
        if (turned) _townScroll.ScrollVertical = 0;
        _town.Visible = true;

        Button TownButton(string id, string label, bool can)
        {
            var b = new Button { Text = label, Disabled = !can, FocusMode = Control.FocusModeEnum.None };
            b.Pressed += () => Command?.Invoke(id);
            return b;
        }
        static void Clear(Node of) { foreach (var child in of.GetChildren()) { of.RemoveChild(child); child.QueueFree(); } }
    }

    /// <summary>Points the way to a job. The turn is as seen on the screen, clockwise from straight up. Null text hides it.</summary>
    public void SetWay(string? text, float turn = 0)
    {
        _way.Visible = text != null;
        if (text == null) return;
        if (_wayText.Text != text) { _wayText.Text = text; _way.ResetSize(); _way.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop, Control.LayoutPresetMode.Minsize, 14); }
        _wayMark.Turn = turn;
    }

    /// <summary>A small arrow.</summary>
    internal sealed partial class WayMark : Control
    {
        float _turn;
        public float Turn { set { if (Mathf.Abs(value - _turn) < 0.01f) return; _turn = value; QueueRedraw(); } }
        public override void _Draw()
        {
            DrawSetTransform(Size / 2, _turn);
            DrawColoredPolygon(new Vector2[] { new(0, -11), new(8, 9), new(0, 4), new(-8, 9) }, new Color(0.89f, 0.66f, 0.34f));
        }
    }
}
