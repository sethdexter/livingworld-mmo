namespace LivingWorld.Sim;

public sealed partial class Settler
{
    /// <summary>Whether they have a hood to put up. It is a piece of cloth, cut and sewn on.</summary>
    public bool HasHood { get; internal set; }
    /// <summary>The kind of person their clothes make them out to be, or none.</summary>
    public Job DressedAs { get; internal set; }
    /// <summary>Whether they have a weapon out, as whoever runs them last said. Nobody armed passes for a baker.</summary>
    public bool ArmInHand { get; set; }
    /// <summary>Whether they are taken for the kind of person they are dressed as.</summary>
    public bool PassesAs(Job kind) => DressedAs == kind && !ArmInHand;
    public bool Passes => DressedAs != Job.None && !ArmInHand;
    /// <summary>The one of the land they have dressed to be taken for, as their number plus one; 0 is nobody.</summary>
    public int PassesFor { get; internal set; }
}

/// <summary>
/// Going unknown. People know somebody by their face if they have dealt with them, and otherwise by what they had on. A hood hides
/// the face from those who do not know it well, and other clothes shed whatever stuck to the old ones. Both are things: a hood is a
/// length of cloth, and other clothes are a set a tailor made, put on in place of the old, which are left behind. And hiding has its
/// price: where people have been robbed or are afraid, the careful ones will not deal with a face they cannot see, and guards who are
/// paid out of that fear look under hoods.
/// </summary>
public sealed partial class Realm
{
    /// <summary>Cuts a hood out of a length of cloth from the pack.</summary>
    public Spell MakeHood(Settler who)
    {
        if (!_settlers.Contains(who)) return new(false, ""); if (who.HasHood) return new(false, "You have a hood."); if (!who.Spend(Ware.Cloth, 1)) return new(false, "A hood takes a length of cloth. Weavers make it.");
        who.HasHood = true; who.Touch(); return new(true, "You cut a hood out of the cloth and sew it on.");
    }
    /// <summary>Puts the hood up or down.</summary>
    public Spell Hood(Settler who, bool up)
    {
        if (!_settlers.Contains(who)) return new(false, ""); if (up && !who.HasHood) return new(false, "You have no hood."); if (who.Hooded == up) return new(false, up ? "It is up." : "It is down.");
        who.Dress(who.Look, up); who.Touch(); return new(true, up ? "You pull your hood up. Whoever does not know you well will not see who it is." : "You put your hood down.");
    }
    /// <summary>Puts on other clothes out of the pack. The old ones are left behind, and with them whatever anybody was told they looked like.</summary>
    public Spell ChangeClothes(Settler who)
    {
        if (!_settlers.Contains(who)) return new(false, ""); if (!who.Spend(Ware.Clothes, 1)) return new(false, "You have no other clothes with you. Tailors make them.");
        who.DressedAs = Job.None; who.PassesFor = 0; who.Dress(who.Look + 1, who.Hooded); who.Touch(); return new(true, "You put the other clothes on and leave the old ones behind. Whoever was told what you had on will not know you by it.");
    }

    /// <summary>The kinds of person a set of clothes can make somebody out to be.</summary>
    public static readonly Job[] Guises = { Job.Guard, Job.Smith, Job.Baker, Job.Farmer, Job.Healer, Job.Merchant };
    /// <summary>Makes a set of clothes from the pack over into those of a kind of person, and puts them on. Whoever looks sees that kind of person.
    /// shortcut: any set of clothes will do and nobody sees through it; a guard's coat should be a thing got from a guard, and those who know the face should know it.</summary>
    public Spell DressAs(Settler who, Job kind)
    {
        if (!_settlers.Contains(who) || !Guises.Contains(kind)) return new(false, ""); if (who.DressedAs == kind) return new(false, "You are dressed so already."); if (!who.Spend(Ware.Clothes, 1)) return new(false, "You have no other clothes with you. Tailors make them.");
        who.DressedAs = kind; who.PassesFor = 0; who.Dress(who.Look + 1, who.Hooded); who.Touch(); return new(true, $"You dress as a {kind.ToString().ToLowerInvariant()} and leave the old clothes behind. Whoever looks will take you for one.");
    }

