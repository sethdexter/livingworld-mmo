namespace LivingWorld.Sim;

/// <summary>
/// A paper: words somebody wrote, in a hand. It is a thing. It is carried, handed over, taken with a pack, falls with whoever carried
/// it and can be torn up. Whoever holds it can read it, and nobody else. A hand can be copied by one who has a true paper in it to copy
/// from; how well, depends on how much they have written.
/// shortcut: the sheet is a length of cloth, there is no ink or seal, and the hand is a name and not drawn writing; make those things when a scribe's bench is built.
/// </summary>
public sealed class Paper
{
    public int Id, Day; public string Text = "";
    /// <summary>Who wrote it and whose hand it is in, as settlers' numbers. They differ on a forgery.</summary>
    public int Writer = -1, Hand = -1;
    /// <summary>How well a copied hand was done, 0 to 1.</summary>
    public float Skill;
    /// <summary>If it is a will: whom it names, as a settler's number, and which of the testator's lives it was written in. Otherwise -1.</summary>
    public int Wills = -1, Life, HeirLife;
    public bool Forged => Writer != Hand;
}

public sealed partial class Settler
{
    List<Paper>? _papers;   // a land kept from before has none
    /// <summary>The papers they carry.</summary>
    public IReadOnlyList<Paper> Papers => _papers ??= new();
    internal void TakePaper(Paper p) { (_papers ??= new()).Add(p); Version++; }
    internal bool DropPaper(Paper p) { bool had = (_papers ??= new()).Remove(p); if (had) Version++; return had; }
    /// <summary>How many papers they have written. A practised hand copies another's better, and sees a copy sooner.</summary>
    public int Penned { get; internal set; }
}

public sealed partial class Realm
{
    int _paperIds;
    /// <summary>How many papers somebody can carry, and how long one can be.</summary>
    public const int PapersAtMost = 12, PaperHolds = 200;
    /// <summary>How well somebody copies a hand, and how sharp their eye for a copy is, by what they have written.</summary>
    public static double HandOf(int penned) => Math.Min(0.95, 0.2 + 0.05 * penned);
    string Called(int settler) => settler >= 0 && settler < _settlers.Count && PersonOf(_settlers[settler]) is { } p ? p.Name : "somebody";

    /// <summary>Writes a paper. In another's hand it needs a true paper of theirs to copy from, carried.</summary>
    public Spell Write(Settler who, string text, Paper? copying = null)
    {
        if (!_settlers.Contains(who)) return new(false, ""); text = text.Replace('[', '(').Replace(']', ')').Trim(); if (text.Length == 0) return new(false, "There is nothing to write."); if (text.Length > PaperHolds) text = text[..PaperHolds];
        if (who.Papers.Count >= PapersAtMost) return new(false, "You carry as many papers as you can keep in order."); int me = _settlers.IndexOf(who), hand = me;
        // A copy can be made from a copy, and is no better than it. A hand from a life that has ended is nobody's now.
        if (copying != null) { if (!who.Papers.Contains(copying) || copying.Hand == me || copying.Hand < 0 || copying.Hand >= _settlers.Count || copying.Life != _settlers[copying.Hand].Lives) return new(false, "You need a paper in their own hand to copy from."); hand = copying.Hand; }
        if (!who.Spend(Ware.Cloth, 1)) return new(false, "You have nothing to write on. A length of cloth makes a sheet.");
        who.TakePaper(new Paper { Id = ++_paperIds, Day = Day, Text = text, Writer = me, Hand = hand, Life = _settlers[hand].Lives, Skill = (float)Math.Min(HandOf(who.Penned), copying is { Forged: true } ? copying.Skill : 1) }); who.Penned++; who.Touch();
        return new(true, hand == me ? "You write it out. It is a paper now, and whoever holds it can read it." : $"You write it out in {Called(hand)}'s hand, as well as you can.");
    }
    public bool TearUp(Settler who, int id) { if (who.Papers.FirstOrDefault(p => p.Id == id) is not { } p || !who.DropPaper(p)) return false; who.Touch(); return true; }
    /// <summary>One hands a paper to another who stands by them.</summary>
    public bool HandPaper(Settler from, Settler to, int id)
    {
        if (!_settlers.Contains(from) || !_settlers.Contains(to) || from == to || to.Papers.Count >= PapersAtMost || from.Papers.FirstOrDefault(p => p.Id == id) is not { } p || !from.DropPaper(p)) return false;
        to.TakePaper(p); from.Touch(); to.Touch(); return true;
    }
    /// <summary>Whether a reader sees that a paper is not in the hand it claims: the one whose hand it claims always does, others by their own practice against the copier's.</summary>
    public bool SeesThrough(Settler reader, Paper p) => p.Forged && (_settlers.IndexOf(reader) == p.Hand || HandOf(reader.Penned) > p.Skill);
    /// <summary>A paper as whoever holds it reads it.</summary>
    public string Reads(Settler reader, Paper p)
    {
        int me = _settlers.IndexOf(reader); bool seen = SeesThrough(reader, p);
        return $"{(p.Hand == me && !p.Forged ? "In your own hand" : p.Writer == me ? $"In {Called(p.Hand)}'s hand, by you" : $"In {Called(p.Hand)}'s hand")}, {(Day - p.Day <= 0 ? "written today" : Day - p.Day == 1 ? "a day old" : $"{Day - p.Day} days old")}: \u201c{p.Text}\u201d" + (seen && p.Writer != me ? " The hand is not quite theirs: somebody copied it." : "");
    }
}
