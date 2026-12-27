using System;
using System.Collections.Generic;
using UnityEngine;
using UniVRM10;
using H=UnityEngine.HumanBodyBones;

// V4's hem nodes aren't in its two-entry VRM springs. Constrain the two
// weighted links in a final pose pass, without editing the shared VRM asset,
// spring buffers, or the MMD collider groups also used by ribbons and hair.
internal sealed class TianyiSkirt
{
    const int Count=16;
    static readonly Dictionary<AvatarAnimatorController,TianyiSkirt> active=new Dictionary<AvatarAnimatorController,TianyiSkirt>();
    AvatarAnimatorController owner;
    Animator animator;
    int lastFrame=-1;
    internal static void Track(AvatarAnimatorController c){
        if(!c||!c.animator||!c.gameObject.activeInHierarchy||active.ContainsKey(c))return;
        TianyiSkirt skirt=null;
        try{skirt=Bind(c.animator);}
        catch(Exception ex){Debug.LogWarning("Tianyi skirt: "+ex.Message);}
        active.Add(c,skirt);
        if(skirt==null)return;
        skirt.owner=c;
        // Unity calls this after UniVRM has completed its LateUpdate jobs.
        Canvas.preWillRenderCanvases+=skirt.Draw;
        Debug.Log("Tianyi skirt: fitted 16 panels to V4 leg colliders");
    }
    internal static void Release(AvatarAnimatorController c){
        if(!active.TryGetValue(c,out var skirt))return;
        active.Remove(c);
        if(skirt!=null)Canvas.preWillRenderCanvases-=skirt.Draw;
    }
    void Draw(){
        if(!owner||!animator||owner.animator!=animator||!animator.isActiveAndEnabled){
            Release(owner);return;
        }
        if(lastFrame==Time.frameCount)return;
        lastFrame=Time.frameCount;
        try{Step(Time.deltaTime,owner.isDragging||animator.GetBool("isDragging"));}
        catch(Exception ex){
            Canvas.preWillRenderCanvases-=Draw;
            Debug.LogWarning("Tianyi skirt: "+ex.Message);
        }
    }

    sealed class Link{
        public Transform bone,tip;
        public Quaternion bind;
        public Vector3 axis,direction,velocity,goal;
        public float stiffness,drag,gravity;
        public Vector3 gravityDir;
        public void Integrate(Vector3 target,float dt,bool reset,float lift,float rate){
            target=target.normalized;
            if(reset){direction=target;velocity=Vector3.zero;return;}
            float w=rate*Mathf.Sqrt(stiffness)*(1+.13f*lift);
            float damping=.60f+.4f*drag+.19f*lift;
            float k=w*w*dt;
            velocity=(velocity+(target-direction)*k)/(1+2*damping*w*dt+k*dt);
            direction=(direction+velocity*dt).normalized;
            velocity-=direction*Vector3.Dot(velocity,direction);
        }
        public void Apply(Quaternion rest,Vector3 solved){
            if(Vector3.Dot(direction,solved)<.99995f)velocity*=.52f;
            direction=solved;
            bone.rotation=Quaternion.FromToRotation(rest*axis,direction)*rest;
        }
    }
    readonly Link[] upper=new Link[Count],hem=new Link[Count];
    readonly Vector3[] radial=new Vector3[Count],roots=new Vector3[Count],outward=new Vector3[Count];
    Transform waist,left,right,leftKnee,rightKnee;
    Quaternion restInverse;
    float lift;
    bool started;

