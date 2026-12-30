using LivingWorld.Sim;
using Xunit;

public class Seated
{
    /// <summary>At supper time nobody eats on the floor of a house while a seat of it is free, no two share a seat, and of an evening there are people in a village's own inn.</summary>
    [Fact]
    public void Whoever_can_sit_sits_and_a_village_has_an_inn_to_sit_in()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); var frames = new RealmFrames(r) { HourSeconds = 600 }; frames.Skip(24 * World.DaysPerYear * 4 + 1); int inInns = 0;
        for (int h = 1; h < 22; h++)
        {
            var f = frames.Next(); if (f.Hour % 24 < 17) continue; var seated = new List<Point>(); var floor = new List<Point>();
            for (int i = 0; i < f.Count; i++)
            {
                var w = f.Walkers[i]; if (r.Souls[w.Id].Clan >= 0 || w.At(0.98, out _, out _, out _) || !w.Inside(0.98, 0, out var k, out _)) continue;
                if (k.Pose is Pose.Seated or Pose.Dines or Pose.Chats or Pose.Drinks) { Assert.DoesNotContain(seated, s => Map.Distance(s, k.At) < 0.1); seated.Add(k.At); } else if (k.Pose == Pose.Eats) floor.Add(k.At);
                if (frames.Busy(w.Id).Contains("in the inn")) inInns++;
            }
            foreach (var at in floor) Assert.DoesNotContain(frames.Perches(at), p => p.Kind == Rests.Seat && !seated.Exists(s => Map.Distance(s, p.At) < 0.1) && !frames.IsTaken(p, f, 0.98));
        }
        Assert.True(inInns > 5, $"{inInns} in the inns of an evening");
    }

    /// <summary>People go in and out of a house by its door and not through its walls, and indoors they stand on its floor and not on the ground under it.</summary>
    [Fact]
    public void Nobody_walks_through_a_house_or_stands_under_its_floor()
    {
        var r = new Realm(new RealmOptions { Seed = 3, Trolls = false }); var frames = new RealmFrames(r) { HourSeconds = 600 }; frames.Skip(24 * World.DaysPerYear * 4 + 7); double all = 0, through = 0;
        for (int h = 7; h < 19; h++)
        {
            var f = frames.Next(); var houses = r.Houses.Where(x => x.Complete).ToList();
            for (int i = 0; i < f.Count; i++)
            {
                var w = f.Walkers[i]; if (r.Souls[w.Id].Clan >= 0) continue; Point? was = null;
                for (int k = 0; k <= 200; k++)
                {
                    if (!w.At(k / 200.0, out var at, out _, out bool moving)) { was = null; if (w.Inside(k / 200.0, 1 / (1.3 * 600), out var nook, out _) && houses.Exists(x => Map.Distance(x.Pitch.Middle, nook.At) < 15 && x.Pitch.Covers(nook.At, -0.3))) Assert.True(nook.Up > 0.15, $"{frames.Busy(w.Id)}: {nook.Up} m up"); continue; }
                    bool inside = houses.Exists(x => Map.Distance(x.Pitch.Middle, at) < 15 && x.Pitch.Covers(at, -0.6)); if (inside && !moving) Assert.Fail($"{frames.Busy(w.Id)}: stands in a house as if out of doors");
                    if (was is { } p) { double d = Map.Distance(p, at); all += d; if (inside) through += d; } was = at;
                }
            }
        }
        Assert.True(through < all / 2000, $"{through:0} of {all:0} m through houses");
    }
}
