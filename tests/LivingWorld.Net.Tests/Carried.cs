using LivingWorld.Net;
using LivingWorld.Sim;
using static SharedLand;

public class Carried
{
    [Fact]
    public void ALandPlayedAloneIsOpenedToOthersWithItsPlayerAndTheirHouseInIt()
    {
        string dir = Directory.CreateTempSubdirectory().FullName, alone = Path.Combine(dir, "alone.land"), shared = Path.Combine(dir, "shared", "own.land");
        try
        {
            var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 1 })); frames.Skip(World.DaysPerYear * 24 + 10); var realm = frames.Realm; realm.Settle(5); var me = realm.Settle(777); me.Take(Ware.Bread, 3);
            // Clear of the village, on dry ground.
            var shown = frames.Next(); var centre = realm.Places.First(p => p.Living).Centre; int x = 0, z = 0; for (int out_ = 60; out_ < 400; out_ += 4) { x = (int)(centre.X + out_) / 2 * 2; z = -(int)centre.Y / 2 * 2; if (realm.WhyNotBuild(me, new(x + 1, -(z + 1))) == null) break; }
            var lots = new Lots(); var lot = new Lot { X = x, Z = z }; lot.Pieces.Add(new Laid(Lots.Parts.First(p => p.Piece.StartsWith("floor")).Piece, 1, 0, 1, 0)); lots.All.Add(lot);
            Keeping.Save(Keeping.Write(new Kept { Land = frames, Shown = shown, Part = 0.25, Seed = 1, You = me, At = new(x + 3, -(z + 1)) }), alone); byte[] before = File.ReadAllBytes(alone); string secret = Visit.NewSecret();
            Carrying.Copy(alone, lots.Save(), secret, shared); Assert.Equal(before, File.ReadAllBytes(alone)); Assert.ThrowsAny<InvalidOperationException>(() => Carrying.Copy(alone, null, secret, shared));

            using var host = Land(file: shared); Assert.Equal(realm.Year, host.Realm.Year); Assert.Equal(realm.People, host.Realm.People); Assert.Equal(2, host.Realm.Settlers.Count);
            using var a = new Visit("127.0.0.1", host.Port, secret); using var b = new Visit("127.0.0.1", host.Port); var both = new[] { a, b };
            Assert.True(Until(host, both, () => a.Now != null && b.Now != null && a.Built.Count > 0, 40), a.Gone ?? b.Gone);
            Assert.Equal(1, a.Who); Assert.Equal(2, b.Who); Assert.Contains("777", a.Stands.Purse); Assert.Equal(3, host.Realm.Settlers[1].Has(Ware.Bread)); Assert.True(Map.Distance(a.At, new(x + 3, -(z + 1))) < 1); var (key, its) = a.Built.Single(); Assert.Equal((1, x, z), key); Assert.True(its.May);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ALandNobodyHasSetFootInIsOpenedAsItIs()
    {
        string dir = Directory.CreateTempSubdirectory().FullName, alone = Path.Combine(dir, "alone.land"), shared = Path.Combine(dir, "own.land");
        try
        {
            var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 2 })); frames.Skip(31); Keeping.Save(Keeping.Write(new Kept { Land = frames, Shown = frames.Next(), Seed = 2 }), alone); Carrying.Copy(alone, null, Visit.NewSecret(), shared);
            using var host = Land(file: shared); using var a = new Visit("127.0.0.1", host.Port); Assert.True(Until(host, new[] { a }, () => a.Now != null, 40), a.Gone); Assert.Equal(0, a.Who); Assert.Equal(frames.Realm.People, host.Realm.People);
        }
        finally { Directory.Delete(dir, true); }
    }
}
