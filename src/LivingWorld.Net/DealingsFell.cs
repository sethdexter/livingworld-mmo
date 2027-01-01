using System.Globalization;
using LivingWorld.Sim;
namespace LivingWorld.Net;

// Bringing a tree down, stroke by stroke. Which trees stand in a wood is only drawn, so the player's game says which of them it is and how
// large; the server sees to it that there is wood there, within an axe's reach, and that nobody cuts faster than their arms allow. Whether
// a stroke was a clean one is the game's own word too: over a slow line only that end can tell. The most it can ever bring is twice the pace.
sealed partial class Dealings
{
    double _cutSince, _cut, _needs; float _treeSize; Point _tree; int _strokes;
    const double TreeReach = 4, StrokeTakes = Labour.StrokeSeconds * Realm.FellingEase, GivesUp = 90;
    /// <summary>Set when a tree has come down by their hand, until the server has told them.</summary>
    public bool Downed { get; set; }
    /// <summary>The tree they last cut at.</summary>
    public Point CutAt => _tree;
    /// <summary>Set when there turned out to be no wood where they cut, until the server has told them.</summary>
    public bool Barren { get; set; }
    /// <summary>Set when they have got better at something, until the server has told them.</summary>
    public bool Bettered { get; set; }
    /// <summary>How fast they cut: strokes for every one of somebody who has only just taken up an axe.</summary>
    /// <summary>0 = stone, 1 = ore, 2 = clay.</summary>
    int _dig;
    float Pace => _busy == Busy.Mine ? (float)(_dig == 2 ? Mastery.Fells(Me.CraftSkill(Job.ClayDigger)) * (Me.HasTool(Ware.Spade) ? 1 : 0.5) : Mastery.Fells(Me.CraftSkill(_dig == 1 ? Job.Miner : Job.Quarryman)) * (Me.HasTool(Ware.Pick) ? 1 : 0.5)) : _busy == Busy.Fell ? (float)(Mastery.Fells(Me.CraftSkill(Job.Woodcutter)) * (Me.HasTool(Ware.Axe) ? 1 : 0.5)) : 0;     // bare hands can, a tool is twice as fast

    const string FellPrompt = "F  fell a tree";
    /// <summary>Whether there is timber within an axe's reach of them, in the piece of land they stand on or the next.</summary>
    bool WoodBy() { for (int i = 0; i < 9; i++) if (Sim.Land.At(new(At.X + (i % 3 - 1) * TreeReach, At.Y + (i / 3 - 1) * TreeReach)) is >= 0 and var c && Sim.Land.LogsIn(_realm.Land.Trees[c]) > 0) return true; return false; }
    /// <summary>What is before them, and a tree first wherever one may stand and nothing closer is meant: only their own game knows if one does, and leaves it out if not.</summary>
    (Hand What, int Id, Undertaking? Job, string Prompt) Look()
    {
        var seen = LookAbout(); if (seen.What is not (Hand.Nothing or Hand.Water or Hand.Herd or Hand.Ground or Hand.Tree) || !WoodBy()) return seen;
        return seen with { Prompt = seen.Prompt == "" ? FellPrompt : $"{FellPrompt}  ·  {seen.Prompt}" };
    }

    /// <summary>True if what they ask for had to do with a tree.</summary>
    bool TreeDo(string what, double now)
    {
        if (what is "cut:0" or "cut:1") { if (_busy is Busy.Fell or Busy.Mine && !Puffed) Cuts(what == "cut:1", now); return true; }
        if (!what.StartsWith("tree:")) return false; var w = what.Split(':'); if (_busy != Busy.None) return true;
        if (w.Length != 4 || !Number(w[1], out double size) || !Number(w[2], out double x) || !Number(w[3], out double y) || size is not (>= 0.3 and <= 2.1)) { _word = "That has changed."; return true; }
        var at = new Point(x, y); int c = Sim.Land.At(at); if (Map.Distance(at, At) > TreeReach || c < 0 || Sim.Land.LogsIn(_realm.Land.Trees[c]) == 0) { Barren = true; _word = "There is nothing left here worth felling."; return true; }
        Begin(Busy.Fell, now, GivesUp); _word = _realm.WarnRight(Me, at, Right.Wood); (_tree, _treeSize, _cut, _needs, _cutSince, _strokes) = (at, (float)size, 0, Realm.StrokesFor((float)size), now, 0); return true;
        static bool Number(string s, out double n) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out n) && double.IsFinite(n);
    }
    void BeginMining(int dig, double now)
    {
        if (_busy != Busy.None) return;
        Begin(Busy.Mine, now, GivesUp);
        _word = dig == 2 ? "" : _realm.WarnRight(Me, At, dig == 1 ? Right.Ore : Right.Stone);
        (_dig, _cut, _needs, _cutSince, _strokes) = (dig, 0, Protocol.MiningStrokes, now, 0);
    }
    void Cuts(bool clean, double now)
    {
        // Strokes may come in together after the line has stuck, so they are counted from the first and not from the last.
        if (_strokes + 1 > (now - _cutSince) * Pace / StrokeTakes * 1.1 + 1) return; _strokes++; _cut += clean ? 2 : 1; if (_cut < _needs) return;
        if (_busy == Busy.Mine)
        {
            _busy = Busy.None;
            Ware mined = _dig == 2 ? Ware.Clay : _dig == 1 ? Ware.Ore : Ware.Stone;
            int before = Me.Has(mined);
            _word = _dig == 2 ? _realm.DigsClay(Me, At) : _dig == 1 ? _realm.Mines(Me, At, Saw()) : _realm.Quarries(Me, At, Saw());
            if (Me.Has(mined) - before is > 0 and var got) _realm.RecordBatch(Me, mined, At, got);
            return;
        }
        _busy = Busy.None; int had = Me.Has(Ware.Log); var (logs, level) = _realm.BringDown(Me, _tree, Realm.LogsOf(_treeSize)); if (logs == 0) { Barren = true; _word = "There is nothing left here worth felling."; return; }
        if (Me.Has(Ware.Log) - had is > 0 and var addedLogs) _realm.RecordBatch(Me, Ware.Log, _tree, addedLogs);
        Downed = true; Bettered = level > 0; _word = $"The tree comes down. {logs} {(logs == 1 ? "log" : "logs")}." + (Me.Has(Ware.Log) - had is var took && took < logs ? took <= 0 ? " You cannot carry any more. They lie here." : $" You take up {took}. The rest lie here." : "") + (level > 0 ? $" You are getting better with an axe in the woods: {Mastery.InWords(Me.CraftSkill(Job.Woodcutter))} (level {level})." : "") + _realm.Poached(Me, _tree, Right.Wood, Saw());
    }
}
