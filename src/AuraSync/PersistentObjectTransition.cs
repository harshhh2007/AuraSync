using System;
using System.Windows;
using System.Windows.Controls;

namespace AuraSync
{
    public sealed class PersistentObjectTransition
    {
        private readonly FrameworkElement element;

        private readonly Rect sourceBounds;

        private readonly Rect targetBounds;

        private readonly double sourceOpacity;

        private readonly double targetOpacity;

        private readonly double duration;

        public bool IsCompleted { get; private set; }

        public PersistentObjectTransition(
            FrameworkElement element,
            Rect sourceBounds,
            Rect targetBounds,
            double sourceOpacity,
            double targetOpacity,
            double durationMilliseconds)
        {
            this.element = element;

            this.sourceBounds = sourceBounds;

            this.targetBounds = targetBounds;

            this.sourceOpacity = Math.Clamp(
                sourceOpacity, 0, 1);

            this.targetOpacity = Math.Clamp(
                targetOpacity, 0, 1);

            duration = Math.Clamp(
                durationMilliseconds,
                80,
                1200);

            ApplyFrame(0);
        }

        // ==========================================
        // PLAYBACK-BASED UPDATE
        // ==========================================

        public bool Update(
            double elapsedMilliseconds)
        {
            if (IsCompleted)
                return false;

            double progress = Math.Clamp(
                elapsedMilliseconds / duration,
                0,
                1);

            ApplyFrame(progress);

            if (progress >= 1)
            {
                IsCompleted = true;

                return false;
            }

            return true;
        }

        // ==========================================
        // APPLY VISUAL STATE
        // ==========================================

        private void ApplyFrame(double progress)
        {
            Rect bounds =
                PersistentSceneEngine
                    .InterpolateBounds(
                        sourceBounds,
                        targetBounds,
                        progress);

            Canvas.SetLeft(
                element,
                bounds.X);

            Canvas.SetTop(
                element,
                bounds.Y);

            element.Width = bounds.Width;

            element.Height = bounds.Height;

            element.Opacity =
                PersistentSceneEngine
                    .InterpolateOpacity(
                        sourceOpacity,
                        targetOpacity,
                        progress);
        }

        // ==========================================
        // COMPLETE IMMEDIATELY
        // ==========================================

        public void Complete()
        {
            ApplyFrame(1);

            IsCompleted = true;
        }
    }
}