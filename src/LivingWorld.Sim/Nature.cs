namespace LivingWorld.Sim;

/// <summary>
/// What somebody is like, for life. It comes from a seed of their own, and a child's lies between their parents' with
/// something of its own. Each part runs from 0 to 1, with most people near the middle. Nothing here decides what anyone
/// does: it leans every choice they make, so two people in the same place on the same day go different ways.
/// </summary>
/// <param name="Early">Up with the birds, against late to rise.</param>
/// <param name="Diligent">Works long, against as little as will do.</param>
/// <param name="Sociable">Seeks company: calls on friends, sits in inns.</param>
/// <param name="Restless">Is out of doors, wanders, and changes trade when another looks better.</param>
/// <param name="Careful">Keeps a full larder and coin put by, against living from day to day.</param>
/// <param name="Steady">Does the same each day, against as the mood takes them.</param>
/// <param name="Brisk">Walks and drives fast.</param>
public readonly record struct Nature(float Early, float Diligent, float Sociable, float Restless, float Careful, float Steady, float Brisk)
{
    public static readonly Nature Middling = new(0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f);

    public static Nature Of(int seed) => new(Draw(seed, 1), Draw(seed, 2), Draw(seed, 3), Draw(seed, 4), Draw(seed, 5), Draw(seed, 6), Draw(seed, 7));
    static float Draw(int seed, int part) => (float)((World.Own(seed, part, 31) + World.Own(seed, part, 32)) / 2);

    /// <summary>A child takes after both parents, and a good deal after nobody.</summary>
    public static Nature Child(Nature a, Nature b, int seed)
    {
        var own = Of(seed);
        return new(Mix(a.Early, b.Early, own.Early), Mix(a.Diligent, b.Diligent, own.Diligent), Mix(a.Sociable, b.Sociable, own.Sociable), Mix(a.Restless, b.Restless, own.Restless),
            Mix(a.Careful, b.Careful, own.Careful), Mix(a.Steady, b.Steady, own.Steady), Mix(a.Brisk, b.Brisk, own.Brisk));
        // Spread out again from the middle, or in a few generations everyone would be alike.
        static float Mix(float a, float b, float own) => Math.Clamp(0.5f + 1.45f * (0.25f * a + 0.25f * b + 0.5f * own - 0.5f), 0, 1);
    }

    /// <summary>What a neighbour would say of them: the two things that stand out most, or nothing for someone in the middle of everything.</summary>
    public string InWords()
    {
        var says = new (float Off, string High, string Low)[]
        {
            (Early - 0.5f, "up early", "slow to rise"), (Diligent - 0.5f, "hard-working", "easy-going"), (Sociable - 0.5f, "fond of company", "keeps to themselves"),
            (Restless - 0.5f, "restless", "a home bird"), (Careful - 0.5f, "careful with money", "lives from day to day"), (Steady - 0.5f, "set in their ways", "goes as the mood takes them"), (Brisk - 0.5f, "always in a hurry", "never in a hurry"),
        }.Where(x => Math.Abs(x.Off) > 0.13f).OrderByDescending(x => Math.Abs(x.Off)).Take(2).Select(x => x.Off > 0 ? x.High : x.Low).ToArray();
        string s = string.Join(", ", says);
        return s.Length == 0 ? "" : char.ToUpper(s[0]) + s[1..];
    }
}
