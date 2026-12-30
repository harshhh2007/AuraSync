using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace AuraSync
{
    public sealed class ProceduralSceneGenerator : IDisposable
    {
        private sealed class VisualNode
        {
            public FrameworkElement Element = null!;

            public ScaleTransform Scale = new(1, 1);
            public RotateTransform Rotation = new();
            public TranslateTransform Translation = new();

            public CharacterTypographyEngine? Characters;

            public PersistentObjectTransition? Persistence;

            public SceneMotion Motion;

            public double Delay;
            public double Duration;
            public double BaseOpacity = 1;
            public double BaseRotation;
            private double phase;
            public double Phase
            {
                get => phase;
                set { phase = value; PhaseSin = Math.Sin(value); PhaseCos = Math.Cos(value); }
            }
            public double PhaseSin;
            public double PhaseCos = 1;

            public bool ReactToBeat;
            public bool IsWord;
            public bool IsEmphasized;

            public Line? Connection;

            public double EndX;
            public double EndY;
        }

        // ==========================================
        // CORE SYSTEMS
        // ==========================================

        private readonly Canvas host;

        private readonly ProceduralShapeFactory
            shapeFactory = new();

        private readonly CharacterAnimationDirector
            characterDirector = new();

        private readonly PersistentSceneEngine
            persistentEngine = new();

        private readonly SceneMorphMatcher
            morphMatcher = new();

        private readonly LiveShapeMorphController
            morphController;

        private readonly List<VisualNode>
            nodes = new();

        private readonly Dictionary<
            SceneObjectPlan,
            FrameworkElement> objectElements = new();

        private FrameworkElement? morphTarget;

        private readonly List<WidgetTransformationHost> reusableWidgets = new();
        private Canvas? sceneLayer;
        private Canvas? outgoingLayer;

        private AnimationScenePlan? currentPlan;

        private LyricsStyleSettings settings = new();

        private readonly MusicDrivenMotionEngine liveMotion = new();
        private double beatEnvelope;
        private double previousPosition = -1;
        private double previousPlaybackPosition = -1;

        private double outgoingAge;
        private double smoothedEnergy;
        private double smoothedBass;
        private double morphStartPosition;

        private int characterCount;

        private const int MaxCharactersPerScene = 160;

        private bool disposed;
        private readonly bool softwareRendering = (RenderCapability.Tier >> 16) == 0;
        private int objectGlowCount;
        private double qualityGlow = 1;
        private const int ParticlePoolLimit = 64;
        private readonly List<(Color Color, FrameworkElement Element)> particlePool = new();
        private readonly Dictionary<FrameworkElement, Color> activeParticles = new();

        private FrameworkElement RentParticle(SceneObjectPlan obj, double width, double height)
        {
            FrameworkElement? element = null;
            for (int i = particlePool.Count - 1; i >= 0; i--)
            {
                if (particlePool[i].Color != obj.Color) continue;
                element = particlePool[i].Element;
                particlePool.RemoveAt(i);
                break;
            }
            element ??= shapeFactory.Create(obj, width, height);
            element.Width = width;
            element.Height = height;
            element.Visibility = Visibility.Visible;
            activeParticles.Add(element, obj.Color);
            return element;
        }

        // Only recycle particles after their layer is no longer visible.
        private void ReleaseLayer(Canvas layer)
        {
            host.Children.Remove(layer);
            for (int i = layer.Children.Count - 1; i >= 0; i--)
            {
                if (layer.Children[i] is not FrameworkElement element ||
                    !activeParticles.Remove(element, out Color color)) continue;
                layer.Children.RemoveAt(i);
                element.Effect = null;
                element.RenderTransform = Transform.Identity;
                element.Opacity = 0;
                element.Visibility = Visibility.Visible;
                if (particlePool.Count < ParticlePoolLimit)
                    particlePool.Add((color, element));
            }
            layer.Children.Clear();
        }

        // Bounded, immutable WPF resources shared across scenes.
        private readonly Dictionary<Color, SolidColorBrush> brushes = new();
        private readonly Dictionary<string, FontFamily> fonts = new();
        private readonly Dictionary<(Color, double, double), DropShadowEffect> glows = new();

        private SolidColorBrush GetBrush(Color color)
        {
            if (brushes.TryGetValue(color, out var brush)) return brush;
            brush = new SolidColorBrush(color);
            brush.Freeze();
            if (brushes.Count >= 128) brushes.Clear();
            brushes[color] = brush;
            return brush;
        }

        private FontFamily GetFont(string name)
        {
            if (fonts.TryGetValue(name, out var font)) return font;
            font = new FontFamily(name);
            if (fonts.Count >= 32) fonts.Clear();
            fonts[name] = font;
            return font;
        }

        private DropShadowEffect GetGlow(Color color, double radius, double opacity)
        {
            var key = (color, radius, opacity);
            if (glows.TryGetValue(key, out var effect)) return effect;
            effect = new DropShadowEffect { Color = color, BlurRadius = radius,
                ShadowDepth = 0, Opacity = opacity, RenderingBias = RenderingBias.Performance };
            effect.Freeze();
            if (glows.Count >= 128) glows.Clear();
            glows[key] = effect;
            return effect;
        }

        public int PersistentObjectCount =>
            nodes.Count(x => x.Persistence != null);

        // ==========================================
        // CONSTRUCTOR
        // ==========================================

        public ProceduralSceneGenerator(Canvas host)
        {
            this.host = host;

            morphController =
                new LiveShapeMorphController(host);

            host.SizeChanged += OnSizeChanged;
        }

        // ==========================================
        // SETTINGS
        // ==========================================

        public void UpdateSettings(
            LyricsStyleSettings newSettings)
        {
            if (disposed)
                return;

            StopMorph();

            persistentEngine.Clear();

            settings = newSettings;

            if (currentPlan != null)
                BuildScene(currentPlan, false);
        }

        // ==========================================
        // LIVE RENDERING
        // ==========================================

        public void Render(
            AnimationScenePlan plan,
            LyricTimingFrame timing,
            MusicMoodResult music)
        {
            if (disposed)
                return;

            if (host.ActualWidth <= 0 ||
                host.ActualHeight <= 0)
            {
                return;
            }

            double playbackPosition =
                timing.Position.TotalMilliseconds;

            double lineAge = Math.Max(
                0,
                (timing.Position -
                 timing.StartTime).TotalMilliseconds);

            bool playbackSeek =
                previousPlaybackPosition >= 0 &&
                (
                    playbackPosition <
                        previousPlaybackPosition ||

                    playbackPosition -
                        previousPlaybackPosition > 500
                );

            bool newScene =
                currentPlan == null ||
                currentPlan.SceneId != plan.SceneId;

            if (newScene)
            {
                StopMorph();

                persistentEngine.Clear();

                bool allowTransition =
                    !playbackSeek &&
                    currentPlan != null &&
                    plan.LineIndex ==
                        currentPlan.LineIndex + 1;

                bool allowContinuity =
                    allowTransition &&
                    settings.EnableAnimations &&
                    settings.EnableDecorations &&
                    lineAge < 150;

                // Prepare reusable objects before
                // replacing the previous scene.

                if (allowContinuity)
                {
                    persistentEngine.Prepare(
                        currentPlan,
                        plan,
                        objectElements);
                }

                SceneMorphMatch? match = null;

                FrameworkElement? sourceElement = null;

                Rect sourceBounds = Rect.Empty;

                // Give persistence priority over
                // morphing for this transition.

                if (allowContinuity &&
                    persistentEngine.MatchCount == 0)
                {
                    match = morphMatcher.FindMatch(
                        currentPlan,
                        plan);

                    if (match != null &&
                        objectElements.TryGetValue(
                            match.Source,
                            out var source))
                    {
                        if (source.Opacity > 0.1 &&
                            source.Visibility ==
                                Visibility.Visible)
                        {
                            sourceElement = source;

                            sourceBounds =
                                GetObjectBounds(
                                    source, true);
                        }
                    }
                }

                BuildScene(
                    plan,
                    allowTransition);

                // Begin geometry morphing when
                // persistence was not selected.

                if (match != null &&
                    sourceElement != null &&
                    !sourceBounds.IsEmpty &&
                    !DynamicWidgetEngine.Supports(match.Source.Type) &&
                    !DynamicWidgetEngine.Supports(match.Target.Type) &&
                    objectElements.TryGetValue(
                        match.Target,
                        out var target))
                {
                    Rect targetBounds =
                        GetObjectBounds(
                            target, false);

                    double speed = Math.Clamp(
                        music.AnimationSpeed *
                        settings.AnimationSpeed,
                        0.1, 5);

                    double targetReadyTime =
                        match.Target.DelayMilliseconds +
                        Math.Max(
                            60,
                            match.Target.DurationMilliseconds
                                / speed);

                    double duration = Math.Max(
                        plan.TransitionMilliseconds,
                        targetReadyTime - lineAge);

                    double remainingLineTime =
                        Math.Max(
                            0,
                            plan.DurationMilliseconds -
                            lineAge);

                    if (duration >= 100 &&
                        duration <= 1200 &&
                        duration <= remainingLineTime &&
                        !targetBounds.IsEmpty)
                    {
                        bool started =
                            morphController.Begin(
                                match.Source,
                                match.Target,
                                sourceBounds,
                                targetBounds,
                                duration,
                                0,
                                settings.Opacity);

                        if (started)
                        {
                            sourceElement.Visibility =
                                Visibility.Hidden;

                            target.Visibility =
                                Visibility.Hidden;

                            morphTarget = target;

                            morphStartPosition =
                                playbackPosition;
                        }
                    }
                }

                persistentEngine.Clear();
            }

            UpdateFrame(timing, music);
        }

        // ==========================================
        // MORPH BOUNDS
        // ==========================================

        private Rect GetObjectBounds(
            FrameworkElement element,
            bool includeTransform)
        {
            double x = Canvas.GetLeft(element);
            double y = Canvas.GetTop(element);

            double width = element.Width;
            double height = element.Height;

            if (!double.IsFinite(x) ||
                !double.IsFinite(y) ||
                !double.IsFinite(width) ||
                !double.IsFinite(height) ||
                width <= 0 ||
                height <= 0)
            {
                return Rect.Empty;
            }

            double size = Math.Min(width, height);

            Rect bounds = new Rect(
                x + (width - size) / 2,
                y + (height - size) / 2,
                size,
                size);

            if (includeTransform &&
                element.IsArrangeValid &&
                element.RenderSize.Width > 0 &&
                element.RenderSize.Height > 0)
            {
                try
                {
                    GeneralTransform transform =
                        element.TransformToAncestor(host);

                    Rect localBounds = new Rect(
                        (width - size) / 2,
                        (height - size) / 2,
                        size,
                        size);

                    Rect transformed =
                        transform.TransformBounds(
                            localBounds);

                    if (!transformed.IsEmpty &&
                        transformed.Width > 0 &&
                        transformed.Height > 0 &&
                        double.IsFinite(transformed.X) &&
                        double.IsFinite(transformed.Y) &&
                        double.IsFinite(transformed.Width) &&
                        double.IsFinite(transformed.Height))
                    {
                        return transformed;
                    }
                }
                catch (InvalidOperationException)
                {
                    // Use planned bounds.
                }
            }

            return bounds;
        }

        // ==========================================
        // MORPH CONTROL
        // ==========================================

        private void UpdateMorph(
            double playbackPosition)
        {
            if (!morphController.IsActive)
                return;

            if (!settings.EnableAnimations ||
                !settings.EnableDecorations)
            {
                StopMorph();
                return;
            }

            double elapsed =
                playbackPosition -
                morphStartPosition;

            if (elapsed < 0)
            {
                StopMorph();
                return;
            }

            bool active =
                morphController.Update(
                    elapsed,
                    beatEnvelope);

            if (!active)
                StopMorph();
        }

        private void StopMorph()
        {
            morphController.Clear();

            if (morphTarget != null)
            {
                morphTarget.Visibility =
                    Visibility.Visible;
            }

            morphTarget = null;
            morphStartPosition = 0;
        }

        // ==========================================
        // SCENE CREATION
        // ==========================================

        private void BuildScene(
            AnimationScenePlan plan,
            bool transition)
        {
            double width = host.ActualWidth;
            double height = host.ActualHeight;

            if (width <= 0 || height <= 0)
                return;

            StopMorph();
            RemoveOutgoingLayer();

            if (!transition)
                persistentEngine.Clear();

            if (sceneLayer != null)
            {
                if (transition &&
                    settings.EnableAnimations)
                {
                    outgoingLayer = sceneLayer;
                    outgoingAge = 0;
                }
                else
                {
                    ReleaseLayer(sceneLayer);
                }
            }

            reusableWidgets.Clear();
            if (transition && settings.EnableAnimations && settings.EnableDecorations)
            {
                foreach (var old in nodes)
                    if (old.Element is WidgetTransformationHost widget && widget.Opacity > 0.15)
                        reusableWidgets.Add(widget);
            }
            nodes.Clear();
            objectElements.Clear();

            characterCount = 0;

            currentPlan = plan;

            previousPosition = -1;

            sceneLayer = new Canvas
            {
                Width = width,
                Height = height,

                IsHitTestVisible = false,
                ClipToBounds = true,

                Opacity = Math.Clamp(
                    settings.Opacity, 0, 1)
            };

            host.Children.Add(sceneLayer);

            double areaWidth =
                Math.Min(width * 0.88, 1100);

            double areaHeight =
                Math.Min(height * 0.72, 650);

            double originX = Math.Clamp(
                width * settings.PositionX -
                areaWidth / 2,
                0,
                Math.Max(0, width - areaWidth));

            double originY = Math.Clamp(
                height * settings.PositionY -
                areaHeight / 2,
                0,
                Math.Max(0, height - areaHeight));

            objectGlowCount = 0;
            qualityGlow = AdaptiveQualityEngine.GlowMultiplier;
            var random = new Random(plan.Seed);

            var wordPositions =
                new Dictionary<int, Point>();

            foreach (SceneWordPlan word in plan.Words)
            {
                CreateWord(
                    word,
                    plan,
                    originX,
                    originY,
                    areaWidth,
                    areaHeight,
                    random,
                    wordPositions);
            }

            if (settings.EnableDecorations)
            {
                int particleCount = 0;
                int particleLimit = (int)Math.Ceiling(plan.Objects.Take(120).Count(o => o.Type == SceneObjectType.Particle) * AdaptiveQualityEngine.ParticleMultiplier);
                if (softwareRendering) particleLimit = Math.Min(20, particleLimit);
                foreach (SceneObjectPlan obj
                    in plan.Objects.Take(120))
                {
                    if (obj.Type == SceneObjectType.Particle && particleCount++ >= particleLimit)
                        continue;
                    CreateObject(
                        obj,
                        plan,
                        originX,
                        originY,
                        areaWidth,
                        areaHeight,
                        random,
                        wordPositions);
                }
            }
            reusableWidgets.Clear();
        }

        // ==========================================
        // CHARACTER TYPOGRAPHY
        // ==========================================

        private void CreateWord(
            SceneWordPlan word,
            AnimationScenePlan plan,
            double originX,
            double originY,
            double areaWidth,
            double areaHeight,
            Random random,
            Dictionary<int, Point> positions)
        {
            double fontSize = Math.Clamp(
                settings.FontSize * word.Scale,
                10,
                180);

            var text = new TextBlock
            {
                Text = word.Text,

                FontFamily =
                    GetFont(word.FontFamily),

                FontSize = fontSize,

                Foreground = GetBrush(
                    word.IsEmphasized
                        ? word.Color
                        : settings.TextColor),

                FontWeight =
                    word.IsEmphasized
                        ? FontWeights.Bold
                        : FontWeights.Normal,

                TextAlignment =
                    TextAlignment.Center,

                IsHitTestVisible = false
            };

            if (word.Treatment ==
                TypographyTreatment.Handwritten)
            {
                text.FontStyle = FontStyles.Italic;
            }

            if (word.Treatment ==
                TypographyTreatment.Cinematic)
            {
                text.FontWeight = FontWeights.Light;
            }

            Size infiniteSize = new Size(
                double.PositiveInfinity,
                double.PositiveInfinity);

            text.Measure(infiniteSize);

            double maxWordWidth =
                areaWidth * 0.55;

            if (text.DesiredSize.Width > maxWordWidth)
            {
                text.FontSize *=
                    maxWordWidth /
                    text.DesiredSize.Width;

                text.Measure(infiniteSize);
            }

            FrameworkElement element = text;

            CharacterTypographyEngine? characters = null;

            bool allowCharacters =
                settings.EnableAnimations &&
                word.Treatment !=
                    TypographyTreatment.Handwritten &&
                CharacterTypographyEngine.CanAnimate(
                    word.Text) &&
                characterCount + word.Text.Length
                    <= MaxCharactersPerScene;

            if (allowCharacters)
            {
                CharacterAnimationPlan characterPlan =
                    characterDirector.Generate(
                        word,
                        plan);

                int characterSeed = unchecked(
                    plan.Seed ^
                    (word.Index * 397));

                characters =
                    new CharacterTypographyEngine(
                        text,
                        characterPlan,
                        characterSeed);

                if (characters.Visual.Width >
                    maxWordWidth)
                {
                    text.FontSize *=
                        maxWordWidth /
                        characters.Visual.Width;

                    text.Measure(infiniteSize);

                    characters =
                        new CharacterTypographyEngine(
                            text,
                            characterPlan,
                            characterSeed);
                }

                element = characters.Visual;

                characterCount += word.Text.Length;
            }

            element.Measure(infiniteSize);

            double wordWidth =
                element.DesiredSize.Width;

            double wordHeight =
                element.DesiredSize.Height;

            double x =
                originX + word.X * areaWidth;

            double y =
                originY + word.Y * areaHeight;

            Rect bounds = new Rect(
                x - wordWidth / 2,
                y - wordHeight / 2,
                wordWidth,
                wordHeight);

            for (int attempt = 0;
                attempt < 12;
                attempt++)
            {
                bool collision = false;

                foreach (VisualNode existing in nodes)
                {
                    if (!existing.IsWord)
                        continue;

                    FrameworkElement existingElement =
                        existing.Element;

                    Rect other = new Rect(
                        Canvas.GetLeft(existingElement),
                        Canvas.GetTop(existingElement),
                        existingElement.DesiredSize.Width,
                        existingElement.DesiredSize.Height);

                    other.Inflate(6, 4);

                    if (bounds.IntersectsWith(other))
                    {
                        collision = true;
                        break;
                    }
                }

                if (!collision)
                    break;

                bounds.Y += wordHeight * 0.55;
            }

            bounds.X = Math.Clamp(
                bounds.X,
                0,
                Math.Max(
                    0,
                    host.ActualWidth - bounds.Width));

            bounds.Y = Math.Clamp(
                bounds.Y,
                0,
                Math.Max(
                    0,
                    host.ActualHeight - bounds.Height));

            Canvas.SetLeft(element, bounds.X);
            Canvas.SetTop(element, bounds.Y);

            positions[word.Index] = new Point(
                bounds.X + bounds.Width / 2,
                bounds.Y + bounds.Height / 2);

            if (settings.EnableGlow && (!softwareRendering || word.IsEmphasized))
            {
                element.Effect = GetGlow(word.IsEmphasized ? plan.PrimaryColor : Colors.Black,
                    Math.Clamp(settings.GlowIntensity * plan.GlowIntensity * qualityGlow, 3, softwareRendering ? 16 : 35), 0.7);
            }

            Panel.SetZIndex(element, 20);

            var node = CreateNode(element);

            node.Characters = characters;
            node.IsWord = true;

            node.IsEmphasized =
                word.IsEmphasized;

            node.Motion =
                word.EntranceMotion;

            node.Delay =
                word.RevealDelayMilliseconds;

            node.Duration = Math.Max(
                60,
                word.RevealDurationMilliseconds);

            node.BaseRotation =
                word.Rotation *
                settings.RotationIntensity;

            node.ReactToBeat =
                word.IsEmphasized;

            node.Phase =
                random.NextDouble() * Math.PI * 2;

            element.Opacity = 0;

            sceneLayer!.Children.Add(element);

            nodes.Add(node);
        }

        // ==========================================
        // VECTOR OBJECT CREATION
        // ==========================================

        private void CreateObject(
            SceneObjectPlan obj,
            AnimationScenePlan plan,
            double originX,
            double originY,
            double areaWidth,
            double areaHeight,
            Random random,
            Dictionary<int, Point> positions)
        {
            if (obj.Type ==
                SceneObjectType.ConnectionLine)
            {
                CreateConnection(
                    obj,
                    plan,
                    originX,
                    originY,
                    areaWidth,
                    areaHeight,
                    positions);

                return;
            }

            double width = Math.Max(
                2, obj.Width * areaWidth);

            double height = Math.Max(
                2, obj.Height * areaHeight);

            bool isDynamicWidget =
                DynamicWidgetEngine.Supports(obj.Type);

            if (isDynamicWidget)
            {
                width = Math.Min(areaWidth * 0.65,
                    Math.Max(width, settings.FontSize * 7));
                double ratio = obj.Type switch
                {
                    SceneObjectType.MapRoute => 0.58,
                    SceneObjectType.ProgressBar => 0.42,
                    SceneObjectType.MessageBubble => 0.48,
                    _ => 0.5
                };
                height = width * ratio;
                if (height > areaHeight * 0.65)
                {
                    height = areaHeight * 0.65;
                    width = height / ratio;
                }
            }

            double x =
                originX + obj.X * areaWidth;

            double y =
                originY + obj.Y * areaHeight;

            Rect targetBounds = new Rect(
                x - width / 2,
                y - height / 2,
                width,
                height);

            if (isDynamicWidget)
            {
                targetBounds.X = Math.Clamp(targetBounds.X, 0, Math.Max(0, host.ActualWidth - width));
                targetBounds.Y = Math.Clamp(targetBounds.Y, 0, Math.Max(0, host.ActualHeight - height));
                var widget = reusableWidgets.FirstOrDefault(w => w.WidgetType == obj.Type)
                    ?? reusableWidgets.FirstOrDefault();
                if (widget != null)
                {
                    reusableWidgets.Remove(widget);
                    if (widget.Parent is Panel parent) parent.Children.Remove(widget);
                    widget.TransformTo(obj, targetBounds,
                        Math.Max(1, Math.Min(plan.DurationMilliseconds,
                            Math.Clamp(plan.TransitionMilliseconds / Math.Clamp(plan.AnimationSpeed * settings.AnimationSpeed, 0.1, 5), 100, 900))));
                }
                else widget = new WidgetTransformationHost(obj, targetBounds);
                Panel.SetZIndex(widget, 5);
                ApplyObjectGlow(widget, obj);
                sceneLayer!.Children.Add(widget);
                objectElements[obj] = widget;
                nodes.Add(CreateNode(widget));
                random.NextDouble();
                return;
            }

            // Consume a random phase for every
            // object, including reused objects.

            double phase =
                random.NextDouble() * Math.PI * 2;

            // ======================================
            // PERSISTENT OBJECT REUSE
            // ======================================

            if (persistentEngine.TryTake(
                    obj, out var match) &&
                match != null)
            {
                CreatePersistentObject(
                    obj,
                    plan,
                    match,
                    targetBounds,
                    phase);

                return;
            }

            // ======================================
            // NEW OBJECT
            // ======================================

            FrameworkElement element = obj.Type == SceneObjectType.Particle
                ? RentParticle(obj, width, height)
                : shapeFactory.Create(obj, width, height);

            objectElements[obj] = element;

            Canvas.SetLeft(
                element, targetBounds.X);

            Canvas.SetTop(
                element, targetBounds.Y);

            Panel.SetZIndex(
                element,
                obj.Type == SceneObjectType.Particle
                    ? 0
                    : 5);

            ApplyObjectGlow(element, obj);

            var node = CreateNode(element);

            node.Motion = isDynamicWidget ? SceneMotion.Fade : obj.Motion;

            node.Delay = obj.DelayMilliseconds;

            node.Duration = Math.Max(
                80, obj.DurationMilliseconds);

            node.BaseOpacity = Math.Clamp(
                obj.Opacity, 0, 1);

            node.BaseRotation = isDynamicWidget ? 0 :
                obj.Rotation * settings.RotationIntensity;

            node.ReactToBeat =
                obj.ReactToBeat;

            node.Phase = phase;

            element.Opacity = 0;

            sceneLayer!.Children.Add(element);

            nodes.Add(node);
        }

        // ==========================================
        // PERSISTENT OBJECT CREATION
        // ==========================================

        private void CreatePersistentObject(
            SceneObjectPlan obj,
            AnimationScenePlan plan,
            PersistentSceneEngine.PersistentMatch match,
            Rect targetBounds,
            double phase)
        {
            FrameworkElement element =
                match.Element;

            double previousScaleX = 1;
            double previousScaleY = 1;
            double previousRotation = 0;
            double previousX = 0;
            double previousY = 0;

            // Preserve the previous object's
            // current animated transform.

            if (element.RenderTransform
                is TransformGroup oldTransforms)
            {
                foreach (Transform transform
                    in oldTransforms.Children)
                {
                    if (transform is ScaleTransform scale)
                    {
                        previousScaleX = scale.ScaleX;
                        previousScaleY = scale.ScaleY;
                    }
                    else if (
                        transform is RotateTransform rotation)
                    {
                        previousRotation = rotation.Angle;
                    }
                    else if (
                        transform is TranslateTransform translation)
                    {
                        previousX = translation.X;
                        previousY = translation.Y;
                    }
                }
            }

            Rect sourceBounds =
                match.SourceBounds;

            double scaledWidth = Math.Max(
                1,
                sourceBounds.Width *
                Math.Abs(previousScaleX));

            double scaledHeight = Math.Max(
                1,
                sourceBounds.Height *
                Math.Abs(previousScaleY));

            // Approximate the current displayed
            // position and size before reparenting.

            sourceBounds = new Rect(
                sourceBounds.X +
                (sourceBounds.Width - scaledWidth) / 2 +
                previousX,

                sourceBounds.Y +
                (sourceBounds.Height - scaledHeight) / 2 +
                previousY,

                scaledWidth,
                scaledHeight);

            element = PersistentSceneEngine.Reparent(
                match,
                sceneLayer!);

            objectElements[obj] = element;

            Panel.SetZIndex(element, 5);

            ApplyObjectGlow(element, obj);

            var node = CreateNode(element);

            node.Motion = obj.Motion;

            // A persistent object has already
            // appeared, so don't reveal it again.

            node.Delay = 0;

            node.Duration = Math.Max(
                80,
                obj.DurationMilliseconds);

            node.BaseOpacity = Math.Clamp(
                obj.Opacity, 0, 1);

            node.BaseRotation =
                obj.Rotation *
                settings.RotationIntensity;

            node.ReactToBeat =
                obj.ReactToBeat;

            node.Phase = phase;

            { double value = previousRotation; if (node.Rotation.Angle != value) node.Rotation.Angle = value; }

            double duration = Math.Clamp(
                plan.TransitionMilliseconds,
                80,
                Math.Max(
                    80,
                    Math.Min(
                        900,
                        plan.DurationMilliseconds)));

            node.Persistence =
                new PersistentObjectTransition(
                    element,
                    sourceBounds,
                    targetBounds,
                    match.SourceOpacity,
                    node.BaseOpacity,
                    duration);

            // Persistent objects are already
            // attached to the new scene layer.

            nodes.Add(node);
        }

        // ==========================================
        // OBJECT GLOW
        // ==========================================

        private void ApplyObjectGlow(
            FrameworkElement element,
            SceneObjectPlan obj)
        {
            if (settings.EnableGlow &&
                obj.Glow > 0.25 &&
                obj.Type != SceneObjectType.Particle &&
                (!softwareRendering || objectGlowCount < 4))
            {
                objectGlowCount++;
                element.Effect = GetGlow(obj.Color,
                    Math.Clamp(obj.Glow * settings.GlowIntensity * qualityGlow, 0, softwareRendering ? 12 : 25), 0.6);
            }
            else
            {
                element.Effect = null;
            }
        }

        // ==========================================
        // CONSTELLATION CONNECTIONS
        // ==========================================

        private void CreateConnection(
            SceneObjectPlan obj,
            AnimationScenePlan plan,
            double originX,
            double originY,
            double areaWidth,
            double areaHeight,
            Dictionary<int, Point> positions)
        {
            Point start = new Point(
                originX + obj.X * areaWidth,
                originY + obj.Y * areaHeight);

            Point end = new Point(
                start.X + obj.Width * areaWidth,
                start.Y + obj.Height * areaHeight);

            int index = plan.Words.FindIndex(
                x => x.Index == obj.LinkedWordIndex);

            if (index > 0)
            {
                int previousIndex =
                    plan.Words[index - 1].Index;

                if (positions.TryGetValue(
                    previousIndex, out Point p1))
                {
                    start = p1;
                }

                if (positions.TryGetValue(
                    obj.LinkedWordIndex, out Point p2))
                {
                    end = p2;
                }
            }

            var line = new Line
            {
                X1 = start.X,
                Y1 = start.Y,

                X2 = start.X,
                Y2 = start.Y,

                Stroke = GetBrush(
                    obj.Color),

                StrokeThickness = 1.5,

                StrokeStartLineCap =
                    PenLineCap.Round,

                StrokeEndLineCap =
                    PenLineCap.Round,

                Opacity = 0,

                IsHitTestVisible = false
            };

            Panel.SetZIndex(line, 1);

            var node = CreateNode(line);

            node.Connection = line;

            node.EndX = end.X;
            node.EndY = end.Y;

            node.Motion = SceneMotion.Draw;

            node.Delay = obj.DelayMilliseconds;

            node.Duration = Math.Max(
                80, obj.DurationMilliseconds);

            node.BaseOpacity = obj.Opacity;

            sceneLayer!.Children.Add(line);

            nodes.Add(node);
        }

        // ==========================================
        // TRANSFORM MANAGEMENT
        // ==========================================

        private static VisualNode CreateNode(
            FrameworkElement element)
        {
            var node = new VisualNode
            {
                Element = element
            };

            var transforms = new TransformGroup();

            transforms.Children.Add(node.Scale);
            transforms.Children.Add(node.Rotation);
            transforms.Children.Add(node.Translation);

            element.RenderTransform = transforms;

            element.RenderTransformOrigin =
                new Point(0.5, 0.5);

            return node;
        }

        // ==========================================
        // LIVE FRAME UPDATE
        // ==========================================

        public void UpdateFrame(
            LyricTimingFrame timing,
            MusicMoodResult music)
        {
            if (disposed ||
                currentPlan == null ||
                sceneLayer == null)
            {
                return;
            }

            double playbackPosition =
                timing.Position.TotalMilliseconds;

            double position = Math.Max(
                0,
                (timing.Position -
                 timing.StartTime).TotalMilliseconds);

            double rawDelta =
                previousPosition < 0
                    ? 0
                    : position - previousPosition;

            double playbackDelta =
                previousPlaybackPosition < 0
                    ? 0
                    : playbackPosition -
                        previousPlaybackPosition;

            bool seek =
                rawDelta < 0 ||
                rawDelta > 500 ||
                playbackDelta < 0 ||
                playbackDelta > 500;

            double delta = Math.Clamp(playbackDelta, 0, 500);

            previousPosition = position;

            previousPlaybackPosition =
                playbackPosition;

            if (seek)
            {
                beatEnvelope = 0;

                RemoveOutgoingLayer();

                StopMorph();

                // Rebuild after seeking so that
                // retained objects don't contain
                // state from the previous playback.

                persistentEngine.Clear();

                BuildScene(currentPlan, false);

                previousPosition = position;

                previousPlaybackPosition =
                    playbackPosition;

                smoothedEnergy = music.Energy;
                smoothedBass = music.Bass;

                delta = 0;
            }

            if (seek) liveMotion.Reset();
            liveMotion.Update(playbackPosition, music);
            beatEnvelope = liveMotion.Pulse;
            smoothedEnergy = liveMotion.Energy;
            smoothedBass = liveMotion.Bass;

            UpdateOutgoingLayer(delta);

            foreach (VisualNode node in nodes)
            {
                if (node.Element is WidgetTransformationHost widgetHost)
                {
                    widgetHost.Update(timing, music, settings);
                    continue;
                }
                AnimateNode(node, position, music, delta);
                if (node.Element is DynamicWidgetEngine widget)
                    widget.Update(timing, music, settings);
            }

            UpdateMorph(playbackPosition);
        }

        // ==========================================
        // PERSISTENT OBJECT ANIMATION
        // ==========================================

        private void AnimatePersistentObject(
            VisualNode node,
            double position,
            MusicMoodResult music,
            double delta)
        {
            if (node.Persistence == null)
                return;

            bool active =
                node.Persistence.Update(position);

            if (!settings.EnableAnimations)
            {
                node.Persistence.Complete();

                active = false;
            }

            double transitionDuration = Math.Clamp(
                currentPlan!.TransitionMilliseconds,
                80,
                Math.Max(
                    80,
                    Math.Min(
                        900,
                        currentPlan.DurationMilliseconds)));

            double progress = Math.Clamp(
                position / transitionDuration,
                0,
                1);

            double intensity = Math.Clamp(
                music.AnimationIntensity *
                settings.AnimationIntensity * liveMotion.IntensityFactor,
                0,
                3);

            double scale = 1;

            if (settings.EnableAnimations &&
                node.ReactToBeat &&
                currentPlan.ReactToBeats)
            {
                scale +=
                    beatEnvelope *
                    0.12 *
                    intensity *
                    progress;
            }

            { double value = scale; if (node.Scale.ScaleX != value) node.Scale.ScaleX = value; }
            { double value = scale; if (node.Scale.ScaleY != value) node.Scale.ScaleY = value; }

            // Smoothly approach the target rotation.

            node.Rotation.Angle +=
                (node.BaseRotation -
                 node.Rotation.Angle) *
                (active ? AnimationMotionMath.Response(delta, 100) : 1);

            { double value = 0; if (node.Translation.X != value) node.Translation.X = value; }
            { double value = 0; if (node.Translation.Y != value) node.Translation.Y = value; }

            if (!active)
            {
                node.Persistence = null;

                { double value = node.BaseOpacity; if (node.Element.Opacity != value) node.Element.Opacity = value; }

                // Prevent a second entrance
                // animation after persistence.

                node.Delay = -5000;
            }
        }

        // ==========================================
        // CHARACTER ANIMATION
        // ==========================================

        private void AnimateCharacters(
            VisualNode node,
            double age,
            MusicMoodResult music)
        {
            if (node.Characters == null)
                return;

            if (age < 0)
            {
                { double value = 0; if (node.Element.Opacity != value) node.Element.Opacity = value; }
                return;
            }

            double speed = Math.Clamp(
                currentPlan!.AnimationSpeed *
                settings.AnimationSpeed,
                0.1, 5);

            double duration = Math.Max(
                1,
                Math.Min(
                    node.Duration,
                    node.Duration / speed));

            { double value = node.BaseOpacity; if (node.Element.Opacity != value) node.Element.Opacity = value; }

            node.Characters.Update(
                age,
                duration,
                music,
                settings,
                beatEnvelope);

            { double value = node.BaseRotation; if (node.Rotation.Angle != value) node.Rotation.Angle = value; }

            { double value = 0; if (node.Translation.X != value) node.Translation.X = value; }
            { double value = 0; if (node.Translation.Y != value) node.Translation.Y = value; }

            double scale = 1;

            if (settings.EnableAnimations &&
                node.IsEmphasized)
            {
                scale += smoothedEnergy * 0.035;
            }

            { double value = scale; if (node.Scale.ScaleX != value) node.Scale.ScaleX = value; }
            { double value = scale; if (node.Scale.ScaleY != value) node.Scale.ScaleY = value; }
        }

        // ==========================================
        // PROCEDURAL MOTION
        // ==========================================

        private void AnimateNode(
            VisualNode node,
            double position,
            MusicMoodResult music,
            double delta)
        {
            // Persistence controls the visual
            // until its transition completes.

            if (node.Persistence != null)
            {
                AnimatePersistentObject(
                    node,
                    position,
                    music,
                    delta);

                return;
            }

            double age = position - node.Delay;

            if (age < 0)
            {
                { double value = 0; if (node.Element.Opacity != value) node.Element.Opacity = value; }
                return;
            }

            if (node.Characters != null)
            {
                AnimateCharacters(
                    node,
                    age,
                    music);

                return;
            }

            bool animations =
                settings.EnableAnimations;

            double speed = Math.Clamp(
                currentPlan!.AnimationSpeed *
                settings.AnimationSpeed,
                0.1, 5);

            double duration = Math.Max(
                60,
                node.Duration / speed);

            double progress = animations
                ? Math.Clamp(age / duration, 0, 1)
                : 1;

            double eased = EaseOut(progress);

            double remaining = 1 - eased;

            double time = age / 1000.0;

            double intensity = Math.Clamp(
                music.AnimationIntensity *
                settings.AnimationIntensity * liveMotion.IntensityFactor,
                0, 3);

            double distance = Math.Clamp(
                music.MovementDistance *
                intensity,
                0, 160);

            double x = 0;
            double y = 0;
            double scale = 1;

            double rotation = node.BaseRotation;

            double opacity =
                node.BaseOpacity * eased;

            // ======================================
            // CONNECTION DRAWING
            // ======================================

            if (node.Connection != null)
            {
                Line line = node.Connection;

                { double value = line.X1 +
                    (node.EndX - line.X1) * eased; if (line.X2 != value) line.X2 = value; }

                { double value = line.Y1 +
                    (node.EndY - line.Y1) * eased; if (line.Y2 != value) line.Y2 = value; }

                { double value = Math.Clamp(
                    opacity, 0, 1); if (line.Opacity != value) line.Opacity = value; }

                return;
            }

            // ======================================
            // MOTION TYPES
            // ======================================

            if (animations)
            {
                switch (node.Motion)
                {
                    case SceneMotion.Spring:

                        scale =
                            0.65 +
                            Spring(progress) * 0.35;

                        y = distance * remaining;

                        break;

                    case SceneMotion.Float:

                        y =
                            Math.Sin(
                                liveMotion.Phase +
                                node.Phase)
                            * 7 * intensity;

                        y +=
                            distance * 0.4 *
                            remaining;

                        break;

                    case SceneMotion.Flow:

                        x =
                            Math.Sin(
                                liveMotion.Phase +
                                node.Phase)
                            * 8 * intensity;

                        x -=
                            distance * remaining;

                        break;

                    case SceneMotion.Fall:

                        y = -distance * remaining;

                        if (!node.IsWord)
                        {
                            y +=
                                ((time * 75 * speed)
                                    % 100) - 50;
                        }

                        break;

                    case SceneMotion.Rise:

                        y = distance * remaining;

                        if (!node.IsWord)
                        {
                            y -=
                                Math.Sin(time * speed)
                                * 15 * intensity;
                        }

                        break;

                    case SceneMotion.Fly:

                        x = -distance * remaining;

                        y =
                            distance * 0.5 *
                            remaining;

                        rotation +=
                            -12 * remaining;

                        break;

                    case SceneMotion.Orbit:

                        x =
                            Math.Cos(
                                liveMotion.Phase +
                                node.Phase)
                            * 12 * intensity;

                        y =
                            Math.Sin(
                                liveMotion.Phase +
                                node.Phase)
                            * 12 * intensity;

                        break;

                    case SceneMotion.Shake:

                        x =
                            Math.Sin(time * 45)
                            * 8 * remaining
                            * intensity;

                        break;

                    case SceneMotion.Pulse:

                        scale =
                            1 +
                            Math.Sin(
                                time * 3 * speed)
                            * 0.05 * intensity;

                        break;

                    case SceneMotion.Shatter:

                        x =
                            node.PhaseCos
                            * distance * remaining;

                        y =
                            node.PhaseSin
                            * distance * remaining;

                        rotation +=
                            25 * remaining;

                        scale =
                            0.7 + eased * 0.3;

                        break;

                    case SceneMotion.Burn:

                        y =
                            -Math.Abs(
                                Math.Sin(
                                    time * 4 +
                                    node.Phase))
                            * 10 * intensity;

                        scale =
                            0.85 + eased * 0.15;

                        break;

                    case SceneMotion.Expand:

                        scale =
                            0.2 +
                            Spring(progress) * 0.8;

                        break;

                    case SceneMotion.Contract:

                        scale =
                            1 + remaining * 0.5;

                        break;

                    case SceneMotion.Burst:

                        x =
                            node.PhaseCos
                            * distance * remaining;

                        y =
                            node.PhaseSin
                            * distance * remaining;

                        scale =
                            0.4 +
                            Spring(progress) * 0.6;

                        break;

                    case SceneMotion.Dissolve:

                        scale =
                            0.95 + eased * 0.05;

                        opacity =
                            node.BaseOpacity *
                            progress;

                        break;

                    case SceneMotion.Typewriter:

                        x = -12 * remaining;

                        break;

                    case SceneMotion.Draw:

                        scale =
                            0.85 + eased * 0.15;

                        break;

                    default:

                        y = 10 * remaining;

                        break;
                }

                // ==================================
                // MUSIC REACTION
                // ==================================

                if (node.ReactToBeat &&
                    currentPlan!.ReactToBeats)
                {
                    double amount =
                        node.IsWord ? 0.10 : 0.18;

                    scale *=
                        1 +
                        beatEnvelope *
                        amount *
                        intensity;

                    scale *=
                        1 +
                        smoothedBass * 0.035;
                }

                if (!node.IsWord && node.Motion != SceneMotion.Fall &&
                    node.Motion != SceneMotion.None)
                {
                    y += Math.Sin(liveMotion.Phase + node.Phase) *
                        liveMotion.Treble * liveMotion.Activity * 3 * intensity * eased;
                }

                if (node.IsEmphasized)
                {
                    scale *=
                        1 + smoothedEnergy * 0.035;
                }
            }

            // ======================================
            // APPLY TRANSFORMS
            // ======================================

            { double value = Math.Clamp(scale, 0.05, 2.5); if (node.Scale.ScaleX != value) node.Scale.ScaleX = value; }

            { double value = node.Scale.ScaleX; if (node.Scale.ScaleY != value) node.Scale.ScaleY = value; }

            { double value = rotation; if (node.Rotation.Angle != value) node.Rotation.Angle = value; }

            { double value = x; if (node.Translation.X != value) node.Translation.X = value; }
            { double value = y; if (node.Translation.Y != value) node.Translation.Y = value; }

            { double value = Math.Clamp(opacity, 0, 1); if (node.Element.Opacity != value) node.Element.Opacity = value; }

            if (ReferenceEquals(
                    node.Element,
                    morphTarget) &&
                morphController.IsActive)
            {
                if (node.Element.Visibility != Visibility.Hidden)
                    node.Element.Visibility = Visibility.Hidden;
            }
        }

        // ==========================================
        // OUTGOING SCENE
        // ==========================================

        private void UpdateOutgoingLayer(
            double delta)
        {
            if (outgoingLayer == null ||
                currentPlan == null)
            {
                return;
            }

            outgoingAge += delta;

            double duration = Math.Clamp(
                currentPlan.TransitionMilliseconds,
                100, 900);

            double progress = Math.Clamp(
                outgoingAge / duration,
                0, 1);

            double easedProgress = AnimationMotionMath.SmoothStep(progress);
            outgoingLayer.Opacity =
                Math.Clamp(settings.Opacity, 0, 1) *
                (1 - easedProgress);

            double distance = 0;

            switch (currentPlan.Transition)
            {
                case SceneTransition.Slide:
                case SceneTransition.Morph:
                case SceneTransition.Continue:

                    distance = -35 * easedProgress;

                    break;

                case SceneTransition.Impact:
                case SceneTransition.Scatter:

                    distance = -65 * easedProgress;

                    break;
            }

            if (outgoingLayer.RenderTransform
                is TranslateTransform translation &&
                !translation.IsFrozen)
            {
                translation.Y = distance;
            }
            else
            {
                outgoingLayer.RenderTransform =
                    new TranslateTransform(
                        0, distance);
            }

            if (progress >= 1)
                RemoveOutgoingLayer();
        }

        private void RemoveOutgoingLayer()
        {
            if (outgoingLayer == null)
                return;

            ReleaseLayer(outgoingLayer);

            outgoingLayer = null;

            outgoingAge = 0;
        }

        // ==========================================
        // EASING
        // ==========================================

        private static double EaseOut(double value)
        {
            value = Math.Clamp(value, 0, 1);

            return 1 -
                Math.Pow(1 - value, 3);
        }

        private static double Spring(double value)
        {
            return AnimationMotionMath.DampedSpring(value);
        }

        // ==========================================
        // RESIZE
        // ==========================================

        private void OnSizeChanged(
            object sender,
            SizeChangedEventArgs e)
        {
            if (!disposed &&
                currentPlan != null)
            {
                StopMorph();

                persistentEngine.Clear();

                BuildScene(currentPlan, false);
            }
        }

        // ==========================================
        // CLEAR
        // ==========================================

        public void Clear()
        {
            StopMorph();

            persistentEngine.Clear();

            RemoveOutgoingLayer();

            if (sceneLayer != null)
            {
                ReleaseLayer(sceneLayer);

                sceneLayer = null;
            }

            reusableWidgets.Clear();
            nodes.Clear();

            objectElements.Clear();

            characterCount = 0;

            currentPlan = null;
            activeParticles.Clear();
            particlePool.Clear();

            previousPosition = -1;

            previousPlaybackPosition = -1;

            morphStartPosition = 0;

            outgoingAge = 0;

            beatEnvelope = 0;

            smoothedEnergy = 0;

            smoothedBass = 0;
            liveMotion.Reset();
        }

        // ==========================================
        // DISPOSE
        // ==========================================

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            host.SizeChanged -= OnSizeChanged;

            Clear();

            morphController.Dispose();
            brushes.Clear();
            fonts.Clear();
            glows.Clear();
        }
    }
}