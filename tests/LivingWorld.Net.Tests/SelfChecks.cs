using LivingWorld.Net;

public class SelfChecks
{
    [Fact]
    public void TheCheckForAStrangeComputerPassesHereAndLeavesNothingBehind()
    {
        string dir = Directory.CreateTempSubdirectory("living-world-tests").FullName; var said = new List<string>();
        try { Assert.True(SelfCheck.Run(dir, said.Add), string.Join("\n", said)); Assert.Equal("online check passed", said[^1]); Assert.Empty(Directory.GetFileSystemEntries(dir)); }
        finally { Directory.Delete(dir, true); }
    }
    [Fact]
    public void ItFailsAndSaysSoWhereNothingCanBeWritten()
    {
        string file = Path.GetTempFileName(); var said = new List<string>();
        try { Assert.False(SelfCheck.Run(file, said.Add)); Assert.Equal("online check FAILED", said[^1]); } finally { File.Delete(file); }
    }
}
