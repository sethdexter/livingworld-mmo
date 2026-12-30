using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Text;
namespace LivingWorld.View;

// What the player sees written when they are on foot in the wider land: what F would do, the state of their purse and pack,
// the way to a job, and the page where they deal with people. MainFolk.cs says what is on it; this part only draws it.
public partial class RealmHud
{
    PanelContainer _folk = null!, _folkWay = null!, _prompt = null!, _purse = null!;
    Label _folkTitle = null!, _folkWayText = null!, _promptText = null!, _purseText = null!;
    RichTextLabel _folkNote = null!;
    VBoxContainer _folkRows = null!;
    ScrollContainer _folkScroll = null!;
    Hud.WayMark _folkMark = null!;
    string _folkWas = ""; TradeBox _trade = null!;
    const float FolkWide = 340, FolkTall = 440;

    Pain _pain = null!;
    const string FootHelp = "WASD or a click walks  ·  Shift runs  ·  Space springs aside  ·  F does what is nearest  ·  O what to do next  ·  I what to work towards  ·  J you and your jobs  ·  L land and beasts  ·  G take up arms  ·  Q and E turn  ·  wheel zooms  ·  Tab back up";
    const string ArmedHelp = "click or V strikes toward the pointer  ·  Space springs aside: do it as the club falls, then strike  ·  right mouse or Ctrl raises a shield  ·  G changes what is in hand  ·  WASD walks  ·  Shift runs";
    public void SetArmed(bool armed) => _footHelp.Text = armed ? ArmedHelp : FootHelp;
    /// <summary>A wince of red, from 0 to 1, that fades by itself.</summary>
    public void Wince(float strength) => _pain.Left = Mathf.Max(_pain.Left, Mathf.Clamp(strength, 0, 1));

