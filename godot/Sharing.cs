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
    /// <summary>The router that has been asked to let others in from the internet. Null if nobody wanted that, or nothing is open.</summary>
    public static Router? Router => _router; static volatile Router? _router;

    /// <summary>The shared lands kept here, named as "--host" names them and the one last open first. Those somebody plays by themselves are apart from these.</summary>
    public static List<string> Lands
    {
        get { string dir = ProjectSettings.GlobalizePath("user://shared"); return !Directory.Exists(dir) ? new() : Directory.GetFiles(dir, "land-*").Select(f => f.EndsWith(".older") ? f[..^6] : f).Where(f => f.EndsWith(".land")).Distinct().OrderByDescending(Left).ToList(); }
    }
    /// <summary>When a kept land was last saved.</summary>
    public static DateTime Left(string file) => File.GetLastWriteTime(File.Exists(file) ? file : Keeping.Older(file));
    /// <summary>Opens a land that has never been: another island each time. Those that are kept stay as they are.</summary>
    public static void StartNew(bool outside = false)
    {
        int seed; string file; do file = ProjectSettings.GlobalizePath($"user://shared/land-{seed = Random.Shared.Next(1, 100000)}.land"); while (Carrying.Is(file));
        Start(file, null, outside, seed);
    }
    /// <summary>The shared copy of a land the player has played alone.</summary>
    public static string CopyOf(int seed) => ProjectSettings.GlobalizePath($"user://shared/own-{seed}.land");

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
    /// <param name="first">What has to be done before, away from the screen.</param>
    /// <param name="outside">Whether the router is to be asked to let friends in from the internet, for as long as the land is open.</param>
    public static void Start(string file, Action? first = null, bool outside = false, int seed = 1)
    {
        // One that was called off while it grew goes on to the end of that, and saves it. The next waits for it, and finds the land there.
        if (Runs && !_stop!.IsCancellationRequested) return; var before = _runs; var stop = _stop = new(); _open = false; _says = "";
        var o = new HostOptions { Island = true, Years = 16, Wolves = true, Travel = true, Kin = true, DeathIsFinal = true, File = file, Seed = seed, Password = Password };
        _runs = Task.Run(() =>
        {
            try { before?.Wait(); } catch (AggregateException) { }       // said already
            first?.Invoke(); if (stop.IsCancellationRequested) return;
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
