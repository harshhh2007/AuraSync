using System;
namespace AuraSync
{
    internal static class AnimationMotionMath
    {
        public static double Response(double milliseconds, double tau)
        {
            if (!double.IsFinite(milliseconds) || !double.IsFinite(tau) || tau <= 0) return 0;
            return 1 - Math.Exp(-Math.Clamp(milliseconds, 0, 500) / tau);
        }
        public static double SmoothStep(double progress)
        {
            double t = Math.Clamp(progress, 0, 1);
            return t*t*(3-2*t);
        }
        // Analytic damped entrance, normalized to exact endpoints.
        public static double DampedSpring(double progress)
        {
            double t = Math.Clamp(progress, 0, 1);
            if (t == 0 || t == 1) return t;
            double response = 1 - Math.Exp(-7*t)*(Math.Cos(10*t)+0.7*Math.Sin(10*t));
            return response + (1-(1-Math.Exp(-7)*(Math.Cos(10)+0.7*Math.Sin(10))))*SmoothStep(t);
        }
    }
}
