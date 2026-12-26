using LivingWorld.Net;
using static SharedLand;

public class KnownLandsTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("known-lands").FullName; static readonly byte[] One = { 1, 2, 3 }, Two = { 4, 5, 6 };
    public void Dispose() => Directory.Delete(_dir, true);
    KnownLands At(string host, string name = "first") => new(_dir, name, host, 24610);

    [Fact]
    public void ALandKnowsAPlayerAgainAtWhateverAddressItIs()
    {
        string s = At("203.0.113.5").For(One)!; At("203.0.113.5").LetIn(One); Assert.Equal(s, At("203.0.113.5").For(One)); Assert.Equal(s, At("198.51.100.7").For(One)); Assert.NotEqual(s, At("198.51.100.7").For(Two)); Assert.NotEqual(s, At("203.0.113.5", "second").For(One));
    }
    [Fact]
    public void AnotherLandAtTheSameAddressIsToldNothingUntilThePlayerSaysSo()
    {
        var at = At("203.0.113.5"); string s = at.For(One)!; at.LetIn(One); Assert.Null(at.For(Two)); string other = at.For(Two, true)!; Assert.NotEqual(s, other); at.LetIn(Two);
        // A friend may go back and forth between two lands of theirs. Both are known by now.
        Assert.Equal(s, at.For(One)); Assert.Equal(other, at.For(Two));
    }
    [Fact]
    public void WhoWasKnownByAddressBeforeIsStillKnown()
    {
        string old = Visit.NewSecret(); File.WriteAllText(Path.Combine(_dir, "first@203.0.113.5_24610.secret"), old); File.WriteAllBytes(Path.Combine(_dir, "first@203.0.113.5_24610.server"), One);
        Assert.Null(At("203.0.113.5").For(Two)); Assert.NotEqual(old, At("203.0.113.5").For(Two, true)); Assert.Equal(old, At("203.0.113.5").For(One)); Assert.Equal(old, At("198.51.100.7").For(One));
        File.WriteAllText(Path.Combine(_dir, "first@127.0.0.1_24610.secret"), old); Assert.Equal(old, At("127.0.0.1").Here()); Assert.Equal(old, At("127.0.0.1").For(Two));
    }
    [Fact]
    public void WhereNothingCanBeWrittenItHoldsForAsLongAsTheGameRuns()
    {
        string file = Path.Combine(_dir, "a file"); File.WriteAllText(file, ""); KnownLands Lost() => new(file, "first", "203.0.113.5", 24610);
        string s = Lost().For(One)!; Lost().LetIn(One); Assert.Equal(s, Lost().For(One)); Assert.Null(Lost().For(Two)); Assert.Equal(new KnownLands(file, "first", "127.0.0.1", 1).Here(), new KnownLands(file, "first", "127.0.0.1", 1).Here());
    }
    [Fact]
    public void AGameTurnsRoundWithoutAWordOrGoesInAsTheKeySays()
    {
        using var host = Land(); int asked = 0; using var a = new Visit("127.0.0.1", host.Port, who: _ => { asked++; return null; });
        Assert.True(Until(host, new[] { a }, () => a.Gone != null)); Assert.True(a.Another); Assert.Null(a.ServerKey); Assert.Equal(1, asked); Assert.Equal(0, host.Players);
        string me = Visit.NewSecret(); int who; using (var b = new Visit("127.0.0.1", host.Port, who: _ => me)) { Assert.True(Until(host, new[] { b }, () => b.Now != null, 40), b.Gone); who = b.Who; }
        Assert.True(Until(host, Array.Empty<Visit>(), () => host.Players == 0)); using var c = new Visit("127.0.0.1", host.Port, me); Assert.True(Until(host, new[] { c }, () => c.Now != null, 40), c.Gone); Assert.Equal(who, c.Who);
    }
}
