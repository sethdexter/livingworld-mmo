using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Ground somebody has built on by hand is taken like anybody's, and dressed stone is stone, a tool and time.</summary>
public class BuiltGround
{
    static IEnumerable<Point> Square(Point at, int side) { for (int x = 0; x < side; x++) for (int y = 0; y < side; y++) yield return new(Math.Round(at.X / 2) * 2 + 1 + 2 * x, Math.Round(at.Y / 2) * 2 + 1 + 2 * y); }

    [Fact]
    public void NobodyBuildsOnWhatIsSomebodysAndIsToldWhy()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(3 * World.DaysPerYear); var who = r.Settle(100); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First();
        Assert.Contains("market place", r.WhyNotBuild(who, s.Centre)); var strip = r.Fields.First(x => x.Family >= 0); Assert.Contains("plough", r.WhyNotBuild(who, strip.At));
        var house = r.Houses.First(h => h.Household >= 0); Assert.NotNull(r.WhyNotBuild(who, house.Pitch.Middle)); Assert.NotNull(r.WhyNotBuild(who, new(-9000, 0)));
        int free = 0; for (int i = 0; i < 200; i++) { var p = new Point(s.Centre.X + (30 + i) * Math.Cos(i * 2.4), s.Centre.Y + (30 + i) * Math.Sin(i * 2.4)); if (r.WhyNotBuild(who, p) == null) free++; } Assert.True(free > 40, $"{free} of 200 spots free");
    }

    [Fact]
    public void WhatIsBuiltByHandIsKeptClearByEverybodyElse()
    {
        var a = new Realm(new RealmOptions { Seed = 2, Trolls = false }); var b = new Realm(new RealmOptions { Seed = 2, Trolls = false }); a.RunDays(2 * World.DaysPerYear); b.RunDays(2 * World.DaysPerYear);
        // Where the land without a builder goes on to put houses and strips: a builder in the other takes that very ground first.
        a.RunDays(6 * World.DaysPerYear); var s = a.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); int had = b.Houses.Count;
        var spots = a.Houses.Skip(had).Where(h => Map.Distance(h.Pitch.Middle, s.Centre) < 300).Select(h => h.Pitch.Middle).ToList(); var here = b.Places[s.Id]; var who = b.Settle(50_000);      // enough for six years of ground rent, or the village holds what stands until it is paid
        for (int i = 0; i < 400; i++) spots.Add(new(here.Centre.X + (here.Streets.Reach + 4 + i * 0.4) * Math.Cos(i * 2.4), here.Centre.Y + (here.Streets.Reach + 4 + i * 0.4) * Math.Sin(i * 2.4)));
        var cells = new List<Point>(); int plots = 0; foreach (var p in spots) { var sq = Square(p, 3).ToList(); if (plots < 14 && sq.All(c => b.WhyNotBuild(who, c) == null && !cells.Exists(o => Map.Distance(o, c) < 8))) { cells.AddRange(sq); plots++; } }
        Assert.True(plots >= 8, $"{plots} plots free");
        b.SetBuilt(who, cells.ToArray()); Assert.Same(who, b.BuiltBy(cells[0])); Assert.True(b.BuiltNear(cells[5], 1)); b.RunDays(6 * World.DaysPerYear); Assert.True(b.Houses.Count > had + 3);
        // What still stands of it (a household whose way it barred may have cleared a few squares) is nobody's house, field or path.
        var stands = b.SteadOf(who)!.Cells.ToList(); Assert.True(stands.Count >= cells.Count * 3 / 4, $"{stands.Count} of {cells.Count} squares still stand"); Assert.All(stands, c => Assert.Contains(c, cells));
        foreach (var c in stands)
        {
            Assert.DoesNotContain(b.Houses, h => !h.Gone && h.Pitch.Covers(c)); Assert.DoesNotContain(b.Fields, x => !x.Free && Inside(x.Edge, c));
            Assert.False(b.Places.First(p => p.Id == s.Id).Streets.Open(c), $"people walk over a square built by hand at {c}");
        }
        b.SetBuilt(who, Array.Empty<Point>()); Assert.True(b.Steads.All(x => x.Cells.Count == 0), string.Join("; ", b.Steads.Where(x => x.Cells.Count > 0).Select(x => $"{x.Cells.Count} squares still stand: the builder's own {x.Keeper == who}, held {b.GroundHeld(who, x.Cells[0])}, owes {x.Owes:0}, word '{x.Word}', builder's health {who.Health}, coins {who.Coins}")));   // what is still owed for the ground stays on the books Assert.True(b.Places.First(p => p.Id == s.Id).Streets.Open(cells[0])); Assert.Equal(b.CoinsBrought, b.CountCoins());
    }
    static bool Inside(Point[] e, Point p) { bool odd = false; for (int i = 0, k = e.Length - 1; i < e.Length; k = i++) if (e[i].Y > p.Y != e[k].Y > p.Y && p.X < (e[k].X - e[i].X) * (p.Y - e[i].Y) / (e[k].Y - e[i].Y) + e[i].X) odd = !odd; return odd; }

    [Fact]
    public void ABlockIsStoneAToolAndSomebodysTime()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); r.RunDays(200); var s = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var who = r.Settle(5000);
        Assert.False(r.DressStone(who).Done); who.Take(Ware.Stone, 40); int rough = who.Has(Stuff.Stone); Assert.False(r.DressStone(who).Done); who.Take(Ware.Hammer, 1);
        int spells = 0; while (r.DressStone(who).Done) spells++; Assert.Equal(12, spells); int made = who.Has(Stuff.Block); Assert.InRange(made, 21, 30); Assert.Equal(rough - made, who.Has(Stuff.Stone));
        var offer = r.DressingOffer(who, s.Centre); Assert.NotNull(offer); long had = who.Coins; var p = r.Souls[offer!.Value.Who]; long theirs = r.Families[p.Family].Coins; int got = r.HaveDressed(who, s.Centre);
        Assert.Equal(offer.Value.Blocks, got); Assert.InRange(got, 3, 14); Assert.Equal(made + got, who.Has(Stuff.Block)); Assert.Equal(had - offer.Value.Price, who.Coins); Assert.Equal(theirs + offer.Value.Price, r.Families[p.Family].Coins);
        Assert.NotEqual(offer.Value.Who, r.DressingOffer(who, s.Centre)?.Who ?? -1); r.StepDay(); Assert.Equal(r.CoinsBrought, r.CountCoins());
    }

    [Fact]
    public void WhatIsBuiltIsStillTakenWhenTheLandIsOpenedAgain()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3, Trolls = false })); frames.Skip(24 * 60); var r = frames.Realm; var s = r.Places.First(p => p.Living); var who = r.Settle(100); who.Take(Ware.Stone, 3); who.Take(Ware.Hammer, 1); r.DressStone(who);
        Point at = default; for (int i = 0; i < 300; i++) { at = new Point(s.Centre.X + (25 + i) * Math.Cos(i * 2.4), s.Centre.Y + (25 + i) * Math.Sin(i * 2.4)); if (Square(at, 3).All(c => r.WhyNotBuild(who, c) == null)) break; }
        var cells = Square(at, 3).ToArray(); r.SetBuilt(who, cells); var back = Keeping.Read(Keeping.Write(new Kept { Land = frames, You = who })).Land.Realm;
        Assert.Equal(cells.Length, Assert.Single(back.Steads).Cells.Count); Assert.False(back.Places[s.Id].Streets.Open(cells[0])); Assert.NotNull(back.BuiltBy(cells[4])); back.RunDays(30);
    }
}
