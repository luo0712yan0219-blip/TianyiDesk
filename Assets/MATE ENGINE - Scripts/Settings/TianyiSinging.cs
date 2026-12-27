using System;
using UnityEngine;
using NAudio.CoreAudioApi;
using System.Diagnostics;

// A playback level meter only: no capture streams, audio files or network calls.
internal sealed class SongMeter : IDisposable
{
    MMDeviceEnumerator devices;
    MMDevice output;
    readonly System.Collections.Generic.List<AudioSessionControl> sources=new System.Collections.Generic.List<AudioSessionControl>();
    float refresh,scan,sample,peak;
    public bool Error { get;private set; }
    void ClearSources(){
        foreach(var s in sources)try{s.Dispose();}catch{}
        sources.Clear();
    }
    public void Dispose(){
        ClearSources();
        try{output?.Dispose();}catch{}
        try{devices?.Dispose();}catch{}
        output=null;devices=null;
    }
    public float Read(AvatarAnimatorController c){
        float now=Time.unscaledTime;
        if(now<sample)return peak;
        sample=now+.016f;
        try{
            if(output==null || now>=refresh){
                Dispose();
                devices=new MMDeviceEnumerator();
                output=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
                refresh=now+4;scan=0;
            }
            Error=false;
            var apps=c.allowedApps;
            if(apps==null||apps.Count==0)return peak=output.AudioMeterInformation.MasterPeakValue;
            if(now>=scan){
                scan=now+1;ClearSources();
                var list=output.AudioSessionManager.Sessions;
                for(int i=0;i<list.Count;i++){
                    var s=list[i];
                    try{
                        if(s.GetProcessID==0)continue;
                        using(var p=Process.GetProcessById((int)s.GetProcessID)){
                            var name=p.ProcessName;
                            foreach(string app in apps){
                                if(string.IsNullOrEmpty(app)||!name.StartsWith(app,StringComparison.OrdinalIgnoreCase))continue;
                                sources.Add(s);s=null;break;
                            }
                        }
                    }catch{}finally{s?.Dispose();}
                }
            }
            peak=0;
            foreach(var s in sources)peak=Mathf.Max(peak,s.AudioMeterInformation.MasterPeakValue);
            return peak;
        }catch{Dispose();Error=true;sample=now+1;return peak=0;}
    }
}

// Infer a beat grid from the spacing of attacks in the render meter. A missed
// attack can span two or three beats, and off-beats need not reset the phase.
internal sealed class SongBeat
{
    const int Capacity=28;
    readonly float[] times=new float[Capacity],strengths=new float[Capacity],weights=new float[Capacity];
    int count;
    float clock,period=.55f,correction,previous,contrast,average,lastEstimate;
    internal float beats,confidence,accent;
    internal int Bpm=>(int)(60/period+.5f);
    internal bool Repeating=>count>=3&&clock-times[0]<.14f&&confidence>.22f;

