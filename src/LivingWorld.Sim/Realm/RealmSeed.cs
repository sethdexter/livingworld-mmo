namespace LivingWorld.Sim;

/// <summary>Corn one household gave another on trust, to sow in spring or to eat, to be made good from the harvest.</summary>
public sealed class SeedDebt
{
    /// <summary>The household that sowed it, and the one that gave it.</summary>
    public int Who, To;
    /// <summary>What is still owed, in coins: what the seed would have fetched at the market on the day it was given.</summary>
    public double Worth;
    /// <summary>How many measures were given, and on which day.</summary>
    public double Grain; public int Day;
}

/// <summary>
/// Corn on trust in spring. A household with ground to sow and an empty larder would send everybody out to look for food in the very weeks the
/// plough should go in, and a household at the end of its grain has no seed. Either is given corn by a neighbour of its village who has grain
/// beyond what they keep to eat and to sow themselves: kin first (parents, children, brothers and sisters), then whoever has most lying. What
/// they are given is what they eat while they sow the ground they hold, and the seed for it. It is as if sold on trust at the day's price, and
/// nobody is trusted with more than their ground should bear. As the corn is reaped the giver has their part first, worth for worth at the
/// price of that day. Nobody is trusted who still owes for an earlier crop. There is no coin in it, and no number of its own.
/// The same goes for the evening's meal at any time of year: whoever holds ground and has an empty pot is given what is lacking, against the harvest.
/// </summary>
public sealed partial class Realm
{
    readonly List<SeedDebt> _seedDebts = new();
    /// <summary>What is owed for seed corn, the oldest first.</summary>
    public IReadOnlyList<SeedDebt> SeedDebts => _seedDebts;
    /// <summary>Measures of seed corn given on trust since the land began, and measures given back for it.</summary>
    public double SeedLent, SeedMadeGood;
    /// <summary>What a household still owes for seed corn, in coins; and what it is still owed.</summary>
    public double SeedOwedBy(Family f) { double all = 0; foreach (var d in _seedDebts) if (d.Who == f.Id) all += d.Worth; return all; }
    public double SeedOwedTo(Family f) { double all = 0; foreach (var d in _seedDebts) if (d.To == f.Id) all += d.Worth; return all; }

    /// <summary>What a strip should give in an ordinary year, well tended: what anybody who knows the ground would say of it in spring.</summary>
    static double Bears(Croft x) => Croft.Yields * x.Size * x.Soil * (0.5 + 0.55 * x.Heart);

    /// <summary>
    /// Sowing time, and they would all be out looking for food while their ground lies unsown. They ask for what they will eat until it is
    /// sown, by their own hands and beasts.
    /// </summary>
    void CornToSowOn(Family f, Settlement s)
    {
        FeedAsleepDay();
        if (f.Fields.Count == 0) return; double eats = Eats(f), days = Larder(f) / eats; if (!(days < 1.2 || days < 4 && f.Short > 0.2)) return;
        double unsown = 0; foreach (var x in f.Fields) if (x.Rough <= 0 && x.Sown < 1) unsown += x.Size * (1 - x.Sown); if (unsown < 0.02) return;
        int hands = 0; foreach (int i in f.Members) if (Souls[i] is var p && p.Grown(Day) && !p.Sick && (p.Calling == Job.Farmer || p.Spare == Job.Farmer)) hands++; if (hands == 0) return;
        double sowing = Math.Min(World.DaysPerYear / 4 - DayOfYear, Math.Ceiling(Croft.SowDays * unsown / PloughPace(Strong(f)) / hands) + 1), lacks = (eats * sowing - Larder(f)) / Callings.Feeds[(int)Ware.Grain];
        if (lacks > 0.05) SeedOnTrust(f, s, lacks);
    }

    /// <summary>
    /// The pot is short this evening, after all they found and bought. Whoever holds ground is good for the meal: a neighbour gives what is
    /// lacking, against the harvest like seed corn. Returns what they were given, in measures of grain.
    /// </summary>
    double BreadOnTrust(Family f, Settlement s, double lacks) { FeedAsleepDay(); return f.Fields.Count == 0 || lacks < 0.05 ? 0 : SeedOnTrust(f, s, lacks / Callings.Feeds[(int)Ware.Grain]); }

    /// <summary>They are short of so much corn for the ground they are sowing. Returns how much of it they were given.</summary>
    double SeedOnTrust(Family f, Settlement s, double needs)
    {
        _seedDebts.RemoveAll(d => Families[d.Who].Gone || Families[d.To].Gone);
        // A crop's year runs from the end of one harvest to the end of the next. Nobody trusts who still owes for another crop.
        int spring = Day - (DayOfYear + World.DaysPerYear / 4) % World.DaysPerYear; if (needs < 0.05 || _seedDebts.Exists(d => d.Who == f.Id && d.Day < spring)) return 0;
        double price = Math.Max(1e-6, s.Market.Price[(int)Ware.Grain]), got = 0, bears = 0; foreach (var x in f.Fields) if (x.Rough <= 0) bears += Bears(x);
        needs = Math.Min(needs, bears - SeedOwedBy(f) / price); if (needs < 0.05) return 0;       // nor with more than their ground should bear
        while (needs - got > 0.05)
        {
            Family? giver = null; double most = 0; bool near = false;
            foreach (int i in s.Families)
            {
                var g = Families[i]; if (g.Gone || g == f || g.Members.Count == 0) continue; double spare = g.Stock[(int)Ware.Grain] - Keep(g, Ware.Grain, Eats(g), g.Fields.Count > 0); if (spare < 1) continue;
                if (Feels(g, f) < -Friend) continue;        // nobody trusts corn to a house they will not speak to
                bool kin = Kin(f, g) || Feels(g, f) > Friend; if (giver == null || kin && !near || kin == near && spare > most) { giver = g; most = spare; near = kin; }
            }
            if (giver == null) break;
            double n = Math.Min(most, needs - got); giver.Stock[(int)Ware.Grain] -= (float)n; f.Stock[(int)Ware.Grain] += (float)n; got += n; SeedLent += n;
            if (_seedDebts.Find(d => d.Who == f.Id && d.To == giver.Id && d.Day >= spring) is { } has) { has.Worth += n * price; has.Grain += n; } else { _seedDebts.Add(new SeedDebt { Who = f.Id, To = giver.Id, Worth = n * price, Grain = n, Day = Day }); Deed(f, giver, 0.1); }
            CallsOn(Head(f), giver, "Goes to ask for corn on trust", 9);
        }
        return got;
    }

    /// <summary>So much has been reaped today. Whoever gave the seed has their part of it first.</summary>
    void MakeGoodSeed(Family f, Settlement s, double reaped)
    {
        if (_seedDebts.Count == 0 || reaped <= 0) return; double price = Math.Max(1e-6, s.Market.Price[(int)Ware.Grain]);
        for (int i = 0; i < _seedDebts.Count && reaped > 0.01; i++)
        {
            var d = _seedDebts[i]; if (d.Who != f.Id) continue; var giver = Families[d.To]; if (giver.Gone) { _seedDebts.RemoveAt(i--); continue; }
            double n = Math.Min(Math.Min(reaped, f.Stock[(int)Ware.Grain]), d.Worth / price); f.Stock[(int)Ware.Grain] -= (float)n; giver.Stock[(int)Ware.Grain] += (float)n; reaped -= n; SeedMadeGood += n; d.Worth -= n * price;
            if (d.Worth < 0.5) { _seedDebts.RemoveAt(i--); Deed(giver, f, 0.15); Deed(f, giver, 0.05); }       // lent and paid back
        }
    }
}