    void AddFolk(Control root)
    {
        root.AddChild(_pain = new Pain { Color = Colors.Transparent, MouseFilter = Control.MouseFilterEnum.Ignore }); _pain.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 6);
        _folkTitle = new Label { HorizontalAlignment = HorizontalAlignment.Center }; _folkTitle.AddThemeColorOverride("font_color", new Color(0.89f, 0.66f, 0.34f));
        _folkTitle.AddThemeFontSizeOverride("font_size", 20);
        box.AddChild(_folkTitle);
        box.AddChild(_folkNote = Rich(FolkWide));
        box.AddChild(_trade = new TradeBox { Visible = false }); _trade.Say = id => Command?.Invoke(id);
        _folkRows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _folkRows.AddThemeConstantOverride("separation", 10);
        _folkScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(FolkWide, 0) };
        _folkScroll.AddChild(_folkRows);
        // As tall as what is on it, up to a point; after that it scrolls.
        _folkRows.Resized += () =>
        {
            float tall = Mathf.Min(_folkRows.Size.Y, FolkTall);
            if (Mathf.Abs(_folkScroll.CustomMinimumSize.Y - tall) > 0.5f) { _folkScroll.CustomMinimumSize = new Vector2(FolkWide, tall); _folk.CallDeferred(Control.MethodName.ResetSize); }
        };
        box.AddChild(_folkScroll);
        var shut = FolkButton("folk:close", "Close", true); shut.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter; box.AddChild(shut);
        _footHelp = new Label { Text = FootHelp, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _footHelp.AddThemeFontSizeOverride("font_size", 13);
        _footHelp.AddThemeColorOverride("font_color", new Color(0.6f, 0.55f, 0.46f));
        root.AddChild(_footHelp);
        _footHelp.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.Minsize, 8);
        _footHelp.GrowHorizontal = Control.GrowDirection.Begin; _footHelp.GrowVertical = Control.GrowDirection.Begin;
        _folk = Placed(box, Control.LayoutPreset.TopRight, 14);
        _folk.GrowHorizontal = Control.GrowDirection.Begin; _folk.Theme = Small(); _folk.AddThemeStyleboxOverride("panel", Framed(20));

        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 10);
        line.AddChild(_folkMark = new Hud.WayMark { CustomMinimumSize = new Vector2(24, 24), MouseFilter = Control.MouseFilterEnum.Ignore });
        line.AddChild(_folkWayText = new Label());
        _folkWay = Placed(line, Control.LayoutPreset.CenterTop, 14);
        _prompt = Placed(_promptText = new Label(), Control.LayoutPreset.CenterBottom, 84);
        _purse = Placed(_purseText = new Label(), Control.LayoutPreset.CenterBottom, 34);
        _prompt.GrowVertical = _purse.GrowVertical = Control.GrowDirection.Begin;

        PanelContainer Placed(Control inside, Control.LayoutPreset where, int margin)
        {
            var p = Panel(inside);
            root.AddChild(p);
            p.SetAnchorsAndOffsetsPreset(where, Control.LayoutPresetMode.Minsize, margin);
            p.GrowHorizontal = Control.GrowDirection.Both;
            p.Visible = false;
            return p;
        }
    }

    /// <summary>A thing to put in or take out, as its picture; how many there are stands in the corner and what it is under the pointer.</summary>
    Button Pictured(Texture2D pic, string id, string label, bool can) { string many = label.Split(' ')[0]; var b = Tile(pic, label, many.All(char.IsDigit) ? many : "", 44, 44, false, () => Command?.Invoke(id)); b.Disabled = !can; return b; }
    /// <summary>The server's grey words, light enough to read on a page the land shows through.</summary>
    static string Lit(string text) => text.Replace("#998c75", "#c7b596");
    /// <summary>The look of a page: smaller words and buttons that are little more than words, so that the land shows through.</summary>
    Theme Small()
    {
        var t = (Theme)Look.Duplicate(); t.DefaultFontSize = 15; t.SetFontSize("font_size", "Button", 14); t.SetConstant("outline_size", "RichTextLabel", 3); t.SetColor("font_outline_color", "RichTextLabel", new Color(0, 0, 0, 0.5f)); t.SetConstant("outline_size", "Label", 3); t.SetColor("font_outline_color", "Label", new Color(0, 0, 0, 0.5f)); t.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = new Color(0.72f, 0.5f, 0.3f, 0.5f), Thickness = 1 });
        foreach (var (state, fill, edge) in new[] { ("normal", 0.05f, 0.4f), ("hover", 0.2f, 0.9f), ("pressed", 0.3f, 1f), ("disabled", 0f, 0.15f) }) { var s = new StyleBoxFlat { BgColor = new Color(0.9f, 0.68f, 0.4f, fill), BorderColor = new Color(0.72f, 0.5f, 0.3f, edge) }; s.SetBorderWidthAll(1); s.SetCornerRadiusAll(3); s.SetContentMarginAll(3); s.ContentMarginLeft = s.ContentMarginRight = 9; t.SetStylebox(state, "Button", s); }
        return t;
    }
    Button FolkButton(string id, string label, bool can)
    {
        var b = new Button { Text = label, Disabled = !can, FocusMode = Control.FocusModeEnum.None };
        b.Pressed += () => Command?.Invoke(id);
        return b;
    }

    /// <summary>What is only of use from above, put away while the player is on foot, and the other way about.</summary>
    readonly List<Control> _aboveOnly = new();
    Label _footHelp = null!;
    public void SetAfoot(bool on) { foreach (var c in _aboveOnly) c.Visible = !on; _footHelp.Visible = on; }
    public void SetPrompt(string? text) => Say(_prompt, _promptText, text);
    public void SetPurse(string? text) => Say(_purse, _purseText, text);
    static void Say(PanelContainer panel, Label label, string? text)
    {
        panel.Visible = text != null;
        if (text == null || label.Text == text) return;
        label.Text = text; panel.ResetSize();
    }

    /// <summary>Keeps what is said in the middle in the middle of the land that can still be seen, clear of a wide page at the side.</summary>
    void Middle()
    {
        // A page that changes width while it is open keeps to the right edge. Resetting its size holds its left corner, which pushed a page that got the trade box off the screen and left one that lost it standing out in the land.
        if (_folk.Visible && _folk.GetParentOrNull<Control>() is { } whole) { float right = whole.Size.X - 14 - _folk.Size.X; if (Mathf.Abs(_folk.Position.X - right) > 0.5f) _folk.Position = _folk.Position with { X = right }; }
        foreach (var c in new Control[] { _flash, _prompt, _purse, _folkWay })
        {
            if (!c.Visible || c.GetParentOrNull<Control>() is not { } all) continue; float room = _folk.Visible && _trade.Visible ? _folk.Position.X : all.Size.X;
            // What is said stands between the panel at the left and whatever is open at the right, and takes more lines where there is less room.
            if (c == _flash) { float wide = Mathf.Clamp(room - (_online ? 40 : 474 + 12), 300, 620); if (Mathf.Abs(c.CustomMinimumSize.X - wide) > 0.5f) { c.CustomMinimumSize = new(wide, 0); c.Size = new(wide, 0); } }
            float x = Mathf.Max(_online ? 8 : c == _folkWay ? 464 : c == _flash ? 474 : 8, (room - c.Size.X) / 2); if (Mathf.Abs(c.Position.X - x) > 0.5f) c.Position = c.Position with { X = x };
        }
    }

    /// <summary>Points the way to a job. The turn is as seen on the screen, clockwise from straight up. Null text hides it.</summary>
    /// <summary>What the arrow's line and the words in the middle say just now, for a play-through to read.</summary>
    public string WayText => _folkWay.Visible ? _folkWayText.Text : ""; public string FlashText => _flash.Visible ? _flash.Text : "";
    public void SetWay(string? text, float turn = 0) { Say(_folkWay, _folkWayText, text); _folkMark.Turn = turn; }

    public void HideFolk() { _folk.Visible = false; _folkWas = ""; }

    /// <summary>Shows a page, with the trade box on it if it is with somebody, or brings the open one up to date. Nothing is rebuilt if it says the same as before, so a button is never pulled from under the mouse.</summary>
    public void SetFolk(string title, string note, IReadOnlyList<TownRow> rows, LivingWorld.Net.Box? trade = null)
    {
        _personPanel.Visible = false;
        // The trade box sees to its own changes, so that typing in it is not cut short when a word beside it changes.
        if (trade != null) _trade.Lay(trade); if (_trade.Visible != (trade != null)) { _trade.Visible = trade != null; _folk.CallDeferred(Control.MethodName.ResetSize); }
        var sum = new StringBuilder(title).Append('|').Append(note);
        foreach (var r in rows) { sum.Append('\n').Append(r.Text); foreach (var b in r.Buttons) sum.Append('|').Append(b.Id).Append(b.Label).Append(b.Can); }
        string now = sum.ToString();
        if (now == _folkWas && _folk.Visible) return;
        bool turned = _folkTitle.Text != title;
        _folkWas = now;
        _folkTitle.Text = title;
        _folkNote.Text = Lit(note); _folkNote.Visible = note != "";
        foreach (var child in _folkRows.GetChildren()) { _folkRows.RemoveChild(child); child.QueueFree(); }
        foreach (var r in rows)
        {
            var one = new VBoxContainer();
            one.AddThemeConstantOverride("separation", 4);
            if (r.Text != "") { var text = Rich(FolkWide - 14); text.Text = Lit(r.Text); one.AddChild(text); }
            if (r.Buttons.Length > 0)
            {
                var row = new HFlowContainer { CustomMinimumSize = new Vector2(FolkWide - 14, 0) };
                foreach (var (id, label, can) in r.Buttons) row.AddChild(PicOf(id) is { } pic ? Pictured(pic, id, label, can) : FolkButton(id, label, can));
                one.AddChild(row);
            }
            _folkRows.AddChild(one);
        }
        if (turned) _folkScroll.ScrollVertical = 0;
        _folk.Visible = true;
    }
}

/// <summary>The red that comes over the eyes when somebody is struck.</summary>
public partial class Pain : ColorRect
{
    public float Left;
    public override void _Process(double delta) { if (Left <= 0 && Color.A <= 0) return; Color = new Color(0.25f, 0.02f, 0.02f, 0.75f * Left); Left = Mathf.Max(0, Left - (float)delta * 1.6f); }
}
