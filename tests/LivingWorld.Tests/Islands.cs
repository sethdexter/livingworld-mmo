using LivingWorld.Sim;
using Xunit;
namespace LivingWorld.Tests;

public class Islands
{
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(8)]
    public void An_island_is_one_piece_with_sea_all_round_mountains_and_every_kind_of_country(int seed)
    {
        var land = new Land(seed, true); int all = land.Kind.Count(k => k != Terrain.Sea);
        for (int i = 0; i < Land.Side; i++) foreach (int c in new[] { i, i * Land.Side, i * Land.Side + Land.Side - 1, (Land.Side - 1) * Land.Side + i }) Assert.Equal(Terrain.Sea, land.Kind[c]);
        int first = Array.FindIndex(land.Kind, k => k != Terrain.Sea); var seen = new HashSet<int> { first }; var todo = new Stack<int>(seen);
        while (todo.TryPop(out int c)) foreach (int n in Land.Beside(c)) if (land.Kind[n] != Terrain.Sea && seen.Add(n)) todo.Push(n);
        Assert.Equal(all, seen.Count); Assert.InRange(all, land.Kind.Length * 0.35, land.Kind.Length * 0.7); Assert.InRange(land.Height.Max(), 300, 745);
        foreach (var kind in Enum.GetValues<Biome>()) Assert.True(Enumerable.Range(0, land.Kind.Length).Count(c => land.Kind[c] != Terrain.Sea && land.BiomeOf(c) == kind) > all / 200, $"hardly any {kind}");
        // Everybody's game grows it again from the seed, so it has to come out the same.
        var again = new Land(seed, true); Assert.Equal(land.Height, again.Height); Assert.Equal(land.Kind, again.Kind);
        Assert.Equal(4, new Realm(new RealmOptions { Seed = seed, Island = true }).Places.Count);
    }
}
