using System;
namespace AuraSync
{
    // UI dispatcher only; one lyrics overlay owns the diagnostic session.
    internal static class AdaptiveQualityEngine
    {
        private static int level, slow, healthy, cooldown;
        private static int targetFps = 60;
        public static int TargetFps { get => targetFps; set { if (targetFps != value) { targetFps = Math.Max(30, value); Reset(); } } }
        public static bool BatteryLimited {get;set;}
        public static double ParticleMultiplier => Math.Min(BatteryLimited ? .45 : 1,level == 0 ? 1 : level == 1 ? .65 : .35);
        public static double GlowMultiplier => Math.Min(BatteryLimited ? .5 : 1,level == 0 ? 1 : level == 1 ? .70 : .40);
        public static void Reset() { level = slow = healthy = cooldown = 0; }
        public static void Observe(bool valid, double fps)
        {
            if (!valid || !double.IsFinite(fps)) { slow = healthy = 0; return; }
            if (cooldown > 0) { cooldown--; return; }
            slow = fps < targetFps * .80 ? slow + 1 : 0;
            healthy = fps >= targetFps * .95 ? healthy + 1 : 0;
            if (slow >= 3 && level < 2) { level++; Changed(); }
            else if (healthy >= 8 && level > 0) { level--; Changed(); }
        }
        private static void Changed()
        {
            slow = healthy = 0; cooldown = 5;
            System.Diagnostics.Debug.WriteLine($"AuraSync adaptive quality: {level}");
        }
    }
}
