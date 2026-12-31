using LiteNetLib.Utils;
using LivingWorld.Sim;
namespace LivingWorld.Net;

/// <summary>What somebody looks like: their clothes and the tool in their hand, or the cart they drive. The names are those the game draws by.</summary>
public enum Figure : byte
{
    Townsman, Townswoman, Boy, Girl, Militia, MilitiaSword, MilitiaMaul, Guard, Builder, Smith, Baker, Innkeeper, Healer, Merchant, Farmer, Farmwife, Woodcutter, Miner, Troll, TrollWarrior, Wagon, HorseWagon, Wolf, Boar, Archer, Longbowman, Coach, Goblin, Bear, Werewolf, Vampire,
}
/// <summary>
/// What somebody is seen to do. From Strike on it is told how far they are through it. Cook to Drink are what people are at where they stay
/// (<see cref="Pose"/>): Eat and Talk on the ground or standing, Dine and Chat on a bench at a table. Sit is on the ground.
/// </summary>
/// <summary>A small thing somebody has in their hand for a moment, for all to see: a paper shown or handed over, coins counted out, a vial.</summary>
public enum Palm : byte { Nothing, Paper, Coins, Vial, Goods }

/// <summary>What shows of limbs lost for good: 1 a leg, on a wooden peg, 2 an arm, 3 both. The first lost is the leg.</summary>
public static class Lost { public static int Bits(int limbs) => limbs <= 0 ? 0 : limbs == 1 ? 1 : 3; }

public enum Does : byte { Stand, Walk, Run, Climb, Chop, Mine, Hammer, Fork, Knead, Serve, Saw, Cook, Eat, Talk, Warm, Play, Seated, Dine, Chat, Drink, Stab, Fray, Guard, Strike, Reel, Fall, Down, Sleep, Sit, Creep, Bound, Stocks, Sneak, Stagger }      // the first 32 go in five bits; from Sneak on a sixth goes in the byte that follows (Glimpse.More)

/// <summary>
/// Somebody in sight. Players, the land's own people and trolls all come like this and nothing in it says which they are.
/// The number is theirs only for as long as they are in sight, and only for whoever sees them. The seed gives their height and colours.
/// </summary>
/// <param name="Hooded">Their hood is up.</param>
/// <param name="Lit">They hold up a lit torch, or have a lit lantern in that hand if <paramref name="Lantern"/>.</param>
/// <param name="Through">Of a blow or a troll knocked down, the share that is done; of a stagger or a fall, seconds.</param>
public readonly record struct Seen(int Id, Figure Figure, int Seed, float X, float Y, float Up, float Facing, Does Does, float Through, Along Along, float Size = 1, bool Hooded = false, byte Armour = 0, Palm Shows = Palm.Nothing, byte Limbs = 0, bool Limps = false, bool Lit = false, Slung Slung = default, Hold Hold = Hold.None, bool Lantern = false)
{
    /// <summary>They lead a village: nobody else carries its staff.</summary>
    public bool Leads => Hold == Hold.StaffLeader;
    /// <summary>What they would strike with.</summary>
    public Arm Arm => Hold == Hold.Dagger ? Arm.Dagger : Folk.Holds(Figure);
    public bool Troll => Figure is Figure.Troll or Figure.TrollWarrior;
    public bool Beast => Figure is Figure.Wolf or Figure.Boar or >= Figure.Goblin;
}