    void Attack(float strength,float dt){
        count=Math.Min(count+1,Capacity);
        for(int i=count-1;i>0;i--){
            times[i]=times[i-1];strengths[i]=strengths[i-1];
        }
        // Sample times are quantised to frames. Use the middle of the interval
        // for the estimated attack rather than the end of the display frame.
        times[0]=clock-Mathf.Min(.035f,.5f*dt);
        strengths[0]=strength;
        accent=Mathf.Clamp01(strength*3);
        if(count<3)return;

        // Fit a repeating grid to several possible downbeats. A quiet offbeat
        // should neither reset the phase nor double the estimated tempo.
        float total=0,mean=0;
        for(int i=0;i<count;i++)mean+=strengths[i];
        mean/=count;
        for(int i=0;i<count;i++){
            float level=Mathf.Clamp(strengths[i]/mean,.22f,1.65f);
            weights[i]=(.45f+.55f*level*level)*Mathf.Exp(-.47f*(clock-times[i]));
            total+=weights[i];
        }
        float best=0,estimate=period,phase=0,evidence=0;
        for(int bpm=60;bpm<=190;bpm++){
            float p=60f/bpm;
            float tolerance=.13f+.036f/p;
            float bias=Mathf.Sqrt(p)*(1+.07f*confidence*Mathf.Clamp01(1-Mathf.Abs(period-p)/.07f));
            for(int j=0;j<Math.Min(count,4);j++){
                float score=0,residual=0;
                int matches=0;
                for(int i=0;i<count;i++){
                    float distance=(times[j]-times[i])/p;
                    float delta=distance-(int)(distance+(distance<0?-.5f:.5f));
                    float error=delta/tolerance;
                    if(Mathf.Abs(error)>=1)continue;
                    float fit=weights[i]*(1-error*error);
                    score+=fit;
                    residual+=delta*fit;
                    matches++;
                }
                if(matches<3||score*bias<=best)continue;
                best=score*bias;
                estimate=p;
                phase=(clock-times[j])/p+residual/score;
                evidence=Mathf.Clamp01((score/total-.48f)*2.3f);
            }
        }
        // Use the contrast between alternating accents only when both groups
        // repeat. This distinguishes slow strong/weak pairs from a fast pulse.
        if(estimate<=.50f&&count>=6){
            float even=0,odd=0;
            int nEven=0,nOdd=0;
            for(int i=0;i<Math.Min(16,count);i++){
                float cycles=(clock-times[i])/estimate-phase;
                int k=(int)(cycles+(cycles<0?-.5f:.5f));
                if(Mathf.Abs(cycles-k)>.22f)continue;
                if((k&1)==0){even+=strengths[i];nEven++;}
                else{odd+=strengths[i];nOdd++;}
            }
            if(nEven>=3&&nOdd>=3){
                even/=nEven;odd/=nOdd;
                if(Mathf.Min(even,odd)<.72f*Mathf.Max(even,odd)){
                    estimate*=2;phase=.5f*(phase+(odd>even?1:0));
                }
            }
        }
        if(best>0&&evidence<.9f){
            float subdivisions=0;
            for(int i=0;i<count;i++){
                float half=Mathf.Abs((clock-times[i])/estimate-phase);
                float error=Mathf.Abs(half-(int)half-.5f);
                float proximity=error/.14f;
                subdivisions+=weights[i]*Mathf.Max(0,1-proximity*proximity);
            }
            evidence=Mathf.Clamp01(evidence+1.25f*subdivisions/total);
        }
        // A new grid has to agree across successive onsets. Irregular sounds
        // often admit an excellent fit for just one three-attack window.
        if(lastEstimate>0){
            float delta=Mathf.Abs(estimate-lastEstimate)/lastEstimate;
            evidence*=1-.88f*Mathf.Clamp01((delta-.04f)/.095f);
        }
        lastEstimate=estimate;
        if(evidence>.24f){
            period+=(estimate-period)*(confidence<.28f?1:.50f);
            // Slew to the nearest beat. The hand path always moves forward.
            float distance=beats+dt/period-phase;
            correction=((int)(distance+(distance<0?-.5f:.5f))-distance)*.86f;
        }
        confidence+=.46f*(evidence-confidence);
    }
    internal void Step(float fast,float slow,float dt){
        clock+=dt;
        float age=count>0?clock-times[0]:10;
        if(age>2.15f*period)confidence*=Mathf.Exp(-2.8f*dt);
        if(age>2f){count=0;correction=0;clock=0;lastEstimate=0;}
        accent*=Mathf.Exp(-7.5f*dt);
        // Detect a new rise, not each frame of a loud sustained note.
        float rise=Mathf.Max(0,fast-previous);
        previous=fast;
        contrast=contrast*Mathf.Exp(-17*dt)+rise;
        average+=(contrast-average)*(1-Mathf.Exp(-2.1f*dt));
        if(age>.15f&&fast>slow+.042f&&contrast>Mathf.Max(.075f,average*1.55f)){
            Attack(contrast+(fast-slow)*.35f,dt);
            contrast=0;
        }
        else if(count>0&&age<.075f)
            strengths[0]=Mathf.Max(strengths[0],(fast-slow)*1.45f);
        float adjust=Mathf.Clamp(correction*4,-.48f,.48f)*dt/period;
        correction-=adjust;
        if(count>0||fast>.05f)beats+=Mathf.Lerp(1.15f,1/period,Mathf.Clamp01(confidence*2.5f))*dt+adjust;
    }
}

