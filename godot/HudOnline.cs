using Godot;
using LivingWorld.Net;
using System.Linq;
namespace LivingWorld.View;

// The same panels for somebody playing on a server: a clock nobody can stop, and pages the server has written.
public partial class RealmHud
{
    const string OnlineHelp = "F1 how to play  ·  WASD walks  ·  F does what is nearest  ·  J you and your jobs  ·  I what to work towards  ·  L land and beasts  ·  K workshop  ·  B builds  ·  G takes up a weapon  ·  Space springs aside  ·  Shift sprints  ·  C crouches  ·  R sneaks  ·  T lights a torch  ·  Z lies down to sleep  ·  Enter speaks to those near";
    /// <summary>Puts away what only the master of a land has a use for: the pace, the skips, the chronicle.</summary>
    public void BeOnline() { SetAfoot(true); _buttons["pause"].GetParent<Control>().Visible = false; _footHelp.Text = OnlineHelp; }
    /// <summary>The page that tells somebody new what there is to do and which key does it. It is the game's own, and the server knows nothing of it.</summary>
    public void SetGuide() => SetSheet(new("How to play", "Nobody tells you what to do here. The people of this land live their own lives, and you live among them.", new Line[]
    {
        new($"{K("W A S D")} walk, {K("Shift")} sprints, {K("Q E")} turn the view, the wheel zooms, and at its nearest it comes down behind your shoulder. There the mouse is the view: you look and face where you turn it, {K("Alt")} held gives the pointer back to press something, and the wheel back out gives the angled view again. {K("F")} does what is nearest: the words at the bottom say what."),
        new($"First, drink at a brook or a well, and get bread. Speak to anybody in a village with {K("F")}, or knock at a door with {K("N")}, and ask what people want done and who has a bed. They show you the way to whoever wants it, and it is agreed with them. {K("O")} goes through what is worth doing near you, {K("I")} shows what to work towards."),
        new($"{K("J")} is you, {K("L")} your land and beasts, {K("K")} your workshop. {K("B")} builds, {K("H")} hunts, {K("P")} picks what grows, {K("U")} splits logs into planks, {K("X")} rides."),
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
