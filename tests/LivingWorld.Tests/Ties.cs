using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Tests;

/// <summary>People who spend their evenings in the same company come to matter to each other, and nobody else does.</summary>
public class Ties
{
    [Fact]
    public void EveningsInTheSameCompanyMakeFriendsAndAFewGrudges()
    {
        var frames = new RealmFrames(new Realm(new RealmOptions { Seed = 3 })); var r = frames.Realm; frames.Skip((5 * World.DaysPerYear + 30) * 24);
        for (int h = 0; h < 24 * 40; h++) frames.Next();
        var tied = r.Souls.Where(p => p.Alive && p.Ties.Count > 0).ToList(); int grown = r.Souls.Count(p => p.Alive && p.Clan < 0 && p.Years(r.Day) >= 14);
        Assert.True(tied.Count > grown / 3, $"{tied.Count} of {grown} grown people know anybody");
        Assert.All(tied, p => { Assert.True(p.Ties.Count <= Realm.TiesKept); Assert.All(p.Ties, t => { Assert.NotEqual(p.Family, r.Souls[t.Who].Family); Assert.InRange(t.Feeling, -1f, 1f); }); });
        int friends = tied.Sum(p => p.Ties.Count(t => r.FeelingAbout(p, t.Who) > Realm.Friend)), foes = tied.Sum(p => p.Ties.Count(t => r.FeelingAbout(p, t.Who) < 0));
        Assert.True(friends > 0, "nobody has made a friend in forty evenings"); Assert.True(foes > 0, "nobody has taken against anybody"); Assert.True(friends + foes < tied.Sum(p => p.Ties.Count));
        Assert.Contains(tied, p => r.TiesInWords(p) is { } said && said.StartsWith("Friends with"));
        var a = tied.First(p => p.Ties.Any(t => r.FeelingAbout(p, t.Who) > Realm.Friend)); var best = r.BestFriend(a, r.Families[a.Family].Place);
        if (best != null) Assert.True(r.FeelingAbout(a, best.Id) > Realm.Friend);
        // Deeds count too: by the sixth year somebody has been lent corn, or stood in a line with a neighbour, before anybody looked.
        var old = new Realm(new RealmOptions { Seed = 1 }); old.RunDays(6 * World.DaysPerYear); Assert.Contains(old.Souls, p => p.Alive && p.Ties.Count > 0);
        // A played person is one of them: what a household's head comes to feel about them decides whether it will deal with them.
        var who = old.Settle(1000); var f = old.Families.First(x => !x.Gone && x.Members.Count > 0 && old.Places[x.Place].Living); var head = old.Head(f)!;
        if (old.PersonOf(who) is { } me && me.Family != f.Id)
        {
            Assert.Null(old.ThinksOf(head, who)); Assert.False(old.Shuns(f, who)); old.Moves(head, me.Id, 0.4); Assert.Equal("Counts you a friend", old.ThinksOf(head, who));
            old.Moves(head, me.Id, -0.9); Assert.Equal("Will not speak to you", old.ThinksOf(head, who)); Assert.True(old.Shuns(f, who));
        }
        // News is known where it happened and goes on from household to household, and to other villages with whoever travels.
        var wed = old.Families.Where(x => !x.Gone).SelectMany(x => x.Heard).OrderBy(e => e.Day).LastOrDefault(); Assert.True(wed != null, $"nobody has heard anything; {old.Events.Count} things happened");
        var knows = old.Families.Where(x => !x.Gone && x.Heard.Contains(wed!)).ToList(); var other = old.Families.First(x => !x.Gone && !x.Heard.Contains(wed)); old.Gossip(knows[0], other); Assert.Contains(wed, other.Heard); Assert.Contains(wed!.Text, old.NewsInWords(other, 8)!);
        Assert.All(old.Families, x => Assert.True(x.Heard.Count <= Realm.NewsKept)); Assert.Contains(r.Families, x => !x.Gone && x.Heard.Count > 1);
        System.Console.WriteLine($"TIES grown {grown} tied {tied.Count} friends {friends} foes {foes} ties {tied.Sum(p => p.Ties.Count)}");
    }
}
