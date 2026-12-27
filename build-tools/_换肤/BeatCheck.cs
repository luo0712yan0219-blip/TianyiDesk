using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
// No Unity player, audio input, system sound or musical material is required.
static class Mathf {
    public static float Max(float a,float b)=>MathF.Max(a,b);
    public static float Min(float a,float b)=>MathF.Min(a,b);
    public static float Abs(float a)=>MathF.Abs(a);
    public static float Clamp(float v,float a,float b)=>Math.Clamp(v,a,b);
    public static float Clamp01(float v)=>Math.Clamp(v,0,1);
    public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
    public static float Exp(float v)=>MathF.Exp(v);
    public static float Sin(float v)=>MathF.Sin(v);
    public static float Sqrt(float v)=>MathF.Sqrt(v);
    public static float SmoothStep(float a,float b,float t){t=Clamp01(t);return a+(b-a)*t*t*(3-2*t);}
}

public static class BeatCheck {
    enum Trace { Simple, Dense, Soft, Skipped, Syncopated, Variable, Compressed }
    static readonly int[] rates={15,24,30,60,90,144};
    static readonly int[] speeds={74,85,96,109,120,128,143,158,172};
    static double Peak(double u,double width)=>Math.Exp(-u/width);
    static float Level(Trace trace,double t,double bpm,Random rng){
        double beat=t*bpm/60,phase=beat%1;
        int n=(int)beat;
        double main=Peak(phase,.127);
        double off=phase<.5?0:Peak(phase-.5,.082);
        double background=.057+.009*Math.Sin(t*12.5)+.005*rng.NextDouble();
        switch(trace){
            case Trace.Dense:return (float)(background+.33*main+.18*off);
            case Trace.Soft:return (float)(.014+.047*main+.004*rng.NextDouble());
            case Trace.Skipped:return (float)(background+(n%8==3||n%8==6?0:.33)*main);
            case Trace.Syncopated:
                return (float)(background+.3*main+(n%4==2?.185:0)*off+(n%8==5&&phase>.72?.14*Peak(phase-.72,.10):0));
            case Trace.Variable:
                double swell=.67+.29*Math.Sin(t*1.35);
                return (float)((background+.3*main+.05*off)*swell+.025*rng.NextDouble());
            case Trace.Compressed:return (float)(.52+.19*main+.026*Math.Sin(t*9.2)+.026*rng.NextDouble());
            default:return (float)(.045+.35*main);
        }
    }
    static (double correct,double phase,int bpm,double coverage) Sample(Trace trace,int fps,int bpm,int seed,float threshold){
        var song=new SongMotion();
        var rng=new Random(seed);
        double nextSample=0,t=0,good=0,secs=0,confident=0,err=0;
        float last=0;
        while(t<20){
            float dt=(float)((1+.15*(rng.NextDouble()-.5))/fps);
            t+=dt;
            if(t>=nextSample){last=Level(trace,t,bpm,rng);nextSample=t+.016;}
            song.Step(last,threshold,dt);
            if(t<8)continue;
            secs+=dt;
            if(song.rhythm.confidence<.45f||song.stage<.95f)continue;
            confident+=dt;
            if(Math.Abs(song.rhythm.Bpm-bpm)>4)continue;
            good+=dt;
            double offset=song.rhythm.beats-t*bpm/60;
            err+=dt*Math.Abs(offset-Math.Round(offset))*60000/bpm;
        }
        return (good/secs,good>0?err/good:999,song.rhythm.Bpm,confident/secs);
    }
    static void Need(bool ok,string label,bool report){
        Console.WriteLine((ok?"PASS ":"FAIL ")+label);
        if(!ok&&!report)throw new Exception(label);
    }
    static void NoPattern(int fps,bool report){
        var rng=new Random(5124);
        double t=0,next=.2,at=0,unclear=0;
        var m=new SongMotion();
        while(t<60){
            float dt=1f/fps;
            t+=dt;
            if(t>next){at=t;next=t+.12+.71*rng.NextDouble();}
            m.Step((float)(.05+.2*Math.Exp(-(t-at)*21)),.02f,dt);
            if(t>5&&m.rhythm.confidence>.45f)unclear+=dt;
        }
        Need(unclear/55<.32,$"irregular attacks display a tempo for {unclear/55:P0} at {fps} fps",report);
    }
    static void TempoChanges(int fps,bool report){
        var m=new SongMotion();
        int old=0;
        foreach(int bpm in new[]{86,132,165,97}){
            float dt=1f/fps;
            int streak=0;
            double locked=-1;
            for(int i=0;i<fps*12;i++){
                double phase=i*dt*bpm/60.0;
                m.Step((float)(.085+.3*Peak(phase%1,.14)),.02f,dt);
                if(Math.Abs(bpm-m.rhythm.Bpm)<=4&&m.rhythm.confidence>.45)streak++;
                else streak=0;
                if(streak>=fps&&locked<0)locked=(i-fps+1)*dt;
            }
            Need(locked>=0&&locked<7,$"{old} -> {bpm} at {fps} fps, stable in {locked:F2} s",report);
            old=bpm;
        }
    }
    public static void Run(bool detail,bool report){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        foreach(float threshold in new[]{.02f,.2f}){
        Console.WriteLine($"Trigger threshold {threshold}");
        double all=0;int num=0;
        foreach(Trace kind in Enum.GetValues(typeof(Trace))){
            double hit=0,msec=0,shown=0;
            int n=0;
            foreach(int fps in rates)foreach(int bpm in speeds){
                var (accurate,phase,estimate,coverage)=Sample(kind,fps,bpm,13771+bpm*fps,threshold);
                hit+=accurate;shown+=coverage;msec+=phase*accurate;n++;
                if(detail&&(accurate<.8||phase>75))Console.WriteLine($"  {kind} {fps} fps {bpm} -> {estimate}, on target {accurate:P0}, phase {phase:F0} ms");
            }
            num+=n;all+=hit;
            Console.WriteLine($"{kind,-12} {n,3} cases, on target {hit/n:P1}, confident {shown/n:P1}, phase {msec/Math.Max(.01,hit):F0} ms");
        }
        Need(all/num>=.95,$"{num} traces within 4 BPM and confidence >=0.45 during {all/num:P1} of measured time",report);
        }
        var stable=new SongMotion();
        for(int i=0;i<1800;i++)stable.Step(.28f,.02f,1f/60);
        Need(stable.rhythm.confidence<.1f,"flat level does not produce a false tempo",report);
        var quiet=new SongMotion();
        for(int i=0;i<900;i++)quiet.Step(.045f+.002f*MathF.Sin(i),.20f,1f/60);
        Need(quiet.stage==0,"sub-threshold constant sound cannot start a performance",report);
        for(int i=0;i<900;i++)quiet.Step(i%30<4?.05f:.011f,.20f,1f/60);
        Need(quiet.stage==1&&Math.Abs(quiet.rhythm.Bpm-120)<3,"quiet repeated accents can take over at default threshold",report);
        for(int i=0;i<360;i++)quiet.Step(.031f,.20f,1f/60);
        Need(quiet.stage==0,"quiet background cannot keep a finished song alive",report);
        var demo=new SongDemo();
        for(int i=0;i<200;i++)demo.Read(i==43?.85f:0,.02f,.02f);
        Need(!demo.Finished,"single click does not cancel demo",report);
        for(int i=0;i<10;i++)demo.Read(.27f,.02f,.02f);
        Need(demo.Live&&demo.Finished,"live level takes priority during demo",report);
        var soft=new SongMotion{range=0};var auto=new SongMotion();var wide=new SongMotion{range=2};
        for(int i=0;i<950;i++){
            float t=i*.02f,p=SongDemo.Peak(t);
            soft.Step(p,.02f,.02f);auto.Step(p,.02f,.02f);wide.Step(p,.02f,.02f);
            if(i==444)Need(auto.mouth<.005f&&auto.stage==1&&auto.rest>.3f,"silent breath between phrases",report);
            if(i==355||i==920)Need(soft.intensity<auto.intensity&&auto.intensity<wide.intensity&&
                soft.rhythm.Bpm==wide.rhythm.Bpm&&Math.Abs(soft.mouth-wide.mouth)<.001f,
                "gesture range independent of tempo and mouth at "+t.ToString("F1")+" s",report);
        }
        foreach(int fps in new[]{15,30,60}){NoPattern(fps,report);TempoChanges(fps,report);}
        foreach(int fps in rates){
            var click=new SongMotion();
            for(int i=0;i<fps;i++)click.Step(i==0?.3f:0,.02f,1f/fps);
            Need(click.stage==0,"one-frame transient ignored at "+fps+" fps",report);
        }
    }
}