    internal static TianyiSkirt Bind(Animator a){
        var vrm=a.GetComponentInParent<Vrm10Instance>();
        if(!vrm||!a.isHuman||vrm.SpringBone==null)return null;
        var s=new TianyiSkirt{animator=a,left=a.GetBoneTransform(H.LeftUpperLeg),right=a.GetBoneTransform(H.RightUpperLeg),
            leftKnee=a.GetBoneTransform(H.LeftLowerLeg),rightKnee=a.GetBoneTransform(H.RightLowerLeg)};
        if(!s.left||!s.right||!s.leftKnee||!s.rightKnee)return null;
        var states=vrm.DefaultTransformStates;
        int found=0;
        foreach(var spring in vrm.SpringBone.Springs){
            if(spring.Joints.Count!=2)continue;
            var j=spring.Joints[0];var k=spring.Joints[1];
            if(!j||!k||!j.name.StartsWith("Skirt_0_",StringComparison.Ordinal))continue;
            string suffix=j.name.Substring(8);
            const string marker="_springBone";
            if(suffix.EndsWith(marker,StringComparison.Ordinal))suffix=suffix.Substring(0,suffix.Length-marker.Length);
            if(!int.TryParse(suffix,out int i)||i<0||i>=Count||s.upper[i]!=null)return null;
            var t=j.transform;var m=k.transform;
            if(!t.parent||t.parent.name!="LowerBody"||m.parent!=t||m.name.Replace(marker,"")!="Skirt_1_"+i||m.childCount!=1)return null;
            var end=m.GetChild(0);
            if(end.name.Replace(marker,"")!="Skirt_2_"+i||!states.ContainsKey(t)||!states.ContainsKey(m))return null;
            if(s.waist&&s.waist!=t.parent)return null;
            s.waist=t.parent;
            Link Make(VRM10SpringBoneJoint joint,Transform tip)=>new Link{
                bone=joint.transform,tip=tip,bind=states[joint.transform].LocalRotation,axis=tip.localPosition.normalized,
                stiffness=Mathf.Clamp(joint.m_stiffnessForce,.6f,2f),drag=Mathf.Clamp01(joint.m_dragForce),
                gravity=Mathf.Clamp(joint.m_gravityPower,0f,1.5f),gravityDir=joint.m_gravityDir.normalized};
            s.upper[i]=Make(j,m);s.hem[i]=Make(k,end);
            found++;
        }
        if(found!=Count||!states.TryGetValue(s.waist,out var basePose))return null;
        s.restInverse=Quaternion.Inverse(basePose.Rotation);
        for(int i=0;i<Count;i++){
            float angle=i*(6.283185307f/Count);
            s.radial[i]=new Vector3(-Mathf.Sin(angle),0,Mathf.Cos(angle));
        }
        return s;
    }

