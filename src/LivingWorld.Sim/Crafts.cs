namespace LivingWorld.Sim;

/// <summary>One thing a settler can make of another.</summary>
/// <param name="AtHome">How many of <paramref name="From"/> make one without the proper room, at a campfire or a hearth. Nought means it cannot be done there.</param>
/// <param name="Seconds">How long one takes, before practice quickens it.</param>
public sealed record Craft(string Doing, Fitting Fitting, Stuff From, Stuff To, double AtHome, float Seconds)
{
    /// <summary>In a proper room one makes one, as it does for the town's own bakers and smiths.</summary>
    public static readonly Craft Bake = new("bake", Fitting.Oven, Stuff.Grain, Stuff.Bread, 1.5, 0.5f), Forge = new("forge", Fitting.Forge, Stuff.Ore, Stuff.Tool, 0, 6);
    public static readonly Craft[] All = { Bake, Forge };
}

public sealed partial class World
{
    /// <summary>
    /// A settler makes things where they stand: at a room they own or have paid for today, or else as best they can.
    /// </summary>
    /// <returns>How many were made, and what to tell them.</returns>
    public (int Made, string Say) Make(Settler who, Craft craft, Point at, int count)
    {
        if (!_settlers.Contains(who) || count <= 0) return (0, "");
        string room = Workrooms.Names[(int)craft.Fitting];
        bool proper = _premises.Any(r => r.Fitting == craft.Fitting && Map.Distance(r.At, at) <= HireBoard.Near && MayUse(who, r));
        if (!proper && craft.AtHome <= 0) return (0, RoomAt(craft.Fitting, at) is { } r ? $"A place here is {r.Fee} coins for the day." : $"That takes a {room}.");
        double takes = proper ? 1 : craft.AtHome;
        int made = (int)Math.Min(count, Math.Floor(who.Has(craft.From) / takes));
        if (made <= 0) return (0, $"You have too little {Labour.Many[(int)craft.From]}.");
        // What is made is never heavier than what it was made from, so it always fits.
        who.Spend(craft.From, (int)Math.Ceiling(made * takes));
        who.Take(craft.To, made);
        return (made, proper ? $"{Labour.Count(craft.To, made)}." : $"{Labour.Count(craft.To, made)}, and some of it spoilt. A {room} wastes nothing.");
    }
}
