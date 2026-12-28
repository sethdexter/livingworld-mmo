namespace LivingWorld.Sim;

/// <summary>
/// Signs over shop doors. Where everybody knows whose door is whose nobody wants one. Whoever sells from their own house thinks of a sign as more
/// strangers come by and more others follow the same trade. It is a board on the drawing of the house like any other, so it takes a plank and
/// somebody's work to put up. It comes down when nobody in the house follows the trade any more.
/// </summary>
public sealed partial class Realm
{
    /// <summary>Days somebody has kept shop before they think of a sign, and the days' pay that has to be in the purse.</summary>
    const int SignAfter = 40, SignPurse = 3;

    void SignOver(Soul p, Family f, Settlement s)
    {
        if (f.Home is not { Complete: true } h) return; var hangs = h.Design.Sign;
        if (hangs != Job.None) { if (!Follows(f, hangs)) h.Redraw(h.Design with { Sign = Job.None }); return; }
        if (Architect.SignFor(p.Calling) == null || Day - p.SinceDay <= SignAfter || Callings.Of(p.Calling)!.Kit.Length > 0 && f.GearFor(p.Calling) == null) return;
        var m = s.Market; if (f.Stock[(int)Ware.Plank] < 1 && f.Coins < SignPurse * m.DaysPay) return;
        // An inn lives off people who have never been there before.
        double strangers = s.Families.Count / 10.0 + (m.Seat == s.Id ? m.Crowd.Max() / 5 : 0) + (p.Calling == Job.Innkeeper ? 1 : 0), rivals = 0.3 * Math.Max(0, m.Hands[(int)p.Calling] - 1);
        if (strangers + rivals < 1.6 - 0.8 * p.Nature.Sociable) return;
        h.Redraw(h.Design with { Sign = p.Calling }); if (!h.Complete) Tell("trade", $"{p.Name} of {s.Name}, {Callings.Of(p.Calling)!.Name}, means to hang a sign over the door.");
    }
}
