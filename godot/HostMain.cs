using Godot;
using LivingWorld.Net;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace LivingWorld.View;

/// <summary>
/// The server inside the game's own program, so that nothing else has to be installed to try the shared land: it draws nothing and only
/// runs the land for others. Start it with "--headless -- --host". A rented server runs LivingWorld.Server instead; both are the same Host.
/// </summary>
public partial class HostMain : Node3D
{
    readonly CancellationTokenSource _stop = new(); Task? _runs;
    public static bool Wanted(string[] args) => args.Contains("--host");

    public override void _Ready()
    {
        Engine.MaxFps = 10; GetTree().AutoAcceptQuit = false;
        var args = OS.GetCmdlineUserArgs(); var o = new HostOptions { Island = true, Years = 16, Wolves = true, Travel = true, Kin = true, DeathIsFinal = true };
        for (int i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == "--free-building") o.FreeBuilding = args[i + 1] == "yes"; if (args[i] == "--falls") o.Falls = Enum.Parse<Sim.Falls>(args[i + 1], true); if (args[i] == "--seed") o.Seed = int.Parse(args[i + 1]); if (args[i] == "--players") o.MostPlayers = int.Parse(args[i + 1]); if (args[i] == "--years") o.Years = int.Parse(args[i + 1]); if (args[i] == "--port") o.Port = int.Parse(args[i + 1]);
            if (args[i] == "--opens") o.Opens = int.Parse(args[i + 1]);
            if (args[i] == "--password") o.Password = args[i + 1];
            if (args[i] == "--opens") o.Opens = int.Parse(args[i + 1]);      // hours into the first year that is played
            if (args[i] == "--hour-seconds") o.SecondsPerHour = double.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
        }
        if (args.Contains("--outfit")) o.Outfit = true; if (args.Contains("--loads")) o.Loads = true; if (args.Contains("--mint")) o.Mint = true; if (args.Contains("--helps")) o.Helps = true; if (args.Contains("--guarded")) o.Guarded = true; if (args.Contains("--steward")) o.Steward = true; if (args.Contains("--benches")) o.Benches = true; if (args.Contains("--builds")) o.Builds = true; if (args.Contains("--daywork")) o.DayWork = true; if (args.Contains("--camps")) o.Camps = true; if (Array.IndexOf(args, "--robbers") is >= 0 and var rb && rb + 1 < args.Length) o.Robbers = args[rb + 1]; if (args.Contains("--roughs")) o.Roughs = true; if (args.Contains("--taps")) o.Taps = true; if (args.Contains("--rule")) o.Rules = true; if (args.Contains("--acclaimed")) o.Acclaimed = true; if (args.Contains("--rides")) o.Rides = true; if (args.Contains("--company")) o.Company = true; if (args.Contains("--horses")) o.Horses = true;
        // A folder of its own: the lands somebody plays by themselves are not touched.
        if (!args.Contains("--forget")) o.File = ProjectSettings.GlobalizePath($"user://shared/land-{o.Seed}.land");
        _runs = Task.Run(() => { using var host = new Host(o, s => Console.WriteLine($"{DateTime.Now:HH:mm:ss}  {s}")); host.Run(_stop.Token); });
    }
    public override void _Process(double delta)
    {
        if (_runs is not { IsCompleted: true }) return; if (_runs.Exception is { } e) Console.WriteLine("The server has stopped: " + e.InnerException?.Message); GetTree().Quit(_runs.IsFaulted ? 1 : 0); _runs = null;
    }
    public override void _Notification(int what) { if (what == NotificationWMCloseRequest) _stop.Cancel(); }
}
