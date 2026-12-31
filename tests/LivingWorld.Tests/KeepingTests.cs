using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>A saved land goes on exactly as it would have, and a bad file never costs more than the last few minutes.</summary>
public sealed class AKeptLand : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lands").FullName;
    string At => Path.Combine(_dir, "one.land");
    public void Dispose() => Directory.Delete(_dir, true);

    static Kept Land(int seed, int days)
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = seed })); var you = frames.Realm.Settle(4000);
        frames.Skip(24 * days + 9); return new Kept { Land = frames, Shown = frames.Next(), Seed = seed, You = you, At = new(12, 34), Afoot = true };
    }

    [Fact]
    public void WhatAHouseholdHasIsTakenAtItsChestAndNowhereElse()
    {
        var land = Land(3, 200); var realm = land.Land.Realm; var you = land.You!;
        var who = land.Shown.Walkers.Take(land.Shown.Count).First(w => realm.Souls[w.Id] is { Clan: < 0, Family: >= 0 } p && land.Land.StoreOf(p.Family) != null && realm.Families[p.Family].Stock.Any(s => s >= 1));
        int family = realm.Souls[who.Id].Family; var chest = land.Land.StoreOf(family)!.Value;
        Assert.False(land.Land.Steal(you, who.Id, 5, new Point(chest.X + 8, chest.Y), 0, land.Shown).Done);      // by the person, or in the yard, there is nothing to take
        Assert.Equal(family, land.Land.StoreAt(chest)); Assert.NotEqual("It is empty.", land.Land.Keeps(family));
        var deed = land.Land.StealFrom(you, family, 5, chest, 0, land.Shown); Assert.True(deed.Done); Assert.True(deed.Goods > 0); Assert.NotEmpty(realm.Wrongs);
    }

    [Fact]
    public void FromBeforeAWareWasThoughtOfIsBroughtUpToDate()
    {
        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic; var land = Land(3, 60); var realm = land.Land.Realm; int old = 32;
        void Short(object of, string field) { var f = of.GetType().GetField(field, any)!; var a = (Array)f.GetValue(of)!; var b = Array.CreateInstance(a.GetType().GetElementType()!, old); Array.Copy(a, b, old); f.SetValue(of, b); }
        foreach (var f in realm.Families) foreach (var n in new[] { "Stock", "Due", "Uses", "Ask" }) Short(f, n); foreach (var m in realm.Markets) foreach (var n in new[] { "Price", "Worth", "Sold", "Unmet", "OnSale" }) Short(m, n); Short(realm, "_offers"); realm.GetType().GetField("_waresKnown", any)!.SetValue(realm, 0);
        double log = realm.Markets[0].Price[(int)Ware.Log]; var back = Keeping.Read(Keeping.Write(land)).Land; Assert.All(back.Realm.Families, f => Assert.Equal(Callings.Wares, f.Stock.Length));
        Assert.Equal(log, back.Realm.Markets[0].Price[(int)Ware.Log]); Assert.Equal(Callings.Remembered[old], back.Realm.Markets[0].Price[old]); back.Skip(72);
    }

    [Theory, InlineData(3), InlineData(6)]
    public void GoesOnAsItWouldHave(int seed)
    {
        var land = Land(seed, 500); var realm = land.Land.Realm; var you = land.You!;
        // With something of everything the player can have a hand in: a bed, a job, a stall with somebody minding it, goods and a crime.
        foreach (var w in new[] { Ware.Plank, Ware.Log, Ware.Bread }) you.Take(w, Realm.StallPlanks + 5);
        // A stall stands only where a market sits, and where strangers are not asked for a permit first.
        var town = realm.Places.Where(p => p.Living && p.Market.Seat == p.Id).OrderBy(p => realm.WhyNoStall(you, p.Id) == null ? 0 : 1).ThenByDescending(p => p.Streets.Reach).First();
        if (realm.Beds(you, town.Id) is { Count: > 0 } beds) realm.TakeBed(you, beds[0].Family); if (realm.Board(town.Id).FirstOrDefault(j => realm.WhyNot(you, j) == null) is { } job) land.Heading = realm.TakeJob(you, job);
        if (realm.WhyNoStall(you, town.Id) != null) realm.BuyPermit(you, Enumerable.Range(0, realm.Souls.Count).First(i => realm.PermitAsked(you, i) != null && realm.Families[realm.Souls[i].Family].Place == town.Id));
        if (realm.OpenBooth(you, town.Id) is { } stall) { realm.Shelve(stall, Ware.Log, 4); realm.MoveCoins(stall, 400); realm.HireClerk(stall); realm.SetBid(stall, Ware.Grain, 10, 100); }
        var who = land.Shown.Walkers.Take(land.Shown.Count).First(w => realm.Souls[w.Id].Clan < 0); land.Land.Steal(you, who.Id, 5, land.Land.StoreOf(realm.Souls[who.Id].Family) ?? who.From, 0, land.Shown); Assert.NotEmpty(realm.Wrongs); Assert.True(realm.Booths.Count > 0, $"no stall: {realm.WhyNoStall(you, town.Id)}");

        var again = Keeping.Read(Keeping.Write(land)); Assert.NotSame(land.Land, again.Land); Assert.Contains(again.You!, again.Land.Realm.Settlers); Assert.Equal(land.Heading == null, again.Heading == null); Assert.True(again.Heading == null || again.Land.Realm.Tasks.Contains(again.Heading));
        Assert.Equal(land.At, again.At); Assert.Equal(you.Coins, again.You!.Coins); Assert.Equal(realm.Booths.Count, again.Land.Realm.Booths.Count);
        for (int part = 0; part < 3; part++)
        {
            land.Land.Skip(24 * 20 + 5); again.Land.Skip(24 * 20 + 5); land.Shown = land.Land.Next(); again.Shown = again.Land.Next();
            Assert.True(Keeping.Write(land).AsSpan().SequenceEqual(Keeping.Write(again)), $"the two lands part between day {again.Land.Realm.Day - 21} and {again.Land.Realm.Day}");
        }
        Assert.Equal(again.Land.Realm.CoinsBrought, again.Land.Realm.CountCoins());
    }

    [Fact]
    public void FieldsOfALandKeptFromBeforeStripsWereHalvedStayPackedAndBearAsMuch()
    {
        var land = Land(2, 150); var before = Keeping.Read(Keeping.Write(land)).Land.Realm; Assert.NotEmpty(before.Fields);
        // As they lay before: twice the ground for a strip of the same size.
        foreach (var c in land.Land.Realm.Commons) { c.Broad *= Math.Sqrt(2); var lines = (List<(double A, double B)>)typeof(Common).GetField("Lines", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(c)!; for (int i = 0; i < lines.Count; i++) lines[i] = (lines[i].A * Math.Sqrt(2), lines[i].B * Math.Sqrt(2)); }
        double Tilled(Realm r) => r.Fields.Where(x => x.Family >= 0).Sum(x => x.Size); double Ground(Realm r) => r.Commons.Sum(c => c.Strips.Sum(x => x.Size)) * Croft.Acre;
        var kept = Keeping.Read(Keeping.Write(land)); var now = kept.Land.Realm; Assert.InRange(Tilled(now) / Tilled(before), 0.9, 1.1); Assert.True(Ground(now) < Ground(before) * 1.15);
        Assert.Equal(now.Fields.Count, now.Commons.Sum(c => c.Strips.Count)); Assert.All(now.Fields, x => Assert.True(x.In.Covers(x.At)));
        Assert.Equal(before.Fields.Where(x => x.Family >= 0).Select(x => x.Family).ToHashSet(), now.Fields.Where(x => x.Family >= 0).Select(x => x.Family).ToHashSet());
        Assert.All(kept.Shown.Commons, c => Assert.Contains(now.Commons, o => ReferenceEquals(o.Edge, c.Edge)));
    }

    [Fact]
    public void ADamagedSaveFallsBackOnTheOneBefore()
    {
        var land = Land(2, 20); Assert.Null(Keeping.Load(At, out _)); Keeping.Save(Keeping.Write(land), At); int first = land.Land.Realm.Day;
        land.Land.Skip(48); Keeping.Save(Keeping.Write(land), At); Assert.Equal(first + 2, Keeping.Load(At, out bool older)!.Land.Realm.Day); Assert.False(older);
        var bytes = File.ReadAllBytes(At); bytes[bytes.Length / 2] ^= 1; File.WriteAllBytes(At, bytes);
        Assert.Equal(first, Keeping.Load(At, out older)!.Land.Realm.Day); Assert.True(older);
        // Saving again must not put the damaged one in place of the good one.
        Keeping.Save(Keeping.Write(land), At); Assert.Equal(first + 2, Keeping.Load(At, out older)!.Land.Realm.Day); Assert.False(older); File.Delete(At); Assert.Equal(first, Keeping.Load(At, out older)!.Land.Realm.Day); Assert.True(older);
        // Half a file, and nothing older: it says so, and setting them aside keeps both.
        File.WriteAllBytes(At, bytes[..(bytes.Length / 3)]); File.WriteAllBytes(Keeping.Older(At), bytes); Assert.Throws<KeepingException>(() => Keeping.Load(At, out _));
        Keeping.SetAside(At); Assert.Null(Keeping.Load(At, out _)); Assert.True(File.Exists(Keeping.Aside(At)) && File.Exists(Keeping.Aside(Keeping.Older(At))));
    }
}