    // A tapered capsule is evaluated in thigh-length units. Rotate the
    // outward contact normal with the leg, so a fast knee can't switch
    // a front pleat to the back side of the same collider in a single frame.
    struct Leg{
        public Vector3 hip,axis;
        public Quaternion rotation;
        public Leg(Vector3 start,Vector3 end,Vector3 down){
            hip=start;axis=(end-start).normalized;rotation=Quaternion.FromToRotation(down,axis);
        }
        // A bent thigh can cut through the middle of a long pleat even
        // when both endpoints are outside. Resolve the closest point on
        // the segment against the rounded hip end and the tapered shaft.
        public Vector3 Sweep(Vector3 root,Vector3 dir,float length){
            var offset=root-hip;
            float along=Vector3.Dot(dir,axis);
            float distance=Vector3.Dot(offset,axis);
            float t=(distance*along-Vector3.Dot(dir,offset))/Mathf.Max(.001f,1-along*along);
            t=Mathf.Clamp(t,length*.42f,length);
            float z=Mathf.Clamp(distance+along*t,0,.92f);
            t=Mathf.Clamp(z*along-Vector3.Dot(dir,offset),length*.42f,length);
            z=Mathf.Clamp(distance+along*t,0,.92f);
            var p=offset+t*dir-z*axis;
            float radius=Radius(z);
            if(p.sqrMagnitude>=radius*radius||p.sqrMagnitude<.000001f)return dir;
            var n=p.normalized;
            float limit=Mathf.Min(.96f,(radius-Vector3.Dot(n,offset))/t);
            return Support(dir,n,limit);
        }
        // Taper from the volume of the hip and upper leg to the knee.
        // The margin includes cloth thickness and spacing between pleats.
        static float Radius(float z)=>Mathf.Lerp(.269f,.21f,Mathf.Clamp01((z-.3f)*1.5f));
        public Vector3 Clip(Vector3 basePoint,Vector3 dir,float length,Vector3 normal){
            var n=rotation*normal;
            var origin=basePoint-hip;
            var p=origin+dir*length;
            float z=Vector3.Dot(p,axis);
            float radius=Radius(z);
            float side=Vector3.Dot(p,Vector3.Cross(n,axis));
            float cap=z-Mathf.Clamp(z,.015f,.93f);
            float d=radius*radius-side*side-cap*cap;
            if(d<=0)return dir;
            float min=(Mathf.Sqrt(d)-Vector3.Dot(origin,n))/length;
            float dot=Vector3.Dot(dir,n);
            if(dot>=min)return dir;
            min=Mathf.Min(min,.995f);
            var tangent=dir-n*dot;
            if(tangent.sqrMagnitude<.00001f)tangent=axis;
            return tangent.normalized*Mathf.Sqrt(1-min*min)+n*min;
        }
    }
    static Vector3 Smooth(Link[] row,int i){
        return (row[i].goal*.62f+(row[(i+15)%Count].goal+row[(i+1)%Count].goal)*.19f).normalized;
    }
    static Vector3 Support(Vector3 dir,Vector3 normal,float limit){
        float dot=Vector3.Dot(dir,normal);
        if(dot>=limit)return dir;
        limit=Mathf.Min(limit,.995f);
        var tangent=dir-normal*dot;
        if(tangent.sqrMagnitude<.000001f)return normal;
        return tangent.normalized*Mathf.Sqrt(1-limit*limit)+normal*limit;
    }
    internal void Step(float dt,bool dragging){
        float span=(Vector3.Distance(left.position,leftKnee.position)+Vector3.Distance(right.position,rightKnee.position))*.5f;
        if(span<.0001f)return;
        var center=(left.position+right.position)*.5f;
        var pelvis=waist.rotation;
        var rotation=pelvis*restInverse;
        var down=rotation*Vector3.down;
        var l=new Leg((left.position-center)/span,(leftKnee.position-center)/span,down);
        var r=new Leg((right.position-center)/span,(rightKnee.position-center)/span,down);
        bool reset=!started||dt>.16f;
        dt=Mathf.Clamp(dt,.001f,.06667f);
        lift=Mathf.MoveTowards(lift,dragging?1f:0f,dt*(dragging?8:4));
        started=true;
        for(int i=0;i<Count;i++){
            var top=upper[i];var low=hem[i];
            var upRest=pelvis*top.bind;
            var n=outward[i]=rotation*radial[i];
            roots[i]=(top.bone.position-center)/span;
            var swing=Quaternion.Slerp(r.rotation,l.rotation,Mathf.Clamp01(.5f-radial[i].x*.78f));
            var legAxis=swing*down;
            var spread=swing*n;
            var target=Vector3.Slerp(down,legAxis,.45f+.23f*lift);
            var bend=Quaternion.FromToRotation(down,target);
            var d0=bend*(upRest*top.axis);
            var d1=bend*(upRest*low.bind*low.axis);
            // While hanging the body tips forward. Let the unsupported hem
            // fall independently of that tilt, then ease back on release.
            if(lift>0)d1=Vector3.Slerp(d1,Vector3.down,.68f*lift);
            var gust=(top.bone.rotation*top.axis-d0);
            top.Integrate(d0+top.gravityDir*(top.gravity*.25f)+spread*.065f+gust*(.035f-.025f*lift),dt,reset,lift,32);
            low.Integrate(d1+low.gravityDir*(low.gravity*.32f)+spread*.095f+gust*(.065f-.05f*lift),dt,reset,lift,21);
            top.goal=top.direction;low.goal=low.direction;
        }
        for(int i=0;i<Count;i++){
            var top=upper[i];var low=hem[i];var n=outward[i];
            var root=roots[i];
            float len=Vector3.Distance(top.bone.position,low.bone.position)/span;
            float len2=Vector3.Distance(low.bone.position,low.tip.position)/span;
            var d=Smooth(upper,i);
            // Support the top of the sewn pleats on the pelvis, even when
            // the suspended character bends far forward at the waist.
            float minimum=Vector3.Dot(pelvis*top.bind*top.axis,n)+.018f;
            for(int k=0;k<3;k++){
                d=Support(d,n,minimum);
                d=r.Clip(root,l.Clip(root,d,len,n),len,n);
                d=r.Sweep(root,l.Sweep(root,d,len),len);
            }
            var middle=root+d*len;
            var h=Vector3.Lerp(Smooth(hem,i),d,.25f-.18f*lift).normalized;
            for(int k=0;k<3;k++)h=r.Clip(middle,l.Clip(middle,h,len2,n),len2,n);
            top.Apply(pelvis*top.bind,d);
            low.Apply(top.bone.rotation*low.bind,h);
        }
    }
}
