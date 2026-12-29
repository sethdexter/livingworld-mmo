namespace LivingWorld.Sim;

/// <summary>
/// A piece in somebody's hand over a house of the land that is going up. It is aimed by the same rules as on a house of their own
/// (<see cref="Lots.AimAt"/>), on that house's own grid, and may go up where the drawing has such a piece marked.
/// </summary>
public static class Raising
{
    /// <summary>Where the piece would go on the plot, which of the marked pieces that is, or -1, and why it cannot go up there.</summary>
    public static (Laid Aimed, int Match, string? Why) Aim(in Plot plot, List<Laid> standing, IReadOnlyList<Laid> wanted, BuildPart part, Point spot, int floor, int turns)
    {
        var lots = new Lots(); lots.All.Add(new Lot { X = 0, Z = 0, Pieces = standing }); var (x, z) = new Pitch(plot, 0, 0, 0).Of(spot); var aim = lots.AimAt(part, (float)x, (float)z, floor, turns);
        var aimed = new Laid(aim.Part.Piece, aim.X, aim.Y, aim.Z, aim.Turn, aim.Floor); bool kind = false, turned = false; int match = -1; double best = double.MaxValue;
        for (int i = 0; i < wanted.Count; i++)
        {
            var w = wanted[i]; if (InMenu(w.Piece) != InMenu(part.Piece)) continue; kind = true;
            // Loose things stand to a quarter of a metre, which nobody could hit by eye: near is near enough, and they are set as they are drawn.
            float near = part.Fit == Fit.Loose ? 0.8f : 0.1f; if (Lots.FloorOf(w) != aim.Floor || Math.Abs(w.X - aim.X) > near || Math.Abs(w.Z - aim.Z) > near) continue;
            if (Turns(part) && w.Turn != aim.Turn) { turned = true; continue; }
            double off = Math.Abs(w.X - aim.X) + Math.Abs(w.Z - aim.Z); if (off < best) { best = off; match = i; }
        }
        if (match >= 0) return (wanted[match], match, null);
        return (aimed, -1, turned ? "It goes there, but turned another way. R turns it." : kind ? "That is not where one is marked. The green ones are." : $"Nobody wants that here today. Marked: {Named(wanted)}.");
    }
    /// <summary>Whether it matters which way the builder turns it. A floor or a post is the same all round, and a gable or a ridge takes its turn from the roof.</summary>
    static bool Turns(BuildPart p) => p.Fit is Fit.Edge && p.Role is not (Role.Ridge or Role.Gable) || p.Fit is Fit.Diagonal || p.Fit is Fit.Cell && p.Role != Role.Floor;
    /// <summary>The piece as the build menu has it: the other-handed twin of a gable is not in it.</summary>
    public static string InMenu(string piece) => Lots.PartOf(piece) is { Mirror: { } plain } p && Array.IndexOf(Lots.Parts, p) < 0 ? plain : piece;
    /// <summary>Pieces in words, each kind once with how many.</summary>
    public static string Named(IEnumerable<Laid> pieces) => string.Join(", ", pieces.GroupBy(p => InMenu(p.Piece)).Select(g => (g.Count() > 1 ? $"{g.Count()} x " : "") + (Lots.PartOf(g.Key)?.Label.ToLowerInvariant() ?? g.Key)));
}