/// <summary>What goes over the line of one body at one moment, in whole numbers, so that it is easy to tell whether anything has changed.</summary>
readonly record struct Glimpse(Figure Figure, ushort Seed, int X, int Y, short Up, byte Facing, Does Does, ushort Through, byte Led, byte Flags, byte Size = 100, bool Hooded = false, byte Armour = 0, Palm Shows = Palm.Nothing, byte Limbs = 0, bool Limps = false, bool Lit = false, ushort Slung = 0, Hold Hold = Hold.None, bool Lantern = false)
{
    /// <summary>Places are told to two centimetres.</summary>
    const double Fine = 50; const int Rises = 32, Goes = 64, Far = 128, More = 128;
    /// <summary>Told along with the figure.</summary>
    const int Hood = 128, Clad = 32, Shape = 31;     // five bits say the figure, two what armour is worn (0 none, 1 padded, 2 mail, 3 plate), one the hood
    public static int Whole(double metres) => (int)Math.Round(metres * Fine);
    public static Glimpse Of(Figure figure, ushort seed, Point at, double up, double facing, Does does, double through = 0, Along along = default, double size = 1, bool hooded = false, int armour = 0, Palm shows = Palm.Nothing, int limbs = 0, bool limps = false, bool lit = false, Slung slung = default, Hold hold = Hold.None, bool lantern = false) =>
        new(figure, seed, Whole(at.X), Whole(at.Y), Math.Abs(up) < 0.05 ? (short)0 : (short)Math.Clamp(up * 100, -30_000, 30_000), (byte)(int)Math.Round(facing / (2 * Math.PI) * 256), does, does < Does.Strike ? (ushort)0 : (ushort)Math.Clamp(through * 1000, 0, 5000), along.Led, along.Flags, (byte)Math.Clamp(Math.Round(size * 100), 10, 100), hooded && does != Does.Fall, (byte)(armour & 3), shows, (byte)(limbs & 3), limps, lit, slung.Bits, hold, lit && lantern);     // it slips back when they fall

    /// <summary>Those of whom it is told how large they are.</summary>
    static bool Sized(Figure f) => f is Figure.Troll or Figure.Wolf or Figure.Boar or >= Figure.Goblin;
    public const int Most = 21;
    public void Write(NetDataWriter to, int id, int x, int y)
    {
        bool more = (int)Does > 31, far = Shows != Palm.Nothing || Limbs != 0 || Limps || Lit || more || Slung != 0 || Hold != Hold.None; to.Put((ushort)id); to.Put((byte)((int)Does & 31 | (Up != 0 ? Rises : 0) | (Led != 0 || Flags != 0 ? Goes : 0) | (far ? Far : 0))); to.Put((byte)((int)Figure | Armour * Clad | (Hooded ? Hood : 0))); to.Put(Seed); to.Put((short)(X - x)); to.Put((short)(Y - y)); to.Put(Facing); if (Sized(Figure)) to.Put(Size);
        if (Does >= Does.Strike && !more) to.Put(Through); if (Up != 0) to.Put(Up); if (Led != 0 || Flags != 0) { to.Put(Led); to.Put(Flags); } if (far) to.Put((byte)((int)Shows & 3 | ((int)Shows & 4) << 4 | Limbs << 2 | (Limps ? 16 : 0) | (Lit ? 32 : 0) | (more ? More : 0))); if (far) { to.Put(Slung); to.Put((byte)((int)Hold | (Lit && Lantern ? 128 : 0))); }     // two bits and the seventh what is held out, two what limbs are lost, one a limp, one a lit torch, and the eighth, the sixth bit of what they do; then what hangs on them and what they hold
    }
    public static Seen Read(NetDataReader from, int x, int y)
    {
        int id = from.GetUShort(), what = from.GetByte(); var does = (Does)(what & 31); byte looks = from.GetByte(); var figure = (Figure)(looks & Shape); int seed = from.GetUShort(); int ex = x + from.GetShort(), ey = y + from.GetShort(); float facing = (float)(from.GetByte() / 256.0 * 2 * Math.PI), size = Sized(figure) ? from.GetByte() / 100f : 1;
        float through = does >= Does.Strike ? from.GetUShort() / 1000f : 0, up = (what & Rises) != 0 ? from.GetShort() / 100f : 0; var along = (what & Goes) != 0 ? Along.Of(from.GetByte(), from.GetByte()) : default; int more = (what & Far) != 0 ? from.GetByte() : 0; var shows = (Palm)(more & 3 | more >> 4 & 4); if ((more & More) != 0) does += 32;
        var slung = (what & Far) != 0 ? LivingWorld.Net.Slung.Of(from.GetUShort()) : default; int held = (what & Far) != 0 ? from.GetByte() : 0;      // the top bit of what they hold: the light in the other hand is a lantern
        return new(id, figure, seed, (float)(ex / Fine), (float)(ey / Fine), up, facing, does, through, along, size, (looks & Hood) != 0, (byte)(looks / Clad & 3), shows, (byte)(more >> 2 & 3), (more & 16) != 0, (more & 32) != 0, slung, (Hold)(held & 127), held > 127);
    }
}

/// <summary>How people are told of, and how they look. The same for everybody.</summary>
public static class Folk
{
    /// <summary>
    /// How many tenths of a second go by between two words of somebody this far off. It goes by distance alone: were players told of
    /// oftener than villagers, a game could tell them apart by that.
    /// </summary>
    public static int Every(double metres) => metres <= 30 ? 1 : metres <= 80 ? 3 : 10;
    /// <summary>How high whoever rides in a passenger wagon has their feet: the benches' height, less 0.45. The bench they are on is told in the centimetres above that.</summary>
    internal const double RidesHigh = 1.0;
    /// <summary>Which bench of a wagon somebody seen seated so high is on, or -1.</summary>
    public static int BenchTold(float up) => (int)Math.Round((up - RidesHigh) * 100) is >= 0 and <= 6 and var bench ? bench : -1;
    /// <summary>Whoever does nothing new is told of again after so many tenths, in case the last word was lost.</summary>
    internal const int Again = 30;

    static uint Mixed(uint x) { x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; x ^= x >> 16; return x; }
    internal static bool Woman(int seed) => (Mixed((uint)seed) >> 9 & 1) != 0;

