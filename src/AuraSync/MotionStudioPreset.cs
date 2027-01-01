using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AuraSync;

public enum StudioEase { Linear, Smooth, EaseIn, EaseOut, EaseInOut }
public sealed class StudioKeyframe
{
    public double Time {get;set;}
    public double X {get;set;}=50;
    public double Y {get;set;}=50;
    public double Scale {get;set;}=100;
    public double Rotation {get;set;}
    public double Opacity {get;set;}=100;
    public StudioEase Ease {get;set;}=StudioEase.Smooth;
    public StudioKeyframe Copy()=>new(){Time=Time,X=X,Y=Y,Scale=Scale,Rotation=Rotation,Opacity=Opacity,Ease=Ease};
}
public sealed class MotionStudioPreset
{
    public int Version {get;set;}=1;
    public string Name {get;set;}="Cinematic Drift";
    public double Duration {get;set;}=4;
    public List<StudioKeyframe> Lyrics {get;set;}=new();
    public List<StudioKeyframe> Background {get;set;}=new();
    internal MotionStudioPreset Copy()=>new(){Version=Version,Name=Name,Duration=Duration,Lyrics=Lyrics.Select(x=>x.Copy()).ToList(),Background=Background.Select(x=>x.Copy()).ToList()};
}
internal readonly record struct StudioPose(double X,double Y,double Scale,double Rotation,double Opacity);
internal static class MotionStudioStore
{
    private static readonly JsonSerializerOptions Json=new(){WriteIndented=true,MaxDepth=10,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        Converters={new JsonStringEnumConverter<StudioEase>(allowIntegerValues:false)}};
    private const int MaxBytes=128*1024;
    private static string FilePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AuraSync","motion-studio-v1.json");
    private static MotionStudioPreset? current;
    internal static int Revision {get;private set;}
    internal static MotionStudioPreset Current
    {
        get { if(current!=null)return current;try{current=Read(FilePath);}catch(Exception){current=Default();}return current;}
    }
    internal static MotionStudioPreset Default()=>new()
    {
        Lyrics=new(){new(){Time=0,X=50,Y=61,Scale=82,Opacity=0,Rotation=-4},new(){Time=18,X=50,Y=50,Scale=103,Opacity=100},
            new(){Time=80,X=50,Y=50,Scale=100,Opacity=100},new(){Time=100,X=50,Y=42,Scale=106,Opacity=0,Rotation=2}},
        Background=new(){new(){Time=0,X=30,Y=35,Scale=100,Opacity=78},new(){Time=50,X=70,Y=62,Scale=135,Rotation=24,Opacity=88},
            new(){Time=100,X=30,Y=35,Scale=100,Opacity=78}}
    };
    private static bool In(double v,double min,double max)=>double.IsFinite(v)&&v>=min&&v<=max;
    internal static void Validate(MotionStudioPreset p)
    {
        if(p.Version!=1||string.IsNullOrWhiteSpace(p.Name)||p.Name.Length>100||p.Name.Any(char.IsControl)||!In(p.Duration,.5,30))
            throw new InvalidDataException("Name, version or duration is invalid (0.5–30 seconds).");
        void Track(List<StudioKeyframe>? keys)
        {
            if(keys==null||keys.Count<2||keys.Count>64)throw new InvalidDataException("Each track needs 2–64 keyframes.");
            double previous=-1;
            foreach(var k in keys)
            {
                if(k==null||!In(k.Time,0,100)||k.Time<=previous||!In(k.X,0,100)||!In(k.Y,0,100)||
                    !In(k.Scale,25,200)||!In(k.Rotation,-180,180)||!In(k.Opacity,0,100)||!Enum.IsDefined(k.Ease))
                    throw new InvalidDataException("Keyframe times must increase; check X/Y 0–100, scale 25–200, rotation ±180 and opacity 0–100.");
                previous=k.Time;
            }
            if(keys[0].Time!=0||keys[^1].Time!=100)throw new InvalidDataException("Each track needs endpoints at 0 and 100%.");
        }
        Track(p.Lyrics);Track(p.Background);
    }
    private static void Unique(JsonElement el)
    {
        if(el.ValueKind==JsonValueKind.Object){var keys=new HashSet<string>(StringComparer.Ordinal);foreach(var prop in el.EnumerateObject()){if(!keys.Add(prop.Name))throw new InvalidDataException("Duplicate JSON field.");Unique(prop.Value);}}
        else if(el.ValueKind==JsonValueKind.Array)foreach(var child in el.EnumerateArray())Unique(child);
    }
    internal static MotionStudioPreset Read(string path)
    {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length<=0||stream.Length>MaxBytes)throw new InvalidDataException("Motion preset exceeds size limit.");
        using var doc=JsonDocument.Parse(stream,new JsonDocumentOptions{MaxDepth=10});Unique(doc.RootElement);
        var value=doc.RootElement.Deserialize<MotionStudioPreset>(Json)??throw new InvalidDataException("Empty preset.");
        Validate(value);return value;
    }
    internal static void Write(string path,MotionStudioPreset value)
    {Validate(value);System.IO.File.WriteAllText(path,JsonSerializer.Serialize(value,Json));}
    internal static void Apply(MotionStudioPreset value)
    {
        Validate(value);var copy=value.Copy();Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        string temp=FilePath+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{Write(temp,copy);File.Move(temp,FilePath,true);}
        finally{if(File.Exists(temp))File.Delete(temp);}
        current=copy;Revision++;
    }
    internal static StudioPose Evaluate(IReadOnlyList<StudioKeyframe> keys,double percent)
    {
        if(keys.Count<2)return new(.5,.5,1,0,1);
        double t=Math.Clamp(double.IsFinite(percent)?percent:0,0,100);
        int i=0;while(i+1<keys.Count-1&&t>keys[i+1].Time)i++;
        var a=keys[i];var b=keys[i+1];
        double u=WordStackMotion.Unit((t-a.Time)/Math.Max(.001,b.Time-a.Time));
        u=b.Ease switch{StudioEase.Linear=>u,StudioEase.EaseIn=>u*u,StudioEase.EaseOut=>1-(1-u)*(1-u),
            StudioEase.EaseInOut=>u*u*(3-2*u),_=>WordStackMotion.Ease(u)};
        double L(double x,double y)=>x+(y-x)*u;
        return new(L(a.X,b.X)/100,L(a.Y,b.Y)/100,L(a.Scale,b.Scale)/100,L(a.Rotation,b.Rotation),L(a.Opacity,b.Opacity)/100);
    }
}
