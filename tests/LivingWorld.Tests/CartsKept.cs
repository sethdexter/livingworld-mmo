using LivingWorld.Sim;

public class CartsKept
{
    /// <summary>Carts do not pile up: whoever has no use for theirs breaks it up, and those who haul keep theirs or make a new one.</summary>
    [Fact]
    public void ACartNobodyNeedsIsBrokenUp()
    {
        var r = new Realm(new RealmOptions { Seed = 9 }); r.RunDays(World.DaysPerYear * 3); var f = r.Families.Where(x => !x.Gone).ToList(); int carts = f.Count(x => x.HasCart);
        Assert.True(r.CartsBroken > 0 && carts < 0.85 * f.Count && carts > 0.2 * f.Count, $"{carts} carts among {f.Count} households, {r.CartsBroken} broken up");
    }

    /// <summary>Villagers are seen on the move with their carts every day, and at a player's pace by the shafts.</summary>
    [Fact]
    public void CartsAreOutEveryDay()
    {
        Assert.InRange(Realm.CartPace(Team.Hand, 0), 0.8, 0.9); Assert.InRange(Realm.CartPace(Team.Hand, 250), 0.5, 0.6); Assert.Equal(1, Realm.CartPace(Team.None, 0));
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 9 })) { HourSeconds = 600 }; frames.Skip(24 * (World.DaysPerYear * 2 + 70)); var seen = new HashSet<(int, int)>();
        for (int h = 0; h < 96; h++) { var f = frames.Next(); for (int i = 0; i < f.Count; i++) if (f.Walkers[i].Hauls is { Count: > 0 }) seen.Add((h / 24, f.Walkers[i].Id)); }
        Assert.True(seen.Count >= 16, $"{seen.Count} times in four days somebody was out with a cart");
    }
}
