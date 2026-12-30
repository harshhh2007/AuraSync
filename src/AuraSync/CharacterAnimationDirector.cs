using System;

namespace AuraSync
{
    public sealed class CharacterAnimationDirector
    {
        public CharacterAnimationPlan Generate(
            SceneWordPlan word,
            AnimationScenePlan scene)
        {
            CharacterMotion motion =
                SelectMotion(word, scene);

            var plan = new CharacterAnimationPlan
            {
                Motion = motion,

                Distance = Math.Clamp(
                    scene.MovementDistance,
                    10, 100),

                Intensity = Math.Clamp(
                    scene.AnimationIntensity,
                    0, 2),

                Rotation = 15,

                Stagger = 0.35,

                ReactToBeat =
                    word.IsEmphasized &&
                    scene.ReactToBeats
            };

            switch (motion)
            {
                case CharacterMotion.Scatter:

                    plan.Stagger = 0.25;
                    plan.Rotation = 55;
                    break;

                case CharacterMotion.Wave:

                    plan.Stagger = 0.30;
                    plan.ContinuousMotion = true;
                    break;

                case CharacterMotion.Float:

                    plan.Stagger = 0.40;
                    plan.ContinuousMotion = true;
                    break;

                case CharacterMotion.Typewriter:

                    plan.Stagger = 0.90;
                    plan.Rotation = 0;
                    break;

                case CharacterMotion.Impact:

                    plan.Stagger = 0.15;
                    plan.Rotation = 8;
                    break;

                case CharacterMotion.Elegant:

                    plan.Stagger = 0.50;
                    plan.Distance *= 0.35;
                    plan.Rotation = 0;
                    break;

                case CharacterMotion.Shake:

                    plan.Rotation = 12;
                    plan.Stagger = 0.15;
                    break;

                case CharacterMotion.Dissolve:

                    plan.Stagger = 0.60;
                    break;

                case CharacterMotion.Burn:

                    plan.Stagger = 0.30;
                    plan.ContinuousMotion = true;
                    break;
            }

            return plan;
        }

        private static CharacterMotion SelectMotion(
            SceneWordPlan word,
            AnimationScenePlan scene)
        {
            if (word.IsEmphasized)
            {
                switch (word.EntranceMotion)
                {
                    case SceneMotion.Shatter:
                    case SceneMotion.Burst:
                        return CharacterMotion.Scatter;

                    case SceneMotion.Fall:
                        return CharacterMotion.Fall;

                    case SceneMotion.Rise:
                    case SceneMotion.Fly:
                        return CharacterMotion.Rise;

                    case SceneMotion.Burn:
                        return CharacterMotion.Burn;

                    case SceneMotion.Shake:
                        return CharacterMotion.Shake;

                    case SceneMotion.Expand:
                        return CharacterMotion.Impact;

                    case SceneMotion.Dissolve:
                        return CharacterMotion.Dissolve;
                }
            }

            if (scene.Concept == VisualConcept.Message ||
                scene.Concept == VisualConcept.PhoneCall)
            {
                return CharacterMotion.Typewriter;
            }

            if (scene.Energy > 0.75 &&
                word.IsEmphasized)
            {
                return CharacterMotion.Impact;
            }

            if (word.Treatment ==
                    TypographyTreatment.Handwritten ||
                word.Treatment ==
                    TypographyTreatment.Elegant)
            {
                return CharacterMotion.Elegant;
            }

            return word.EntranceMotion switch
            {
                SceneMotion.Float
                    => CharacterMotion.Float,

                SceneMotion.Flow
                    => CharacterMotion.Wave,

                SceneMotion.Spring
                    => CharacterMotion.Spring,

                SceneMotion.Pulse
                    => CharacterMotion.Impact,

                SceneMotion.Typewriter
                    => CharacterMotion.Typewriter,

                SceneMotion.Fall
                    => CharacterMotion.Fall,

                SceneMotion.Rise
                    => CharacterMotion.Rise,

                SceneMotion.Dissolve
                    => CharacterMotion.Dissolve,

                _ => CharacterMotion.Fade
            };
        }
    }
}