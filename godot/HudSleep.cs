using Godot;
using LivingWorld.Sim;
namespace LivingWorld.View;

// How the player's sleep is going, on a small page while they lie asleep.
public partial class RealmHud
{
    PanelContainer? _sleep; Slumber _sleepWas;
    /// <summary>Shows how their sleep is going, or puts it away once they are up.</summary>
    public void Sleep(Slumber? now)
    {
        if (now is not { } s) { _sleep?.QueueFree(); _sleep = null; return; }
        if (_sleep != null && s == _sleepWas) return; _sleepWas = s; _sleep?.QueueFree(); const float Wide = 260;
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 5); int minutes = Mathf.RoundToInt(s.Hours * 60);
        Row(s.Where, minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60:00} min", 17, new Color(0.89f, 0.66f, 0.34f));
        Measure("Health", s.Health, s.Mended, new Color(0.7f, 0.36f, 0.26f)); Measure("Exhaustion", 100 - s.Work + s.Eased, s.Eased, new Color(0.72f, 0.6f, 0.38f), $"{100 - s.Work}%{(s.Eased > 0 ? $"  (-{s.Eased})" : "")}");
        box.AddChild(Line(s.Says, 14, new Color(0.78f, 0.71f, 0.59f), Wide));
        _sleep = Panel(box); _sleep.Theme = Small(); _sleep.AddThemeStyleboxOverride("panel", Folder); _sleep.MouseFilter = Control.MouseFilterEnum.Ignore; _prompt.GetParent().AddChild(_sleep);
        _sleep.GrowHorizontal = Control.GrowDirection.Both; _sleep.GrowVertical = Control.GrowDirection.Begin; _sleep.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.Minsize, 170);

        void Row(string left, string right, int size, Color colour) { var row = new HBoxContainer(); var l = Line(left, size, colour, 0); l.AutowrapMode = TextServer.AutowrapMode.Off; l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; var r = Line(right, 14, colour, 0); r.AutowrapMode = TextServer.AutowrapMode.Off; row.AddChild(l); row.AddChild(r); box.AddChild(row); }
        // What sleep has given, or taken off, stands lighter at the end of the bar.
        void Measure(string what, int has, int gained, Color colour, string? says = null)
        {
            Row(what, says ?? (gained > 0 ? $"{has}%  (+{gained})" : $"{has}%"), 14, new Color(0.9f, 0.86f, 0.76f)); var bar = new Panel { CustomMinimumSize = new Vector2(Wide, 6), MouseFilter = Control.MouseFilterEnum.Ignore }; bar.AddThemeStyleboxOverride("panel", Flat(new Color(1, 0.92f, 0.78f, 0.12f))); box.AddChild(bar);
            foreach (var (from, to, c) in new[] { (0, has - gained, colour), (has - gained, has, colour.Lightened(0.4f)) }) if (to > from) { var part = new ColorRect { Color = c, MouseFilter = Control.MouseFilterEnum.Ignore }; bar.AddChild(part); part.AnchorLeft = from / 100f; part.AnchorRight = to / 100f; part.AnchorBottom = 1; }
        }
    }
}
