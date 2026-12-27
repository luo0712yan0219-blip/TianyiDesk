using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UniGLTF;
using UniVRM10;
using Springs=UniVRM10.FastSpringBones.FastSpringBoneService;
using H=UnityEngine.HumanBodyBones;

public static class SingSmoke {
    const BindingFlags Internal=BindingFlags.Static|BindingFlags.NonPublic;
    const BindingFlags Instance=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Rhythm(Type motion){
        var step=motion.GetMethod("Step",Instance);
        var m=Activator.CreateInstance(motion,true);
        var beat=motion.GetField("rhythm",Instance).GetValue(m);
        foreach(int bpm in new[]{80,120,160,90}){
            for(int i=0;i<500;i++){
                float phase=i*.02f*bpm/60f;
                float peak=phase-(int)phase<.13f?.32f:.061f;
                step.Invoke(m,new object[]{peak,.02f,.02f});
            }
            int measured=(int)beat.GetType().GetProperty("Bpm",Instance).GetValue(beat);
            float confidence=(float)beat.GetType().GetField("confidence",Instance).GetValue(beat);
            Need(Math.Abs(measured-bpm)<6&&confidence>.45f,"tempo "+bpm+" -> "+measured+" confidence "+confidence);
        }
        for(int i=0;i<160;i++)step.Invoke(m,new object[]{.23f,.02f,.02f});
        Need((float)beat.GetType().GetField("confidence",Instance).GetValue(beat)<.1f,"steady note relaxes pulse");
        for(int i=0;i<400;i++)step.Invoke(m,new object[]{i%25<3?.4f:i%25>=13&&i%25<16?.26f:.045f,.02f,.02f});
        int dense=(int)beat.GetType().GetProperty("Bpm",Instance).GetValue(beat);
        Need(Math.Abs(dense-120)<5&&(float)beat.GetType().GetField("confidence",Instance).GetValue(beat)>.4f,"eighth notes -> "+dense);
    }
    static void Need(bool pass,string label){
        if(!pass)throw new Exception("Failed "+label);
        Debug.Log("Singer test: "+label);
    }
    static void Pose(AvatarAnimatorController c,bool render){
        var a=c.animator;
        var face=c.GetComponent<UniversalBlendshapes>();
        Need(face,"expression driver");
        // DanceSmoke disables every MonoBehaviour to keep unrelated startup
        // scripts out of the test. The live pose pass needs this one enabled.
        if(!render)face.enabled=true;
        var type=typeof(TianyiSinging);
        var frame=type.GetMethod("Frame",Internal);
        c.isDancing=false;c.isDragging=false;
        if(!render){
            c.enableDancing=true;c.allowedApps.Clear();
            frame.Invoke(null,new object[]{c,false});
            var meter=type.GetField("meter",Internal).GetValue(null);
            Need(meter!=null&&!(bool)meter.GetType().GetProperty("Error").GetValue(meter),"Windows playback peak meter opened");
            TianyiSinging.Release(c);
        }
        c.enableDancing=false;
        frame.Invoke(null,new object[]{c,true});
        var vrm=a.GetComponentInParent<Vrm10Instance>();
        if(render){
            Need(vrm,"VRM expression binding");
            face=vrm.gameObject.AddComponent<UniversalBlendshapes>();
            type.GetField("face",Internal).SetValue(null,face);
            Springs.Instance.UpdateType=Springs.UpdateTypes.Manual;
            for(int k=0;k<75;k++){vrm.Runtime.Process();Springs.Instance.ManualUpdate(.02f);}
        }
        var late=typeof(UniversalBlendshapes).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic);
        var song=type.GetField("song",Internal).GetValue(null);
        var step=song.GetType().GetMethod("Step",BindingFlags.Instance|BindingFlags.NonPublic);
        if(!render)Rhythm(song.GetType());
        var rigField=type.GetField("rig",Internal);
        for(int k=0;k<14;k++)step.Invoke(song,new object[]{k<3?.42f:0,.02f,.02f});
        Need((float)song.GetType().GetField("stage",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(song)==0,"ignored short click");
        var hand=a.GetBoneTransform(H.RightHand);
        var head=a.GetBoneTransform(H.Head);
        float maxMouth=0,quiet=0;
        Transform mic=null;
        var hips=a.GetBoneTransform(H.Hips);
        var foot=a.GetBoneTransform(H.LeftFoot);
        var spine=a.GetBoneTransform(H.Spine);
        var left=a.GetBoneTransform(H.LeftHand);
        var tracking=a.GetComponent<AvatarMouseTracking>();
        if(!tracking)tracking=a.gameObject.AddComponent<AvatarMouseTracking>();
        tracking.headBlend=.7f;tracking.spineBlend=.6f;
        Vector3 anchor=Vector3.zero,start=Vector3.zero;
        float slide=0,range=0,jump=0;
        Vector3 previous=Vector3.zero;
        for(int i=0;i<660;i++){
            var rig=rigField.GetValue(null);
            if(rig!=null)rig.GetType().GetMethod("Restore",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(rig,null);
            a.Update(.02f);
            float peak=i<480?.18f+.14f*Mathf.Sin(.27f*i):0;
            step.Invoke(song,new object[]{peak,.02f,.02f});
            if(i==140){
                rig.GetType().GetMethod("FadeTracking",Instance).Invoke(rig,new object[]{1f});
                TianyiSinging.Perform(face);
                Need(tracking.headBlend==0&&tracking.spineBlend==0,"cursor body tracking suppressed");
                var p=hand.position;var q=left.position;var r=foot.position;
                rig.GetType().GetMethod("Restore",Instance).Invoke(rig,null);
                Need(tracking.headBlend==.7f&&tracking.spineBlend==.6f,"cursor tracking restored");
                var pos=hips.localPosition;var rot=spine.localRotation;
                hips.localPosition+=Vector3.right*.15f;
                spine.localRotation=Quaternion.AngleAxis(40,Vector3.up)*rot;
                TianyiSinging.Perform(face);
                Need(Vector3.Distance(p,hand.position)+Vector3.Distance(q,left.position)+Vector3.Distance(r,foot.position)<.0001f,"idle hip and spine excluded");
                rig.GetType().GetMethod("Restore",Instance).Invoke(rig,null);
                Need(Vector3.Distance(hips.localPosition,pos+Vector3.right*.15f)<.0001f,"underlying pose restored");
                hips.localPosition=pos;spine.localRotation=rot;
            }
            if(render){
                late.Invoke(face,null);
                vrm.Runtime.Process();
                Springs.Instance.ManualUpdate(.02f);
            }else TianyiSinging.Perform(face);
            float mouth=0;
            for(int vowel=8;vowel<=12;vowel++)mouth+=TianyiSinging.Vowel(0,vowel,face);
            if(mouth<0||mouth>1.001f)throw new Exception("unbounded mouth");
            if(i<180)maxMouth=Mathf.Max(maxMouth,mouth);
            if(i>=520)quiet=Mathf.Max(quiet,mouth);
            if(i==60){anchor=foot.position;start=left.position;}
            if(i>60&&i<480){
                slide=Mathf.Max(slide,Vector3.Distance(foot.position,anchor));
                range=Mathf.Max(range,Vector3.Distance(left.position,start));
                jump=Mathf.Max(jump,Vector3.Distance(left.position,previous));
            }
            previous=left.position;
            if(i==48){
                mic=hand.Find("Tianyi Vocal Mic");
                Need(mic&&mic.gameObject.activeInHierarchy,"grip active");
                Need(mic.GetComponentsInChildren<MeshRenderer>(true).Length>=6,"mic geometry");
                Debug.Log("Singer test: head "+head.position+" grille "+mic.TransformPoint(Vector3.up*.088f)+" mic "+mic.position);
            }
            if(i==513)Need(mic.gameObject.activeInHierarchy,"short gap held");
            if(render&&(i==52||i==136||i==98||i==210||i==380||i==425)){
                Debug.Log("Singer test: simulated mouth="+mouth+" wrist="+hand.position+" grip="+mic.position+" eyes="+a.GetBoneTransform(H.LeftEye).position);
                Capture(a,"pose-"+i+".png");
            }
        }
        Need(slide<.01f&&range>.16f,"foot drift "+slide+" gesture span "+range);
        Need(jump<.06f,"smooth wrist path max step "+jump);
        Need(maxMouth>.2f&&quiet<.03f,"vowels open and close");
        Need(!mic.gameObject.activeSelf,"mic lowered after silence");
        if(render){
            c.enableDancing=true;
            frame.Invoke(null,new object[]{c,false});
            Review(a,vrm,face,rigField.GetValue(null),mic);
            CheckIdles(c,face,vrm,rigField.GetValue(null),mic);
            type.GetField("song",Internal).SetValue(null,song);
        }
        c.enableDancing=true;
        for(int i=0;i<60;i++)step.Invoke(song,new object[]{.24f,.02f,.02f});
        Need(TianyiDance.Preview(c),"performer owns idle update");
        TianyiSinging.Perform(face);
        Need(mic.gameObject.activeSelf,"singing resumed");
        c.isDragging=true;
        Need(!TianyiDance.Preview(c)&&!mic.gameObject.activeSelf,"drag releases singing pose");
        c.isDragging=false;
        TianyiSinging.Release(c);
        if(!render)face.enabled=false;
    }
    static float Angle(Vector3 before,Vector3 after){
        return (float)(57.2957795*Math.Acos(Mathf.Clamp(Vector3.Dot(before,after),-1,1)));
    }
    static void CheckIdles(AvatarAnimatorController c,UniversalBlendshapes face,Vrm10Instance vrm,object rig,Transform mic){
        var a=c.animator;
        var type=typeof(TianyiSinging);
        var current=type.GetField("song",Internal);
        var motion=current.FieldType;
        var restore=rig.GetType().GetMethod("Restore",Instance);
        var step=motion.GetMethod("Step",Instance);
        var late=typeof(UniversalBlendshapes).GetMethod("LateUpdate",Instance);
        var idle=Animator.StringToHash("IdleIndex");
        var prev=a.GetFloat(idle);
        var wrist=a.GetBoneTransform(H.LeftHand);
        var hand=a.GetBoneTransform(H.RightHand);
        var head=a.GetBoneTransform(H.Head);
        var left=new Vector3[20];var right=new Vector3[20];var top=new Vector3[20];
        var eyeL=a.GetBoneTransform(H.LeftEye);var eyeR=a.GetBoneTransform(H.RightEye);
        float clearance=1f;
        float drift=0,maxMove=0,maxAngle=0;
        var clips=new System.Collections.Generic.HashSet<string>();
        var view=new ReviewCamera(a);
        int worst=0;
        for(int i=0;i<c.totalIdleAnimations;i++){
            restore.Invoke(rig,null);
            a.SetFloat(idle,i);a.SetFloat("isFemale",1);a.SetFloat("isMale",0);
            for(int k=0;k<16;k++)a.Update(.075f);
            var names=a.GetCurrentAnimatorClipInfo(0);
            foreach(var clip in names)clips.Add(clip.clip.name);
            var song=Activator.CreateInstance(motion,true);
            current.SetValue(null,song);
            Vector3 p=wrist.position,q=hand.position,d=wrist.up;
            for(int j=0;j<80;j++){
                restore.Invoke(rig,null);a.Update(.02f);
                step.Invoke(song,new object[]{.26f+.13f*Mathf.Sin(j*.24f),c.SOUND_THRESHOLD,.02f});
                late.Invoke(face,null);
                vrm.Runtime.Process();Springs.Instance.ManualUpdate(.02f);
                if(j>8){
                    float speed=Mathf.Max(Vector3.Distance(p,wrist.position),Vector3.Distance(q,hand.position));
                    if(speed>maxMove){maxMove=speed;worst=i;}
                    maxAngle=Mathf.Max(maxAngle,Angle(d,wrist.up));
                }
                if(j==26)view.Render("idle-"+i+".png");
                if(j>=9&&mic.gameObject.activeSelf&&mic.lossyScale.y>.45f){
                    var grille=mic.TransformPoint(Vector3.up*.088f);
                    clearance=Mathf.Min(clearance,Mathf.Min(Vector3.Distance(grille,eyeL.position),Vector3.Distance(grille,eyeR.position)));
                }
                p=wrist.position;q=hand.position;d=wrist.up;
                if(j<60)continue;
                int ix=j-60;
                if(i==0){left[ix]=p;right[ix]=q;top[ix]=head.position;}
                drift=Mathf.Max(drift,Vector3.Distance(p,left[ix])+Vector3.Distance(q,right[ix])+Vector3.Distance(head.position,top[ix]));
            }
        }
        view.Close();restore.Invoke(rig,null);
        a.SetFloat(idle,prev);a.Update(.02f);
        Debug.Log("Singer test: idle sweep "+c.totalIdleAnimations+" entries "+clips.Count+" distinct clips, max deviation "+drift+" wrist move "+maxMove+" at "+worst+" angle "+maxAngle);
        Need(clips.Count>1&&drift<.001f&&mic.gameObject.activeSelf,"identical singing pose across idle slots");
        Need(clearance>.06f,"mic clears eyes by "+clearance);
        Need(maxMove<.065f&&maxAngle<24,"idle entry continuity");
    }
    // Use the application's character, tracking pass, expressions and spring
    // solver in a fixed camera. Input consists of silent synthetic peaks only.
    static void Review(Animator a,Vrm10Instance vrm,UniversalBlendshapes face,object rig,Transform mic){
        var type=typeof(TianyiSinging);
        var toggle=type.GetMethod("ToggleDemo",Internal);
        var demo=type.GetField("demo",Internal);
        var current=type.GetField("song",Internal);
        var advance=type.GetMethod("Advance",Internal);
        var restore=rig.GetType().GetMethod("Restore",Instance);
        var late=typeof(UniversalBlendshapes).GetMethod("LateUpdate",Instance);
        var left=a.GetBoneTransform(H.LeftHand);
        var right=a.GetBoneTransform(H.RightHand);
        var footL=a.GetBoneTransform(H.LeftFoot);var footR=a.GetBoneTransform(H.RightFoot);
        var head=a.GetBoneTransform(H.Head);
        var l=left.up;var r=right.up;var lateral=left.right;
        float spin=0,spinR=0,move=0,slide=0,minHead=10,highest=0,lowest=0;
        int at=0,blinks=0;
        var last=left.position;
        var fl=footL.position;var fr=footR.position;
        bool movie=Array.IndexOf(Environment.GetCommandLineArgs(),"-singMovie")>=0;
        if(movie)Directory.CreateDirectory("SongFrames");
        var view=new ReviewCamera(a);
        float loud=0,soft=0;
        int nSoft=0,nLoud=0;
        float maximum=0;
        for(int i=0;i<1250;i++){
            float t=i/50f;
            restore.Invoke(rig,null);
            a.Update(.02f);
            if(i==50){
                toggle.Invoke(null,null);
                Need(demo.GetValue(null)!=null,"silent preview started");
            }
            advance.Invoke(null,new object[]{0f,.2f,.02f});
            var song=current.GetValue(null);
            late.Invoke(face,null);vrm.Runtime.Process();Springs.Instance.ManualUpdate(.02f);
            float stage=(float)song.GetType().GetField("stage",Instance).GetValue(song);
            float intensity=(float)song.GetType().GetField("intensity",Instance).GetValue(song);
            if(t>4&&t<8.9f){soft+=intensity;nSoft++;}
            if(t>16&&t<21.4f){loud+=intensity;nLoud++;}
            if(i==110){fl=footL.position;fr=footR.position;}
            if(i>110&&i<1048){
                if(stage<.999f)throw new Exception("unexpected break at "+i);
                float d=Mathf.Max(Angle(l,left.up),Angle(lateral,left.right));
                if(d>spin){spin=d;at=i;}
                spinR=Mathf.Max(spinR,Angle(r,right.up));
                move=Mathf.Max(move,Vector3.Distance(last,left.position));
                slide=Mathf.Max(slide,Mathf.Max(Vector3.Distance(fl,footL.position),Vector3.Distance(fr,footR.position)));
                float grille=(mic.TransformPoint(Vector3.up*.088f)-head.position).y;
                minHead=Mathf.Min(minHead,Vector3.Distance(head.position,mic.TransformPoint(Vector3.up*.088f)));
                highest=Mathf.Max(highest,grille);lowest=Mathf.Min(lowest,grille);
                if(TianyiSinging.Vowel(0,0,face)>.75f)blinks++;
            }
            if(i>1&&stage<1&&stage>0)maximum=Mathf.Max(maximum,Angle(l,left.up));
            if(i==496)Need(mic.gameObject.activeSelf&&TianyiSinging.Vowel(0,8,face)<.01f,"mic held and mouth closed in rest");
            if(i==375||i==990){
                int expected=i==375?90:144;
                int bpm=(int)song.GetType().GetField("displayBpm",Instance).GetValue(song);
                Need(Math.Abs(expected-bpm)<5,"detected demo tempo "+bpm);
            }
            if(i==1249)Need(demo.GetValue(null)==null&&!mic.gameObject.activeSelf&&stage==0,"preview ends and returns to idle");
            l=left.up;r=right.up;lateral=left.right;last=left.position;
            if(movie) view.Render("SongFrames/song-"+i.ToString("0000")+".png");
            if((i>=50&&i<=100&&i%5==0)||(i>=1040&&i<=1100&&i%5==0)||i==64||i==96||i==230||i==267||i==420||i==499||i==698||i==759||i==817||i==892||i==1017||i==1170)
                view.Render("review-"+i+".png");
            if(i==230||i==499||i==759||i==892)view.Render("side-"+i+".png",true);
        }
        view.Close();
        Debug.Log("Singer test: review spin "+spin+" at "+at+" mic wrist "+spinR+" transition "+maximum+" step "+move+" foot slide "+slide);
        Debug.Log("Singer test: grille to head "+minHead+" height "+lowest+" to "+highest+" blink frames "+blinks);
        Need(loud/nLoud>soft/nSoft+.09f,"expressiveness soft "+soft/nSoft+" strong "+loud/nLoud);
        Need(slide<.008f&&move<.06f&&blinks>0,"continuous motion with planted feet and blinks");
        Need(spin<8&&spinR<10&&maximum<16,"wrist continuity incl. entry/exit");
        toggle.Invoke(null,null);
        for(int i=0;i<70;i++)advance.Invoke(null,new object[]{0f,.02f,.02f});
        toggle.Invoke(null,null);
        for(int i=0;i<52;i++)advance.Invoke(null,new object[]{0f,.02f,.02f});
        Need(demo.GetValue(null)==null&&!(bool)type.GetProperty("OwnsBody",Internal).GetValue(null),"preview cancellation releases pose");
        toggle.Invoke(null,null);
        for(int i=0;i<80;i++)advance.Invoke(null,new object[]{i<63?0f:.25f,.02f,.02f});
        Need(demo.GetValue(null)==null&&(bool)type.GetProperty("OwnsBody",Internal).GetValue(null),"real playback takes over without dropping pose");
    }
    sealed class ReviewCamera{
        Camera cam;
        Light key;
        RenderTexture rt;
        Texture2D tex;
        SkinnedMeshRenderer[] skins;
        readonly Vector3 center=new Vector3(0,.8f,0);
        public ReviewCamera(Animator a){
            skins=a.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach(var skin in skins)skin.updateWhenOffscreen=true;
            cam=new GameObject("Review").AddComponent<Camera>();
            cam.enabled=false;cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.135f,.214f,.321f,1);
            cam.nearClipPlane=.03f;cam.farClipPlane=10;cam.fieldOfView=32;
            key=new GameObject("Review light").AddComponent<Light>();
            key.transform.position=new Vector3(-.7f,1.93f,1.12f);
            key.intensity=1.15f;key.color=Color.white;
            rt=RenderTexture.GetTemporary(800,1000,24);
            tex=new Texture2D(800,1000,TextureFormat.RGBA32,false);
            cam.targetTexture=rt;
        }
        public void Render(string file,bool side=false){
            foreach(var skin in skins){skin.enabled=false;skin.enabled=true;}
            cam.transform.position=center+(side?new Vector3(-2.77f,.22f,1.33f):new Vector3(0,.15f,3.10f));
            cam.transform.rotation=Quaternion.LookRotation(center-cam.transform.position,Vector3.up);
            cam.Render();RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,800,1000),0,0);tex.Apply(false,false);
            File.WriteAllBytes(file,ImageConversion.EncodeToPNG(tex));
            RenderTexture.active=null;
        }
        public void Close(){
            cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
            key.enabled=false;UnityEngine.Object.Destroy(tex);
        }
    }
    static void Capture(Animator a,string file){
        var head=a.GetBoneTransform(H.Head);
        var r=a.GetBoneTransform(H.RightUpperArm).position-a.GetBoneTransform(H.LeftUpperArm).position;
        var f=Vector3.Cross(r,Vector3.up).normalized;
        foreach(var skin in a.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            skin.updateWhenOffscreen=true;skin.enabled=false;skin.enabled=true;
            if(skin.sharedMesh.blendShapeCount>21){
                Debug.Log("Singer test: actual open="+skin.GetBlendShapeWeight(11));
                Need(skin.GetBlendShapeWeight(11)>0,"driven mouth shape");
            }
        }
        var camera=new GameObject("Test camera").AddComponent<Camera>();
        camera.enabled=false;
        bool full=file=="pose-380.png";
        var center=head.position-Vector3.up*(full?.63f:.16f);
        camera.transform.position=center+f*(full?2.85f:1.60f);
        camera.transform.rotation=Quaternion.LookRotation(center-camera.transform.position,Vector3.up);
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.24f,.31f,.4f,1);
        camera.nearClipPlane=.03f;camera.farClipPlane=10;camera.fieldOfView=38;
        var light=new GameObject("Key").AddComponent<Light>();
        light.transform.position=head.position+f+Vector3.up*.42f-r.normalized*.45f;
        light.intensity=1.15f;light.color=Color.white;
        var rt=RenderTexture.GetTemporary(720,720,24);
        camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
        var tex=new Texture2D(720,720,TextureFormat.RGBA32,false);
        tex.ReadPixels(new Rect(0,0,720,720),0,0);tex.Apply(false,false);
        File.WriteAllBytes(file,ImageConversion.EncodeToPNG(tex));
        RenderTexture.active=null;camera.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
        light.enabled=false;
    }
    public static void Test(AvatarAnimatorController c){
        var old=c.animator;
        Pose(c,false);
        const string path=@"local-models\character.vrm";
        if(!File.Exists(path))return;
        using var data=new GlbBinaryParser(File.ReadAllBytes(path),path).Parse();
        using var importer=new Vrm10Importer(Vrm10Data.Parse(data));
        var loaded=importer.LoadAsync(new ImmediateCaller()).GetAwaiter().GetResult();
        foreach(var skin in loaded.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.enabled=true;
        var avatar=loaded.Root.GetComponentInChildren<Animator>(true);
        Need(avatar&&avatar.isHuman,"VRM loaded");
        avatar.runtimeAnimatorController=old.runtimeAnimatorController;
        avatar.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        avatar.Rebind();avatar.Update(.04f);
        for(int i=0;i<310;i++)avatar.Update(.04f);
        foreach(var skin in c.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.enabled=false;
        c.animator=avatar;
        Pose(c,true);
        c.animator=old;
        loaded.Root.SetActive(false);
    }
}
