using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
namespace LivingWorld.View;

// How the player's own body is, written small at the foot of the screen, what is worth doing near by, and the card the game opens with. Nothing here hangs over anybody's head.
public partial class RealmHud
{
    BodyMarks _marks = null!; PanelContainer _aims = null!; VBoxContainer _aimRows = null!; string _aimsWas = ""; Action<string> _picks = _ => { };
    static readonly Color Dim = new(0.78f, 0.71f, 0.59f);

    public void AddFeel(Action<string> picks)
    {
        _picks = picks; var root = _prompt.GetParent<Control>(); root.AddChild(_marks = new BodyMarks { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false }); _marks.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); root.MoveChild(_marks, 0);
        _aimRows = new VBoxContainer(); _aimRows.AddThemeConstantOverride("separation", 3); _aims = Panel(_aimRows); _aims.Theme = Small(); _aims.AddThemeStyleboxOverride("panel", Framed(18)); _aims.Visible = false; root.GetChildren().OfType<VBoxContainer>().First().AddChild(_aims);
    }

    public void Body(float health, bool limps, float breath, bool showBreath, float opening) { _marks.Visible = true; _marks.Health = health; _marks.Limps = limps; _marks.Breath = breath; _marks.ShowBreath = showBreath; _marks.Opening = opening; }
    public void Spent() => _marks.SpentFor = 0.5f;
    public void Stroke(float part, float bites, float near, float cut) { _marks.Part = part; _marks.Bites = bites; _marks.Near = near; _marks.Cut = cut; }
    public void Clean() => _marks.CleanFor = 0.35f;
    public void Mistimed() => _marks.MissedFor = 0.3f;
    /// <summary>A word or two that are gone in a moment.</summary>
    public void Word(string text) { _marks.Said = text; _marks.SaidFor = 0.9f; }

    /// <summary>The jobs in hand, and what is worth doing near by. Rebuilt only when it says something else, so that no line moves from under the mouse.</summary>
    public void SetProspects(List<(string Id, string What, string Why, bool On)> jobs, List<Prospect> all, string? picked, Ambition? longer = null)
    {
        var sum = new StringBuilder(picked); foreach (var j in jobs) sum.Append('\n').Append(j.What).Append(j.Why).Append(j.On); foreach (var p in all) sum.Append('\n').Append(p.What).Append(p.Why).Append(Far(p.Metres)); if (longer != null) sum.Append('\n').Append(longer.What).Append(longer.Next?.How).Append(longer.Part); string now = sum.ToString(); if (now == _aimsWas) return; _aimsWas = now;
        foreach (var c in _aimRows.GetChildren()) { _aimRows.RemoveChild(c); c.QueueFree(); }
        if (jobs.Count > 0) { Head("In hand"); foreach (var j in jobs) Row(j.Id, j.What, j.Why, j.On, new Color(0.84f, 0.72f, 0.44f)); }
        if (all.Count > 0) { Head("Worth doing here"); foreach (var p in all) Row(p.Id, p.What, $"{p.Why}{(p.Metres > 60 ? $" {Far(p.Metres)} off." : "")}", p.Id == picked, p.Kind switch { ProspectKind.Need => new Color(0.86f, 0.62f, 0.42f), ProspectKind.Fight => new Color(0.82f, 0.4f, 0.34f), ProspectKind.Gain => new Color(0.66f, 0.74f, 0.8f), _ => new Color(0.84f, 0.76f, 0.5f) }); }
        if (longer is { Next: { } next }) { Head($"In the long run ({(_online ? "Y" : "I")})"); Row("longer", longer.What, $"{next.What}. {next.How}", false, Steel); _aimRows.AddChild(new StepBar { Aim = longer, CustomMinimumSize = new Vector2(330, 9), MouseFilter = Control.MouseFilterEnum.Ignore }); }
        _aims.CallDeferred(Control.MethodName.ResetSize);
        void Head(string text) { var l = new Label { Text = text }; l.AddThemeFontSizeOverride("font_size", 14); l.AddThemeColorOverride("font_color", Dim); _aimRows.AddChild(l); }
        void Row(string id, string what, string why, bool on, Color colour)
        {
            var b = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(330, 0), MouseDefaultCursorShape = Control.CursorShape.PointingHand }; var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; box.AddThemeConstantOverride("separation", -2);
            var plain = new StyleBoxFlat { BgColor = on ? new Color(0.3f, 0.21f, 0.1f, 0.75f) : Colors.Transparent }; plain.SetCornerRadiusAll(3); plain.SetContentMarginAll(5); var under = (StyleBoxFlat)plain.Duplicate(); under.BgColor = new Color(0.36f, 0.27f, 0.15f, 0.8f); b.AddThemeStyleboxOverride("panel", plain); b.MouseEntered += () => b.AddThemeStyleboxOverride("panel", under); b.MouseExited += () => b.AddThemeStyleboxOverride("panel", plain);
            Label Text(string t, int size, Color c) { var l = new Label { Text = t, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(320, 0), MouseFilter = Control.MouseFilterEnum.Ignore }; l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", c); return l; }
            box.AddChild(Text(char.ToUpper(what[0]) + what[1..], 16, colour)); box.AddChild(Text(why, 13, Dim)); b.AddChild(box); b.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { b.AcceptEvent(); _picks(id); } }; _aimRows.AddChild(b);
        }
    }
    static string Far(double metres) => metres < 1000 ? $"{Math.Round(metres / 25) * 25:0} m" : $"{metres / 1000:0.0} km";
    /// <summary>Put away while they are not on foot, or have a wide page open.</summary>
    void ShowFeel() { if (_aims == null) return;     // before the player is there
        bool on = _online || _footHelp.Visible; if (_online) _footHelp.Visible = Peek; _aims.Visible = on && (!_online || Peek) && _aimRows.GetChildCount() > 0; if (!on) { _marks.Visible = false; Aims(null, ""); } }

    // ---- the card the game opens with ----

    /// <summary>Lays a card over everything, with a few ways to go on. Whoever is asked for one of them takes the card away.</summary>
    public Control Card(string title, string note, params (string Label, string Note, Action Do)[] ways)
    {
        var over = new ColorRect { Color = new Color(0.02f, 0.02f, 0.02f, 0.72f), MouseFilter = Control.MouseFilterEnum.Stop }; _prompt.GetParent().AddChild(over); over.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); var middle = new CenterContainer(); over.AddChild(middle); middle.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(560, 0) }; box.AddThemeConstantOverride("separation", 10); var head = new Label { Text = title, HorizontalAlignment = HorizontalAlignment.Center }; head.AddThemeFontSizeOverride("font_size", 36); box.AddChild(head);
        var say = new Label { Text = note, AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(540, 0) }; say.AddThemeColorOverride("font_color", Dim); box.AddChild(say);
        foreach (var (label, about, act) in ways)
        {
            var b = new Button { Text = label, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 46) }; b.AddThemeFontSizeOverride("font_size", 20); b.Pressed += act; box.AddChild(b);
            var l = new Label { Text = about, AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(540, 0) }; l.AddThemeFontSizeOverride("font_size", 14); l.AddThemeColorOverride("font_color", Dim); box.AddChild(l);
        }
        middle.AddChild(Panel(box)); return over;
    }
    PanelContainer? _tale; Label _taleHead = null!, _taleText = null!;
    /// <summary>What is said while the years go by before a life begins. Null puts it away.</summary>
    public void Tale(string? head, string text = "")
    {
        if (head == null) { _tale?.QueueFree(); _tale = null; return; }
        if (_tale == null)
        {
            var box = new VBoxContainer { CustomMinimumSize = new Vector2(620, 0) }; foreach (var l in new[] { _taleHead = new Label { HorizontalAlignment = HorizontalAlignment.Center }, _taleText = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(600, 0) } }) box.AddChild(l);
            _taleHead.AddThemeFontSizeOverride("font_size", 26); _tale = Panel(box); _prompt.GetParent().AddChild(_tale); _tale.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.Minsize, 60); _tale.GrowHorizontal = Control.GrowDirection.Both; _tale.GrowVertical = Control.GrowDirection.Begin;
        }
        _taleHead.Text = head; _taleText.Text = text;
    }
    public void Plain(bool on) { foreach (var c in _aboveOnly) c.Visible = !on; if (on) _wait.Visible = false; }
}

