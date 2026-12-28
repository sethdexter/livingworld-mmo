namespace LivingWorld.Sim;

// Armour buys blows. Without any, one or two blows from a weapon put somebody down. Each kind of armour takes so many blows for its wearer
// before it is beaten out of use, and every blow it took has to be mended at a bench. The heavier it is, the slower its wearer goes.
// What put somebody down decides the wound: an edge leaves a cut that bleeds until it is bound, a heavy blow breaks a bone that wants a splint and rest.
//
// shortcut: its weight is felt as a slower pace only; make it cost breath and be heard once those are the server's to reckon.
// shortcut: armour is made and mended by whoever wears it; let villagers make, sell and mend it once made things are each a thing in a store.

public enum Armour { None, Padded, Mail, Plate }
public enum Wound { None, Cut, Break, Arrow }

public sealed partial class Settler
{
    /// <summary>What they wear against blows, and how many it will still take before it must be mended.</summary>
    public Armour Armour { get; internal set; }
    public int ArmourLeft { get; internal set; }
    /// <summary>Arrows in their quiver. shortcut: a count on the person, not a ware, so they cannot be sold or stored; make them a ware when kept lands can take a new one.</summary>
    public int Arrows { get; internal set; }
    /// <summary>The wound on them: whether it still bleeds, and whether a broken bone is splinted.</summary>
    public Wound Sore { get; internal set; }
    public bool Bleeds { get; internal set; }
    internal int NightsBled;
    public int LostLimbs { get; internal set; }
    public bool Splinted { get; internal set; }
}

public sealed partial class Realm
{
    /// <summary>Blows each kind takes when whole, how much slower its wearer goes, and what it is called.</summary>
    public static int Takes(Armour a) => (int)a;
    public static double Slows(Armour a) => a switch { Armour.Mail => 0.08, Armour.Plate => 0.18, _ => 0 };
    public static string Named(Armour a) => a switch { Armour.Padded => "a padded jack", Armour.Mail => "a mail shirt", Armour.Plate => "a coat of plates", _ => "no armour" };
    /// <summary>Days a broken bone takes, what a splint takes off it, and how much slower somebody goes on one.</summary>
    public const int BreakDays = 8, SplintSaves = 3; public const double BreakSlows = 0.4;
    /// <summary>The wound a weapon leaves on whoever it puts down.</summary>
    public static Wound Leaves(Arm arm) => arm switch { Arm.Bow or Arm.Longbow => Wound.Arrow, Arm.Maul or Arm.Hammer or Arm.None => Wound.Break, _ => Wound.Cut };

