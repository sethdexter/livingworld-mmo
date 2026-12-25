using System.Text.Json;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>Makes a land that somebody has played alone into one a server can open to others, with them, and all they have built, in it.</summary>
public static class Carrying
{
    /// <summary>Whether a server has a land kept there already.</summary>
    public static bool Is(string file) => File.Exists(file) || File.Exists(Keeping.Older(file));

    /// <summary>Copies the land. The one it is copied from is only read.</summary>
    /// <param name="land">The land as the game played alone keeps it, and <paramref name="built"/> what was built by hand in it, if anything was.</param>
    /// <param name="secret">What the player will be known by on the server, so that they come in as who they were.</param>
    /// <param name="to">The server's file. There must be nothing there yet: what others have done in a shared land is not written over.</param>
    public static void Copy(string land, string? built, string secret, string to)
    {
        if (Is(to)) throw new InvalidOperationException("There is a shared copy of this land already.");
        var from = Keeping.Load(land, out _) ?? throw new KeepingException("The land is not there to be copied."); var realm = from.Land.Realm; int who = from.You == null ? -1 : realm.Settlers.ToList().IndexOf(from.You);
        // The land itself goes last. Without it the rest is nothing, and is written again the next time.
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(to))!); from.Land.Follow = -1; File.Delete(to + ".players"); File.Delete(to + ".built");
        if (who >= 0)
        {
            File.WriteAllText(to + ".players", JsonSerializer.Serialize(new Dictionary<string, Host.Known> { [Host.Hidden(secret)] = new(who, from.At.X, from.At.Y) }));
            if (built != null) { var yards = new Yards(); yards.Of(who).Lots = Lots.Load(built); File.WriteAllText(to + ".built", yards.Save()); }
        }
        Keeping.Save(Keeping.Write(new Kept { Land = from.Land, Shown = from.Shown, Ahead = from.Ahead, Part = from.Part, Seed = from.Seed }), to);
    }
}
