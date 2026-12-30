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
    /// A place that somebody leads, or that holds strangers to rules, puts up a board to say so, for three planks and a day's work out of its chest. It takes
    /// ground of its own as near the middle as there is room, like any other work of the place, so that no house is built over it.
    /// shortcut: it goes up in a day with nobody seen building it, and stays when the fear has passed; make it one of the works the
    /// place builds together when small things are built that way.
    /// </summary>
    void PutsUpABoard(Settlement s)
    {
        if (s.Works.Exists(w => w.Plan == NoticeBoard))
        {
            if (s._rightAsks != null) foreach (var r in Enum.GetValues<Right>()) if (s.AsksFor(r) > 0) PostsRight(s, r);
            return;
        }
        if (s.Leader < 0 && (FearOfStrangers(s) <= AsksPassesAbove || GuardOf(s.Id) < 0)) return;
        long cost = (long)Math.Ceiling(CostOf(NoticeBoard, s.Market)); if (s.Treasury < cost) return;
        if (s.Streets.Look(ref _rng, Nature.Middling, new[] { s.Centre }, null, 2, 2, true, p => 4 * Map.Distance(p, s.Centre)) is not { } pitch || Map.Distance(pitch.Middle, s.Centre) > 60) return;
        Board(s, new Plot(pitch.Middle, pitch.Place.Facing, 0), cost, pitch);
    }
    void PostsRight(Settlement s, Right r)
    {
        if (s._rightPosts?[(int)r] == 1 || !s.Works.Exists(w => w is { Plan: NoticeBoard, Done: true }) || GroundOf(s, r) is not { } ground) return;
        long cost = (long)Math.Ceiling(CostOf(NoticeBoard, s.Market)); if (s.Treasury < cost + GuardDays * GuardsOf(s).Sum(p => p.Pay)) return;
        double a = Math.Atan2(s.Centre.Y - ground.Y, s.Centre.X - ground.X);
        for (int d = 6; d < Math.Min(120, Map.Distance(ground, s.Centre)); d += 4)
        {
            var at = new Point(ground.X + d * Math.Cos(a), ground.Y + d * Math.Sin(a));
            if (!Clear(at) || OnField(at, 2) || Places.Exists(p => p.Streets.OnPlot(at, 2)) || BoardBy(at, 5) != null) continue;
            if (Board(s, new Plot(at, a, 0), cost, says: $"{s.Name} puts up a board by its ground: nobody takes from it without {RightName(r)} rights.")) (s._rightPosts ??= new int[5])[(int)r] = 1;
            return;
        }
    }
    bool Board(Settlement s, Plot plot, long cost, Pitch? pitch = null, string? says = null)
    {
        // The price is paid to the household that makes it, a builder's if the place has one and else the one with least, so that no coin is lost.
        if (s.Families.Select(i => Families[i]).Where(f => !f.Gone).OrderBy(f => f.Members.Exists(m => Souls[m].Calling == Job.Builder) ? 0 : 1).ThenBy(f => f.Coins).ThenBy(f => f.Id).FirstOrDefault() is not { } makes) return false;
        if (pitch is { } ground) TakeGround(ground, s); s.Treasury -= cost; makes.Coins += cost; var b = Start(s, NoticeBoard, -1, plot); b.Planks = b.NeedPlanks; b.Days = b.NeedDays;
        Tell("board", says ?? $"{s.Name} puts up a notice board, so that everybody knows what is asked of them."); return true;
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
