using System.Diagnostics;
using LivingWorld.Sim;

// run:    dotnet run -c Release -- run [days] [seed] [people] [trolls]
// follow: dotnet run -c Release -- follow [startDay] [seed]
// crowd:  dotnet run -c Release -- crowd [startDay]            (how many people a player would see, hour by hour)
// report: dotnet run -c Release -- report [days] [worlds]   (checks several worlds against the targets)
string mode = args.Length > 0 ? args[0] : "run";
int Arg(int i, int fallback) => args.Length > i ? int.Parse(args[i]) : fallback;

if (mode == "crowd") Crowd(Arg(1, 60));
else if (mode == "report") Report(Arg(1, 360), Arg(2, 4));
else if (mode == "follow") Follow(Arg(1, 30), Arg(2, 1));
else Run(Arg(1, 120), Arg(2, 1), Arg(3, 10_000), Arg(4, 300));

static void Run(int days, int seed, int people, int trolls)
{
    var w = new World(new WorldOptions { Seed = (ulong)seed, People = people, Trolls = trolls });
    Console.WriteLine("day  pop    hungry homeless houses building | grain bread wood  ore   tool  cloth | median  treasury | trolls war food | held born died left came theft");
    var clock = Stopwatch.StartNew();
    for (int d = 0; d < days; d++)
    {
        w.RunDays(1);
        var t = w.History[^1];
        if (d % 10 == 9 || d == 0)
            Console.WriteLine($"{t.Day,4} {t.Population,6} {t.Hungry,6} {t.Homeless,6} {t.HousesFinished,6} {t.HousesBeingBuilt,5}   | {string.Join(" ", t.Prices.Select(x => $"{x,5:0.0}"))} | {t.MedianCoins,6} {t.Treasury,9} | {t.Trolls,5} {t.Warriors,4} {t.CampFoodDays,4:0} | {t.BridgesHeld,3} {t.Births,4} {t.Deaths,4} {t.Left,4} {t.Arrived,4} {t.Thefts,4}");
    }
    clock.Stop();
    Console.WriteLine();
    foreach (var e in w.Events.Where((e, i) => e.Kind is "siege" or "raid" || i >= w.Events.Count - 12)) Console.WriteLine($"day {e.Day} {e.Hour:00}:00  {e.Text}");
    var last = w.History[^1];
    Console.WriteLine();
    Console.WriteLine("Jobs: " + string.Join(", ", Enum.GetValues<Job>().Select(j => $"{j} {last.Jobs[(int)j]} ({w.JobIncome[(int)j]:0})")));
    Console.WriteLine($"Starved {w.History.Sum(x => x.Starved)}, killed {w.History.Sum(x => x.Killed)}, trades {w.History.Sum(x => (long)x.Trades)}, coins {(w.CountCoins() == w.CoinsAtStart ? "balance" : "DO NOT BALANCE")}");
    Console.WriteLine($"{clock.Elapsed.TotalMilliseconds / days:0.0} ms per simulated day");
}

static void Follow(int start, int seed)
{
    var w = new World(new WorldOptions { Seed = (ulong)seed });
    w.RunDays(start);
    var p = w.People.First(x => x.Alive && x.Job == Job.Baker && x.Spouse >= 0 && w.Households[x.Household].Members.Count > 3);
    var home = w.Households[p.Household];
    Console.WriteLine($"{p.Name}, {p.AgeYears(w.Day)}, {p.Job.ToString().ToLower()}. Household of {home.Members.Count} with {home.Coins} coins and {home.Bread} bread.");
    w.Watcher = (who, what) => { if (who.Household == p.Household) Console.WriteLine($"day {w.Day} {w.Hour:00}:00  {who.Name} {what}"); };
    w.RunDays(3);
}

static void Report(int days, int worlds)
{
    Console.WriteLine("seed trolls | pop start-end  low | hungry avg worst | starved | bread low-high | trolls low-high | bridge N/E held | strikes: siege won, raid won | ore open/held (east), wood open/held (north) | coins | ms/day");
    var lines = new string[worlds * 2];
    Parallel.For(0, worlds * 2, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, k =>
    {
        int seed = k / 2 + 1; bool trolls = k % 2 == 0;
        var w = new World(new WorldOptions { Seed = (ulong)seed, Trolls = trolls ? 300 : 0 });
        double north = 0, east = 0, oreOpen = 0, oreHeld = 0, woodOpen = 0, woodHeld = 0;
        var clock = Stopwatch.StartNew();
        for (int d = 0; d < days; d++)
        {
            w.RunDays(1);
            bool n = w.Held(Site.NorthBridge), e = w.Held(Site.EastBridge);
            if (n) { north++; woodHeld += w.AveragePrice[2]; } else woodOpen += w.AveragePrice[2];
            if (e) { east++; oreHeld += w.AveragePrice[3]; } else oreOpen += w.AveragePrice[3];
        }
        double ms = clock.Elapsed.TotalMilliseconds / days;
        var h = w.History;
        int Count(string kind, bool won) => w.Events.Count(x => x.Kind == kind && x.Text.Contains("break through") == won);
        string Mean(double sum, double n) => n == 0 ? "-" : $"{sum / n:0}";
        lines[k] = $"{seed,4} {(trolls ? "yes" : "no"),6} | {h[0].Population,6}-{h[^1].Population} {h.Min(x => x.Population),6} | {h.Average(x => 100.0 * x.Hungry / x.Population),6:0.00}% {h.Max(x => 100.0 * x.Hungry / x.Population),5:0.0}% | {h.Sum(x => x.Starved),4} | {h.Min(x => x.Prices[1]),4:0}-{h.Max(x => x.Prices[1]),3:0} | {h.Min(x => x.Trolls),4}-{h.Max(x => x.Trolls),3} | {100 * north / days,3:0}% {100 * east / days,3:0}% | siege {Count("siege", true)}/{Count("siege", true) + Count("siege", false)} raid {Count("raid", true)}/{Count("raid", true) + Count("raid", false)} | {Mean(oreOpen, days - east)}/{Mean(oreHeld, east)} {Mean(woodOpen, days - north)}/{Mean(woodHeld, north)} | {(w.CountCoins() == w.CoinsAtStart ? "ok" : "LOST")} | {ms:0.0}";
    });
    foreach (var l in lines) Console.WriteLine(l);
}

static void Crowd(int start)
{
    var w = new World();
    w.RunDays(start);
    Console.WriteLine("hour | within 60 m of the market | in the busiest 60 m | cross a line through the town centre");
    for (int h = 0; h < 24; h++)
    {
        w.StepHour();
        var cells = new Dictionary<(int, int), int>(); int market = 0, cross = 0;
        foreach (var p in w.People)
        {
            if (!p.Alive) continue;
            var at = w.PositionOf(p); var was = w.PositionOf(p, 0);
            if (Map.Distance(at, Map.Market) < 60) market++;
            if (at.X < 0 != was.X < 0) cross++;
            // Half-overlapping squares about the size of a screen, so a crowd on an edge is not missed.
            for (int dx = 0; dx < 2; dx++) for (int dy = 0; dy < 2; dy++)
            {
                var key = ((int)Math.Floor(at.X / 60 + dx * 0.5) * 2 + dx, (int)Math.Floor(at.Y / 60 + dy * 0.5) * 2 + dy);
                cells[key] = cells.GetValueOrDefault(key) + 1;
            }
        }
        Console.WriteLine($"{h,4} | {market,5} | {cells.Values.Max(),5} | {cross,5}");
    }
}
