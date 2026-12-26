using Godot;
using LivingWorld.Net;
using System.Linq;
namespace LivingWorld.View;

// The same panels for somebody playing on a server: a clock nobody can stop, and pages the server has written.
public partial class RealmHud
{
    const string OnlineHelp = "WASD walks  ·  Shift runs  ·  F does what is nearest  ·  J you and your jobs  ·  L land and beasts  ·  K workshop  ·  X rides  ·  G takes up a weapon, then click or V strikes and the right button holds up a shield  ·  B builds  ·  Enter speaks to those near  ·  Q and E turn  ·  wheel zooms";
    /// <summary>Puts away what only the master of a land has a use for: the pace, the skips, the chronicle.</summary>
    public void BeOnline() { SetAfoot(true); _buttons["pause"].GetParent<Control>().Visible = false; _footHelp.Text = OnlineHelp; }
    public void SetStatus(string text) { if (_top.Text != text) _top.Text = text; }
    public void SetSheet(Sheet? page) { if (page == null) HideFolk(); else SetFolk(page.Title, page.Note, page.Lines.Select(l => new TownRow(l.Text, l.Knobs.Select(k => (k.Id, k.Label, k.Can)).ToArray())).ToList(), page.Box); }
}
