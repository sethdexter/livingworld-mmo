namespace LivingWorld.Sim;

public sealed partial class Paper
{
    /// <summary>If it is a trade manual: the craft whose methods it sets down (<see cref="Job.None"/> if none), and the author's skill when it was penned.</summary>
    public Job ManualCraft = Job.None;
    public float ManualSkill;
}

public sealed partial class Settler
{
    /// <summary>The household they are apprenticed to, plus one (0 if none), the trade, days served, and the last day plus one they served.</summary>
    public int ApprenticedToPlusOne;
    public Job ApprenticeCraft = Job.None;
    public int ApprenticeDays;
    public int ApprenticeServedDay;
    /// <summary>The last day, plus one, on which they studied a manual for each craft.</summary>
    Dictionary<Job, int>? _studiedManualDay;
    public Dictionary<Job, int> StudiedManualDay => _studiedManualDay ??= new();
}

/// <summary>
/// Learning a trade through physical manuals and apprenticeship under a master. A notebook sets down the methods of a practised hand and teaches
/// whoever reads it up near the writer's mark, though never their full steadiness of hand. An apprentice puts in days of service for a master's
/// household, earning trust and closer instruction until the master sets down their own methods for them.
/// </summary>
public sealed partial class Realm
{
    public const int ManualLevel = 4, TrustedApprenticeDays = 3;
    public const double ManualMargin = 0.08, StudyWork = 0.15, ApprenticeWork = 0.35, MasterSkill = 0.95;

    static string ManualNotes(Job craft, double skill)
    {
        string trade = Callings.NameOf(craft), tools = Callings.ToolsOf(craft) is { Length: > 0 } t ? string.Join(" and ", t.Select(Named)) : "steady hands";
        return $"Notes on a {trade}'s work ({Mastery.InWords(skill)}): how to handle {tools}, read the stock and keep the measure true.";
    }

    internal string ManualLine(Paper p) => p.ManualCraft == Job.None ? "" : $" It sets out a {Callings.NameOf(p.ManualCraft)}'s methods ({Mastery.InWords(p.ManualSkill)}, level {Mastery.Level(p.ManualSkill)}).";

    /// <summary>Sets down a manual for a craft they know to at least level 4, spending a hide or a length of cloth for the sheet.</summary>
    public Spell PenManual(Settler who, Job craft)
    {
        if (!_settlers.Contains(who) || craft == Job.None) return new(false, "There is no such trade.");
        double skill = who.CraftSkill(craft);
        if (Mastery.Level(skill) < ManualLevel) return new(false, $"You have not enough command of a {Callings.NameOf(craft)}'s work to set it down yet.");
        if (who.Papers.Count >= PapersAtMost) return new(false, "You carry as many papers as you can keep in order.");
        if (!who.Spend(Ware.Hide, 1) && !who.Spend(Ware.Cloth, 1)) return new(false, "You have nothing to write on. A hide or length of cloth makes a sheet.");
        int me = _settlers.IndexOf(who); bool sealed_ = who.Has(Ware.Quill) > 0 || HasDesk(who);
        who.TakePaper(new Paper
        {
            Id = ++_paperIds, Day = Day, Text = ManualNotes(craft, skill), Writer = me, Hand = me,
            Seal = sealed_ ? me : -1, Life = who.Lives, Skill = 1, ManualCraft = craft, ManualSkill = (float)skill
        });
        who.Penned++; who.Touch();
        return new(true, $"You set down what you know of a {Callings.NameOf(craft)}'s trade. Whoever holds the notebook can study from it.");
    }

    /// <summary>Reads over a manual they carry: once a day per craft, advancing skill toward <c>ManualSkill - 0.08</c> without conferring the author's full hand.</summary>
    public Spell StudyManual(Settler who, int paperId)
    {
        if (!_settlers.Contains(who) || who.Papers.FirstOrDefault(x => x.Id == paperId) is not { ManualCraft: not Job.None } p)
            return new(false, "You carry no such manual.");
        var craft = p.ManualCraft;
        if (who.StudiedManualDay.TryGetValue(craft, out int last) && last == Day + 1)
            return new(false, $"You have taken in all you can of a {Callings.NameOf(craft)}'s notes for today.");
        double cap = Math.Max(Mastery.Least, p.ManualSkill - ManualMargin), now = who.CraftSkill(craft);
        if (now >= cap - 1e-6) return new(false, "The notes have nothing left to teach you; the rest only your own hands can learn.");
        if (who.DayLeft(Day) < StudyWork - 1e-4 || Strength(who, StudyWork) <= 0)
            return new(false, "You are too exhausted to study carefully today.");
        double gain = Math.Max(0.035, (cap - now) * 0.45), next = Math.Min(cap, now + gain);
        int wasLevel = Mastery.Level(now), nowLevel = Mastery.Level(next);
        who.Crafts[craft] = next; who.StudiedManualDay[craft] = Day + 1; who.Touch();
        return new(true, $"You study the {Callings.NameOf(craft)}'s notes and work through the measures." + (nowLevel > wasLevel ? $" You are now {Mastery.InWords(next)} (level {nowLevel})." : ""));
    }