// A silent, opt-in motion preview. Values are scalar levels only. There is no
// sound source, sampled track, audio buffer, clip or external service.
internal sealed class SongDemo
{
    internal const float Duration=20;
    internal float elapsed;
    float incoming;
    internal bool Finished=>elapsed>=Duration||incoming>=.13f;
    internal bool Live=>incoming>=.13f;
    internal static float Peak(float t){
        if(t<0||t>=Duration||(t>=8&&t<9.25f))return 0;
        bool gentle=t<8;
        float beat=gentle?t*1.5f:(t-9.25f)*2.4f;
        float phase=beat-(int)beat;
        float tap=phase<.125f?1:!gentle&&phase>=.5f&&phase<.58f?.37f:0;
        float pad=gentle?.055f:.17f;
        return pad*(1.15f+.36f*Mathf.Sin(17*t)+.19f*Mathf.Sin(9*t))+tap*(gentle?.15f:.42f);
    }
    internal float Read(float live,float threshold,float dt){
        dt=Mathf.Clamp(dt,0,.10f);
        incoming=Mathf.Max(0,incoming+(live>Mathf.Clamp(threshold,.003f,.06f)?dt:-dt));
        float signal=Peak(elapsed);
        elapsed+=dt;
        return Finished?live:signal;
    }
}

internal sealed class SongMotion
{
    internal readonly SongBeat rhythm=new SongBeat();
    internal float stage,mouth,energy,pulse,syllable,roundness,spread,groove;
    internal float intensity,rest,blink,articulation;
    internal float delta;
    internal int frame;
    internal int range=1;
    internal int displayBpm;
    float hold,fast,slow,gain=.12f,onset,envelope,baseline,quiet,tempoHold,stable;
    float nextBlink=2.85f,blinkTime=1f;
    int blinkIndex;
    internal float Weight=>stage*stage*(3-2*stage);
    static float Follow(float a,float b,float rate,float dt)=>a+(b-a)*(1-Mathf.Exp(-rate*dt));
    void Expression(float dt){
        // Recover before the next phrase. Allow an avatar's own blink to take
        // precedence so the two never produce a rapid double blink.
        blinkTime+=dt;
        if(stage>.95f&&hold>0){
            nextBlink-=dt;
            if(nextBlink<=0||(nextBlink<1.1f&&rest>.12f)){
                blinkTime=0;
                nextBlink=4.4f+1.26f*Mathf.Sin(++blinkIndex*2.4f);
            }
        }
        float x=blinkTime<.075f?blinkTime/.075f:1-(blinkTime-.075f)/.135f;
        blink=Mathf.SmoothStep(0,1,x);
    }
    internal void AvatarBlink(){nextBlink=Mathf.Max(nextBlink,2.45f);blinkTime=1;blink=0;}
    internal void EndPreview(){hold=0;onset=0;}
    void Dynamics(float peak,float gate,float dt){
        envelope=Follow(envelope,peak,peak>envelope?5.5f:2.7f,dt);
        baseline=Follow(baseline,envelope,baseline<=0?100: .47f,dt);
        float rise=Mathf.Clamp((envelope-baseline)/Mathf.Max(.055f,baseline),-.7f,.7f);
        float speed=Mathf.Clamp01((rhythm.Bpm-72)/88f);
        float drive=.11f+.33f*energy+.41f*groove*speed+.15f*Mathf.Clamp01(envelope/.22f)+.50f*rise;
        // Change the target, not the current pose, when the user selects a range.
        if(range==0)drive*=.57f;
        if(range==2)drive=.26f+.85f*drive;
        intensity=Follow(intensity,Mathf.Clamp01(drive),drive>intensity?2.35f:1.65f,dt);
        // A quiet space between two beats is not necessarily a phrase break.
        quiet=peak>gate?0:quiet+dt;
        float grace=Mathf.Lerp(.31f,.9f*60/rhythm.Bpm,groove);
        float pause=Mathf.SmoothStep(0,1,(quiet-grace)/.53f);
        rest=Follow(rest,pause,pause>rest?7.5f:9f,dt);
        // Show stable tempo only, without changing the label at frame rate.
        stable=Mathf.Clamp(stable+(rhythm.confidence>.49f?dt:-2*dt),0,.6f);
        tempoHold-=dt;
        if(stable<=0||rest>.6f)displayBpm=0;
        else if(stable>.45f&&tempoHold<=0){
            if(Mathf.Abs(displayBpm-rhythm.Bpm)>1)displayBpm=rhythm.Bpm;
            tempoHold=.55f;
        }
    }
    internal void Step(float peak,float threshold,float dt){
        dt=Mathf.Clamp(dt,0,.1f);
        delta=dt;frame++;
        peak=Mathf.Clamp01(peak);
        float gate=Mathf.Clamp(threshold,.003f,.06f);
        // Keep the ordinary trigger for unstructured sounds. A quiet passage
        // can use a lower floor only after a regular beat has been established.
        float floor=Mathf.Min(gate,Mathf.Max(.02f,.10f*threshold));
        // Ignore brief UI clicks while allowing rests between sung phrases.
        onset=Mathf.Clamp(onset+(peak>gate?dt:-2*dt),0,.18f);
        gain=Follow(gain,Mathf.Max(.055f,peak),peak>gain?12:.72f,dt);
        float level=Mathf.Clamp01((peak-floor*.42f)/(gain*1.14f));
        fast=Follow(fast,level,level>fast?36:17,dt);
        slow=Follow(slow,level,3.5f,dt);
        rhythm.Step(fast,slow,dt);
        groove=Follow(groove,rhythm.confidence,4,dt);
        float activeGate=rhythm.confidence>.4f?floor:gate;
        if(peak>activeGate&&(hold>0||onset>=.18f||rhythm.Repeating))hold=1.55f;else hold=Mathf.Max(0,hold-dt);
        stage=Mathf.Clamp01(stage+(hold>0?1.42f:-1.12f)*dt);
        pulse=Follow(pulse,rhythm.accent,22,dt);
        energy=Follow(energy,slow,3.8f,dt);
        Dynamics(peak,activeGate,dt);
        Expression(dt);
        syllable+=dt*(10+11*fast+3*pulse+groove*2.5f);
        float shape=.74f+.14f*Mathf.Sin(syllable)+.10f*Mathf.Sin(.57f*syllable+1.5f);
        float voice=quiet>.095f?0:Mathf.Clamp01(fast*shape+.16f*pulse);
        mouth=Follow(mouth,voice,voice>mouth?30:23,dt);
        roundness=.225f+.17f*Mathf.Sin(syllable*.39f);
        spread=.215f+.15f*Mathf.Sin(syllable*.26f+.4f);
        articulation=.32f+.20f*Mathf.Sin(.48f*syllable+.6f);
    }
}

