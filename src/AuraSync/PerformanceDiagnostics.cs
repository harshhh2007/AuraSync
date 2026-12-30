using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace AuraSync
{
    internal sealed class PerformanceDiagnostics : IDisposable
    {
        private readonly FrameworkElement root;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Process process = Process.GetCurrentProcess();
        private readonly DispatcherTimer timer;
        private StreamWriter? writer;
        private double lastSample, lastFrame = -1, totalFrame, maxFrame;
        private TimeSpan lastCpu, lastRenderingTime = TimeSpan.MinValue;
        private int frames, intervals, spikes;
        private bool disposed;

        public PerformanceDiagnostics(FrameworkElement root)
        {
            this.root = root;
            lastCpu = process.TotalProcessorTime;
            AdaptiveQualityEngine.Reset();
            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AuraSync", "Diagnostics");
                Directory.CreateDirectory(folder);
                writer = new StreamWriter(Path.Combine(folder, $"performance-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.csv"));
                writer.WriteLine("elapsed_s,render_callbacks_fps,mean_interval_ms,max_interval_ms,intervals_over_25ms,cpu_percent_machine,working_set_mb,managed_heap_mb,visual_count");
                writer.Flush();
            }
            catch (IOException) { DisableWriter(); }
            catch (UnauthorizedAccessException) { DisableWriter(); }
            timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
            timer.Tick += Sample;
            CompositionTarget.Rendering += OnRendering;
            timer.Start();
        }

        private void OnRendering(object? sender, EventArgs e)
        {
            if (disposed || !root.IsVisible) { lastFrame = -1; return; }
            if (e is RenderingEventArgs rendering)
            {
                if (rendering.RenderingTime == lastRenderingTime) return;
                lastRenderingTime = rendering.RenderingTime;
            }
            double now = clock.Elapsed.TotalMilliseconds;
            frames++;
            if (lastFrame >= 0)
            {
                double delta = now - lastFrame;
                intervals++;
                totalFrame += delta;
                maxFrame = Math.Max(maxFrame, delta);
                if (delta > 25) spikes++;
            }
            lastFrame = now;
        }

        private static int CountVisuals(DependencyObject node)
        {
            int count = 1;
            int children = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < children; i++) count += CountVisuals(VisualTreeHelper.GetChild(node, i));
            return count;
        }

        private void Sample(object? sender, EventArgs e)
        {
            if (disposed) return;
            double now = clock.Elapsed.TotalMilliseconds;
            double elapsed = Math.Max(1, now - lastSample);
            AdaptiveQualityEngine.Observe(root.IsVisible && intervals >= 10, frames * 1000 / elapsed);
            process.Refresh();
            TimeSpan cpu = process.TotalProcessorTime;
            double percent = Math.Clamp((cpu - lastCpu).TotalMilliseconds / elapsed / Environment.ProcessorCount * 100, 0, 100);
            string line = FormattableString.Invariant($"{now / 1000:F2},{frames * 1000 / elapsed:F2},{(intervals == 0 ? 0 : totalFrame / intervals):F2},{maxFrame:F2},{spikes},{percent:F2},{process.WorkingSet64 / 1048576.0:F2},{GC.GetTotalMemory(false) / 1048576.0:F2},{CountVisuals(root)}");
            Debug.WriteLine("AuraSync performance: " + line);
            try { writer?.WriteLine(line); writer?.Flush(); }
            catch (IOException) { DisableWriter(); }
            catch (UnauthorizedAccessException) { DisableWriter(); }
            lastSample = now; lastCpu = cpu;
            frames = intervals = spikes = 0;
            totalFrame = maxFrame = 0;
        }

        private void DisableWriter()
        {
            try { writer?.Dispose(); } catch (IOException) { }
            writer = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            CompositionTarget.Rendering -= OnRendering;
            timer.Stop();
            timer.Tick -= Sample;
            DisableWriter();
            process.Dispose();
            AdaptiveQualityEngine.Reset();
        }
    }
}
