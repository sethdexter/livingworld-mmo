using Godot;
using LivingWorld.Net;
using LivingWorld.Sim;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>
/// The server run by a game that is also played: opened at the door, and shut, with its land saved, when whoever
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
    /// <summary>The router that has been asked to let others in from the internet. Null if nobody wanted that, or nothing is open.</summary>
    public static Router? Router => _router; static volatile Router? _router;

    /// <summary>The shared lands kept here, the one last open first: those named as "--host" names them, and the copies of lands that were once played alone.</summary>
    public static List<string> Lands
    {
        get { string dir = ProjectSettings.GlobalizePath("user://shared"); return !Directory.Exists(dir) ? new() : Directory.GetFiles(dir).Select(f => f.EndsWith(".older") ? f[..^6] : f).Where(f => f.EndsWith(".land")).Distinct().OrderByDescending(Left).ToList(); }
    }
    /// <summary>When a kept land was last saved.</summary>
    public static DateTime Left(string file) => File.GetLastWriteTime(File.Exists(file) ? file : Keeping.Older(file));
    /// <summary>Opens a land that has never been: another island each time. Those that are kept stay as they are.</summary>
    public static void StartNew(bool outside = false, int years = 16)
    {
        int seed; string file; do file = ProjectSettings.GlobalizePath($"user://shared/land-{seed = Random.Shared.Next(1, 100000)}.land"); while (File.Exists(file) || File.Exists(Keeping.Older(file)));
        Start(file, outside, seed, years);
    }

    static string? _password;
    static string PasswordFile => ProjectSettings.GlobalizePath("user://shared/password.txt");
    /// <summary>What others have to know to come into a land opened here. Kept for the next time. Empty if anybody may.</summary>
    public static string Password
    {
        get { if (_password != null) return _password; try { return _password = File.Exists(PasswordFile) ? File.ReadAllText(PasswordFile).Trim() : ""; } catch (IOException e) { GD.PrintErr(e); return ""; } }
        // It holds from here on even if it cannot be written down: a land is never opened to everybody because a file could not be saved.
        set { _password = value.Trim(); Directory.CreateDirectory(Path.GetDirectoryName(PasswordFile)!); File.WriteAllText(PasswordFile, _password); }
    }

    /// <param name="file">The land to open. A new one is grown if there is none there.</param>
    /// <param name="outside">Whether the router is to be asked to let friends in from the internet, for as long as the land is open.</param>
    public static void Start(string file, bool outside = false, int seed = 1, int years = 16)
    {
        // One that was called off while it grew goes on to the end of that, and saves it. The next waits for it, and finds the land there.
        if (Runs && !_stop!.IsCancellationRequested) return; var before = _runs; var stop = _stop = new(); _open = false; _says = "";
        var o = new HostOptions { Island = true, Years = years, Wolves = true, Dark = true, Travel = true, Kin = true, DeathIsFinal = true, Rich = OS.GetCmdlineUserArgs().Contains("--rich"), File = file, Seed = seed, Password = Password };
        _runs = Task.Run(() =>
        {
            try { before?.Wait(); } catch (AggregateException) { }       // said already
            if (stop.IsCancellationRequested) return;
            using var host = new Host(o, s => { _says = s; Console.WriteLine($"{DateTime.Now:HH:mm:ss}  {s}"); });
            _open = !stop.IsCancellationRequested; if (outside && _open) _router = new(o.Port); try { host.Run(stop.Token); } finally { _open = false; _router?.Dispose(); _router = null; }
        });
    }
    /// <summary>Shuts it and waits until the land is saved. One that is still growing has nothing to save, and is left to itself. Says what went wrong, if anything did.</summary>
    public static string? Stop()
    {
        if (_runs == null) return null; bool saves = _open; _stop!.Cancel(); if (!saves && !_runs.IsCompleted) return null;
        try { _runs.Wait(); return null; } catch (AggregateException e) { GD.PrintErr(e); return "The shared land could not be saved: " + e.InnerException?.Message; } finally { _runs = null; }
    }
}
