using System.Runtime.CompilerServices;

/// <summary>These tests call at doors at whatever hour their land is at, so here every knock is answered. The rule itself is played by the view's --home-shots run. They also hand people cartloads, so nobody is held to what a body carries but in <see cref="Bagged"/>.</summary>
static class AnyHour
{
    [ModuleInitializer] internal static void Set() => LivingWorld.Net.Dealings.KnockAnyHour = LivingWorld.Net.Dealings.CarryAnything = true;
}