    /// <summary>What somebody wears, from what they do, as the game has it for the land's own people when nobody else is there.</summary>
    internal static Figure Of(Look look, Job job, int seed, bool fights = false)
    {
        bool woman = Woman(seed);
        return look switch { Look.Guard => Figure.Guard, Look.Troll => Figure.Troll, Look.TrollWarrior => Figure.TrollWarrior, Look.Child => woman ? Figure.Girl : Figure.Boy, Look.Carter => Figure.Wagon, _ => Trade() };
        Figure Trade() => job switch
        {
            Job.Woodcutter => Figure.Woodcutter, Job.Miner or Job.Quarryman => Figure.Miner, Job.Smith => Figure.Smith, Job.Builder => Figure.Builder, Job.Healer => Figure.Healer, Job.Farmer when !woman => Figure.Farmer,
            // Whoever lives off the road has a weapon in hand all day.
            _ when fights || job == Job.Warrior => ((Mixed((uint)seed) >> 11) % 3) switch { 0 => Figure.Militia, 1 => Figure.MilitiaSword, _ => Figure.MilitiaMaul },
            Job.Farmer => Figure.Farmwife, Job.Baker => Figure.Baker, Job.Innkeeper => Figure.Innkeeper, Job.Carter => Figure.Merchant, _ => woman ? Figure.Townswoman : Figure.Townsman,
        };
    }
    /// <summary>What somebody looks like who has a certain thing in hand.</summary>
    internal static Figure With(Arm arm, int seed) => arm switch { Arm.Spear => Figure.Militia, Arm.SwordAndShield => Figure.MilitiaSword, Arm.Maul => Figure.MilitiaMaul, Arm.Axe => Figure.Woodcutter, Arm.Pick => Figure.Miner, Arm.Hammer => Figure.Builder, Arm.Bow => Figure.Archer, Arm.Longbow => Figure.Longbowman, _ => Woman(seed) ? Figure.Townswoman : Figure.Townsman };
    /// <summary>What a figure has in hand.</summary>
    public static Arm Holds(Figure figure) => figure switch { Figure.Militia => Arm.Spear, Figure.MilitiaSword or Figure.Guard => Arm.SwordAndShield, Figure.MilitiaMaul => Arm.Maul, Figure.Woodcutter => Arm.Axe, Figure.Miner => Arm.Pick, Figure.Builder or Figure.Smith => Arm.Hammer, Figure.Archer => Arm.Bow, Figure.Longbowman => Arm.Longbow, _ => Arm.None };
    /// <summary>What they are seen to do at their work.</summary>
    internal static Does WorkOf(Figure figure, Job job = Job.None) => figure switch
    {
        Figure.Woodcutter => Does.Chop, Figure.Miner => Does.Mine, Figure.Smith or Figure.Builder => Does.Hammer, Figure.Farmer or Figure.Farmwife => Does.Fork, Figure.Baker => Does.Knead, Figure.Innkeeper => Does.Serve,
        // Trades with no dress of their own, as the art kit's list of trades has them.
        _ => job switch { Job.Butcher => Does.Chop, Job.Sawyer => Does.Saw, Job.Joiner or Job.Shoemaker => Does.Hammer, Job.Weaver or Job.Tailor or Job.Chandler => Does.Knead, Job.Brewer or Job.Tanner or Job.Miller or Job.Gardener or Job.ClayDigger or Job.CharcoalBurner => Does.Fork, Job.Potter => Does.Knead, Job.Quarryman => Does.Mine, Job.Fisher or Job.Hunter => Does.Stab, Job.Forager => Does.Fork, Job.Healer or Job.Scribe => Does.Knead, Job.Grocer or Job.Merchant or Job.Priest => Does.Serve, _ => Does.Stand },
    };
    /// <summary>What they are seen to do where they stay.</summary>
    internal static Does Of(Pose pose) => pose switch
    {
        Pose.Sits => Does.Sit, Pose.Cooks => Does.Cook, Pose.Eats => Does.Eat, Pose.Sleeps => Does.Sleep, Pose.Talks => Does.Talk, Pose.Warms => Does.Warm, Pose.Plays => Does.Play, Pose.Tends => Does.Fork,
        Pose.Drinks => Does.Drink, Pose.Seated => Does.Seated, Pose.Dines => Does.Dine, Pose.Chats => Does.Chat,
        Pose.Reaches or Pose.Kneads => Does.Knead, Pose.Hammers => Does.Hammer, Pose.Saws => Does.Saw, Pose.Chops => Does.Chop, Pose.Serves => Does.Serve, Pose.Bound => Does.Bound, Pose.Stocks => Does.Stocks, _ => Does.Stand,
    };
    /// <summary>What somebody at a bench of this trade is seen to do, whoever they are.</summary>
    internal static Does AtBench(Job job) => WorkOf(Of(Look.Commoner, job, 0), job) is not Does.Stand and var work ? work : Does.Knead;
    public static Does At(Busy what) => what switch { Busy.Mine => Does.Mine, Busy.Fell or Busy.Clear or Busy.Split => Does.Chop, Busy.Raise or Busy.Knock => Does.Hammer, Busy.Gather or Busy.Till => Does.Fork, Busy.Mind or Busy.Craft => Does.Knead, Busy.Fish or Busy.Hunt => Does.Stab, Busy.Sit => Does.Sit, Busy.Ride => Does.Seated, Busy.Lie => Does.Sleep, _ => Does.Stand };
}