    /// <summary>Whether this villager is a skilled master craftsperson who can take on an apprentice.</summary>
    public bool IsMasterCraftsperson(int soul) =>
        soul >= 0 && soul < Souls.Count && Souls[soul] is { Alive: true, Clan: < 0, Family: >= 0 } p && !p.Played && p.Grown(Day)
        && p.Calling is not (Job.None or Job.Guard or Job.Warrior) && p.SkillAt(p.Calling) >= MasterSkill && !Families[p.Family].Gone;

    /// <summary>Binds the player as apprentice to a skilled villager master's household in their calling.</summary>
    public Spell AskApprentice(Settler who, int soul)
    {
        if (!_settlers.Contains(who) || !IsMasterCraftsperson(soul)) return new(false, "They have no trade to teach you.");
        var p = Souls[soul]; var f = Families[p.Family];
        if (Shuns(f, who)) return new(false, "They want nothing to do with you.");
        if (who.ApprenticedToPlusOne == f.Id + 1 && who.ApprenticeCraft == p.Calling)
            return new(false, $"You are apprenticed to {p.Name} in a {Callings.NameOf(p.Calling)}'s work already.");
        who.ApprenticedToPlusOne = f.Id + 1; who.ApprenticeCraft = p.Calling; who.ApprenticeDays = 0; who.ApprenticeServedDay = 0;
        Know(who, f.Id); who.Touch();
        return new(true, $"{p.Name}: \u201cPut in honest days beside us at a {Callings.NameOf(p.Calling)}'s work, and I will show you what cannot be guessed at.\u201d");
    }

    /// <summary>Multiplier for bench learning while apprenticed to the master household in that craft.</summary>
    internal double ApprenticeBonus(Settler who, Bench x)
    {
        if (who.ApprenticedToPlusOne <= 0 || who.ApprenticeCraft != x.Job) return 1;
        int fam = who.ApprenticedToPlusOne - 1;
        return fam >= 0 && fam < Families.Count && !Families[fam].Gone && (x.Lent == fam || x.Place == Families[fam].Place) ? 1.5 : 1;
    }

    /// <summary>Whether the player is standing by the master or working at a bench lent by the master's household.</summary>
    public bool CanServeApprentice(Settler who, int soul, Point? at = null)
    {
        if (!_settlers.Contains(who) || soul < 0 || soul >= Souls.Count || Souls[soul] is not { Alive: true, Clan: < 0, Family: >= 0 } p) return false;
        if (who.ApprenticedToPlusOne != p.Family + 1 || who.ApprenticeCraft != p.Calling || who.ApprenticeServedDay == Day + 1) return false;
        if (Shuns(Families[p.Family], who) || who.DayLeft(Day) < ApprenticeWork - 1e-4) return false;
        return at is not { } spot || ShopAt(who, spot) is { } x && x.Lent == p.Family && x.Job == p.Calling || Map.Distance(spot, p.At) <= 12 || Map.Distance(spot, HomeOf(Families[p.Family])) <= 30;
    }

    /// <summary>Performs a day's apprentice service under the master: builds skill and household trust, and from day 3 earns a guarded technique and the master's written manual.</summary>
    public Spell ServeApprentice(Settler who, int soul)
    {
        if (!_settlers.Contains(who) || soul < 0 || soul >= Souls.Count || Souls[soul] is not { Alive: true, Clan: < 0, Family: >= 0 } p)
            return new(false, "They are not here.");
        var f = Families[p.Family]; var craft = who.ApprenticeCraft;
        if (who.ApprenticedToPlusOne != f.Id + 1 || craft == Job.None || p.Calling != craft)
            return new(false, "You are not apprenticed to them in this trade.");
        if (Shuns(f, who)) return new(false, "They want nothing to do with you.");
        if (who.ApprenticeServedDay == Day + 1) return new(false, "You have already put in your day's service with them.");
        if (who.DayLeft(Day) < ApprenticeWork - 1e-4 || Strength(who, ApprenticeWork) <= 0)
            return new(false, "You are too exhausted for a day's service.");

        who.ApprenticeServedDay = Day + 1;
        who.ApprenticeDays++;
        Know(who, f.Id);

        double master = Math.Max(MasterSkill, p.SkillAt(craft)), now = who.CraftSkill(craft);
        bool firstTrust = who.ApprenticeDays == TrustedApprenticeDays, trusted = who.ApprenticeDays >= TrustedApprenticeDays;
        double step = 1.5 * Mastery.PerFind * 2.5 + (firstTrust ? 0.08 : trusted ? 0.025 : 0);
        if (now < master) who.Crafts[craft] = Math.Min(master, now + step * Math.Max(0.25, (master - now) / (Mastery.Most - Mastery.Least) + 0.35));

        string gift = "";
        if (trusted && who.Papers.Count < PapersAtMost && !who.Papers.Any(x => x.ManualCraft == craft && x.Hand == -2 - soul))
        {
            Know(who, f.Id);
            who.TakePaper(new Paper
            {
                Id = ++_paperIds, Day = Day, Text = ManualNotes(craft, master),
                Writer = -2 - soul, Hand = -2 - soul, Skill = 1, ManualCraft = craft, ManualSkill = (float)master
            });
            gift = $" {p.Name} trusts you with a closely kept technique and hands you a manual in their own hand.";
        }
        else if (firstTrust) gift = $" {p.Name} trusts you enough now to show you a closely kept technique.";

        who.Touch();
        return new(true, $"You put in a spell of service for {p.Name}, tending the stock and working under their eye.{gift}");
    }
}