/// <summary>How the player is: health and breath as two thin bars at the foot of the screen, and the swing of an axe while they are cutting.</summary>
public partial class BodyMarks : Control
{
    public float Health = 1, Breath = 1, Opening, SpentFor, Part = -1, Bites, Near, Cut, CleanFor, MissedFor, SaidFor; public bool Limps, ShowBreath; public string Said = "";
    float _health = 1, _breath = 1;
    public override void _Process(double delta) { float d = (float)delta; _health = Mathf.MoveToward(_health, Health, d * 0.7f); _breath = Mathf.Lerp(_breath, Breath, 1 - Mathf.Exp(-18 * d)); SpentFor -= d; CleanFor -= d; MissedFor -= d; SaidFor -= d; if (Visible) QueueRedraw(); }
    public override void _Draw()
    {
        float mid = Size.X / 2, y = Size.Y - 154; const float Wide = 260; var back = new Color(0.03f, 0.025f, 0.02f, 0.8f);
        void Bar(float top, float tall, float part, float was, Color c) { DrawRect(new Rect2(mid - Wide / 2 - 2, top - 2, Wide + 4, tall + 4), back); if (was > part) DrawRect(new Rect2(mid - Wide / 2, top, Wide * was, tall), new Color(0.75f, 0.62f, 0.45f, 0.8f)); DrawRect(new Rect2(mid - Wide / 2, top, Wide * Mathf.Clamp(part, 0, 1), tall), c); }
        if (Health < 0.995f || ShowBreath) Bar(y, 7, Health, _health, Limps ? new Color(0.72f, 0.1f, 0.06f) : new Color(0.52f, 0.1f, 0.07f));
        if (ShowBreath) Bar(y + 12, 4, _breath, 0, SpentFor > 0 ? new Color(0.85f, 0.3f, 0.2f) : new Color(0.68f, 0.7f, 0.62f));
        var font = GetThemeFont("font", "Label");
        if (Opening > 0) { float w = 120 * Opening; DrawRect(new Rect2(mid - w / 2, y - 10, w, 3), new Color(0.95f, 0.85f, 0.55f, 0.9f)); }
        if (SaidFor > 0) DrawString(font, new Vector2(0, y - 17), Said, HorizontalAlignment.Center, Size.X, 22, new Color(0.96f, 0.88f, 0.66f, Mathf.Min(1, SaidFor * 3)));
        if (Part < 0) return;
        // The stroke: a mark runs along, and the pale stretch is where the axe bites.
        float left = mid - 110, top = Size.Y - 192, W = 220; DrawRect(new Rect2(left - 3, top - 3, W + 6, 16), back); DrawRect(new Rect2(left + W * (Bites - Near), top, W * Near * 2, 10), CleanFor > 0 ? new Color(1, 0.88f, 0.5f) : new Color(0.62f, 0.54f, 0.36f, 0.85f));
        DrawRect(new Rect2(left + W * Mathf.Min(Part, 1) - 2, top - 5, 4, 20), MissedFor > 0 ? new Color(0.85f, 0.25f, 0.15f) : new Color(0.95f, 0.92f, 0.82f)); DrawRect(new Rect2(left, top + 16, W * Mathf.Clamp(Cut, 0, 1), 3), new Color(0.72f, 0.55f, 0.33f));
        DrawString(font, new Vector2(0, top - 12), CleanFor > 0 ? "Clean" : "F as the axe bites", HorizontalAlignment.Center, Size.X, 15, new Color(0.8f, 0.74f, 0.62f));
    }
}