public static class TianyiSinging
{
    const string Pref="Tianyi.Performance.Sing.v1";
    const string RangePref="Tianyi.Performance.Range.v1";
    static int range=-1;
    static int mode=-1;
    static SongMeter meter;
    static SongMotion song;
    static SongDemo demo;
    static string paused;
    static SingerRig rig;
    static AvatarAnimatorController owner;
    static UniversalBlendshapes face;
    static bool failed;
    public static bool Enabled {
        get{if(mode<0)mode=PlayerPrefs.GetInt(Pref,0);return mode==1;}
    }
    internal static int Range {
        get{if(range<0)range=Mathf.Clamp(PlayerPrefs.GetInt(RangePref,1),0,2);return range;}
    }
    internal static bool SetRange(int next){
        if(next<0||next>2)return false;
        try{PlayerPrefs.SetInt(RangePref,next);PlayerPrefs.Save();}
        catch(Exception){return false;}
        range=next;
        return true;
    }
    internal static bool Trying=>demo!=null;
    internal static bool MayTry=>Enabled&&(Trying||(!OwnsBody&&owner&&owner.enableDancing&&
        face&&face.isActiveAndEnabled&&!failed&&paused==null));
    internal static void EndDemo(){
        if(demo==null)return;
        demo=null;song?.EndPreview();
    }
    internal static void ToggleDemo(){
        if(Trying){EndDemo();return;}
        if(!MayTry)return;
        song=new SongMotion();
        demo=new SongDemo();
    }
    internal static string Status {
        get{
            if(!Enabled)return "跟随音乐  ·  当前使用已保留的舞蹈";
            if(failed)return "未能绑定演唱动作，请检查人形骨骼";
            if(owner&&!owner.enableDancing)return "请先在托盘开启随音乐表演";
            if(!owner||!face||!face.isActiveAndEnabled)return "等待角色载入";
            if(paused!=null)return paused;
            if(Trying)return demo.elapsed<8?"试唱慢拍  ·  90 BPM":
                demo.elapsed<9.25f?"试唱停顿  ·  等待下一句":"试唱快拍  ·  144 BPM";
            if(meter!=null&&meter.Error)return "播放设备不可用，正在重试";
            if(song!=null&&song.stage>.05f){
                if(song.rest>.55f)return "音乐停顿  ·  等待下一句";
                return song.displayBpm>0?"正在演唱  ·  约 "+song.displayBpm+" BPM":"正在演唱  ·  正在听节奏";
            }
            return "等待音乐  ·  只读取播放音量";
        }
    }
    internal static bool SetMode(bool sing){
        int next=sing?1:0;
        try{PlayerPrefs.SetInt(Pref,next);PlayerPrefs.Save();}
        catch(Exception){return false;}
        mode=next;
        if(!sing)Reset();
        return true;
    }
    public static void Release(AvatarAnimatorController c){TianyiSkirt.Release(c);if(owner==c)Reset();}
    internal static bool OwnsBody=>!failed&&face&&face.isActiveAndEnabled&&song!=null&&song.stage>0;
    static void Reset(){
        rig?.Dispose();rig=null;
        meter?.Dispose();meter=null;
        owner=null;face=null;song=null;demo=null;paused=null;failed=false;
    }
    internal static void Frame(AvatarAnimatorController c,bool blocked){
        if(!Enabled)return;
        if(owner!=c||(rig!=null&&!rig.Matches(c.animator))){
            Reset();owner=c;
            song=new SongMotion();
        }
        rig?.Restore();
        var a=c.animator;
        if(!face||!face.isActiveAndEnabled){
            face=a?a.GetComponent<UniversalBlendshapes>():null;
            if(!face)face=c.GetComponent<UniversalBlendshapes>();
            if(!face)face=c.GetComponentInChildren<UniversalBlendshapes>(true);
        }
        paused=failed||!a||!a.runtimeAnimatorController?"等待角色载入":
            !c.enableDancing||blocked?"表演已暂停":
            c.isDragging||a.GetBool("isDragging")||(!TianyiDance.PlayerOpen&&Input.GetMouseButtonDown(0))?"松开角色后继续":
            a.GetBool("isSitting")||a.GetBool("isWindowSit")?"站起来后可以演唱":
            c.isDancing||a.GetBool("isCustomDancing")||a.GetBool("isWaitingForDancing")?"等待舞蹈结束":null;
        if(paused!=null||!face||!face.isActiveAndEnabled){
            EndDemo();
            if(meter!=null){meter.Dispose();meter=null;song=new SongMotion();}
            else if(song.stage>0)song=new SongMotion();
            rig?.Hide();
            return;
        }
        if(!TianyiDance.PlayerOpen)EndDemo();
        if(meter==null)meter=new SongMeter();
        Advance(meter.Read(c),c.SOUND_THRESHOLD,Time.unscaledDeltaTime);
    }
    static void Advance(float peak,float threshold,float dt){
        bool performing=song.stage>0;
        song.range=Range;
        if(Trying){
            peak=demo.Read(peak,threshold,dt);
            if(!demo.Finished)threshold=.02f;
            if(demo.Finished){
                if(demo.Live)demo=null;
                else EndDemo();
            }
        }
        song.Step(peak,threshold,dt);
        if(song.stage<=0){
            rig?.Hide();
            if(performing)song=new SongMotion();
        }
        else if(OwnsBody)rig?.FadeTracking(song.Weight);
    }
    public static void Perform(UniversalBlendshapes source){
        if(source!=face||!owner||song==null||failed)return;
        if(song.stage<=0){rig?.Hide();return;}
        try{
            if(rig==null)rig=new SingerRig(owner.animator);
            rig.Apply(song);
        }catch(Exception ex){
            failed=true;rig?.Dispose();rig=null;
            UnityEngine.Debug.LogWarning("Tianyi performance: "+ex.Message);
        }
    }
    public static float Vowel(float original,int i,UniversalBlendshapes source){
        if(source!=face||song==null||song.stage<=0||failed)return original;
        if(i==0){
            if(original>.06f) song.AvatarBlink();
            return Mathf.Max(original,song.Weight*song.blink);
        }
        if(i<8||i>12)return original;
        float w=Mathf.Clamp01(song.Weight*1.7f);
        float f=song.articulation;
        float share=i==8?1-song.roundness-song.spread:i==9?song.spread*(1-f):
            i==10?song.roundness*f:i==11?song.spread*f:song.roundness*(1-f);
        return original*(1-w)+share*song.mouth*w;
    }
}
