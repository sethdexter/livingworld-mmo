using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
namespace LivingWorld.View;

// What the player could work towards for a season or a year: a page with how far they have come with each, and which one they have set their heart on.
public partial class RealmHud
{
    PanelContainer? _longer; string _longerWas = "";
    static readonly Color Steel = new(0.62f, 0.72f, 0.8f), Reached = new(0.72f, 0.66f, 0.4f);
    public bool AimsOpen => _longer != null;

    /// <summary>Lays the page out, or puts it away if there is nothing to lay out.</summary>
    public void Aims(IReadOnlyList<Ambition>? all, string heart)
    {
        if (all == null) { _longer?.QueueFree(); _longer = null; _longerWas = ""; return; }
        string now = heart + string.Join('\n', all.Select(a => a.What + string.Join('|', a.Rungs.Select(r => $"{r.What}{r.How}{r.Done}{r.Part:0.00}")))); if (_longer != null && now == _longerWas) return; _longerWas = now; _longer?.QueueFree();
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 10); box.AddChild(Line("What to work towards", 26, new Color(0.88f, 0.8f, 0.62f), 900)); box.AddChild(Line("Nobody asks any of this of you. Click one to keep it in sight, and again to let it go.", 14, Dim, 900));
        var two = new GridContainer { Columns = 2 }; two.AddThemeConstantOverride("h_separation", 14); two.AddThemeConstantOverride("v_separation", 12); box.AddChild(two); foreach (var a in all) two.AddChild(Aim(a, a.Id == heart));
        // Beside what is worth doing today, not over it, and solid enough to read against anything.
        _longer = Panel(box); var solid = new StyleBoxFlat { BgColor = new Color(0.055f, 0.045f, 0.04f, 0.97f), BorderColor = new Color(0.4f, 0.3f, 0.18f) }; solid.SetBorderWidthAll(1); solid.SetCornerRadiusAll(3); solid.SetContentMarginAll(14); _longer.AddThemeStyleboxOverride("panel", solid);
        _prompt.GetParent().AddChild(_longer); _longer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterRight, Control.LayoutPresetMode.Minsize, 40); _longer.GrowHorizontal = Control.GrowDirection.Begin; _longer.GrowVertical = Control.GrowDirection.Both; _longer.OffsetTop -= 28; _longer.OffsetBottom -= 28;
    }

    /// <summary>The key that sets about each of them.</summary>
    static string Key(Ambition a) => a.Id switch { "roof" => " B builds.", "land" => " L shows the land about you.", "trade" => " K is for workshops.", "stall" => " J has your stall.", _ => "" };
    static string Small(string s) => char.ToLower(s[0]) + s[1..];
    static Label Line(string text, int size, Color colour, float wide)
    {
        var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(wide, 0), MouseFilter = Control.MouseFilterEnum.Ignore }; l.AddThemeFontSizeOverride("font_size", size); l.AddThemeColorOverride("font_color", colour); return l;
    }

    Control Aim(Ambition a, bool heart)
    {
        const float Wide = 440; var card = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop, MouseDefaultCursorShape = Control.CursorShape.PointingHand, SizeFlagsVertical = Control.SizeFlags.Fill };
        var plain = new StyleBoxFlat { BgColor = heart ? new Color(0.17f, 0.2f, 0.23f, 0.9f) : new Color(0.1f, 0.085f, 0.07f, 0.6f), BorderColor = heart ? Steel : new Color(0.3f, 0.25f, 0.18f) }; plain.SetBorderWidthAll(1); plain.SetCornerRadiusAll(3); plain.SetContentMarginAll(10); card.AddThemeStyleboxOverride("panel", plain);
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; box.AddThemeConstantOverride("separation", 3); card.AddChild(box);
        box.AddChild(Line(a.What, 19, a.Whole ? Reached : Steel, Wide)); box.AddChild(Line(a.Why, 13, Dim, Wide)); box.AddChild(new StepBar { Aim = a, CustomMinimumSize = new Vector2(Wide, 12), MouseFilter = Control.MouseFilterEnum.Ignore });
        // All that is done in one line, then the step they are at in full, then what comes after it.
        var done = a.Rungs.Where(r => r.Done).Select(r => Small(r.What)).ToList(); if (done.Count > 0) box.AddChild(Line($"Done: {string.Join(", ", done)}.", 13, Reached, Wide));
        if (a.Next is { } next) { box.AddChild(Line(next.What, 16, new Color(0.9f, 0.86f, 0.76f), Wide)); box.AddChild(Line(next.How + Key(a), 14, new Color(0.76f, 0.7f, 0.6f), Wide)); }
        var after = a.Rungs.Where(r => !r.Done).Skip(1).Select(r => Small(r.What)).ToList(); if (after.Count > 0) box.AddChild(Line($"Then: {string.Join(", ", after)}.", 13, Dim, Wide));
        card.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { card.AcceptEvent(); _picks("heart:" + a.Id); } }; return card;
    }
}

/// <summary>How far somebody has come with something, a stretch for each step.</summary>
public partial class StepBar : Control
{
    public Ambition Aim = null!;
    public override void _Draw()
    {
        var rungs = Aim.Rungs.OrderByDescending(r => r.Done).ToList(); int n = rungs.Count; const float Gap = 3; float wide = (Size.X - Gap * (n - 1)) / n, top = (Size.Y - 6) / 2; bool next = true;
        for (int i = 0; i < n; i++)
        {
            var r = rungs[i]; float left = i * (wide + Gap); DrawRect(new Rect2(left, top, wide, 6), new Color(0.03f, 0.025f, 0.02f, 0.9f)); float part = r.Done ? 1 : next ? Mathf.Clamp((float)r.Part, 0, 0.95f) : 0; if (!r.Done) next = false;
            if (part > 0) DrawRect(new Rect2(left, top, wide * part, 6), r.Done ? new Color(0.72f, 0.66f, 0.4f) : new Color(0.5f, 0.6f, 0.68f));
        }
    }
}
