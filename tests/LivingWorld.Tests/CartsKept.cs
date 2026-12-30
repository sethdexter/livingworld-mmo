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
}
