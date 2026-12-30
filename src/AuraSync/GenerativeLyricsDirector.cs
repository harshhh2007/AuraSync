using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Controls;

namespace AuraSync
{
    // Per-line composition plan. The actual lyric and its playback timing remain
    // authoritative; a scene never invents a lyric, speaker, or timestamp.
    internal readonly struct GenerativeMotionPlan
    {
        internal readonly LyricsStyle Style;
        internal readonly double EntranceSeconds, Travel, Punch;
        internal readonly int Direction, FocusWord;
        internal GenerativeMotionPlan(LyricsStyle style,double seconds,double travel,double punch,int direction,int focus)
        {Style=style;EntranceSeconds=seconds;Travel=travel;Punch=punch;Direction=direction;FocusWord=focus;}
    }

    internal sealed class GenerativeLyricsDirector : ILyricsRenderer
    {
        private readonly Canvas canvas;
        private ILyricsRenderer? scene;
        private LyricsStyle sceneStyle=LyricsStyle.FocusFlow;
        private LyricsStyleSettings settings=new();
        private MusicAnalysisInfo? audio;
        private string previous="",current="",next="";
        private int sceneLines,lastIndex=-1;
        private TimeSpan lastStart;
        private bool disposed, awaitingFrame, haveAudio;
        private double energy,bass,treble,bpm;
        private GenerativeMotionPlan plan;
        public LyricsStyle Style=>LyricsStyle.GenerativeAI;

