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
        StyleBoxTexture Strap(float light, float solid = 1) { var s = Painted("strap", 8, 8, 6); s.ContentMarginLeft = s.ContentMarginRight = 12; s.ModulateColor = new Color(light, light, light, solid); return s; }
        var edge = new Color(0.36f, 0.28f, 0.17f);
        theme.SetStylebox("panel", "PanelContainer", Box(new Color(0.05f, 0.045f, 0.04f, 0.8f), edge, 14));
        theme.SetStylebox("normal", "Button", Strap(0.85f)); theme.SetStylebox("hover", "Button", Strap(1.25f)); var lit = Strap(1); lit.ModulateColor = new Color(1.35f, 1.2f, 0.75f); theme.SetStylebox("pressed", "Button", lit); theme.SetStylebox("disabled", "Button", Strap(0.6f, 0.45f));
        theme.SetStylebox("normal", "LineEdit", Box(new Color(0.03f, 0.025f, 0.02f, 0.75f), edge, 5)); theme.SetStylebox("focus", "LineEdit", Box(new Color(0.9f, 0.68f, 0.4f, 0.12f), edge, 5)); theme.SetStylebox("read_only", "LineEdit", Box(new Color(0.03f, 0.025f, 0.02f, 0.4f), edge, 5)); theme.SetColor("font_color", "LineEdit", Ink);
        theme.SetStylebox("scroll", "VScrollBar", Box(new Color(0.03f, 0.025f, 0.02f, 0.5f), edge, 3)); foreach (var state in new[] { "grabber", "grabber_highlight", "grabber_pressed" }) theme.SetStylebox(state, "VScrollBar", Box(new Color(0.55f, 0.36f, 0.2f), edge, 3));
        theme.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = new Color(0.72f, 0.5f, 0.3f, 0.5f), Thickness = 1 });
        theme.SetStylebox("focus", "Button", new StyleBoxEmpty()); theme.SetColor("font_disabled_color", "Button", new Color(0.6f, 0.55f, 0.46f, 0.6f)); theme.SetStylebox("panel", "TooltipPanel", Box(new Color(0.05f, 0.045f, 0.04f, 0.95f), edge, 6));
        theme.SetColor("font_color", "Button", Ink);
        theme.SetColor("font_hover_color", "Button", new Color(1, 0.93f, 0.8f));
        theme.SetColor("font_pressed_color", "Button", new Color(1, 0.93f, 0.8f));
        theme.SetFontSize("font_size", "Button", 15);
        theme.SetColor("font_color", "Label", Ink);
        theme.SetColor("default_color", "RichTextLabel", Ink);

        return theme;
    }

    /// <summary>A painted thing as the back of a panel of any size: its corners stay as they are, and what is between them is repeated.</summary>
    public static StyleBoxTexture Painted(string name, float across, float down, float inside)
    {
        var s = new StyleBoxTexture { Texture = Pic(name), TextureMarginLeft = across, TextureMarginRight = across, TextureMarginTop = down, TextureMarginBottom = down, AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.TileFit, AxisStretchVertical = StyleBoxTexture.AxisStretchMode.TileFit };
        s.SetContentMarginAll(inside); return s;
    }
    static StyleBoxTexture Folder => Painted("page_folder", 38, 38, 32);
    public static StyleBoxTexture Tray => Painted("page_tray", 34, 34, 28);
    static StyleBoxTexture Notebook => Painted("page_notebook", 40, 51, 34);
    public static StyleBoxTexture Board => Painted("page_board", 58, 40, 42);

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
