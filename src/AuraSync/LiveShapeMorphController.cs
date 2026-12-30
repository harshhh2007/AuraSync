using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AuraSync
{
    public sealed class LiveShapeMorphController
        : IDisposable
    {
        private readonly Canvas host;

        private readonly VectorMorphEngine engine =
            new(96);

        private Canvas? layer;

        private Path? morphPath;

        private SolidColorBrush? fill;

        private Rect sourceBounds;

        private Rect targetBounds;

        private double sourceOpacity;

        private double targetOpacity;

        private double duration;

        private double startPosition;

        private bool disposed;

        public bool IsActive { get; private set; }

        public LiveShapeMorphController(Canvas host)
        {
            this.host = host;
        }

        public bool Begin(
            SceneObjectPlan source,
            SceneObjectPlan target,
            Rect fromBounds,
            Rect toBounds,
            double milliseconds,
            double position,
            double opacity = 1)
        {
            if (disposed)
                return false;

            Clear();

            if (!MorphGeometryLibrary.IsSupported(
                    source.Type) ||
                !MorphGeometryLibrary.IsSupported(
                    target.Type))
            {
                return false;
            }

            if (fromBounds.IsEmpty ||
                toBounds.IsEmpty ||
                fromBounds.Width <= 0 ||
                fromBounds.Height <= 0 ||
                toBounds.Width <= 0 ||
                toBounds.Height <= 0)
            {
                return false;
            }

            Geometry fromGeometry =
                MorphGeometryLibrary.Create(
                    source.Type);

            Geometry toGeometry =
                MorphGeometryLibrary.Create(
                    target.Type);

            bool prepared = engine.Prepare(
                fromGeometry,
                toGeometry,
                source.Color,
                target.Color);

            if (!prepared)
                return false;

            sourceBounds = fromBounds;

            targetBounds = toBounds;

            sourceOpacity = Math.Clamp(
                source.Opacity * opacity, 0, 1);

            targetOpacity = Math.Clamp(
                target.Opacity * opacity, 0, 1);

            duration = Math.Clamp(
                milliseconds, 100, 1200);

            startPosition = position;

            fill = new SolidColorBrush(source.Color);

            layer = new Canvas
            {
                Width = host.ActualWidth,
                Height = host.ActualHeight,
                IsHitTestVisible = false,
                ClipToBounds = true
            };

            morphPath = new Path
            {
                Data = engine.GetGeometry(0),
                Fill = fill,
                Stretch = Stretch.Fill,
                IsHitTestVisible = false
            };

            layer.Children.Add(morphPath);

            Panel.SetZIndex(layer, 30);

            host.Children.Add(layer);

            IsActive = true;

            ApplyFrame(0, 0);

            return true;
        }

        public bool Update(
            double position,
            double beatStrength = 0)
        {
            if (disposed || !IsActive)
                return false;

            double elapsed =
                position - startPosition;

            if (elapsed < 0)
            {
                Clear();
                return false;
            }

            double progress = Math.Clamp(
                elapsed / duration, 0, 1);

            if (progress >= 1)
            {
                Clear();
                return false;
            }

            ApplyFrame(progress, beatStrength);

            return true;
        }

        private void ApplyFrame(
            double progress,
            double beatStrength)
        {
            if (morphPath == null ||
                fill == null)
            {
                return;
            }

            double eased =
                VectorMorphEngine.SmoothStep(
                    progress);

            double width = Lerp(
                sourceBounds.Width,
                targetBounds.Width,
                eased);

            double height = Lerp(
                sourceBounds.Height,
                targetBounds.Height,
                eased);

            double centerX = Lerp(
                sourceBounds.X +
                    sourceBounds.Width / 2,

                targetBounds.X +
                    targetBounds.Width / 2,

                eased);

            double centerY = Lerp(
                sourceBounds.Y +
                    sourceBounds.Height / 2,

                targetBounds.Y +
                    targetBounds.Height / 2,

                eased);

            double pulse =
                1 + Math.Clamp(
                    beatStrength, 0, 1)
                    * 0.08
                    * Math.Sin(progress * Math.PI);

            width *= pulse;

            height *= pulse;

            morphPath.Width = Math.Max(1, width);

            morphPath.Height = Math.Max(1, height);

            Canvas.SetLeft(
                morphPath,
                centerX - width / 2);

            Canvas.SetTop(
                morphPath,
                centerY - height / 2);

            morphPath.Data =
                engine.GetGeometry(progress);

            fill.Color =
                engine.GetColor(progress);

            morphPath.Opacity = Lerp(
                sourceOpacity,
                targetOpacity,
                eased);
        }

        private static double Lerp(
            double from,
            double to,
            double progress)
        {
            return from +
                (to - from) * progress;
        }

        public void Clear()
        {
            if (layer != null)
            {
                host.Children.Remove(layer);
            }

            layer = null;

            morphPath = null;

            fill = null;

            IsActive = false;

            engine.Reset();
        }

        public void Dispose()
        {
            if (disposed)
                return;

            Clear();

            disposed = true;
        }
    }
}