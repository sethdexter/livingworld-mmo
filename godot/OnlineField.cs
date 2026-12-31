using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Globalization;
namespace LivingWorld.View;

// Setting out a field of their own. White stakes go where the mouse is, turned and sized as they like; a click asks the server, which says whether it may be.
public partial class OnlineMain
{
    bool _field; Pegs? _fieldPegs; PanelContainer? _fieldPanel; Label _fieldSaid = null!; Point _fieldAt; double _fieldFacing; int _fieldLong = 24, _fieldStrips = 3;

    void LayingOut(bool on)
    {
        if (on) { SetBuilding(false); _visit.Do("close"); _me.Goal = null; _runOn = false; }
        if (on && _fieldPegs == null)
        {
            AddChild(_fieldPegs = new Pegs()); _hud.AddChild(_fieldPanel = new PanelContainer { Theme = _hud.Look });
            _fieldPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop, Control.LayoutPresetMode.Minsize, 60); _fieldPanel.GrowHorizontal = Control.GrowDirection.Both;
            var rows = new VBoxContainer(); _fieldPanel.AddChild(rows); rows.AddChild(_fieldSaid = new Label()); var knobs = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }; rows.AddChild(knobs);
            foreach (var (text, key) in new[] { ("Turn (R)", Key.R), ("Longer (PgUp)", Key.Pageup), ("Shorter (PgDn)", Key.Pagedown), ("Wider (+)", Key.Equal), ("Narrower (-)", Key.Minus), ("Done (Esc)", Key.Escape) })
            { var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None }; b.Pressed += () => FieldKey(key); knobs.AddChild(b); }
        }
        _field = on; if (_fieldPanel != null) _fieldPanel.Visible = on; if (!on) _fieldPegs?.Round(new());
    }
    bool FieldKey(Key key)
    {
        switch (key)
        {
            case Key.R: _fieldFacing = (_fieldFacing + Math.PI / 12) % (2 * Math.PI); return true;
            case Key.Pageup: _fieldLong = Math.Min((int)Realm.FieldLongest, _fieldLong + 4); return true;
            case Key.Pagedown: _fieldLong = Math.Max((int)Realm.FieldShortest, _fieldLong - 4); return true;
            case Key.Equal or Key.KpAdd: _fieldStrips = Math.Min(Realm.FieldMostStrips, _fieldStrips + 1); return true;
            case Key.Minus or Key.KpSubtract: _fieldStrips = Math.Max(1, _fieldStrips - 1); return true;
            case Key.Escape or Key.B: LayingOut(false); return key == Key.Escape;
        }
        return false;
    }
    /// <summary>Takes the keys and the clicks that are the field's while one is being set out.</summary>
    bool FieldInput(InputEvent e)
    {
        if (!_field || Typing) return false;
        if (e is InputEventKey { Pressed: true } key) return FieldKey(key.Keycode);
        if (e is not InputEventMouseButton { Pressed: true } click) return false;
        if (click.ButtonIndex == MouseButton.Right) { LayingOut(false); return true; }
        if (click.ButtonIndex != MouseButton.Left) return false;
        _visit.Do(string.Create(CultureInfo.InvariantCulture, $"layfield:{_fieldAt.X:0.##}:{_fieldAt.Y:0.##}:{_fieldFacing:0.####}:{_fieldLong}:{_fieldStrips}")); return true;
    }
    /// <summary>Every frame: the stakes under the mouse.</summary>
    void Fielding()
    {
        if (!_field) return; if (Rooted || _visit.Gone != null) { LayingOut(false); return; }
        if (_shots == null && Keys.Ground(_rig.Cam, GetViewport().GetMousePosition(), _me.Feet.Y) is { } on) _fieldAt = new Point(on.X, -on.Z);
        _fieldPegs!.Round(new() { Realm.FieldCorners(_fieldAt, _fieldFacing, _fieldLong, _fieldStrips) });
        _fieldSaid.Text = $"A field of {_fieldStrips} {(_fieldStrips == 1 ? "strip" : "strips")}, {_fieldLong} m long, {_fieldStrips * Realm.FieldBroad:0} m wide. Click to take it.{(Map.Distance(_fieldAt, MyPoint) > 40 ? " Too far away. Walk closer." : "")}";
    }
}
