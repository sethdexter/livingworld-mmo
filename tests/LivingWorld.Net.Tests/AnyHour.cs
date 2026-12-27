using System.Runtime.CompilerServices;

/// <summary>These tests call at doors at whatever hour their land is at, so here every knock is answered. The rule itself is played by the view's --home-shots run.</summary>
static class AnyHour
{
    [ModuleInitializer] internal static void Set() => LivingWorld.Net.Dealings.KnockAnyHour = true;
}