        internal GenerativeLyricsDirector(Canvas canvas){this.canvas=canvas;}
        private static double U(double x)=>double.IsFinite(x)?Math.Clamp(x,0,1):0;
        private static readonly Regex Words=new(@"\S+",RegexOptions.Compiled);
        private static readonly Regex Dialogue=new(@"\b(you said|i said|she said|he said|you asked|tell me|talk to me|tumne kaha|maine kaha|kya kaha|sun na|reply to me)\b|तुमने कहा|मैंने कहा|मुझसे कहो",RegexOptions.IgnoreCase|RegexOptions.Compiled);
        private static readonly Regex Question=new(@"[?？]\s*$|^\s*(why|how|where|what|kya|kyun|kaise|kab)\b",RegexOptions.IgnoreCase|RegexOptions.Compiled);
        private static readonly Regex Emotive=new(@"^(love|heart|fire|freedom|dream|stars|moon|lost|alone|rain|remember|pyaar|pyar|ishq|dil|yaad|tanha|दिल|प्यार|याद|बारिश|चाँद)$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
        private static readonly Regex Small=new(@"^(i|a|an|the|to|in|of|and|or|is|are|was|were|you|it|my|me|we|ka|ki|ke|hai|ho|mein|se|और|है|में|का|की|के)$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
        private static int FindFocus(MatchCollection tokens)
        {
            int best=-1,score=-1;
            for(int i=0;i<tokens.Count;i++)
            {
                string token=tokens[i].Value.Trim('.',',','!','?',';',':','"','\'','(',')','।');
                if(string.IsNullOrWhiteSpace(token)||Small.IsMatch(token))continue;
                int value=Math.Min(8,token.Length)+(Emotive.IsMatch(token)?14:0)+(i==tokens.Count-1?2:0);
                if(value>score){best=i;score=value;}
            }
            return best;
        }
        // Select a coherent visual family rather than rotating through presets.
        // Dialogue overrides the audio family. Long lyrics use a readable layout.
        // Ambiguous lines inherit a scene for at least two lines.
        private GenerativeMotionPlan Compose(string line,string upcoming)
        {
            var meaning=MotionLyricSemantics.Analyze(line,previous,upcoming);
            var tokens=Words.Matches(line);
            int count=tokens.Count;
            bool repeats=line.Equals(previous,StringComparison.OrdinalIgnoreCase);
            bool dialogue=meaning.Meaning==MotionMeaning.Conversation||Dialogue.IsMatch(line)||
                (Question.IsMatch(line)&&Dialogue.IsMatch(previous+" "+upcoming));
            bool fast=energy>.57&&(bass>.48||bpm>=120);
            bool quiet=energy<.24;
            LyricsStyle target;
            if(count>18||line.Length>150)target=LyricsStyle.FocusFlow;
            else if(dialogue)target=quiet?LyricsStyle.MinimalChat:LyricsStyle.ConversationPro;
            else if(MotionChatRenderer.IsChatStyle(sceneStyle)&&sceneLines<3&&
                meaning.Meaning==MotionMeaning.Neutral&&count<=12)target=sceneStyle;
            else target=meaning.Meaning switch
            {
                MotionMeaning.Love => quiet?LyricsStyle.RomanticAesthetic:LyricsStyle.RomanticChat,
                MotionMeaning.Heartbreak => LyricsStyle.VelvetCinema,
                MotionMeaning.Lonely => LyricsStyle.FocusFlow,
                MotionMeaning.Rain or MotionMeaning.Sky => LyricsStyle.SemanticEmoji,
                MotionMeaning.Memory => LyricsStyle.EchoType,
                MotionMeaning.Anger => LyricsStyle.MotionDepth,
                MotionMeaning.Freedom => fast?LyricsStyle.MotionGraphicsPro:LyricsStyle.ParticleVerse,
                MotionMeaning.Time or MotionMeaning.Journey => LyricsStyle.HorizonScroll,
                MotionMeaning.Hope => LyricsStyle.Liquid3D,
                MotionMeaning.Celebration => LyricsStyle.KineticCollage,
                MotionMeaning.Conflict => LyricsStyle.KineticCollage,
                _ => quiet?LyricsStyle.VelvetCinema:fast?LyricsStyle.MotionGraphicsPro:
                    treble>.55?LyricsStyle.PrismCascade:LyricsStyle.Liquid3D
            };
            if(repeats&&scene!=null)target=sceneStyle;
            if(!dialogue&&meaning.Meaning==MotionMeaning.Neutral&&scene!=null&&sceneLines<2&&count<=18)
                target=sceneStyle;
            double speed=fast ? .36:quiet ? .72:.52;
            if(bpm>=50&&bpm<=200)speed=Math.Clamp((60/bpm)*(fast ? .75:1.1),.28,.85);
            if(count>15)speed=Math.Min(.56,speed);
            double motion=quiet ? .48:fast?1.10:.82;
            int direction=(meaning.Seed&1)==0?-1:1;
            return new GenerativeMotionPlan(target,speed,motion,fast?1:.35,direction,FindFocus(tokens));
        }
        private void SwitchScene(LyricsStyle style,bool seed)
        {
            scene?.Dispose();
            sceneStyle=style;
            scene=MotionChatRenderer.IsChatStyle(style)?(ILyricsRenderer)new MotionChatRenderer(canvas,style):
                new Phase22LyricsRenderer(canvas,style);
            scene.UpdateSettings(settings);
            if(audio!=null)scene.UpdateAudio(audio);
            sceneLines=0;
            // Real immediately preceding line only. Chat history stays intact
            // while consecutive lines use the same chat scene.
            if(seed&&!string.IsNullOrWhiteSpace(previous))
                scene.Render(previous,current,false);
        }
        private void Present(string line,string upcoming,bool animated,bool repeat)
        {
            if(string.IsNullOrWhiteSpace(line)){Clear();return;}
            if(line==current&&!repeat)
            {
                next=upcoming;
                scene?.Render(current,next,animated);
                return;
            }
            previous=current;current=line;next=upcoming;
            plan=Compose(line,upcoming);
            if(scene==null||sceneStyle!=plan.Style)SwitchScene(plan.Style,animated);
            else if(repeat&&scene is not MotionChatRenderer)
            {
                // Restart the actual repeated line without destroying the scene.
                scene.Clear();
                if(audio!=null)scene.UpdateAudio(audio);
            }
            if(scene is Phase22LyricsRenderer type)type.SetGenerativePlan(plan);
            scene?.Render(current,next,animated);
            sceneLines++;
            awaitingFrame=true;
        }
        public void Render(string currentLyric,string nextLyric,bool animate=true)
        {if(!disposed)Present(currentLyric??"",nextLyric??"",animate,false);}
        public void UpdateSettings(LyricsStyleSettings value)
        {if(disposed)return;settings=value;scene?.UpdateSettings(settings);}
        public void UpdateAudio(MusicAnalysisInfo value)
        {
            if(disposed)return;
            audio=value;
            // Smooth music features at the existing analysis cadence; no extra scheduler.
            double a=haveAudio ? .16:1;haveAudio=true;
            energy+=(U(value.Energy)-energy)*a;
            bass+=(U(value.Bass)-bass)*a;
            treble+=(U(value.Treble)-treble)*a;
            if(double.IsFinite(value.BPM)&&value.BPM>=40&&value.BPM<=240)bpm+=(value.BPM-bpm)*(bpm==0?1:a);
            scene?.UpdateAudio(value);
        }
        public void UpdateTiming(LyricTimingFrame frame)
        {
            if(disposed||!frame.HasLyrics)return;
            if(current!=frame.CurrentLyric)Present(frame.CurrentLyric,frame.NextLyric,settings.EnableAnimations,false);
            else if(!awaitingFrame&&lastIndex>=0&&(lastIndex!=frame.LineIndex||lastStart!=frame.StartTime))
                Present(frame.CurrentLyric,frame.NextLyric,settings.EnableAnimations,true);
            awaitingFrame=false;lastIndex=frame.LineIndex;lastStart=frame.StartTime;
            scene?.UpdateTiming(frame);
        }
        public void Clear()
        {
            scene?.Dispose();scene=null;previous=current=next="";
            sceneLines=0;lastIndex=-1;awaitingFrame=false;haveAudio=false;audio=null;
            energy=bass=treble=bpm=0;
        }
        public void Dispose(){if(disposed)return;disposed=true;Clear();}
    }
}
