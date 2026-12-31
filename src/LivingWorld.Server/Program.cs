using LivingWorld.Net;

// The shared land, without a window.  --port 24610  --seed 1  --years 5  --hour-seconds 600  --land file
var o = new HostOptions { Island = true, Wolves = true, Dark = true, Travel = true, Kin = true, DeathIsFinal = true };
for (int i = 0; i + 1 < args.Length; i += 2)
    switch (args[i])
    {
        case "--port": o.Port = int.Parse(args[i + 1]); break;
        case "--seed": o.Seed = int.Parse(args[i + 1]); break;
        case "--free-building": o.FreeBuilding = args[i + 1] == "yes"; break;
        case "--falls": o.Falls = Enum.Parse<LivingWorld.Sim.Falls>(args[i + 1], true); break;
        case "--years": o.Years = int.Parse(args[i + 1]); break;
        case "--players": o.MostPlayers = int.Parse(args[i + 1]); break;
        case "--hour-seconds": o.SecondsPerHour = double.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture); break;
        case "--password": o.Password = args[i + 1]; break;
        case "--land": o.File = args[i + 1]; break;
        default: Console.Error.WriteLine($"What is {args[i]}?"); return 1;
    }
using var stop = new CancellationTokenSource(); Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
using var term = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGTERM, c => { c.Cancel = true; stop.Cancel(); });
using var host = new Host(o, s => Console.WriteLine($"{DateTime.Now:HH:mm:ss}  {s}"));
host.Run(stop.Token);
return 0;
