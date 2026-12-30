using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>What somebody has in hand that their clothes do not say already: the tool of the trade they are at, a mug, a knife at table, a dagger. Everything in the list has a model of that name (godot/things). At the end only, and with a new Protocol.Version.</summary>
public enum Hold : byte
{
    None, Dagger, Hoe, Spade, Rake, Scythe, Flail, Sickle, Crook, FishingRod, FishSpear, KnifeSkinning, KnifeTable, Cleaver, TannerKnife, Peel, RollingPin, Ladle, MashPaddle, GrainShovel, Shears, Shuttle, Awl, HammerShoe,
    DippingRod, Plane, Trowel, Pestle, Censer, Quill, Scoop, Mug, Ledger, BasketForage, HammerSmith, Mallet, Chisel, Crowbar, WedgeHammer, Tongs, Saw, Cudgel, Keys, StaffLeader, TaxBag, Whip, Reins, Strongbox, Fork, Bread, Greens, Fish, Meat, Cheese, Grain,
}

/// <summary>Which tool goes with which work. The same for players and for the people of the land.</summary>
public static class Tools
{
    /// <summary>The tools of each trade. Which of them somebody uses goes by who they are and changes from day to day.</summary>
    public static Hold[] Of(Job job) => job switch
    {
        Job.Farmer => new[] { Hold.Fork, Hold.Hoe, Hold.Rake, Hold.Scythe, Hold.Flail, Hold.Sickle, Hold.Spade }, Job.Gardener => new[] { Hold.Spade, Hold.Hoe, Hold.Rake }, Job.Herder => new[] { Hold.Crook }, Job.Forager => new[] { Hold.BasketForage },
        Job.Fisher => new[] { Hold.FishingRod, Hold.FishSpear }, Job.Hunter => new[] { Hold.KnifeSkinning }, Job.Quarryman => new[] { Hold.WedgeHammer, Hold.Crowbar }, Job.CharcoalBurner => new[] { Hold.Rake, Hold.Spade }, Job.Sawyer => new[] { Hold.Saw },
        Job.Miller => new[] { Hold.GrainShovel, Hold.Scoop }, Job.Baker => new[] { Hold.RollingPin, Hold.Peel }, Job.Butcher => new[] { Hold.Cleaver, Hold.KnifeSkinning }, Job.Grocer => new[] { Hold.Scoop }, Job.Brewer => new[] { Hold.MashPaddle, Hold.Ladle },
        Job.Weaver => new[] { Hold.Shuttle }, Job.Tailor => new[] { Hold.Shears }, Job.Tanner => new[] { Hold.TannerKnife }, Job.Shoemaker => new[] { Hold.HammerShoe, Hold.Awl }, Job.Chandler => new[] { Hold.DippingRod, Hold.Ladle },
        Job.Joiner => new[] { Hold.Mallet, Hold.Plane, Hold.Saw }, Job.Smith => new[] { Hold.HammerSmith }, Job.Builder => new[] { Hold.Trowel, Hold.Mallet, Hold.None }, Job.Healer => new[] { Hold.Pestle }, Job.Priest => new[] { Hold.Censer },
        Job.Scribe => new[] { Hold.Quill }, Job.Merchant => new[] { Hold.Ledger }, Job.Innkeeper => new[] { Hold.Mug }, _ => Array.Empty<Hold>(),
    };
    /// <summary>Tools with a handle too long to put away: they are in hand on the way there and back as well.</summary>
    static bool Long(Hold what) => what is Hold.Fork or Hold.Hoe or Hold.Spade or Hold.Rake or Hold.Scythe or Hold.Flail or Hold.Crook or Hold.FishingRod or Hold.FishSpear or Hold.BasketForage;
    /// <summary>What somebody of the land has in hand, by their trade and what they are at. <paramref name="works"/>: they are at their trade just now.</summary>
    internal static Hold For(Job job, Figure figure, Does does, int seed, int day, bool works, bool outdoors)
    {
        if (figure is Figure.Boy or Figure.Girl or Figure.Guard or Figure.Militia or Figure.MilitiaSword or Figure.MilitiaMaul or >= Figure.Troll) return Hold.None;
        if (does == Does.Dine) return Hold.KnifeTable; if (does == Does.Eat) return Hold.Bread; if (does == Does.Drink) return Hold.Mug; if (does == Does.Cook) return Hold.Ladle;
        var all = Of(job); if (all.Length == 0) return Hold.None; var mine = all[(int)((uint)(seed / 7 + day / 3) % (uint)all.Length)];
        // A saw is for sawing, and a plane for whoever does not swing: the movement of the trade goes with most of them, and where it does not the first tool is taken.
        return works || outdoors && Long(mine) && does is Does.Walk or Does.Stand && outdoors ? mine : Hold.None;
    }
    /// <summary>What somebody who eats it has in hand.</summary>
    internal static Hold Food(Ware w) => w switch { Ware.Greens => Hold.Greens, Ware.Fish => Hold.Fish, Ware.Meat => Hold.Meat, Ware.Cheese => Hold.Cheese, Ware.Grain => Hold.Grain, _ => Hold.Bread };
    /// <summary>What a player has in hand while they are busy so.</summary>
    internal static Hold For(Busy busy, Does hands, Job bench, Arm arm, int seed) => busy switch
    {
        Busy.Till => Hold.Hoe, Busy.Gather => Hold.Sickle, Busy.Fish => Hold.FishingRod, Busy.Mind => Hold.Crook, Busy.Split => Hold.WedgeHammer,
        _ when hands == Does.Drink => Hold.Mug, _ when hands != Does.Stand => Of(bench) is { Length: > 0 } all ? all[(int)((uint)seed / 7 % (uint)all.Length)] : Hold.None,
        Busy.None when arm == Arm.Dagger => Hold.Dagger, _ => Hold.None,
    };
}
