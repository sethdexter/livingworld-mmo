using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>What somebody has in hand that their clothes do not say already: the tool of the trade they are at, a mug, a knife at table, a dagger. Everything in the list has a model of that name (godot/things). At the end only, and with a new Protocol.Version.</summary>
public enum Hold : byte
{
    None, Dagger, Hoe, Spade, Rake, Scythe, Flail, Sickle, Crook, FishingRod, FishSpear, KnifeSkinning, KnifeTable, Cleaver, TannerKnife, Peel, RollingPin, Ladle, MashPaddle, GrainShovel, Shears, Shuttle, Awl, HammerShoe,
    DippingRod, Plane, Trowel, Pestle, Censer, Quill, Scoop, Mug, Ledger, BasketForage, HammerSmith, Mallet, Chisel, Crowbar, WedgeHammer, Tongs, Saw, Cudgel, Keys, StaffLeader, TaxBag, Whip, Reins, Strongbox, Fork, Bread, Greens, Fish, Meat, Cheese, Grain, Pan,
}

/// <summary>Which tool goes with which work. The same for players and for the people of the land: nobody has a tool in hand that they do not own.</summary>
public static class Tools
{
    /// <summary>How a tool shows in the hand. A woodcutter's axe and a miner's pick come with their figures.</summary>
    public static Hold In(Ware tool, Job job = Job.None) => tool switch
    {
        Ware.Crowbar => Hold.Crowbar, Ware.Hammer => job == Job.Shoemaker ? Hold.HammerShoe : Hold.HammerSmith, Ware.Saw => Hold.Saw, Ware.Plane => Hold.Plane, Ware.Hoe => Hold.Hoe, Ware.Scythe => Hold.Scythe, Ware.Spade => Hold.Spade, Ware.Sickle => Hold.Sickle, Ware.Shears => Hold.Shears,
        Ware.Knife => job == Job.Tanner ? Hold.TannerKnife : Hold.KnifeSkinning, Ware.Cleaver => Hold.Cleaver, Ware.Awl => Hold.Awl, Ware.Tongs => Hold.Tongs, Ware.Ladle => Hold.Ladle, Ware.Censer => Hold.Censer, Ware.Rod => Hold.FishingRod, Ware.Crook => Hold.Crook, Ware.Shovel => Hold.GrainShovel, Ware.Peel => Hold.Peel,
        Ware.Paddle => Hold.MashPaddle, Ware.Shuttle => Hold.Shuttle, Ware.Pestle => Hold.Pestle, Ware.Scoop => Hold.Scoop, Ware.Quill => Hold.Quill, Ware.Ledger => Hold.Ledger, Ware.Whip => Hold.Whip, Ware.Pan => Hold.Pan, _ => Hold.None,
    };
    /// <summary>Which of the tools they have somebody uses goes by who they are and changes from day to day. A smith works with the hammer.</summary>
    static Hold One(Job job, IEnumerable<Ware> has, int turn) { var all = has.Where(w => w != Ware.Tongs).Select(w => In(w, job)).Where(h => h != Hold.None).ToArray(); return all.Length == 0 ? Hold.None : all[(int)((uint)turn % (uint)all.Length)]; }
    /// <summary>Tools with a handle too long to put away: they are in hand on the way there and back as well.</summary>
    static bool Long(Hold what) => what is Hold.Hoe or Hold.Spade or Hold.Scythe or Hold.Crook or Hold.FishingRod;
    /// <summary>What somebody of the land has in hand, by their trade and what they are at. <paramref name="works"/>: they are at their trade just now. <paramref name="has"/>: the tools of it their household owns.</summary>
    internal static Hold For(Job job, Figure figure, Does does, int seed, int day, bool works, bool outdoors, Ware[] has, bool pan)
    {
        if (figure is Figure.Boy or Figure.Girl or Figure.Guard or Figure.Militia or Figure.MilitiaSword or Figure.MilitiaMaul or >= Figure.Troll) return Hold.None;
        if (does == Does.Dine) return Hold.KnifeTable; if (does == Does.Eat) return Hold.Bread; if (does == Does.Drink) return Hold.Mug; if (does == Does.Cook) return pan ? Hold.Pan : Hold.None;
        if (does == Does.Mine && figure == Figure.Miner) return Hold.None; // the figure carries the pick
        var mine = One(job, has, seed / 7 + day / 3);
        return works || outdoors && Long(mine) && does is Does.Walk or Does.Stand && outdoors ? mine : Hold.None;
    }
    /// <summary>What somebody who eats it has in hand.</summary>
    internal static Hold Food(Ware w) => w switch { Ware.Greens => Hold.Greens, Ware.Fish => Hold.Fish, Ware.Meat => Hold.Meat, Ware.Cheese => Hold.Cheese, Ware.Grain => Hold.Grain, _ => Hold.Bread };
    /// <summary>What a player has in hand while they are busy so: the tool for it, if they carry one.</summary>
    internal static Hold For(Busy busy, Does hands, Job bench, Arm arm, int seed, Settler who, Ware land)
    {
        Hold Own(Ware tool) => who.HasTool(tool) ? In(tool) : Hold.None;
        return busy switch
        {
            Busy.Till => Own(land), Busy.Gather => Own(Ware.Sickle), Busy.Fish => Own(Ware.Rod), Busy.Mind => Own(Ware.Crook), Busy.Split => Hold.WedgeHammer,
            _ when hands == Does.Drink => Hold.Mug, _ when hands != Does.Stand => One(bench, Callings.ToolsOf(bench).Where(who.HasTool), seed / 7),
            Busy.None when arm == Arm.Dagger => Hold.Dagger, _ => Hold.None,
        };
    }
}
