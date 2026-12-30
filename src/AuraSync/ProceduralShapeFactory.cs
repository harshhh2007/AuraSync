using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AuraSync
{
    public sealed class ProceduralShapeFactory
    {
        public FrameworkElement Create(
            SceneObjectPlan plan,
            double width,
            double height)
        {
            width = Math.Max(1, width);
            height = Math.Max(1, height);

            if (DynamicWidgetEngine.Supports(plan.Type))
            {
                return new DynamicWidgetEngine(plan, width, height);
            }

            var canvas = new Canvas
            {
                Width = 100,
                Height = 100,
                IsHitTestVisible = false
            };

            Color color = plan.Color;
            Color secondary = plan.SecondaryColor;

            switch (plan.Type)
            {
                case SceneObjectType.Heart:
                    DrawHeart(canvas, color, false);
                    break;

                case SceneObjectType.BrokenHeart:
                    DrawHeart(canvas, color, true);
                    break;

                case SceneObjectType.Star:
                    DrawStar(canvas, color);
                    break;

                case SceneObjectType.Moon:
                    DrawMoon(canvas, color);
                    break;

                case SceneObjectType.Sun:
                    DrawSun(canvas, color);
                    break;

                case SceneObjectType.Cloud:
                    DrawCloud(canvas, color);
                    break;

                case SceneObjectType.Rain:
                    AddLine(canvas, 50, 5, 50, 95,
                        color, 3);
                    break;

                case SceneObjectType.Flame:
                    DrawFlame(canvas, color, secondary);
                    break;

                case SceneObjectType.Wave:
                    DrawWave(canvas, color);
                    break;

                case SceneObjectType.MapRoute:
                    DrawMap(canvas, color);
                    break;

                case SceneObjectType.LocationPin:
                    DrawPin(canvas, color);
                    break;

                case SceneObjectType.MessageBubble:
                    DrawMessage(canvas, color);
                    break;

                case SceneObjectType.PhoneWidget:
                    DrawPhone(canvas, color);
                    break;

                case SceneObjectType.Clock:
                    DrawClock(canvas, color);
                    break;

                case SceneObjectType.MemoryCard:
                    DrawMemory(canvas, color);
                    break;

                case SceneObjectType.AudioWave:
                    DrawAudioWave(canvas, color);
                    break;

                case SceneObjectType.MusicNote:
                    DrawMusicNote(canvas, color);
                    break;

                case SceneObjectType.Flower:
                    DrawFlower(canvas, color, secondary);
                    break;

                case SceneObjectType.Wing:
                    DrawWing(canvas, color);
                    break;

                case SceneObjectType.Lightning:
                    AddPath(canvas,
                        "M 55,3 L 15,58 L 45,58 " +
                        "L 35,97 L 88,35 L 57,35 Z",
                        color);
                    break;

                case SceneObjectType.Particle:
                    AddEllipse(canvas, 5, 5,
                        90, 90, color);
                    break;

                case SceneObjectType.GlowRing:
                    AddEllipse(canvas, 5, 5,
                        90, 90, color, true, 2);
                    break;

                case SceneObjectType.ProgressBar:
                    DrawProgress(canvas, color);
                    break;

                default:
                    DrawAbstract(canvas, color);
                    break;
            }

            return new Viewbox
            {
                Width = width,
                Height = height,

                Stretch =
                    plan.Type == SceneObjectType.Rain
                        ? Stretch.Fill
                        : Stretch.Uniform,

                Child = canvas,

                IsHitTestVisible = false
            };
        }

        // ==========================================
        // BASIC DRAWING HELPERS
        // ==========================================

        private static SolidColorBrush Brush(Color color)
        {
            var brush = new SolidColorBrush(color);

            if (brush.CanFreeze)
                brush.Freeze();

            return brush;
        }

        private static void AddPath(
            Canvas canvas,
            string data,
            Color color,
            bool outline = false,
            double thickness = 2)
        {
            var path = new Path
            {
                Data = Geometry.Parse(data),

                Fill = outline
                    ? Brushes.Transparent
                    : Brush(color),

                Stroke = outline
                    ? Brush(color)
                    : null,

                StrokeThickness = thickness,

                StrokeLineJoin = PenLineJoin.Round,

                StrokeStartLineCap = PenLineCap.Round,

                StrokeEndLineCap = PenLineCap.Round
            };

            canvas.Children.Add(path);
        }

        private static void AddEllipse(
            Canvas canvas,
            double x,
            double y,
            double width,
            double height,
            Color color,
            bool outline = false,
            double thickness = 2)
        {
            var ellipse = new Ellipse
            {
                Width = width,
                Height = height,

                Fill = outline
                    ? Brushes.Transparent
                    : Brush(color),

                Stroke = outline
                    ? Brush(color)
                    : null,

                StrokeThickness = thickness
            };

            Canvas.SetLeft(ellipse, x);
            Canvas.SetTop(ellipse, y);

            canvas.Children.Add(ellipse);
        }

        private static void AddRectangle(
            Canvas canvas,
            double x,
            double y,
            double width,
            double height,
            double radius,
            Color color)
        {
            var rectangle = new Rectangle
            {
                Width = width,
                Height = height,

                RadiusX = radius,
                RadiusY = radius,

                Fill = Brush(color)
            };

            Canvas.SetLeft(rectangle, x);
            Canvas.SetTop(rectangle, y);

            canvas.Children.Add(rectangle);
        }

        private static void AddLine(
            Canvas canvas,
            double x1,
            double y1,
            double x2,
            double y2,
            Color color,
            double thickness = 2)
        {
            canvas.Children.Add(new Line
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2,

                Stroke = Brush(color),

                StrokeThickness = thickness,

                StrokeStartLineCap = PenLineCap.Round,

                StrokeEndLineCap = PenLineCap.Round
            });
        }

        // ==========================================
        // HEART GEOMETRY
        // ==========================================

        private static void DrawHeart(
            Canvas canvas,
            Color color,
            bool broken)
        {
            if (!broken)
            {
                AddPath(canvas,
                    "M 50,90 " +
                    "C 30,73 5,55 5,30 " +
                    "C 5,8 32,0 50,25 " +
                    "C 68,0 95,8 95,30 " +
                    "C 95,55 70,73 50,90 Z",
                    color);

                return;
            }

            AddPath(canvas,
                "M 45,88 " +
                "C 25,70 3,50 3,28 " +
                "C 3,5 30,0 47,23 " +
                "L 37,43 L 52,54 " +
                "L 39,70 Z",
                color);

            AddPath(canvas,
                "M 55,88 " +
                "C 75,70 97,50 97,28 " +
                "C 97,5 70,0 53,23 " +
                "L 43,42 L 59,54 " +
                "L 46,71 Z",
                color);
        }

        // ==========================================
        // CELESTIAL OBJECTS
        // ==========================================

        private static void DrawStar(
            Canvas canvas,
            Color color)
        {
            AddPath(canvas,
                "M 50,0 " +
                "Q 55,45 100,50 " +
                "Q 55,55 50,100 " +
                "Q 45,55 0,50 " +
                "Q 45,45 50,0 Z",
                color);
        }

        private static void DrawMoon(
            Canvas canvas,
            Color color)
        {
            AddPath(canvas,
                "M 72,5 " +
                "C 15,-5 -5,55 22,82 " +
                "C 50,110 85,92 96,65 " +
                "C 48,85 20,30 72,5 Z",
                color);
        }

        private static void DrawSun(
            Canvas canvas,
            Color color)
        {
            AddEllipse(canvas, 23, 23,
                54, 54, color);

            for (int i = 0; i < 12; i++)
            {
                double angle =
                    i * Math.PI * 2 / 12;

                AddLine(canvas,

                    50 + Math.Cos(angle) * 35,

                    50 + Math.Sin(angle) * 35,

                    50 + Math.Cos(angle) * 47,

                    50 + Math.Sin(angle) * 47,

                    color, 3);
            }
        }

        private static void DrawCloud(
            Canvas canvas,
            Color color)
        {
            AddPath(canvas,
                "M 15,75 " +
                "C -5,75 0,42 22,42 " +
                "C 20,12 65,10 72,40 " +
                "C 105,35 110,75 82,75 Z",
                color);
        }

        // ==========================================
        // NATURAL OBJECTS
        // ==========================================

        private static void DrawFlame(
            Canvas canvas,
            Color color,
            Color secondary)
        {
            AddPath(canvas,
                "M 50,2 " +
                "C 85,38 100,65 78,88 " +
                "C 60,108 15,100 10,70 " +
                "C 4,45 35,35 32,15 " +
                "C 45,22 47,36 50,42 Z",
                color);

            AddPath(canvas,
                "M 53,42 " +
                "C 76,68 70,95 50,95 " +
                "C 22,95 30,70 53,42 Z",
                secondary);
        }

        private static void DrawWave(
            Canvas canvas,
            Color color)
        {
            for (int i = 0; i < 3; i++)
            {
                var path = new Path
                {
                    Data = Geometry.Parse(
                        "M 0,25 Q 25,0 50,25 " +
                        "T 100,25"),

                    Stroke = Brush(color),

                    StrokeThickness = 4,

                    Opacity = 1 - i * 0.2
                };

                Canvas.SetTop(path, i * 22 + 10);

                canvas.Children.Add(path);
            }
        }

        private static void DrawFlower(
            Canvas canvas,
            Color color,
            Color secondary)
        {
            for (int i = 0; i < 7; i++)
            {
                double angle =
                    i * Math.PI * 2 / 7;

                AddEllipse(canvas,

                    35 + Math.Cos(angle) * 24,

                    35 + Math.Sin(angle) * 24,

                    30, 30, color);
            }

            AddEllipse(canvas,
                37, 37, 26, 26, secondary);
        }

        private static void DrawWing(
            Canvas canvas,
            Color color)
        {
            AddPath(canvas,
                "M 48,85 " +
                "C 15,85 0,50 2,5 " +
                "C 22,30 40,30 48,85 Z",
                color);

            AddPath(canvas,
                "M 52,85 " +
                "C 85,85 100,50 98,5 " +
                "C 78,30 60,30 52,85 Z",
                color);
        }

        // ==========================================
        // DYNAMIC UI OBJECTS
        // ==========================================

        private static void DrawMap(
            Canvas canvas,
            Color color)
        {
            AddRectangle(canvas, 0, 10,
                100, 80, 12,
                Color.FromRgb(24, 34, 48));

            Color road =
                Color.FromRgb(65, 78, 95);

            AddLine(canvas, 5, 25, 95, 70,
                road, 6);

            AddLine(canvas, 20, 15, 40, 85,
                road, 5);

            AddLine(canvas, 75, 15, 65, 85,
                road, 5);

            AddLine(canvas, 5, 65, 95, 35,
                road, 5);

            AddPath(canvas,
                "M 15,75 L 30,50 " +
                "L 55,60 L 78,30",
                color, true, 4);

            AddEllipse(canvas,
                72, 24, 12, 12, color);

            AddEllipse(canvas,
                76, 28, 4, 4, Colors.White);
        }

        private static void DrawPin(
            Canvas canvas,
            Color color)
        {
            AddPath(canvas,
                "M 50,98 " +
                "C 25,65 12,50 12,35 " +
                "C 12,-10 88,-10 88,35 " +
                "C 88,50 75,65 50,98 Z",
                color);

            AddEllipse(canvas,
                35, 20, 30, 30, Colors.White);
        }

        private static void DrawMessage(
            Canvas canvas,
            Color color)
        {
            AddPath(canvas,
                "M 15,15 H 85 " +
                "Q 98,15 98,30 V 65 " +
                "Q 98,80 85,80 " +
                "L 85,95 L 65,80 " +
                "H 15 Q 2,80 2,65 " +
                "V 30 Q 2,15 15,15 Z",
                color);

            for (int i = 0; i < 3; i++)
            {
                AddEllipse(canvas,
                    25 + i * 20,
                    42, 10, 10,
                    Colors.White);
            }
        }

        private static void DrawPhone(
            Canvas canvas,
            Color color)
        {
            AddRectangle(canvas,
                18, 0, 64, 100, 15,
                Color.FromRgb(25, 25, 30));

            AddEllipse(canvas,
                30, 12, 40, 40, color);

            AddEllipse(canvas,
                44, 20, 12, 12, Colors.White);

            AddPath(canvas,
                "M 37,43 Q 50,24 63,43 Z",
                Colors.White);

            AddEllipse(canvas,
                25, 72, 20, 20,
                Color.FromRgb(239, 68, 68));

            AddEllipse(canvas,
                55, 72, 20, 20,
                Color.FromRgb(34, 197, 94));

            AddPath(canvas,
                "M 30,81 Q 35,76 40,81",
                Colors.White, true, 3);

            AddPath(canvas,
                "M 60,81 Q 65,86 70,81",
                Colors.White, true, 3);
        }

        private static void DrawClock(
            Canvas canvas,
            Color color)
        {
            AddEllipse(canvas,
                5, 5, 90, 90, color, true, 4);

            for (int i = 0; i < 12; i++)
            {
                double angle =
                    i * Math.PI * 2 / 12;

                AddLine(canvas,

                    50 + Math.Cos(angle) * 35,

                    50 + Math.Sin(angle) * 35,

                    50 + Math.Cos(angle) * 40,

                    50 + Math.Sin(angle) * 40,

                    color, 2);
            }

            AddLine(canvas, 50, 50,
                50, 20, color, 4);

            AddLine(canvas, 50, 50,
                72, 60, color, 4);

            AddEllipse(canvas,
                46, 46, 8, 8, color);
        }

        private static void DrawMemory(
            Canvas canvas,
            Color color)
        {
            AddRectangle(canvas,
                8, 3, 84, 94, 5,
                Colors.White);

            AddRectangle(canvas,
                15, 10, 70, 65, 2,
                Color.FromRgb(32, 39, 55));

            AddEllipse(canvas,
                60, 18, 15, 15, color);

            AddPath(canvas,
                "M 15,75 L 40,38 " +
                "L 60,60 L 73,45 " +
                "L 85,75 Z",
                color);
        }

        private static void DrawProgress(
            Canvas canvas,
            Color color)
        {
            AddRectangle(canvas,
                5, 40, 90, 20, 10,
                Color.FromArgb(70, 255, 255, 255));

            AddRectangle(canvas,
                5, 40, 60, 20, 10, color);
        }

        // ==========================================
        // MUSIC OBJECTS
        // ==========================================

        private static void DrawAudioWave(
            Canvas canvas,
            Color color)
        {
            for (int i = 0; i < 13; i++)
            {
                double height =
                    15 +
                    Math.Abs(
                        Math.Sin(i * 1.8)) * 65;

                AddRectangle(canvas,

                    4 + i * 7.2,

                    50 - height / 2,

                    4.5,

                    height,

                    2,

                    color);
            }
        }

        private static void DrawMusicNote(
            Canvas canvas,
            Color color)
        {
            AddEllipse(canvas,
                10, 65, 30, 25, color);

            AddRectangle(canvas,
                35, 10, 7, 70, 2, color);

            AddPath(canvas,
                "M 40,10 Q 90,15 70,55 " +
                "Q 70,25 40,30 Z",
                color);
        }

        private static void DrawAbstract(
            Canvas canvas,
            Color color)
        {
            AddPath(canvas,
                "M 50,3 L 97,50 " +
                "L 50,97 L 3,50 Z",
                color, true, 3);

            AddEllipse(canvas,
                30, 30, 40, 40, color, true, 2);
        }
    }
}