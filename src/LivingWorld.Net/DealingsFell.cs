using System.Globalization;
using LivingWorld.Sim;
namespace LivingWorld.Net;

// Bringing a tree down, stroke by stroke. Which trees stand in a wood is only drawn, so the player's game says which of them it is and how
// large; the server sees to it that there is wood there, within an axe's reach, and that nobody cuts faster than their arms allow. Whether
// a stroke was a clean one is the game's own word too: over a slow line only that end can tell. The most it can ever bring is twice the pace.
sealed partial class Dealings
{
    double _cutSince, _cut, _needs; float _treeSize; Point _tree; int _strokes;
    const double TreeReach = 4, StrokeTakes = Labour.StrokeSeconds * Realm.FellingEase, GivesUp = 40;
    /// <summary>Set when a tree has come down by their hand, until the server has told them.</summary>
    public bool Downed { get; set; }
    /// <summary>Set when there turned out to be no wood where they cut, until the server has told them.</summary>
    public bool Barren { get; set; }
    /// <summary>Set when they have got better at something, until the server has told them.</summary>
    public bool Bettered { get; set; }
    /// <summary>How fast they cut: strokes for every one of somebody who has only just taken up an axe.</summary>
    float Pace => _busy == Busy.Fell ? (float)Mastery.Fells(Me.CraftSkill(Job.Woodcutter)) : 0;

    /// <summary>True if what they ask for had to do with a tree.</summary>
    bool TreeDo(string what, double now)
    {
        if (what is "cut:0" or "cut:1") { if (_busy == Busy.Fell) Cuts(what == "cut:1", now); return true; }
        if (!what.StartsWith("tree:")) return false; var w = what.Split(':'); if (_busy != Busy.None) return true;
        if (w.Length != 4 || !Number(w[1], out double size) || !Number(w[2], out double x) || !Number(w[3], out double y) || size is not (>= 0.9 and <= 2.1)) { _word = "That has changed."; return true; }
        var at = new Point(x, y); int c = Sim.Land.At(at); if (Map.Distance(at, At) > TreeReach || c < 0 || _realm.Land.Trees[c] < WoodToFell) { Barren = true; _word = "There is nothing left here worth felling."; return true; }
        Begin(Busy.Fell, now, GivesUp); _word = _realm.WarnRight(Me, at, Right.Wood); (_tree, _treeSize, _cut, _needs, _cutSince, _strokes) = (at, (float)size, 0, Realm.StrokesFor((float)size), now, 0); return true;
        static bool Number(string s, out double n) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out n) && double.IsFinite(n);
    }
    void Cuts(bool clean, double now)
    {
        // Strokes may come in together after the line has stuck, so they are counted from the first and not from the last.
        if (_strokes + 1 > (now - _cutSince) * Pace / StrokeTakes * 1.1 + 1) return; _strokes++; _cut += clean ? 2 : 1; if (_cut < _needs) return;
        _busy = Busy.None; int had = Me.Has(Ware.Log); var (logs, level) = _realm.BringDown(Me, _tree, Realm.LogsOf(_treeSize)); if (logs == 0) { Barren = true; _word = "There is nothing left here worth felling."; return; }
        Downed = true; Bettered = level > 0; _word = $"The tree comes down. {logs} logs." + (Me.Has(Ware.Log) - had is var took && took < logs ? took <= 0 ? " You cannot carry any more. They lie here." : $" You take up {took}. The rest lie here." : "") + (level > 0 ? $" You are getting better with an axe in the woods: {Mastery.InWords(Me.CraftSkill(Job.Woodcutter))} (level {level})." : "") + _realm.Poached(Me, _tree, Right.Wood, Saw());
    }
}
