using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace AuraSync
{
    public sealed class VectorMorphEngine
    {
        private readonly int sampleCount;

        private Point[] sourcePoints =
            Array.Empty<Point>();

        private Point[] targetPoints =
            Array.Empty<Point>();

        private Color sourceColor = Colors.White;

        private Color targetColor = Colors.White;

        public bool IsReady { get; private set; }

        public VectorMorphEngine(
            int sampleCount = 96)
        {
            this.sampleCount = Math.Clamp(
                sampleCount, 24, 256);
        }

        // ==========================================
        // PREPARE MORPH
        // ==========================================

        public bool Prepare(
            Geometry source,
            Geometry target,
            Color fromColor,
            Color toColor)
        {
            Reset();

            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(target);

            Point[] from = SampleGeometry(source);

            Point[] to = SampleGeometry(target);

            if (from.Length != sampleCount ||
                to.Length != sampleCount)
            {
                return false;
            }

            sourcePoints = from;

            targetPoints = AlignPoints(from, to);

            sourceColor = fromColor;

            targetColor = toColor;

            IsReady = true;

            return true;
        }

        // ==========================================
        // GEOMETRY SAMPLING
        // ==========================================

        private Point[] SampleGeometry(
            Geometry geometry)
        {
            PathGeometry flattened =
                geometry.GetFlattenedPathGeometry(
                    0.25,
                    ToleranceType.Absolute);

            List<Point>? bestContour = null;

            double bestLength = 0;

            foreach (PathFigure figure
                in flattened.Figures)
            {
                if (!figure.IsClosed)
                    continue;

                var points = new List<Point>
                {
                    figure.StartPoint
                };

                foreach (PathSegment segment
                    in figure.Segments)
                {
                    if (segment is LineSegment line)
                    {
                        points.Add(line.Point);
                    }
                    else if (
                        segment is PolyLineSegment poly)
                    {
                        foreach (Point point
                            in poly.Points)
                        {
                            points.Add(point);
                        }
                    }
                }

                if (points.Count < 3)
                    continue;

                double length = 0;

                for (int i = 0;
                    i < points.Count;
                    i++)
                {
                    Point a = points[i];

                    Point b = points[
                        (i + 1) % points.Count];

                    length += (b - a).Length;
                }

                if (length > bestLength)
                {
                    bestLength = length;

                    bestContour = points;
                }
            }

            if (bestContour == null ||
                bestLength <= 0.001)
            {
                return Array.Empty<Point>();
            }

            return Resample(bestContour);
        }

        // ==========================================
        // EVENLY SPACED OUTLINE POINTS
        // ==========================================

        private Point[] Resample(
            List<Point> contour)
        {
            int count = contour.Count;

            double[] lengths =
                new double[count + 1];

            for (int i = 0; i < count; i++)
            {
                Point a = contour[i];

                Point b =
                    contour[(i + 1) % count];

                lengths[i + 1] =
                    lengths[i] + (b - a).Length;
            }

            double totalLength = lengths[count];

            if (totalLength <= 0.001)
                return Array.Empty<Point>();

            var result = new Point[sampleCount];

            int segment = 0;

            for (int i = 0; i < sampleCount; i++)
            {
                double distance =
                    totalLength * i / sampleCount;

                while (
                    segment < count - 1 &&
                    lengths[segment + 1] <= distance)
                {
                    segment++;
                }

                double segmentLength =
                    lengths[segment + 1] -
                    lengths[segment];

                double progress =
                    segmentLength > 0.0001
                        ? (distance - lengths[segment])
                            / segmentLength
                        : 0;

                Point a = contour[segment];

                Point b = contour[
                    (segment + 1) % count];

                result[i] = Interpolate(
                    a, b, progress);
            }

            return result;
        }

        // ==========================================
        // ALIGN SOURCE AND TARGET
        // ==========================================

        private Point[] AlignPoints(
            Point[] source,
            Point[] target)
        {
            int count = source.Length;

            Point sourceCenter = GetCenter(source);

            Point targetCenter = GetCenter(target);

            double sourceRadius =
                GetRadius(source, sourceCenter);

            double targetRadius =
                GetRadius(target, targetCenter);

            double bestScore =
                double.PositiveInfinity;

            int bestShift = 0;

            bool bestReverse = false;

            for (int direction = 0;
                direction < 2;
                direction++)
            {
                bool reverse = direction == 1;

                for (int shift = 0;
                    shift < count;
                    shift++)
                {
                    double score = 0;

                    for (int i = 0; i < count; i++)
                    {
                        int index = GetIndex(
                            i, shift, count, reverse);

                        Vector a =
                            (source[i] - sourceCenter)
                            / sourceRadius;

                        Vector b =
                            (target[index] - targetCenter)
                            / targetRadius;

                        Vector difference = a - b;

                        score += difference.LengthSquared;

                        if (score >= bestScore)
                            break;
                    }

                    if (score < bestScore)
                    {
                        bestScore = score;

                        bestShift = shift;

                        bestReverse = reverse;
                    }
                }
            }

            var aligned = new Point[count];

            for (int i = 0; i < count; i++)
            {
                aligned[i] = target[
                    GetIndex(
                        i,
                        bestShift,
                        count,
                        bestReverse)];
            }

            return aligned;
        }

        private static int GetIndex(
            int index,
            int shift,
            int count,
            bool reverse)
        {
            return reverse

                ? (shift - index + count) % count

                : (shift + index) % count;
        }

        private static Point GetCenter(
            Point[] points)
        {
            double x = 0;

            double y = 0;

            foreach (Point point in points)
            {
                x += point.X;

                y += point.Y;
            }

            return new Point(
                x / points.Length,
                y / points.Length);
        }

        private static double GetRadius(
            Point[] points,
            Point center)
        {
            double sum = 0;

            foreach (Point point in points)
            {
                sum +=
                    (point - center).LengthSquared;
            }

            return Math.Max(
                0.001,
                Math.Sqrt(sum / points.Length));
        }

        // ==========================================
        // GENERATE INTERPOLATED GEOMETRY
        // ==========================================

        public Geometry GetGeometry(
            double progress,
            bool smooth = true)
        {
            if (!IsReady)
                return Geometry.Empty;

            progress = Math.Clamp(progress, 0, 1);

            if (smooth)
                progress = SmoothStep(progress);

            var geometry = new StreamGeometry
            {
                FillRule = FillRule.Nonzero
            };

            using (StreamGeometryContext context =
                geometry.Open())
            {
                Point first = Interpolate(

                    sourcePoints[0],

                    targetPoints[0],

                    progress);

                context.BeginFigure(
                    first,
                    true,
                    true);

                for (int i = 1;
                    i < sampleCount;
                    i++)
                {
                    Point point = Interpolate(

                        sourcePoints[i],

                        targetPoints[i],

                        progress);

                    context.LineTo(
                        point,
                        true,
                        false);
                }
            }

            if (geometry.CanFreeze)
                geometry.Freeze();

            return geometry;
        }

        // ==========================================
        // COLOR INTERPOLATION
        // ==========================================

        public Color GetColor(
            double progress,
            bool smooth = true)
        {
            progress = Math.Clamp(progress, 0, 1);

            if (smooth)
                progress = SmoothStep(progress);

            return Color.FromArgb(

                Blend(sourceColor.A,
                    targetColor.A, progress),

                Blend(sourceColor.R,
                    targetColor.R, progress),

                Blend(sourceColor.G,
                    targetColor.G, progress),

                Blend(sourceColor.B,
                    targetColor.B, progress));
        }

        private static byte Blend(
            byte a,
            byte b,
            double progress)
        {
            return (byte)Math.Clamp(

                Math.Round(a + (b - a) * progress),

                0,

                255);
        }

        // ==========================================
        // EASING
        // ==========================================

        public static double SmoothStep(
            double progress)
        {
            progress = Math.Clamp(progress, 0, 1);

            return progress * progress *
                (3 - 2 * progress);
        }

        private static Point Interpolate(
            Point a,
            Point b,
            double progress)
        {
            return new Point(

                a.X + (b.X - a.X) * progress,

                a.Y + (b.Y - a.Y) * progress);
        }

        // ==========================================
        // CLEANUP
        // ==========================================

        public void Reset()
        {
            IsReady = false;

            sourcePoints = Array.Empty<Point>();

            targetPoints = Array.Empty<Point>();
        }
    }
}