using System;
namespace AuraSync;

// Runs on the UI dispatcher, samples accepted animation work (not every compositor callback).
internal sealed class FrameBudgetGovernor
{
    private static readonly int[] Rates={30,45,60,90,120,144,165,180,240,360};
    private int requested=60, ceiling=60, slow, healthy, count;
    private bool adaptive=true,battery;
    private double start=-1, work;
    internal int Effective {get;private set;}=60;
    internal double ObservedFps {get;private set;}
    internal double WorkMs {get;private set;}
    internal bool Configure(int max,bool automatic,bool batteryLimited)
    {
        max=Math.Clamp(max,30,1000);
        if(requested==max&&adaptive==automatic&&battery==batteryLimited)return false;
        requested=max;adaptive=automatic;battery=batteryLimited;
        ceiling=battery?Math.Min(30,max):max;Effective=ceiling;
        Reset();return true;
    }
    internal void Reset(){start=-1;work=0;count=slow=healthy=0;ObservedFps=WorkMs=0;}
    internal bool Observe(double now,double elapsedMs)
    {
        if(start<0){start=now;return false;}
        count++;work+=Math.Max(0,elapsedMs);
        double elapsed=now-start;if(elapsed<1.5)return false;
        ObservedFps=count/elapsed;WorkMs=work/Math.Max(1,count);
        count=0;work=0;start=now;
        if(!adaptive||ceiling<=30)return true;
        double budget=1000d/Effective;
        bool overloaded=ObservedFps<Effective*.72||WorkMs>budget*.65;
        bool stable=ObservedFps>=Effective*.94&&WorkMs<budget*.35;
        slow=overloaded?slow+1:0;healthy=stable?healthy+1:0;
        if(slow>=2&&Effective>30)
        {
            int next=30;foreach(int r in Rates)if(r<Effective)next=r;
            Effective=next;slow=healthy=0;
        }
        else if(healthy>=4&&Effective<ceiling)
        {
            int next=ceiling;foreach(int r in Rates)if(r>Effective){next=Math.Min(ceiling,r);break;}
            Effective=next;slow=healthy=0;
        }
        return true;
    }
}
