using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace AuraSync
{
    public sealed class IntelligentLyricsAnalyzer
    {
        private readonly Dictionary<
            LyricEmotion, string[]> emotionRules = new()
        {
            [LyricEmotion.Romantic] = new[]
            {
                "love", "heart", "kiss", "darling",
                "baby", "beautiful", "together",
                "forever", "romance", "beloved",
                "pyaar", "pyar", "ishq", "mohabbat",
                "dil", "jaan", "sanam"
            },

            [LyricEmotion.Happy] = new[]
            {
                "happy", "smile", "laugh", "joy",
                "wonderful", "sunshine", "glad",
                "khushi", "khush", "muskaan",
                "hasi", "hansi"
            },

            [LyricEmotion.Sad] = new[]
            {
                "sad", "cry", "crying", "tears",
                "pain", "hurt", "sorrow", "goodbye",
                "dard", "aansu", "rona", "udaas",
                "gham", "gum"
            },

            [LyricEmotion.Heartbreak] = new[]
            {
                "broken heart", "broke my heart",
                "heartbreak", "you left",
                "lost you", "without you",
                "never loved", "betrayed",
                "dil toota", "bewafa",
                "tere bina", "judai", "alvida"
            },

            [LyricEmotion.Angry] = new[]
            {
                "hate", "anger", "rage", "fight",
                "revenge", "destroy", "furious",
                "gussa", "nafrat", "badla"
            },

            [LyricEmotion.Energetic] = new[]
            {
                "dance", "party", "jump", "run",
                "wild", "crazy", "loud",
                "tonight", "celebrate",
                "nach", "naach", "masti"
            },

            [LyricEmotion.Dreamy] = new[]
            {
                "dream", "dreams", "dreaming",
                "stars", "moon", "floating",
                "magic", "heaven", "galaxy",
                "sapna", "sapne", "khwab",
                "chaand", "sitare"
            },

            [LyricEmotion.Lonely] = new[]
            {
                "alone", "lonely", "empty",
                "nobody", "missing you",
                "no one", "isolated",
                "tanha", "tanhai", "akela",
                "akele"
            },

            [LyricEmotion.Hopeful] = new[]
            {
                "hope", "believe", "tomorrow",
                "rise", "again", "better",
                "new beginning", "never give up",
                "umeed", "aasha", "savera"
            },

            [LyricEmotion.Nostalgic] = new[]
            {
                "remember", "memories", "memory",
                "yesterday", "used to",
                "old days", "back then",
                "yaad", "yaadein", "purani"
            },

            [LyricEmotion.Mysterious] = new[]
            {
                "shadow", "shadows", "secret",
                "unknown", "darkness", "hidden",
                "mystery", "raaz", "andhera"
            }
        };

        private readonly Dictionary<
            VisualConcept, string[]> conceptRules = new()
        {
            [VisualConcept.Heart] = new[]
            {
                "heart", "love", "kiss",
                "dil", "ishq", "pyaar",
                "pyar", "mohabbat"
            },

            [VisualConcept.BrokenHeart] = new[]
            {
                "broken heart", "broke my heart",
                "heartbreak", "dil toota",
                "bewafa"
            },

            [VisualConcept.Stars] = new[]
            {
                "star", "stars", "galaxy",
                "universe", "constellation",
                "sitara", "sitare", "taare"
            },

            [VisualConcept.Moon] = new[]
            {
                "moon", "moonlight",
                "chaand", "chand"
            },

            [VisualConcept.Sun] = new[]
            {
                "sun", "sunshine", "sunrise",
                "sunset", "suraj", "savera"
            },

            [VisualConcept.Sky] = new[]
            {
                "sky", "cloud", "clouds",
                "heaven", "aasman", "asman"
            },

            [VisualConcept.Rain] = new[]
            {
                "rain", "raining", "rainfall",
                "storm", "baarish", "barish",
                "boond"
            },

            [VisualConcept.Fire] = new[]
            {
                "fire", "flame", "flames",
                "burn", "burning", "aag", "jal"
            },

            [VisualConcept.Ocean] = new[]
            {
                "ocean", "sea", "waves",
                "water", "samundar", "leher"
            },

            [VisualConcept.Travel] = new[]
            {
                "journey", "travel", "road",
                "drive", "safar", "raasta",
                "rasta"
            },

            [VisualConcept.Location] = new[]
            {
                "home", "city", "destination",
                "find my way", "street",
                "ghar", "manzil", "shehar"
            },

            [VisualConcept.Message] = new[]
            {
                "message", "text me", "reply",
                "tell me", "letter", "say",
                "kaho", "chitthi"
            },

            [VisualConcept.PhoneCall] = new[]
            {
                "call me", "phone", "calling",
                "ringing", "telephone"
            },

            [VisualConcept.Time] = new[]
            {
                "time", "clock", "seconds",
                "minutes", "hours", "waqt",
                "samay", "pal", "lamha"
            },

            [VisualConcept.Memories] = new[]
            {
                "memory", "memories", "remember",
                "yesterday", "yaad", "yaadein"
            },

            [VisualConcept.Music] = new[]
            {
                "music", "song", "melody",
                "rhythm", "beat", "gaana",
                "geet", "dhun"
            },

            [VisualConcept.Dance] = new[]
            {
                "dance", "dancing",
                "nach", "naach"
            },

            [VisualConcept.Dreams] = new[]
            {
                "dream", "dreams", "dreaming",
                "sapna", "sapne", "khwab"
            },

            [VisualConcept.Darkness] = new[]
            {
                "dark", "darkness", "shadow",
                "shadows", "night",
                "andhera", "raat"
            },

            [VisualConcept.Light] = new[]
            {
                "light", "shine", "bright",
                "glow", "roshni", "chamak"
            },

            [VisualConcept.Tears] = new[]
            {
                "tears", "cry", "crying",
                "aansu", "rona"
            },

            [VisualConcept.Flowers] = new[]
            {
                "flower", "flowers", "rose",
                "roses", "bloom", "phool",
                "gulab"
            },

            [VisualConcept.Wings] = new[]
            {
                "wing", "wings", "bird",
                "fly", "flying", "pankh"
            },

            [VisualConcept.Lightning] = new[]
            {
                "lightning", "thunder",
                "electric", "electricity",
                "bijli"
            },

            [VisualConcept.Celebration] = new[]
            {
                "party", "celebrate",
                "celebration", "festival",
                "jashn"
            }
        };

        private readonly Dictionary<
            LyricAction, string[]> actionRules = new()
        {
            [LyricAction.Falling] = new[]
            {
                "fall", "falling", "fell",
                "girna", "gira"
            },

            [LyricAction.Rising] = new[]
            {
                "rise", "rising", "rise up",
                "wake up", "uth"
            },

            [LyricAction.Flying] = new[]
            {
                "fly", "flying", "flew",
                "udna", "udaan"
            },

            [LyricAction.Running] = new[]
            {
                "run", "running", "ran",
                "bhaag"
            },

            [LyricAction.Walking] = new[]
            {
                "walk", "walking", "chal",
                "chalte"
            },

            [LyricAction.Breaking] = new[]
            {
                "break", "breaking", "broke",
                "broken", "toot", "toota"
            },

            [LyricAction.Burning] = new[]
            {
                "burn", "burning", "jal",
                "jalna"
            },

            [LyricAction.Floating] = new[]
            {
                "float", "floating", "drift",
                "drifting"
            },

            [LyricAction.Dancing] = new[]
            {
                "dance", "dancing",
                "nach", "naach"
            },

            [LyricAction.Searching] = new[]
            {
                "search", "searching", "find",
                "looking for", "dhoond"
            },

            [LyricAction.Waiting] = new[]
            {
                "wait", "waiting", "intezaar",
                "intazaar"
            },

            [LyricAction.Calling] = new[]
            {
                "call", "calling", "phone",
                "pukaar"
            },

            [LyricAction.Crying] = new[]
            {
                "cry", "crying", "weep",
                "rona"
            },

            [LyricAction.Fading] = new[]
            {
                "fade", "fading", "disappear",
                "vanish", "lost"
            },

            [LyricAction.Exploding] = new[]
            {
                "explode", "exploding",
                "burst", "boom"
            },

            [LyricAction.Connecting] = new[]
            {
                "connect", "connecting",
                "together", "join", "milna"
            },

            [LyricAction.Growing] = new[]
            {
                "grow", "growing",
                "bloom", "blooming"
            }
        };

        private readonly HashSet<string> stopWords =
            new(StringComparer.OrdinalIgnoreCase)
        {
            "i", "you", "he", "she", "it",
            "we", "they", "a", "an", "the",
            "is", "am", "are", "was", "were",
            "to", "of", "in", "on", "at",
            "and", "or", "but", "my", "your",
            "me", "him", "her", "this", "that",
            "with", "for", "be", "been",
            "hai", "hain", "ho", "ka", "ki",
            "ke", "ko", "se", "mein", "main",
            "tu", "tum", "hum", "aur",
            "mera", "meri", "tere", "teri"
        };

        private readonly HashSet<string>
            intensityWords =
                new(StringComparer.OrdinalIgnoreCase)
        {
            "never", "always", "everything",
            "nothing", "forever", "only",
            "really", "completely", "so",
            "bahut", "hamesha", "kabhi",
            "sirf", "sab"
        };

        // ==========================================
        // MAIN ANALYSIS
        // ==========================================

        public LyricAnalysisResult Analyze(
            string currentLyric,
            string previousLyric = "",
            string nextLyric = "")
        {
            currentLyric ??= "";
            previousLyric ??= "";
            nextLyric ??= "";

            var result = new LyricAnalysisResult
            {
                Text = currentLyric,

                IsQuestion =
                    currentLyric.Contains("?"),

                IsExclamation =
                    currentLyric.Contains("!"),

                IsRepeated =
                    !string.IsNullOrWhiteSpace(
                        currentLyric) &&

                    Normalize(currentLyric) ==
                    Normalize(previousLyric)
            };

            if (string.IsNullOrWhiteSpace(
                currentLyric))
            {
                return result;
            }

            string current =
                Normalize(currentLyric);

            string previous =
                Normalize(previousLyric);

            string next =
                Normalize(nextLyric);

            var emotionScores = ScoreRules(
                current,
                previous,
                next,
                emotionRules);

            var conceptScores = ScoreRules(
                current,
                previous,
                next,
                conceptRules);

            var actionScores = ScoreRules(
                current,
                previous,
                next,
                actionRules);

            ApplyContextRules(
                current,
                emotionScores,
                conceptScores,
                actionScores);

            result.EmotionScores =
                emotionScores;

            result.Emotion = GetStrongest(
                emotionScores,
                LyricEmotion.Neutral);

            result.PrimaryConcept = GetStrongest(
                conceptScores,
                VisualConcept.Abstract);

            result.PrimaryAction = GetStrongest(
                actionScores,
                LyricAction.None);

            result.Concepts = conceptScores
                .Where(x => x.Value > 0)
                .OrderByDescending(x => x.Value)
                .Select(x => x.Key)
                .Take(5)
                .ToList();

            result.Actions = actionScores
                .Where(x => x.Value > 0)
                .OrderByDescending(x => x.Value)
                .Select(x => x.Key)
                .Take(3)
                .ToList();

            result.Words =
                AnalyzeWords(currentLyric);

            result.EmotionalIntensity =
                CalculateIntensity(result);

            result.Confidence =
                CalculateConfidence(
                    emotionScores);

            return result;
        }

        // ==========================================
        // CONTEXTUAL SCORING
        // ==========================================

        private Dictionary<T, double> ScoreRules<T>(
            string current,
            string previous,
            string next,
            Dictionary<T, string[]> rules)
            where T : notnull
        {
            var scores =
                new Dictionary<T, double>();

            foreach (var rule in rules)
            {
                double score = 0;

                foreach (string keyword in rule.Value)
                {
                    double weight =
                        keyword.Contains(" ")
                            ? 2.5
                            : 1.0;

                    if (ContainsPhrase(
                        current, keyword))
                    {
                        score += weight * 3;
                    }

                    if (ContainsPhrase(
                        previous, keyword))
                    {
                        score += weight * 0.8;
                    }

                    if (ContainsPhrase(
                        next, keyword))
                    {
                        score += weight * 0.6;
                    }
                }

                if (score > 0)
                    scores[rule.Key] = score;
            }

            return scores;
        }

        private static void AddScore<T>(
            Dictionary<T, double> scores,
            T key,
            double amount)
            where T : notnull
        {
            scores.TryGetValue(
                key,
                out double existing);

            scores[key] = Math.Max(
                0,
                existing + amount);
        }

        private void ApplyContextRules(
            string text,
            Dictionary<LyricEmotion, double> emotions,
            Dictionary<VisualConcept, double> concepts,
            Dictionary<LyricAction, double> actions)
        {
            // Heartbreak should override ordinary love.

            bool heart = ContainsAny(
                text,
                "heart", "love", "dil",
                "pyaar", "ishq");

            bool broken = ContainsAny(
                text,
                "broken", "broke", "break",
                "hurt", "lost", "toota",
                "bewafa");

            if (heart && broken)
            {
                AddScore(
                    emotions,
                    LyricEmotion.Heartbreak,
                    9);

                AddScore(
                    emotions,
                    LyricEmotion.Romantic,
                    -4);

                AddScore(
                    concepts,
                    VisualConcept.BrokenHeart,
                    10);

                AddScore(
                    actions,
                    LyricAction.Breaking,
                    6);
            }

            // Falling in love is not literal falling.

            if (ContainsAny(
                text,
                "falling in love",
                "fall in love",
                "fell in love"))
            {
                AddScore(
                    emotions,
                    LyricEmotion.Romantic,
                    8);

                AddScore(
                    concepts,
                    VisualConcept.Heart,
                    6);

                AddScore(
                    actions,
                    LyricAction.Falling,
                    -10);

                AddScore(
                    actions,
                    LyricAction.Connecting,
                    5);
            }

            // Negative emotional context.

            if (ContainsAny(
                text,
                "not happy",
                "never happy",
                "no happiness"))
            {
                AddScore(
                    emotions,
                    LyricEmotion.Happy,
                    -10);

                AddScore(
                    emotions,
                    LyricEmotion.Sad,
                    7);
            }

            if (ContainsAny(
                text,
                "without you",
                "missing you",
                "tere bina"))
            {
                AddScore(
                    emotions,
                    LyricEmotion.Lonely,
                    6);

                AddScore(
                    emotions,
                    LyricEmotion.Sad,
                    3);
            }

            // Memories combined with sadness.

            if (ContainsAny(
                text,
                "remember", "memories", "yaad") &&

                ContainsAny(
                    text,
                    "tears", "pain", "cry",
                    "dard", "aansu"))
            {
                AddScore(
                    emotions,
                    LyricEmotion.Nostalgic,
                    6);
            }

            // Celestial imagery.

            if (ContainsAny(
                text,
                "stars", "moon", "galaxy",
                "sitare", "chaand") &&

                ContainsAny(
                    text,
                    "dream", "dreaming",
                    "sky", "night", "raat"))
            {
                AddScore(
                    emotions,
                    LyricEmotion.Dreamy,
                    5);
            }
        }

        // ==========================================
        // INDIVIDUAL WORD ANALYSIS
        // ==========================================

        private List<AnalyzedLyricWord> AnalyzeWords(
            string text)
        {
            var result =
                new List<AnalyzedLyricWord>();

            string[] tokens = text.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < tokens.Length; i++)
            {
                string normalized =
                    Normalize(tokens[i]);

                double importance = 0.3;

                if (stopWords.Contains(normalized))
                {
                    importance = 0.1;
                }
                else
                {
                    importance += Math.Min(
                        normalized.Length * 0.035,
                        0.25);
                }

                var concepts = ScoreRules(
                    normalized,
                    "",
                    "",
                    conceptRules);

                var actions = ScoreRules(
                    normalized,
                    "",
                    "",
                    actionRules);

                VisualConcept concept =
                    GetStrongest(
                        concepts,
                        VisualConcept.Abstract);

                LyricAction action =
                    GetStrongest(
                        actions,
                        LyricAction.None);

                if (concept != VisualConcept.Abstract)
                    importance += 0.35;

                if (action != LyricAction.None)
                    importance += 0.2;

                if (intensityWords.Contains(
                    normalized))
                {
                    importance += 0.25;
                }

                if (i == tokens.Length - 1 &&
                    !stopWords.Contains(normalized))
                {
                    importance += 0.1;
                }

                importance = Math.Clamp(
                    importance,
                    0,
                    1);

                result.Add(
                    new AnalyzedLyricWord
                    {
                        Text = tokens[i],

                        Index = i,

                        Importance = importance,

                        IsEmphasized =
                            importance >= 0.65,

                        Concept = concept,

                        Action = action
                    });
            }

            // Ensure at least one meaningful word
            // can receive visual emphasis.

            if (result.Count > 0 &&
                !result.Any(x => x.IsEmphasized))
            {
                var strongest = result
                    .OrderByDescending(
                        x => x.Importance)
                    .First();

                if (strongest.Importance > 0.2)
                    strongest.IsEmphasized = true;
            }

            return result;
        }

        // ==========================================
        // INTENSITY AND CONFIDENCE
        // ==========================================

        private static double CalculateIntensity(
            LyricAnalysisResult result)
        {
            double intensity = 0.2;

            if (result.Emotion !=
                LyricEmotion.Neutral)
            {
                intensity += 0.15;
            }

            if (result.Emotion ==
                    LyricEmotion.Angry ||

                result.Emotion ==
                    LyricEmotion.Heartbreak ||

                result.Emotion ==
                    LyricEmotion.Energetic)
            {
                intensity += 0.25;
            }

            if (result.IsExclamation)
                intensity += 0.15;

            if (result.IsRepeated)
                intensity += 0.1;

            if (result.Words.Count > 0)
            {
                intensity += result.Words
                    .Average(x => x.Importance)
                    * 0.3;
            }

            return Math.Clamp(
                intensity,
                0,
                1);
        }

        private static double CalculateConfidence(
            Dictionary<LyricEmotion, double> scores)
        {
            var ranked = scores.Values
                .Where(x => x > 0)
                .OrderByDescending(x => x)
                .ToArray();

            if (ranked.Length == 0)
                return 0;

            double strongest = ranked[0];

            double second =
                ranked.Length > 1
                    ? ranked[1]
                    : 0;

            double separation =
                (strongest - second) /
                strongest;

            double evidence =
                Math.Min(strongest / 12, 1);

            return Math.Clamp(
                separation * 0.5 +
                evidence * 0.5,
                0,
                1);
        }

        // ==========================================
        // TEXT UTILITIES
        // ==========================================

        private static T GetStrongest<T>(
            Dictionary<T, double> scores,
            T fallback)
            where T : notnull
        {
            if (scores.Count == 0)
                return fallback;

            var strongest = scores
                .OrderByDescending(x => x.Value)
                .First();

            return strongest.Value > 0
                ? strongest.Key
                : fallback;
        }

        private static string Normalize(
            string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return "";

            text = text
                .ToLowerInvariant()
                .Replace("’", "'");

            text = Regex.Replace(
                text,
                @"[^\p{L}\p{N}'\s]",
                " ");

            text = Regex.Replace(
                text,
                @"\s+",
                " ");

            return text.Trim();
        }

        private static bool ContainsPhrase(
            string text,
            string phrase)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;

            return (" " + text + " ").Contains(
                " " + Normalize(phrase) + " ",
                StringComparison.Ordinal);
        }

        private static bool ContainsAny(
            string text,
            params string[] phrases)
        {
            foreach (string phrase in phrases)
            {
                if (ContainsPhrase(text, phrase))
                    return true;
            }

            return false;
        }
    }
}