    /// <summary>The one of the land they are taken for just now, if any: nobody armed is, nor a child, and the dead are known to be dead.</summary>
    public Soul? TakenFor(Settler who) => who.PassesFor > 0 && !who.ArmInHand && who.PassesFor <= Souls.Count && Souls[who.PassesFor - 1] is { Alive: true } p ? p : null;
    /// <summary>
    /// Makes a set of clothes over to those of one person of the land, standing by them to do it. Whoever sees them from then takes them for
    /// that person, and puts no other name to what they do. That person's own household is not fooled.
    /// shortcut: nobody is blamed in their place yet, and it is villagers only; when hearings are built the one passed for must be able to be blamed and cleared.
    /// </summary>
    public Spell DressLike(Settler who, int soul)
    {
        if (!_settlers.Contains(who) || Child(who) || soul < 0 || soul >= Souls.Count || Souls[soul] is not { Alive: true, Clan: < 0, Family: >= 0 } p || p.Years(Day) < 16) return new(false, "");
        if (who.PassesFor == soul + 1) return new(false, "You are dressed as them already."); if (!who.Spend(Ware.Clothes, 1)) return new(false, "You have no other clothes with you. Tailors make them.");
        who.PassesFor = soul + 1; who.DressedAs = Job.None; who.Dress(who.Look + 1, who.Hooded); who.Touch(); return new(true, $"You make the clothes over to look like {p.Name}'s. Whoever does not live with them will take you for them while your hands are empty.");
    }
    /// <summary>Whether somebody who saw them do a thing puts their own name to it.</summary>
    bool PutsANameTo(Settler who, Soul saw) => TakenFor(who) is { } other ? other.Family == saw.Family : _rng.Chance(Math.Min(1, who.DealingsWith(saw.Family) / (double)Justice.KnowsWell) * (who.Hooded ? 1 - Justice.HoodHides : 1));

    /// <summary>
    /// Whether somebody of the land has their hood up when out of doors at this hour. Everybody has cut one out of
    /// clothes that were past mending. They put it up against the cold: the old and the careful first, more by night than by day, and in
    /// summer hardly anybody. And a few never like to be looked at, whatever the season. Guards have to be known, and wear their hats.
    /// </summary>
    public bool HoodUp(Soul p, int hour)
    {
        if (p.Clan >= 0 || p.Family < 0 || p.Calling == Job.Guard) return false;
        if (p.Gang >= 0) return hour is >= 5 and < 21; if (p.Jail >= 0) return false;
        double cold = Season switch { 3 => 0.6, 1 => 0, _ => 0.2 } + (hour < 6 || hour >= 20 ? 0.25 : 0), minds = 0.75 * p.Nature.Careful + (p.Years(Day) >= 55 ? 0.2 : 0);
        return minds > 0.62 || cold + minds > 0.8;
    }

    /// <summary>How afraid of strangers a place is just now, from 0 to 1: by what has been stolen there lately, but not by its own people, and by what it fears from outside.</summary>
    public double FearOfStrangers(Settlement s) => Math.Clamp(s.Dread + (s.Stolen - s.AmongOwn) / Math.Max(1, 3 * s.Market.DaysPay), 0, 1);
    /// <summary>
    /// Whether a family will not deal with them because they cannot see who it is. Those who know the face well see through a hood.
    /// The others weigh what they could lose to a stranger, each by how careful they are.
    /// </summary>
    public bool Wary(Family f, Settler who)
    {
        if (!who.Hooded || who.Passes || f.Gone || Head(f) is not { } head) return false; double knows = Math.Min(1, who.DealingsWith(f.Id) / (double)Justice.KnowsWell); if (knows >= 1) return false;     // a hooded baker is a baker, not a stranger
        return FearOfStrangers(Places[f.Place]) * (1 - knows) * (0.3 + 0.7 * Math.Clamp(head.Nature.Careful, 0, 1)) > 0.35 + 0.5 * Own(f.Id, 0, 91);
    }
    /// <summary>How many households of a place would not deal with them as they are, of how many.</summary>
    public (int Wont, int Of) WaryIn(Settler who, Settlement s) { int wont = 0, of = 0; foreach (int i in s.Families) if (Families[i] is { Gone: false, Members.Count: > 0 } f) { of++; if (Shuns(f, who)) wont++; } return (wont, of); }
    /// <summary>Guards look under a hood where their place is afraid enough to want it.</summary>
    bool GuardsLook(int place) => FearOfStrangers(Places[place]) > 0.5;
    /// <summary>Guards do not look under the hood of one who seems to be of their own.</summary>
    bool GuardsLook(Settler who, int place) => !who.PassesAs(Job.Guard) && GuardsLook(place);
    /// <summary>In how many places guards have their name, and in how many they were told of somebody dressed as they are now.</summary>
    public (int Named, int Described) SoughtIn(Settler who)
    {
        var named = new HashSet<int>(); var told = new HashSet<int>();
        foreach (var c in _wrongs) { if (c.By != who || c.Settled) continue; named.UnionWith(c.Named); if (c.Look == who.Look && Day - c.Day <= Justice.DescriptionFades) told.UnionWith(c.Told); }
        told.ExceptWith(named); return (named.Count, told.Count);
    }
}
