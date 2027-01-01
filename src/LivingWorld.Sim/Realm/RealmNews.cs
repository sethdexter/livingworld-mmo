namespace LivingWorld.Sim;

// News is something a household knows, with the day it happened. It is known first where it happened, by those it happened to, and goes on from
// there only when people of two households spend a while together: at a fire, a well, a table, a door. To another village it goes with whoever
// makes the journey. After a season nobody tells it any more.
//
// shortcut: a telling keeps its first words however often it is retold; let it drift when gossip is built.

public sealed partial class Family
{
    List<WorldEvent>? _heard;
    /// <summary>What this household has heard and still tells, oldest first.</summary>
    public IReadOnlyList<WorldEvent> Heard => _heard ??= new();
    internal List<WorldEvent> News => _heard ??= new();
}

public sealed partial class Realm
{
    public const int NewsKept = 8, NewsStale = 120;

    /// <summary>Something has happened: the households it names in the village it names know of it, or the first one there if it names none.</summary>
    // shortcut: where it happened is read from the village its telling names; give Tell a place once something happens that names none.
    void NewsBreaks(WorldEvent e)
    {
        Settlement? s = null; foreach (var p in Places) if (p.Living && e.Text.Contains(p.Name)) { s = p; break; } if (s == null) return;
        Family? first = null; bool any = false;
        foreach (int i in s.Families) { var f = Families[i]; if (f.Gone) continue; first ??= f; if (e.Text.Contains(NameOf(f))) { NewsTo(f, e); any = true; } }
        if (!any && first != null) NewsTo(first, e);
    }
    static bool SameEvent(WorldEvent a, WorldEvent b) => a.Day == b.Day && a.Hour == b.Hour && a.Kind == b.Kind;
    static string DriftText(WorldEvent e, Family to, int hops)
    {
        if (hops < 2) return e.Text;
        double r = World.Own(to.Id, e.Day + hops, 947);
        double scale = 1.25 + 0.25 * r;
        string text = System.Text.RegularExpressions.Regex.Replace(e.Text, @"\b(\d+)\b", m =>
        {
            if (int.TryParse(m.Value, out int n) && n > 1) return ((int)Math.Ceiling(n * scale)).ToString();
            return m.Value;
        });
        string prefix = r < 0.5 ? "They say " : "Rumour makes it that ";
        return text.StartsWith("They say ", StringComparison.Ordinal) || text.StartsWith("Rumour makes it that ", StringComparison.Ordinal) ? text : prefix + text;
    }
    void NewsTo(Family f, WorldEvent e) { var n = f.News; if (n.Exists(x => SameEvent(x, e))) return; n.RemoveAll(x => Day - x.Day > NewsStale); n.Add(e); if (n.Count > NewsKept) n.RemoveAt(0); if (e.Kind == "took") HearsOfTaking(f, e); }
    /// <summary>Two households have had a while of each other's company: each hears the newest thing the other knows and they do not.</summary>
    public void Gossip(Family a, Family b) { if (a == b || a.Gone || b.Gone) return; Relays(a, b); Relays(b, a); }
    void Relays(Family from, Family to)
    {
        if (from.Heard.Count == 0) return; var has = from.News;
        for (int i = has.Count - 1; i >= 0; i--)
        {
            var e = has[i];
            if (Day - e.Day <= NewsStale && !to.News.Exists(x => SameEvent(x, e)))
            {
                int hops = e.Hops + 1;
                NewsTo(to, e with { Text = DriftText(e, to, hops), Hops = hops });
                return;
            }
        }
    }
    /// <summary>What a household has heard, newest first, each with how long ago it was; null when it is nothing.</summary>
    public string? NewsInWords(Family f, int most = 3)
    {
        if (f.Heard.Count == 0) return null; var told = f.News.Where(e => Day - e.Day <= NewsStale).OrderByDescending(e => e.Day).Take(most).ToList(); if (told.Count == 0) return null;
        return "Has heard:\n" + string.Join("\n", told.Select(e => { int d = Day - e.Day; string when = d switch { <= 0 => "Today", 1 => "Yesterday", _ => $"{d} days ago" }; string say = d > 14 ? $"Word has it, {e.Text}" : e.Text; return $"  {when}: {say}"; }));
    }
}
