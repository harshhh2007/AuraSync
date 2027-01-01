using System;

namespace AuraSync;

// Deterministic playback-clock choreography, independent of monitor refresh rate.
internal static class WordStackMotion
{
    internal static double Unit(double x) => double.IsFinite(x) ? Math.Clamp(x, 0, 1) : 0;
    internal static double Ease(double x)
    {
        x = Unit(x);
        return x*x*x*(10+x*(-15+6*x));
    }
    internal static double Phase(double elapsed, double duration, double speed)
    {
        speed = double.IsFinite(speed) ? Math.Clamp(speed, .15, 3) : 1;
        duration = double.IsFinite(duration) ? Math.Max(.001, duration) : .3;
        return Unit(elapsed / Math.Max(.001, Math.Min(.34 / speed, duration * .78)));
    }
    internal static double Mix(double a,double b,double t) => a + (b-a)*Unit(t);
    internal static double Trail(double phase) => Math.Sin(Math.PI * Unit(phase));
    internal static bool Sequential(int oldLine,int oldWord,int oldCount,int newLine,int newWord)
        => oldLine >= 0 && (newLine == oldLine && newWord == oldWord + 1 ||
            newLine == oldLine + 1 && oldWord == oldCount - 1 && newWord == 0);
}
