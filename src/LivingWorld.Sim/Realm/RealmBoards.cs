using System;
using System.Collections.Generic;
using System.Linq;

namespace LivingWorld.Sim;

public sealed partial class Structure
{
    List<Paper>? _pinned;
    /// <summary>What is pinned up, if this is a notice board.</summary>
    public List<Paper> Pinned => _pinned ??= new();
}

// A notice board: a thing that stands in the middle of a place, with papers on it that anybody may read, add to or take down.
public sealed partial class Realm
{
    /// <summary>The plan a notice board is built by, and the sheets one has room for.</summary>
    public const string NoticeBoard = "notice_board";
    public const int BoardHolds = 12;

    /// <summary>
    /// A place that holds strangers to rules puts up a board in its middle to say so, for three planks and a day's work out of its
    /// chest. It stands between the well and where the stalls begin, turned to the well, on ground that is nobody's.
    /// shortcut: it goes up in a day with nobody seen building it, and stays when the fear has passed; make it one of the works the
    /// place builds together when small things are built that way.
    /// </summary>
    void PutsUpABoard(Settlement s)
    {
        if (s.Works.Exists(w => w.Plan == NoticeBoard) || FearOfStrangers(s) <= AsksPassesAbove || GuardOf(s.Id) < 0) return;
        long cost = (long)Math.Ceiling(CostOf(NoticeBoard, s.Market)); if (s.Treasury < cost) return;
        for (int i = 0; i < 8; i++)
        {
            double a = (s.Id * 2.4 + i * Math.PI / 4) % (2 * Math.PI); var at = new Point(s.Centre.X + 2.7 * Math.Cos(a), s.Centre.Y + 2.7 * Math.Sin(a));
            if (Land.Wet(at) || !s.Streets.Open(at) || s.Streets.OnPlot(at, 0.6)) continue;
            s.Treasury -= cost; var b = Start(s, NoticeBoard, -1, new Plot(at, a + Math.PI, 0)); b.Planks = b.NeedPlanks; b.Days = b.NeedDays;
            Tell("board", $"{s.Name} puts up a notice board, so that strangers know what is asked of them."); return;
        }
    }

    /// <summary>The notice board somebody stands at, if any.</summary>
    public Structure? BoardBy(Point at, double within = 2.4) => Works.Where(w => w is { Plan: NoticeBoard, Done: true } && Map.Distance(w.Place.At, at) <= within).OrderBy(w => Map.Distance(w.Place.At, at)).FirstOrDefault();

    /// <summary>What a place holds strangers to just now, as it stands on its board for anybody to read. Nothing where nobody is afraid or no guard sees to it.</summary>
    public List<string> RulesPosted(int place)
    {
        var rules = new List<string>(); if (place < 0 || place >= Places.Count) return rules; double fear = FearOfStrangers(Places[place]); if (fear <= AsksPassesAbove || GuardOf(place) < 0) return rules;
        rules.Add($"Strangers pay the guard a toll of {Toll:N0} coins, and one more for every {GoodsACoin} goods they bring in. The pass they are given is good for {PassDays} days.");
        rules.Add("No stranger goes with a weapon in hand."); rules.Add($"No stranger keeps a stall without a permit, {Permit:N0} coins from the guard.");
        if (fear > CurfewAbove) rules.Add("Strangers are to be indoors from ten at night till five in the morning."); return rules;
    }

    /// <summary>Pins one of their papers to a board, for anybody to read or take.</summary>
    public bool Pin(Settler who, Structure? board, int paper)
    {
        if (board is not { Plan: NoticeBoard, Done: true } || !_settlers.Contains(who) || board.Pinned.Count >= BoardHolds || who.Papers.FirstOrDefault(p => p.Id == paper) is not { } p || !who.DropPaper(p)) return false;
        board.Pinned.Add(p); board.Version++; who.Touch(); return true;
    }

    /// <summary>Takes a paper down from a board. Anybody may, whoever pinned it.</summary>
    public bool Unpin(Settler who, Structure? board, int paper)
    {
        if (board is not { Plan: NoticeBoard, Done: true } || !_settlers.Contains(who) || who.Papers.Count >= PapersAtMost || board.Pinned.FirstOrDefault(p => p.Id == paper) is not { } p || !board.Pinned.Remove(p)) return false;
        who.TakePaper(p); board.Version++; who.Touch(); return true;
    }
}
