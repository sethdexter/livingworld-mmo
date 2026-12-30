using Godot;
using LivingWorld.Net;
using System.Linq;
namespace LivingWorld.View;

// The same panels for somebody playing on a server: a clock nobody can stop, and pages the server has written.
public partial class RealmHud
{
    const string OnlineHelp = "F1 how to play  ·  F2 a note about the game  ·  WASD walks  ·  F does what is nearest  ·  J you and your jobs  ·  I what you carry  ·  O what to do next  ·  Y what to work towards  ·  L land and beasts  ·  K workshop  ·  B builds  ·  G takes up a weapon  ·  Space springs aside  ·  Shift jogs while your breath lasts  ·  middle mouse runs on  ·  C crouches  ·  R sneaks  ·  T lights a torch  ·  Z lies down to sleep  ·  Enter speaks to those near";
    /// <summary>Puts away what only the master of a land has a use for: the pace, the skips, the chronicle.</summary>
    public void BeOnline() { SetAfoot(true); _buttons["pause"].GetParent<Control>().Visible = false; _footHelp.Text = OnlineHelp; _footHelp.AutowrapMode = TextServer.AutowrapMode.WordSmart; _footHelp.CustomMinimumSize = new Vector2(900, 0); _footHelp.HorizontalAlignment = HorizontalAlignment.Right; Outlined(_footHelp); _online = true;
        // Words stand on the land itself, with nothing behind them.
        foreach (var p in new[] { _prompt, _purse, _folkWay, _top.GetParent().GetParent<PanelContainer>() }) p.AddThemeStyleboxOverride("panel", new StyleBoxEmpty()); foreach (var l in new[] { _promptText, _purseText, _folkWayText }) Outlined(l); _purseText.AddThemeColorOverride("font_color", new Color(0.88f, 0.6f, 0.4f)); _top.AddThemeConstantOverride("outline_size", 5); _top.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.65f)); }
    bool _online;
    /// <summary>While it is on, what is worth doing, the jobs in hand and the keys are shown. Otherwise the screen is the land and little more.</summary>
    public bool Peek;
    static void Outlined(Label l) { l.AddThemeConstantOverride("outline_size", 5); l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.65f)); }
    /// <summary>The page that tells somebody new what there is to do and which key does it. It is the game's own, and the server knows nothing of it.</summary>
    public void SetGuide() => SetSheet(new("How to play", "Nobody tells you what to do here. The people of this land live their own lives, and you live among them.", new Line[]
    {
        new($"{K("W A S D")} walk, {K("Shift")} jogs for as long as your breath lasts, a click of the middle mouse button walks on by itself, {K("Q E")} turn the view, the wheel zooms, and at its nearest it comes down behind your shoulder. There the mouse is the view: you look and face where you turn it, {K("Alt")} held gives the pointer back to press something, and the wheel back out gives the angled view again. {K("F")} does what is nearest: the words at the bottom say what."),
        new($"First, drink at a brook or a well, and get bread. Speak to anybody in a village with {K("F")}, or knock at a door with {K("N")}, and ask what people want done and who has a bed. They show you the way to whoever wants it, and it is agreed with them. {K("Tab")} shows what is worth doing near you and every key, and hides it again; {K("O")} goes through it one by one, {K("Y")} shows what to work towards."),
        new($"{K("I")} is what you carry: a pouch, a satchel and, once you have sewn one, a back pack. A body carries 40 kg and two weapons, one in the hand and one on the back. A cart or a horse takes more: the same page shows what is on your cart, sets it down and takes it along again. It stands where you leave it, for anybody to come at. And what you cannot carry lies at your feet."),
        new($"{K("J")} is you and your affairs, {K("L")} your land and beasts, {K("K")} your workshop. {K("B")} builds, {K("H")} hunts, {K("P")} picks what grows, {K("U")} splits logs into planks, {K("X")} rides."),
        new($"{K("C")} crouches: in the dark you are seen from less far. {K("R")} sneaks, standing or crouched: you are heard from less far. Both are slow, and the same key again ends each. {K("Z")} lies you down to sleep, in a bed of yours if you stand by it and else on the bare ground, where sleep is poor. {K("Z")} again, or a step, gets you up."),
        new("You deal with everybody alike: put down what you give, pick what you want for it, and agree."),
        new($"{K("G")} takes up a weapon, a click strikes, the right button holds up a shield, {K("Space")} springs aside. Blows and springs take breath, and a blow is heaviest just after you have slipped one. Guards come for whoever does wrong. Whoever is killed drops all they carry."),
        new($"{K("Enter")} speaks to those near. {K("F2")} sends a note about the game, if something breaks or makes no sense, to whoever opened this land. {K("F9")} turns sound off and on, {K("F10")} the music."),
        new($"An hour here is ten minutes of yours, and the land goes on without you. {K("F1")} shows this again.")
    }));
    static string K(string key) => $"[color=#e3a857]{key}[/color]";
    public void SetStatus(string text) { if (_top.Text != text) _top.Text = text; }
    public void SetSheet(Sheet? page) { if (page == null) HideFolk(); else SetFolk(page.Title, page.Note, page.Lines.Select(l => new TownRow(l.Text, l.Knobs.Select(k => (k.Id, k.Label, k.Can)).ToArray())).ToList(), page.Box); }
}
