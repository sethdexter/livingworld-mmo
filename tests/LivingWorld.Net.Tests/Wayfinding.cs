using LivingWorld.Net;
using LivingWorld.Sim;
using Xunit;
using Xunit.Abstractions;
public class Wayfinding(ITestOutputHelper say)
{
    /// <summary>From anywhere in a village to anywhere else, and into every house by its door, without a wall in the way.</summary>
    [Fact]
    public void AClickFindsAWayRoundTheHouses()
    {
        var r = new Realm(new RealmOptions { Seed = 3 }); var frames = new RealmFrames(r) { HourSeconds = 600 }; frames.Skip(24 * World.DaysPerYear * 4 + 10); var f = frames.Next(); var houses = new HouseWalls(); houses.Take(f.Homes);
        var town = r.Places.OrderByDescending(p => p.Families.Count).First(); var any = new Random(5); int ways = 0, cut = 0, straight = 0, into = 0, stuck = 0; double slowest = 0; Point? was = null;
        for (int i = 0; i < 400; i++)
        {
            var to = new Point(town.Centre.X + any.NextDouble() * 90 - 45, town.Centre.Y + any.NextDouble() * 90 - 45); bool house = i % 8 == 7; if (house) { var h = f.Homes.Where(h => h.Design.Drawn && h.Standing == null).OrderBy(h => Map.Distance(h.Place.At, to)).First(); var rooms = Rooms.Of(Architect.Draw(h.Design, out int shell), shell); to = Rooms.On(h.Place, rooms.Floor[0]).At; }
            else if (town.Streets.OnPlot(to, 0.6) || r.Land.Wet(to)) continue;
            if (was is { } from)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew(); var way = Wayfinder.Way(r.Land, f, from, to); if (ways > 0) slowest = Math.Max(slowest, clock.Elapsed.TotalMilliseconds); ways++; if (house) into++; if (houses.Between(from, to, 0, false)) straight++;
                var here = from; bool bad = false; foreach (var p in way) { bad |= houses.Between(here, p, 0, false); here = p; } if (bad) { if (way.Count == 1 || house && way.Count == 2) stuck++; else cut++; }
            }
            was = house ? null : to;
        }
        say.WriteLine($"{ways} ways, {straight} with a house between, {into} into a house; {cut} cut a wall, {stuck} had no way, slowest {slowest:0} ms"); Assert.True(straight > 50); Assert.True(cut <= ways / 50); Assert.True(stuck <= ways / 20);
    }
}
