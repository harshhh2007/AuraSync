using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
namespace AuraSync
{
    internal enum MotionMeaning { Neutral, Love, Heartbreak, Rain, Sky, Time, Anger, Freedom, Memory, Lonely, Conversation, Hope, Celebration, Journey, Conflict }
    internal readonly struct MotionMeaningResult
    {
        public readonly MotionMeaning Meaning;
        public readonly string Symbol;
        public readonly int Seed;
        public MotionMeaningResult(MotionMeaning meaning,string symbol,int seed)
        { Meaning=meaning; Symbol=symbol; Seed=seed; }
    }
    // Offline phrase and token matching. No network, no invented lyrics, no
    // model calls. Ambiguous lines stay neutral instead of random emojis.
    internal static class MotionLyricSemantics
    {
        private static readonly (MotionMeaning kind,string emoji,string[] strong,string[] weak)[] Rules =
        {
            (MotionMeaning.Heartbreak,"💔",new[]{"broken heart","heart is broken","left me","goodbye forever","lost you","दिल टूट","dil toot","dil tuta","don t love me","not in love","no longer love"},new[]{"heartbreak","betrayal","separation","bewafa","judai","दर्द"}),
            (MotionMeaning.Lonely,"🌑",new[]{"all alone","no one here","on my own","empty room","tanha hoon","अकेला हूँ"},new[]{"lonely","alone","tanha","akela","अकेला","अकेली"}),
            (MotionMeaning.Rain,"🌧",new[]{"falling rain","rain drops","rain on","bheegi raat","बारिश में"},new[]{"rain","raindrops","storm","baarish","barish","बारिश","बरसात"}),
            (MotionMeaning.Sky,"🌙",new[]{"moon and stars","night sky","shooting star","under the moon","चाँद तारे"},new[]{"moon","stars","starlight","chand","chaand","taare","चाँद","तारे"}),
            (MotionMeaning.Love,"♥",new[]{"love you","my love","in my heart","hold me","ishq hai","मेरे दिल","प्यार है"},new[]{"love","darling","ishq","pyaar","pyar","mohabbat","प्यार","इश्क","मोहब्बत"}),
            (MotionMeaning.Memory,"📷",new[]{"old memories","remember when","those days","back then","yaad aati","याद आती"},new[]{"memories","remember","memory","nostalgia","yaad","याद","यादें"}),
            (MotionMeaning.Time,"⌛",new[]{"time flies","time goes","passing time","one more moment","वक़्त बीत"},new[]{"time","clock","seconds","minutes","waqt","samay","वक्त","समय"}),
            (MotionMeaning.Anger,"🔥",new[]{"burning rage","so angry","set me on fire","gussa hai"},new[]{"anger","rage","furious","fire","gussa","गुस्सा","आग"}),
            (MotionMeaning.Freedom,"🕊",new[]{"set me free","break the chains","spread my wings","free to fly","आजाद हूँ"},new[]{"freedom","wings","fly","azad","आज़ाद","आजादी"}),
            (MotionMeaning.Conversation,"💬",new[]{"you said","i said","tell me","talk to me","you asked","tumne kaha","maine kaha","मुझसे कहो","तुमने कहा"},new[]{"message","reply","whisper","conversation","kaha","कहा"}),
            (MotionMeaning.Hope,"✦",new[]{"new beginning","hold on","better days","light ahead","dream come true","nayi subah","नई सुबह","उम्मीद की किरण"},new[]{"hope","believe","dreams","umeed","उम्मीद","आशा"}),
            (MotionMeaning.Celebration,"✧",new[]{"dance with me","celebrate tonight","feel alive","raise your hands","jashn mana","झूम उठे"},new[]{"dance","party","celebration","jashn","नाच","जश्न"}),
            (MotionMeaning.Journey,"↗",new[]{"on the road","far away","miles apart","long way home","safar pe","दूर चला","घर लौट"},new[]{"journey","road","travel","safar","raasta","सफर","रास्ता"}),
            (MotionMeaning.Conflict,"⚡",new[]{"fight inside","torn between","can't decide","can t decide","war within","dil aur dimag","दिल और दिमाग"},new[]{"conflict","struggle","battle","fight","jang","लड़ाई","जंग"})
        };
        internal static int StableSeed(string text)
        {
            unchecked { uint h=2166136261; foreach(char ch in text??"") {h^=ch;h*=16777619;} return (int)(h&0x7fffffff); }
        }
        private static string Normalize(string value)
        {
            string x=(value??"").Normalize(NormalizationForm.FormKC).ToLowerInvariant();
            return " "+Regex.Replace(x,@"[^\p{L}\p{M}\p{N}]+"," ").Trim()+" ";
        }
        private static bool Match(string value,string phrase) => value.Contains(" "+phrase+" ",StringComparison.Ordinal);
        internal static MotionMeaningResult Analyze(string line,string previous,string next)
        {
            string current=Normalize(line), context=Normalize((previous??"")+" "+(next??""));
            int best=0, runner=0; MotionMeaning kind=MotionMeaning.Neutral; string symbol="";
            foreach(var rule in Rules)
            {
                int score=0;
                foreach(string word in rule.strong)
                    if(Match(current,word) && !Match(current,"not "+word) &&
                       !Match(current,"never "+word) && !Match(current,"don t "+word)) score+=5;
                foreach(string word in rule.weak)
                    if(Match(current,word) &&
                       !Match(current,"not "+word) && !Match(current,"no "+word) &&
                       !Match(current,"never "+word) && !Match(current,"don t "+word)) score+=3;
                // Context only disambiguates a current-line match.
                if(score==0) continue;
                foreach(string word in rule.weak) if(Match(context,word)) score++;
                if(score>best) {runner=best;best=score;kind=rule.kind;symbol=rule.emoji;}
                else if(score>runner) runner=score;
            }
            // Multiple competing themes without a strong preference: use a
            // neutral composition, not an inappropriate symbol.
            if(best<3 || best==runner) {kind=MotionMeaning.Neutral;symbol="";}
            return new MotionMeaningResult(kind,symbol,StableSeed(line));
        }
    }
}