    public const int Sheaf = 12;
    public void Looses(Settler who) { if (who.Arrows > 0) { who.Arrows--; who.Touch(); } }
    /// <summary>A blow lands on them. True if their armour took it: it is the worse for that, and they are bruised and no more.</summary>
    public bool ArmourTakes(Settler who) { if (who.ArmourLeft <= 0) return false; who.ArmourLeft--; who.Touch(); return true; }
    /// <summary>Puts on what they made. Badly made, it takes a blow fewer.</summary>
    internal void PutOn(Settler who, Armour a, float flaw) { who.Armour = a; who.ArmourLeft = Math.Max(1, Takes(a) - (flaw > 0.4f ? 1 : 0)); who.Touch(); }
    /// <summary>Why they cannot mend their armour here, or null. It wants a bench of their own for it, a tool, and stuff for each blow it took.</summary>
    public string? WhyNoMending(Settler who, Point at)
    {
        if (who.Armour == Armour.None) return "You wear no armour."; if (who.ArmourLeft >= Takes(who.Armour)) return "It is whole."; var (job, ware) = who.Armour == Armour.Padded ? (Job.Tailor, Ware.Cloth) : (Job.Smith, Ware.Ore);
        if (ShopAt(who, at) is not { } x || x.Job != job || !x.Gear.Ready) return $"That wants {Callings.Of(job)!.KitName} of your own, and you at it."; if (who.Has(Ware.Tool) < 1) return "You need a tool.";
        int blows = Takes(who.Armour) - who.ArmourLeft; return who.Has(ware) < blows ? $"It took {blows} {(blows == 1 ? "blow" : "blows")}, and wants {Counted(blows, ware)}." : null;
    }
    public string MendArmour(Settler who, Point at)
    {
        if (WhyNoMending(who, at) is { } no) return no; int blows = Takes(who.Armour) - who.ArmourLeft; who.Spend(who.Armour == Armour.Padded ? Ware.Cloth : Ware.Ore, blows); who.ArmourLeft = Takes(who.Armour); Blunts(who, 0.3 * blows);
        who.Practise(who.Armour == Armour.Padded ? Job.Tailor : Job.Smith, Mastery.PerFind * blows); who.Touch(); return $"You mend {Named(who.Armour)}. It will take {who.ArmourLeft} {(who.ArmourLeft == 1 ? "blow" : "blows")} again.";
    }
    /// <summary>What put them down leaves its own wound. A cut bleeds until it is bound; a break lasts longer and wants a splint.</summary>
    void Wounds(Settler who, Wound kind) { who.Sore = kind; who.NightsBled = 0; who.Bleeds = kind is Wound.Cut or Wound.Arrow; who.Splinted = false; if (kind == Wound.Break) who.WoundedUntil = Day + BreakDays; }
    /// <summary>An open wound takes strength and on the third night costs a limb.</summary>
    void Bleed(Settler who)
    {
        if (WoundLeft(who) <= 0) { Wounds(who, Wound.None); return; } if (!who.Bleeds) return;
        if (++who.NightsBled >= 3) { who.LostLimbs = Math.Min(2, who.LostLimbs + 1); Wounds(who, Wound.None); who.Touch(); return; }
        if (who.Health <= 20) Edge(who, "a wound that was left to bleed"); who.Weaken(20, 10);
    }
    /// <summary>How much slower they go for what is on them and in them.</summary>
    public double Hampered(Settler who) => Slows(who.Armour) + 0.15 * who.LostLimbs + (WoundLeft(who) <= 0 ? 0 : who.Sore == Wound.Arrow || who.Sore == Wound.Break && !who.Splinted ? BreakSlows : WoundSlows);
    /// <summary>What they can tell of their own body and what they wear.</summary>
    public string? BodyInWords(Settler who)
    {
        var said = new List<string>(); int left = WoundLeft(who); if (who.Arrows > 0 || who.Owns(Arm.Bow) || who.Owns(Arm.Longbow)) said.Add(who.Arrows == 0 ? "Your quiver is empty." : $"You carry {who.Arrows} {(who.Arrows == 1 ? "arrow" : "arrows")}.");
        if (who.Armour != Armour.None) said.Add($"You wear {Named(who.Armour)}. " + (who.ArmourLeft == 0 ? "It is beaten out of use until it is mended." : $"It will take {who.ArmourLeft} more {(who.ArmourLeft == 1 ? "blow" : "blows")} before it must be mended."));
        if (who.LostLimbs > 0) said.Add(who.LostLimbs == 1 ? "You have lost a limb and walk more slowly." : "You have lost two limbs and walk more slowly.");
        if (left > 0) said.Add(who.Sore switch { Wound.Arrow => "An arrow is lodged in you and you are bleeding. Bind the wound with herbs to draw it.", Wound.Cut => who.Bleeds ? "You have a cut that is still bleeding. Bind it with herbs before it costs you a limb." : $"Your cut is bound. It wants {left} more {(left == 1 ? "day" : "days")}.", Wound.Break => who.Splinted ? $"Your broken bone is splinted. It wants {left} more {(left == 1 ? "day" : "days")} of rest." : $"You have a broken bone, {left} days from mended. A plank and a binding of herbs would splint it.", _ => $"You carry a wound for {left} more {(left == 1 ? "day" : "days")}. Herbs bound on it shorten that." } + " Struck down again before it heals, you might not get up.");
        return said.Count == 0 ? null : string.Join("\n", said);
    }
}
