using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UniGLTF;
using UniVRM10;
using Springs=UniVRM10.FastSpringBones.FastSpringBoneService;
using H=UnityEngine.HumanBodyBones;

public static class ChatSmoke {
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern void ExitProcess(uint code);
    static readonly string[] args=Environment.GetCommandLineArgs();
    static bool Flag(string flag)=>Array.IndexOf(args,flag)>=0;
    static readonly bool control=Flag("-baseline");
    static string dir;
    static Animator a;
    static Vrm10Instance vrm;
    static Transform l,r,kl,kr;
    static SkinnedMeshRenderer skin;
    static Mesh mesh;
    static float scale;
    static Camera cam;
    static Texture2D tex;
    static Action<float,bool> tick;
    static void Log(string m)=>Debug.Log("Skirt: "+m);
    static void Need(bool pass,string name){if(!pass)throw new Exception(name);}
    static void Draw(string name,bool side=false){
        var mid=(l.position+r.position)*.5f;
        var dirView=side?new Vector3(-1.1f,.29f,.71f):new Vector3(0,.14f,1.3f);
        cam.transform.position=mid+scale*dirView;
        cam.transform.rotation=Quaternion.LookRotation(mid-cam.transform.position,Vector3.up);
        skin.enabled=false;skin.enabled=true;
        cam.Render();RenderTexture.active=cam.targetTexture;
        tex.ReadPixels(new Rect(0,0,540,460),0,0);tex.Apply(false,false);
        File.WriteAllBytes(dir+"/"+name+(side?"-side":"")+".png",ImageConversion.EncodeToPNG(tex));
        RenderTexture.active=null;
    }
    static void WriteVec(BinaryWriter writer,Vector3 p){writer.Write(p.x);writer.Write(p.y);writer.Write(p.z);}
    static void MeshSetup(){
        var materials=skin.sharedMaterials;
        var names=new List<string>();
        for(int m=0;m<materials.Length;m++){
            string name=materials[m].name;
            names.Add(name);
            if(name=="skirt"||name=="leg"||name=="clothes1"||name=="stockings"||name=="body"||name=="body_full"){
                var tris=skin.sharedMesh.GetTriangles(m);
                using var writer=new BinaryWriter(File.Create(dir+"/"+name+".tri"));
                foreach(int i in tris)writer.Write(i);
            }
        }
        Log("mesh "+string.Join(" ",names));
    }
    static void Record(string name,bool render){
        if(render&&!Flag("-noShots")){Draw(name);Draw(name,true);}
        skin.BakeMesh(mesh);
        var vertices=mesh.vertices;
        using var writer=new BinaryWriter(File.Create(dir+"/"+name+".xyz"));
        var mid=(l.position+r.position)*.5f;
        foreach(var t in new[]{l,r,kl,kr})WriteVec(writer,(t.position-mid)/scale);
        var origin=skin.transform.position-mid;
        var rot=skin.transform.rotation;
        foreach(var p in vertices)WriteVec(writer,(origin+rot*p)/scale);
    }
    static void Step(bool drag=false){
        const float dt=1f/50f;
        a.Update(dt); vrm.Runtime.Process();
        Springs.Instance.ManualUpdate(dt);
        tick?.Invoke(dt,drag);
    }
    static void TestHook(){
        var c=Resources.FindObjectsOfTypeAll<AvatarAnimatorController>()[0];
        c.gameObject.SetActive(false);
        foreach(var script in c.GetComponentsInChildren<MonoBehaviour>(true))if(script)script.enabled=false;
        c.transform.SetParent(new GameObject("Isolated").transform,false);
        c.gameObject.SetActive(true);
        c.animator=a;
        var type=typeof(TianyiSkin).Assembly.GetType("TianyiSkirt");
        var flags=BindingFlags.Static|BindingFlags.NonPublic;
        var live=(System.Collections.IDictionary)type.GetField("active",flags).GetValue(null);
        type.GetMethod("Track",flags).Invoke(null,new object[]{c});
        var solver=live[c];
        Need(solver!=null,"no live solver");
        var frame=type.GetField("lastFrame",BindingFlags.Instance|BindingFlags.NonPublic);
        Canvas.ForceUpdateCanvases();
        Need((int)frame.GetValue(solver)==Time.frameCount,"post-spring callback");
        type.GetMethod("Track",flags).Invoke(null,new object[]{c});
        Need(live[c]==solver,"no duplicate binding");
        TianyiSinging.Release(c);
        Need(!live.Contains(c),"release on model unload");
        c.gameObject.SetActive(false);
        Log("Hook installed, invoked once and released");
    }
    static void RunAvatar(){
        var original=Resources.FindObjectsOfTypeAll<AvatarAnimatorController>()[0].animator;
        string path=@"local-models\"+(Flag("-alt")?"洛天依":Flag("-alt1")?"未命名1":"未命名")+".vrm";
        using var data=new GlbBinaryParser(File.ReadAllBytes(path),path).Parse();
        using var importer=new Vrm10Importer(Vrm10Data.Parse(data));
        var loaded=importer.LoadAsync(new ImmediateCaller()).GetAwaiter().GetResult();
        scale=Flag("-fullScale")?1f:Flag("-tiny")?.35f:.68f;
        loaded.Root.transform.localScale=Vector3.one*scale;
        a=loaded.Root.GetComponentInChildren<Animator>(true);
        a.runtimeAnimatorController=original.runtimeAnimatorController;a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        vrm=a.GetComponentInParent<Vrm10Instance>();
        Springs.Instance.UpdateType=Springs.UpdateTypes.Manual;
        foreach(var s in a.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            s.enabled=true;s.updateWhenOffscreen=true;
            if(!skin||s.sharedMesh.subMeshCount>skin.sharedMesh.subMeshCount)skin=s;
        }
        l=a.GetBoneTransform(H.LeftUpperLeg);r=a.GetBoneTransform(H.RightUpperLeg);
        kl=a.GetBoneTransform(H.LeftLowerLeg);kr=a.GetBoneTransform(H.RightLowerLeg);
        dir=control?"skirt-original":"skirt-fixed";
        if(Flag("-sweep"))dir+="-sweep";
        if(Flag("-seats"))dir+="-seats";
        if(Flag("-fullScale"))dir+="-1";if(Flag("-tiny"))dir+="-035";if(Flag("-alt"))dir+="-alt";if(Flag("-alt1"))dir+="-alt1";
        Directory.CreateDirectory(dir);
        mesh=new Mesh();
        MeshSetup();
        Log("hip "+l.name+" "+l.position+" knee "+kl.name+" "+kl.position+" scale "+a.transform.lossyScale);
        foreach(var s in vrm.SpringBone.Springs){
            if(s.Joints.Count==0||!s.Joints[0].name.StartsWith("Skirt_0_0"))continue;
            var t=s.Joints[0].transform;
            Log("root "+t.name+" "+t.position+" mid "+t.GetChild(0).position+" hem "+t.GetChild(0).GetChild(0).position+" joints "+s.Joints.Count);
        }
        if(!control){
            var physics=typeof(TianyiSkin).Assembly.GetType("TianyiSkirt");
            var solver=physics.GetMethod("Bind",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{a});
            Need(solver!=null,"skirt not matched");
            tick=(Action<float,bool>)Delegate.CreateDelegate(typeof(Action<float,bool>),solver,physics.GetMethod("Step",BindingFlags.Instance|BindingFlags.NonPublic));
        }
        var key=new GameObject("Key").AddComponent<Light>();
        key.transform.position=new Vector3(-.7f,1.93f,1.12f);key.intensity=1.15f;key.color=Color.white;
        cam=new GameObject("Test").AddComponent<Camera>();cam.enabled=false;cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.14f,.21f,.32f,1);cam.nearClipPlane=.03f;cam.farClipPlane=10;cam.fieldOfView=26;
        cam.targetTexture=RenderTexture.GetTemporary(540,460,24);
        tex=new Texture2D(540,460,TextureFormat.RGBA32,false);
        a.Rebind();a.Update(.04f);
        a.SetFloat("isFemale",1);a.SetFloat("isMale",0);
        for(int i=0;i<180;i++)Step();
        if(!control)TestHook();
        a.CrossFadeInFixedTime("Base Layer.Idle",.18f,0);
        for(int i=0;i<65;i++)Step();
        if(Flag("-sweep")||Flag("-seats")){
            for(int j=0;j<4;j++){
                a.SetFloat("WindowSitIndex",j);a.SetBool("isWindowSit",true);
                a.CrossFadeInFixedTime("Base Layer.WindowSit",.12f,0);
                for(int i=0;i<110;i++){
                    Step();
                    if(i==19||i==42||i==94)Record("Window"+(j*100+i),i==94);
                }
                var clips=a.GetCurrentAnimatorClipInfo(0);
                Need(clips.Length>0&&a.GetCurrentAnimatorStateInfo(0).IsName("WindowSit"),"window sit "+j);
                Log("Window"+j+" "+clips[0].clip.name);
                if(j==0&&Flag("-seats")){
                    foreach(var spring in vrm.SpringBone.Springs){
                        if(spring.Joints.Count<1||!spring.Joints[0].name.StartsWith("Skirt_0_"))continue;
                        var t=spring.Joints[0].transform;
                        var m=t.GetChild(0);var e=m.GetChild(0);var mid=(l.position+r.position)*.5f;
                        Log(t.name+" "+((t.position-mid)/scale)+" "+((m.position-mid)/scale)+" "+((e.position-mid)/scale));
                    }
                }
                a.SetBool("isWindowSit",false);for(int i=0;i<60;i++)Step();
            }
            if(Flag("-seats")){Log("PASS "+dir);return;}
            for(int j=0;j<13;j++){
                a.SetBool("isDancing",true);a.SetFloat("DanceIndex",j);a.CrossFadeInFixedTime("Base Layer.Dance",.15f,0);
                float peak=-2f;
                for(int i=0;i<170;i++){
                    Step();
                    if(i==14||i==50||i==90||i==154)Record("Dance"+(j*1000+i),false);
                    float h=Mathf.Max((kl.position-l.position).y,(kr.position-r.position).y)/scale;
                    if(h>peak){
                        peak=h;
                        if(!Flag("-noShots")&&i%4==0)Draw("lift"+j);
                    }
                }
                var clips=a.GetCurrentAnimatorClipInfo(0);
                if(clips.Length>0)Log("Dance"+j+" "+clips[0].clip.name+" knee "+peak);
            }
            Log("PASS "+dir);return;
        }
        Need(a.GetCurrentAnimatorStateInfo(0).IsName("Idle"),"idle state");
        Record("idle",true);
        foreach(var mode in new[]{"isDragging","isSitting","isDancing"}){
            string tag=mode.Substring(2);
            a.SetBool(mode,true);
            if(mode=="isDancing"){a.SetFloat("DanceIndex",3);a.CrossFadeInFixedTime("Base Layer.Dance",.1f,0);}
            for(int i=0;i<140;i++){
                bool drag=mode=="isDragging";
                if(drag){
                    float t=Mathf.Clamp01((i-22)/15f);
                    float u=Mathf.Clamp01((i-45)/9f);
                    a.transform.localPosition=scale*new Vector3(.38f*(t-u),.55f*(t-u),0);
                }
                Step(drag);
                if(i==30||i==60||i==118){
                    var clips=a.GetCurrentAnimatorClipInfo(0);
                    Log(tag+i+" "+(clips.Length>0?clips[0].clip.name:"none")+" knee "+(kl.position-l.position)/scale);
                }
                if(i==12||i==30||i==37||i==45||i==52||i==60||i==90||i==118||(drag&&i<65&&i%3==0))
                    Record(tag+i,i==37||i==60||i==118);
            }
            a.SetBool(mode,false);
            for(int i=0;i<70;i++){
                Step();
                if(i==9||i==65||(mode=="isDragging"&&i<36&&i%3==0))Record(tag+"-out"+i,i==9&&mode=="isDragging");
            }
        }
        Log("PASS "+dir);
    }
    public static void Run(){
        uint code=2;
        try{RunAvatar();code=0;}catch(Exception e){Debug.LogError("Skirt: FAIL "+e);}
        ExitProcess(code);
    }
}
