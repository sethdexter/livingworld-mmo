using Godot;
using LivingWorld.Net;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>
/// The server run by a game that is also played: opened from the page "Play with others", and shut, with its land saved, when whoever
/// opened it leaves. It is the same Host as everywhere else, on a thread of its own, and the player joins it as anybody would.
/// </summary>
public static class Sharing
{
    static CancellationTokenSource? _stop; static Task? _runs; static volatile bool _open; static volatile string _says = "";
    /// <summary>True once others can join.</summary>
    public static bool Open => _open;
    /// <summary>True from being opened until it is shut again.</summary>
    public static bool Runs => _runs is { IsCompleted: false };
    /// <summary>Why it is not running, if it should be.</summary>
    public static string? Failed => _runs?.Exception?.InnerException?.Message;
    /// <summary>The last thing the server said of itself.</summary>
    public static string Says => _says;

    // The same land that "--host" opens, apart from those somebody plays by themselves.
    static string LandFile => ProjectSettings.GlobalizePath("user://shared/land-1.land");
    public static bool HasLand => File.Exists(LandFile) || File.Exists(Sim.Keeping.Older(LandFile));

    public static void Start()
    {
        // One that was called off while it grew goes on to the end of that, and saves it. The next waits for it, and finds the land there.
        if (Runs && !_stop!.IsCancellationRequested) return; var before = _runs; var stop = _stop = new(); _open = false; _says = "";
        var o = new HostOptions { Years = 16, File = LandFile };
        _runs = Task.Run(() =>
        {
            try { before?.Wait(); } catch (AggregateException) { }       // said already
            using var host = new Host(o, s => { _says = s; Console.WriteLine($"{DateTime.Now:HH:mm:ss}  {s}"); });
            _open = !stop.IsCancellationRequested; try { host.Run(stop.Token); } finally { _open = false; }
        });
    }
    /// <summary>Shuts it and waits until the land is saved. One that is still growing has nothing to save, and is left to itself. Says what went wrong, if anything did.</summary>
    public static string? Stop()
    {
        if (_runs == null) return null; bool saves = _open; _stop!.Cancel(); if (!saves && !_runs.IsCompleted) return null;
        try { _runs.Wait(); return null; } catch (AggregateException e) { GD.PrintErr(e); return "The shared land could not be saved: " + e.InnerException?.Message; } finally { _runs = null; }
    }
}
