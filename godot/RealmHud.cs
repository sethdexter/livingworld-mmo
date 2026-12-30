using Godot;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>What is written on the screen over the land: the hour, the pages, and what is said in passing.</summary>
public partial class RealmHud : CanvasLayer
{
    /// <summary>The look of every panel, for panels made elsewhere.</summary>
    public Theme Look = null!;
    public Action<string>? Command;
    static readonly Color Ink = new(0.86f, 0.8f, 0.68f);
    RichTextLabel _top = null!; Label _flash = null!;
    double _flashLeft;

    /// <summary>The look of every panel, also for the door, which stands before any land.</summary>
    public static Theme NewLook()
    {
        var theme = new Theme { DefaultFont = GD.Load<FontFile>("res://fonts/Alegreya.ttf"), DefaultFontSize = 17 };
        StyleBoxFlat Box(Color bg, Color border, int margin)
        {
            var s = new StyleBoxFlat { BgColor = bg, BorderColor = border };
            s.SetCornerRadiusAll(2); s.SetContentMarginAll(margin);
            return s;
        }
        var edge = new Color(0.36f, 0.28f, 0.17f);
        theme.SetStylebox("panel", "PanelContainer", Box(new Color(0.05f, 0.045f, 0.04f, 0.8f), edge, 14));
        theme.SetStylebox("normal", "Button", Box(new Color(1, 0.92f, 0.78f, 0.09f), edge, 6));
        theme.SetStylebox("hover", "Button", Box(new Color(0.55f, 0.43f, 0.25f, 0.6f), edge, 6));
        theme.SetStylebox("pressed", "Button", Box(new Color(0.6f, 0.46f, 0.26f, 0.8f), edge, 6));
        theme.SetStylebox("focus", "Button", new StyleBoxEmpty()); theme.SetStylebox("disabled", "Button", Box(new Color(1, 0.92f, 0.78f, 0.03f), edge, 6)); theme.SetColor("font_disabled_color", "Button", new Color(0.6f, 0.55f, 0.46f, 0.6f)); theme.SetStylebox("panel", "TooltipPanel", Box(new Color(0.05f, 0.045f, 0.04f, 0.95f), edge, 6));
        theme.SetColor("font_color", "Button", Ink);
        theme.SetColor("font_hover_color", "Button", new Color(1, 0.93f, 0.8f));
        theme.SetColor("font_pressed_color", "Button", new Color(1, 0.93f, 0.8f));
        theme.SetFontSize("font_size", "Button", 15);
        theme.SetColor("font_color", "Label", Ink);
        theme.SetColor("default_color", "RichTextLabel", Ink);

        return theme;
    }

    public override void _Ready()
    {
        var root = new Control { Theme = Look = NewLook(), MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        var left = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        left.AddThemeConstantOverride("separation", 8);
        root.AddChild(left);
        left.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft, Control.LayoutPresetMode.Minsize, 14);

        left.AddChild(Panel(_top = Rich(430)));

        _flash = new Label { Visible = false, HorizontalAlignment = HorizontalAlignment.Center };
        _flash.AddThemeFontSizeOverride("font_size", 22);
        Outlined(_flash); root.AddChild(_flash);
        _flash.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop, Control.LayoutPresetMode.Minsize, 110);
        _flash.GrowHorizontal = Control.GrowDirection.Both;
        _flash.AutowrapMode = TextServer.AutowrapMode.WordSmart; _flash.CustomMinimumSize = new Vector2(620, 0);

        AddFolk(root); Outline();
    }

    static PanelContainer Panel(Control inside) { var p = new PanelContainer(); p.AddChild(inside); return p; }

    static RichTextLabel Rich(float width) => new()
    {
        BbcodeEnabled = true, FitContent = true, ScrollActive = false, CustomMinimumSize = new Vector2(width, 0),
        MouseFilter = Control.MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart,
    };

    public void ClearFlash() { _flashLeft = 0; _flash.Visible = false; }
    public void Flash(string text) { _flash.Text = text; _flash.Visible = true; _flashLeft = 6; }

    public override void _Process(double delta)
    {
        if (_flashLeft > 0 && (_flashLeft -= delta) <= 0) _flash.Visible = false;
        Middle(); ShowFeel();
    }
}
