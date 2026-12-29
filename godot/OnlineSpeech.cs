using Godot;
using LivingWorld.Net;
using System;
using System.Collections.Generic;
using System.Linq;

namespace LivingWorld.View;

// What is said hangs over whoever said it for a few breaths and is gone. There is no list of what was said: whoever wants it kept writes it down.
public partial class OnlineMain
{
    sealed class Spoken { public int Who; public double Until; public PanelContainer Panel = null!; }
    readonly List<Spoken> _spoken = new();

    void Bubble(int who, int loud, string text)
    {
        foreach (var old in _spoken.Where(s => s.Who == who).ToList()) { old.Panel.QueueFree(); _spoken.Remove(old); }
        var label = new Label { Text = loud == 0 ? $"({text})" : loud == 2 ? text.ToUpperInvariant() : text, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(Math.Min(360, 40 + text.Length * (loud == 2 ? 15 : 10)), 0), HorizontalAlignment = HorizontalAlignment.Center };
        label.AddThemeFontSizeOverride("font_size", loud == 0 ? 14 : loud == 2 ? 26 : 18); label.AddThemeColorOverride("font_color", loud == 0 ? new Color(0.25f, 0.25f, 0.25f) : new Color(0.08f, 0.07f, 0.06f));
        var box = new StyleBoxFlat { BgColor = new Color(0.96f, 0.93f, 0.85f, loud == 0 ? 0.8f : 0.95f), ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 5, ContentMarginBottom = 5 }; box.SetCornerRadiusAll(9);
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false }; panel.AddThemeStyleboxOverride("panel", box); panel.AddChild(label); _said.GetParent().AddChild(panel);
        _spoken.Add(new Spoken { Who = who, Until = _time + Math.Min(9, 3 + 0.06 * text.Length), Panel = panel });
    }

    /// <summary>Each bubble stays over its speaker's head as they and the eye move. A voice whose owner is out of sight hangs at the foot of the screen.</summary>
    void Bubbles()
    {
        for (int i = _spoken.Count - 1; i >= 0; i--)
        {
            var s = _spoken[i]; if (_time > s.Until) { s.Panel.QueueFree(); _spoken.RemoveAt(i); continue; }
            var size = s.Panel.Size; var screen = GetViewport().GetVisibleRect().Size;
            if (s.Who < 0 || s.Who > 0 && !_folkSeen.ContainsKey(s.Who)) { s.Panel.Position = new Vector2((screen.X - size.X) / 2, screen.Y - size.Y - 110); s.Panel.Visible = true; continue; }
            var head = (s.Who == 0 ? _me.Feet : _folkSeen[s.Who].Shown) + Vector3.Up * 2.5f; head = Rise.Up(head);
            if (_rig.Cam.IsPositionBehind(head)) { s.Panel.Visible = false; continue; }
            var at = _rig.Cam.UnprojectPosition(head); s.Panel.Position = new Vector2(Math.Clamp(at.X - size.X / 2, 4, screen.X - size.X - 4), Math.Clamp(at.Y - size.Y, 4, screen.Y - size.Y - 4)); s.Panel.Visible = true;
        }
    }
}
