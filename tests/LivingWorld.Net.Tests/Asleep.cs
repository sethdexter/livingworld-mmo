using LivingWorld.Net;
using LivingWorld.Sim;
using Xunit;

namespace LivingWorld.Net.Tests;

/// <summary>Whoever leaves the game lies asleep in the land: seen by others, open to quiet fingers, and told on coming back what befell them.</summary>
public class Asleep
{
    [Fact]
    public void WhoeverLeavesLiesAsleepAndCanBeGoneThrough()
    {
        string secret = Visit.NewSecret(); using var host = SharedLand.Land();
        var a = new Visit("127.0.0.1", host.Port, secret); Assert.True(SharedLand.Until(host, new[] { a }, () => a.Now != null && a.Stands.Purse.StartsWith("500 "), 40), a.Gone);
        var sleeper = host.Realm.Settlers[0]; a.Dispose(); Assert.True(SharedLand.Until(host, Array.Empty<Visit>(), () => host.Players == 0));
        Assert.NotNull(sleeper.LiesAt); var lies = sleeper.LiesAt!.Value;

        using var b = new Visit("127.0.0.1", host.Port); Assert.True(SharedLand.Until(host, new[] { b }, () => b.Now != null && b.Stands.Purse.StartsWith("500 "), 40), b.Gone);
        // They walk up to whoever lies there, see them lying, and are offered to bend over them. Villagers abed near by are seen lying too, so it goes by the place.
        bool Lies(Seen s) => s.Does == Does.Sleep && Map.Distance(new Point(s.X, s.Y), lies) < 0.5;
        var at = b.At; var clock = System.Diagnostics.Stopwatch.StartNew(); double last = 0;
        Assert.True(SharedLand.Until(host, new[] { b }, () =>
        {
            double now = clock.Elapsed.TotalSeconds, step = Math.Min(0.3, (now - last) * 2.5), far = Map.Distance(at, lies); last = now;
            if (far > 1.2) { step = Math.Min(step, far - 1); at = new Point(at.X + (lies.X - at.X) / far * step, at.Y + (lies.Y - at.Y) / far * step); }
            b.Stand(at, 0, (float)Math.Atan2(lies.Y - at.Y, lies.X - at.X), Gait.Walk); return b.Stands.Prompt.Contains("asleep") && b.About.Values.Any(Lies);
        }, 40), $"prompt '{b.Stands.Prompt}', {Map.Distance(at, lies):0.0} m off, sees {b.About.Values.Count(Lies)} asleep");
        b.Do("use"); Assert.True(SharedLand.Until(host, new[] { b }, () => b.Page is { Title: "Somebody asleep" }));
        // The purse, as often as it takes: either it comes away or they wake. Nothing is made or lost.
        var thief = host.Realm.Settlers[1]; string told = ""; b.Told += t => told = t; bool woke = false;
        for (int i = 0; i < 12 && sleeper.Coins > 0 && sleeper.LiesAt is { } still && Map.Distance(still, lies) < 0.1; i++)
        {
            told = ""; if (b.Page == null) { b.Do("use"); Assert.True(SharedLand.Until(host, new[] { b }, () => b.Page != null)); }
            int notes = sleeper.WhileAsleep.Count; b.Do($"rifle:0:purse"); Assert.True(SharedLand.Until(host, new[] { b }, () => sleeper.WhileAsleep.Count > notes && told != ""), $"nothing came of it: told '{told}', page {b.Page?.Title}, lines {string.Join(" | ", b.Page?.Lines.Select(l => l.Text + string.Join(",", l.Knobs.Select(k => k.Id + k.Can))) ?? Array.Empty<string>())}, coins {sleeper.Coins}/{thief.Coins}"); woke |= sleeper.WhileAsleep.Any(s => s.Contains("woke"));
            // A woken sleeper shuts the page: the next try waits until this game has heard of it, or it would press a button that is gone.
            if (told.StartsWith("They wake")) Assert.True(SharedLand.Until(host, new[] { b }, () => b.Page == null));
        }
        Assert.Equal(1000, sleeper.Coins + thief.Coins); Assert.True(woke || thief.Coins == 1000, told);
        Assert.NotEmpty(sleeper.WhileAsleep);
        // They come back where the body lies, and hear of it.
        string heard = ""; using var back = new Visit("127.0.0.1", host.Port, secret); back.Told += t => heard += t;
        Assert.True(SharedLand.Until(host, new[] { b, back }, () => back.Now != null && heard.Contains("While you slept"), 40), heard);
        Assert.Null(sleeper.LiesAt); Assert.False(b.About.Values.Any(Lies) && SharedLand.Until(host, new[] { b, back }, () => !b.About.Values.Any(Lies), 5) == false);
    }
    [Fact]
    public void WhoeverLiesDownIsSeenAsleepAndWakesAtAHandInTheirPurse()
    {
        using var host = SharedLand.Land();
        using var a = new Visit("127.0.0.1", host.Port); Assert.True(SharedLand.Until(host, new[] { a }, () => a.Now != null && a.Stands.Purse.StartsWith("500 "), 40), a.Gone);
        using var b = new Visit("127.0.0.1", host.Port); Assert.True(SharedLand.Until(host, new[] { a, b }, () => b.Now != null && b.Stands.Purse.StartsWith("500 "), 40), b.Gone);
        var sleeper = host.Realm.Settlers[0]; var thief = host.Realm.Settlers[1]; string told = "", heard = ""; a.Told += t => told = t; b.Told += t => heard = t;
        // On the bare ground, where they stand: the game is still here, and they are asleep for all that.
        a.Do("lie"); Assert.True(SharedLand.Until(host, new[] { a, b }, () => a.Stands.Doing == Busy.Lie && sleeper.LiesAt != null && told != ""), told);
        Assert.Contains("bare ground", told); Assert.False(sleeper.LiesAtHome); var lies = sleeper.LiesAt!.Value; Assert.Contains("asleep", a.Stands.Prompt);
        bool Lies(Seen s) => s.Does == Does.Sleep && Map.Distance(new Point(s.X, s.Y), lies) < 0.5;
        Assert.Equal("Asleep on the bare ground", a.Stands.Sleep.Where); Assert.Equal(sleeper.Health, a.Stands.Sleep.Health);
        var at = b.At; var clock = System.Diagnostics.Stopwatch.StartNew(); double last = 0;
        Assert.True(SharedLand.Until(host, new[] { a, b }, () =>
        {
            double now = clock.Elapsed.TotalSeconds, step = Math.Min(0.3, (now - last) * 2.5), far = Map.Distance(at, lies); last = now;
            if (far > 1.2) { step = Math.Min(step, far - 1); at = new Point(at.X + (lies.X - at.X) / far * step, at.Y + (lies.Y - at.Y) / far * step); }
            b.Stand(at, 0, (float)Math.Atan2(lies.Y - at.Y, lies.X - at.X), Gait.Walk); return b.Stands.Prompt.Contains("asleep") && b.About.Values.Any(Lies);
        }, 60), $"prompt '{b.Stands.Prompt}', {Map.Distance(at, lies):0.0} m off, sees {b.About.Values.Count(Lies)} asleep");
        // However their game says they turn, the body lies as it lay down.
        var laid = b.About.Values.First(Lies); a.Stand(a.At, 0, laid.Facing + 2, Gait.Stand); Assert.False(SharedLand.Until(host, new[] { a, b }, () => b.About.Values.Any(s => s.Id == laid.Id && Math.Abs(s.Facing - laid.Facing) > 0.1), 1));
        // A hand at the purse, as often as it takes: it comes away, or they wake and are up. Nothing is made or lost.
        for (int i = 0; i < 12 && sleeper.Coins > 0 && sleeper.RestsFrom > 0; i++)
        {
            heard = ""; if (b.Page == null) { b.Do("use"); Assert.True(SharedLand.Until(host, new[] { a, b }, () => b.Page != null), b.Stands.Prompt); }
            b.Do("rifle:0:purse"); Assert.True(SharedLand.Until(host, new[] { a, b }, () => heard != ""), "nothing came of it");
        }
        Assert.Equal(1000, sleeper.Coins + thief.Coins);
        if (sleeper.RestsFrom > 0) { Assert.Equal(1000, thief.Coins); a.Do("lie"); }
        Assert.True(SharedLand.Until(host, new[] { a, b }, () => a.Stands.Doing == Busy.None && sleeper.LiesAt == null && (told.Contains("wakes you") || told.Contains("While you slept"))), told);
        Assert.False(b.About.Values.Any(Lies) && !SharedLand.Until(host, new[] { a, b }, () => !b.About.Values.Any(Lies), 5));
    }
}
