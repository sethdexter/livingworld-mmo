using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>Somebody played who was wronged by another tells a village themselves: as much as they saw, and no more.</summary>
public class Complaint
{
    static readonly List<int> Nobody = new();

    [Fact]
    public void TheWrongedTellWhatTheySawAFaceAHoodOrNothing()
    {
        var r = new Realm(new RealmOptions { Seed = 1 }); r.RunDays(2); var village = r.Places.Where(p => p.Living).OrderByDescending(p => p.People).First(); var at = village.Centre; var away = new Point(at.X + 300, at.Y);
        var harmed = r.Settle(1000); var robber = r.Settle(1000); var hooded = r.Settle(1000); var sneak = r.Settle(1000); var family = r.Families[village.Families.First(i => !r.Families[i].Gone)];
        // Robbed to their face, with nobody of the land to see: nothing is known until they tell it. Not out in the wilds; in the village.
        r.Wronged(CrimeKind.Robbery, robber, harmed, at, 200, new List<int>()); var first = Assert.Single(r.WrongsDoneTo(harmed)); Assert.True(first.HarmedSaw); Assert.True(first.HarmedSawFace); Assert.Empty(first.Told); Assert.False(r.LookedFor(robber, village.Id));
        Assert.Equal((0, 0, 0), Counts(r.TellOf(harmed, new Point(at.X + 50_000, at.Y)))); Assert.Empty(first.Told); Assert.Equal((0, 0, 0), Counts(r.TellOf(robber, at)));
        var told = r.TellOf(harmed, at); Assert.Equal((1, 0, 0), Counts(told)); Assert.Contains(village.Name, told.Say); Assert.Contains(village.Id, first.Named); Assert.True(r.LookedFor(robber, village.Id)); Assert.True(r.Shuns(family, robber)); Assert.Equal(300 + 2 * 200, r.FineOn(robber, village.Id));
        // Other clothes do not help against a face that is known. Told twice it is told once.
        robber.Dress(robber.Look + 1, false); Assert.True(r.LookedFor(robber, village.Id)); Assert.Equal((1, 0, 0), Counts(r.TellOf(harmed, at))); Assert.Single(r.Wrongs);
        // Struck down by somebody under a hood: they can say what the one had on, and the village looks for the clothes while it remembers.
        hooded.Take(Ware.Cloth, 1); Assert.True(r.MakeHood(hooded).Done); Assert.True(r.Hood(hooded, true).Done); r.Wronged(CrimeKind.Killing, hooded, harmed, at, 0, new List<int>()); var second = r.WrongsDoneTo(harmed).Last(); Assert.True(second.HarmedSaw); Assert.False(second.HarmedSawFace);
        told = r.TellOf(harmed, at); Assert.Equal((1, 1, 0), Counts(told)); Assert.Contains("had on", told.Say); Assert.Contains(village.Id, second.Told); Assert.DoesNotContain(village.Id, second.Named); Assert.True(r.LookedFor(hooded, village.Id)); Assert.Equal(0, r.FineOn(hooded, village.Id));
        hooded.Dress(hooded.Look + 1, true); Assert.False(r.LookedFor(hooded, village.Id));
        // A chest emptied while they were elsewhere: they found it so, saw nobody, and the village is given nobody to look for. Standing a few steps off they would have seen.
        r.Drink(harmed, away); r.Wronged(CrimeKind.Theft, sneak, harmed, at, 50, new List<int>()); var third = r.WrongsDoneTo(harmed).Last(); Assert.False(third.HarmedSaw); told = r.TellOf(harmed, at); Assert.Equal((1, 1, 1), Counts(told)); Assert.Contains("while you were away", told.Say);
        Assert.Empty(third.Told); Assert.Empty(third.Named); Assert.False(r.LookedFor(sneak, village.Id)); Assert.Contains(village.Id, third.Complained);
        r.Drink(harmed, new Point(at.X + 5, at.Y)); r.Wronged(CrimeKind.BreakingIn, sneak, harmed, at, 30, new List<int>()); var fourth = r.WrongsDoneTo(harmed).Last(); Assert.True(fourth.HarmedSaw); Assert.True(fourth.HarmedSawFace);
        // Saved and read again, what they saw is still theirs to tell.
        var back = Keeping.Read(Keeping.Write(new Kept { Land = new RealmFrames(r), You = harmed })); var br = back.Land.Realm; Assert.Equal(4, br.WrongsDoneTo(back.You).Count()); Assert.Equal((2, 1, 1), Counts(br.TellOf(back.You, at)));
        // The guards have the robber: the fine is paid, and the one who was robbed gets back what was taken. No coin is made or lost.
        long mine = harmed.Coins, all = r.CountCoins(); var (paid, days) = r.Arrest(robber, village.Id); Assert.Equal(700, paid); Assert.Equal(0, days); Assert.Equal(mine + 200, harmed.Coins); Assert.Equal(all, r.CountCoins()); Assert.Equal(3, r.WrongsDoneTo(harmed).Count());
        // Whoever is wanted in a village themselves is not heard there.
        r.Wronged(CrimeKind.Robbery, harmed, sneak, at, 10, new List<int>()); Assert.Equal((1, 0, 0), Counts(r.TellOf(sneak, at))); Assert.True(r.FineOn(harmed, village.Id) > 0); told = r.TellOf(harmed, at); Assert.Equal((0, 0, 0), Counts(told)); Assert.Contains("will hear you", told.Say);
    }
    static (int, int, int) Counts((int Named, int Described, int Unseen, string Say) t) => (t.Named, t.Described, t.Unseen);
}
