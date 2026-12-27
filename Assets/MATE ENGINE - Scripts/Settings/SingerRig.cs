using UnityEngine;
using H=UnityEngine.HumanBodyBones;

// Build a full pose from the avatar's rest skeleton. The live animator is only
// used for entry/exit blending, never as the base of the performance.
internal sealed class SingerRig
{
    readonly Transform head,eyeL,eyeR,spine,chest,hips;
    readonly Animator animator;
    readonly Avatar avatar;
    readonly AvatarMouseTracking tracking;
    float headBlend,spineBlend,headMix,spineMix;
    bool faded;
    readonly Transform thighL,kneeL,footL,thighR,kneeR,footR;
    readonly Transform shoulderL,shoulderR;
    readonly Transform upper,elbow,hand,leftArm,leftElbow,leftHand;
    readonly Transform index,middle,little;
    readonly Transform[] grip=new Transform[15];
    readonly Transform[] free=new Transform[15];
    Quaternion palmPose;
    SongMotion lastMotion;
    int palmFrame;
    struct Joint {
        internal Transform bone;
        internal bool gripping;
        internal Quaternion rest,previous;
        internal Vector3 position,previousPosition;
    }
    readonly Joint[] body=new Joint[(int)H.LastBone];
    int count;
    bool applied;
    internal readonly Transform mic;
    internal SingerRig(Animator a){
        animator=a;avatar=a.avatar;tracking=a.GetComponent<AvatarMouseTracking>();
        Transform Bone(H id)=>a.GetBoneTransform(id);
        head=Bone(H.Head);hips=Bone(H.Hips);spine=Bone(H.Spine);chest=Bone(H.Chest);
        thighL=Bone(H.LeftUpperLeg);kneeL=Bone(H.LeftLowerLeg);footL=Bone(H.LeftFoot);
        thighR=Bone(H.RightUpperLeg);kneeR=Bone(H.RightLowerLeg);footR=Bone(H.RightFoot);
        shoulderL=Bone(H.LeftShoulder);shoulderR=Bone(H.RightShoulder);
        eyeL=Bone(H.LeftEye);eyeR=Bone(H.RightEye);
        upper=Bone(H.RightUpperArm);elbow=Bone(H.RightLowerArm);hand=Bone(H.RightHand);
        leftArm=Bone(H.LeftUpperArm);leftElbow=Bone(H.LeftLowerArm);leftHand=Bone(H.LeftHand);
        if(!head||!hips||!upper||!elbow||!hand||!leftArm||!leftElbow||!leftHand)
            throw new System.InvalidOperationException("Incomplete humanoid");
        for(int i=0;i<15;i++)grip[i]=Bone((H)((int)H.RightThumbProximal+i));
        for(int i=0;i<15;i++)free[i]=Bone((H)((int)H.LeftThumbProximal+i));
        index=grip[3];middle=grip[6];little=grip[12];
        var skeleton=a.avatar.humanDescription.skeleton;
        for(int i=0;i<(int)H.LastBone;i++){
            H id=(H)i;
            if(id==H.LeftEye||id==H.RightEye||id==H.Jaw)continue;
            var bone=Bone(id);
            if(!bone)continue;
            var joint=new Joint{bone=bone,rest=bone.localRotation,position=bone.localPosition};
            joint.gripping=i>=(int)H.RightThumbProximal&&i<=(int)H.RightLittleDistal;
            string name=bone.name;
            if(skeleton!=null)foreach(var entry in skeleton){
                if(entry.name!=name)continue;
                joint.rest=entry.rotation;
                joint.position=entry.position;
                break;
            }
            body[count++]=joint;
        }
        mic=VocalMic.Create(hand);
    }
    internal void Hide(){if(mic&&mic.gameObject.activeSelf)mic.gameObject.SetActive(false);}
    internal bool Matches(Animator a)=>a&&a==animator&&a.avatar==avatar&&hips&&hand;
    // Prevent the cursor driver from twisting the singer after the pose pass.
    // Keep gaze active and preserve settings changed while the song plays.
    internal void FadeTracking(float weight){
        if(!tracking)return;
        headBlend=tracking.headBlend;spineBlend=tracking.spineBlend;
        tracking.headBlend=headMix=headBlend*(1-weight);
        tracking.spineBlend=spineMix=spineBlend*(1-weight);
        faded=true;
    }
    internal void Dispose(){Restore();Hide();if(mic)Object.Destroy(mic.gameObject);}
    internal void Restore(){
        if(faded&&tracking){
            if(tracking.headBlend==headMix)tracking.headBlend=headBlend;
            if(tracking.spineBlend==spineMix)tracking.spineBlend=spineBlend;
        }
        faded=false;
        if(!applied)return;
        for(int i=0;i<count;i++){
            ref var j=ref body[i];
            if(!j.bone)continue;
            j.bone.localRotation=j.previous;
            j.bone.localPosition=j.previousPosition;
        }
        applied=false;
    }
    void BeginPose(){
        for(int i=0;i<count;i++){
            ref var j=ref body[i];
            j.previous=j.bone.localRotation;
            j.previousPosition=j.bone.localPosition;
            j.bone.localRotation=j.rest;
            j.bone.localPosition=j.position;
        }
        applied=true;
    }
    void BlendPose(float w){
        if(w>=1)return;
        float gripWeight=Mathf.SmoothStep(0,1,w/.4f);
        for(int i=0;i<count;i++){
            ref var j=ref body[i];
            j.bone.localRotation=Quaternion.Slerp(j.previous,j.bone.localRotation,j.gripping?gripWeight:w);
            j.bone.localPosition=Vector3.Lerp(j.previousPosition,j.bone.localPosition,w);
        }
    }
    static void Rotate(Transform t,Quaternion q){t.rotation=q;}
    void Offset(Transform t,Vector3 axis,float angle){
        if(t)Rotate(t,Quaternion.AngleAxis(angle,axis)*t.rotation);
    }
    void Reach(Transform shoulder,Transform lower,Transform wrist,Vector3 goal,Vector3 hint){
        Vector3 p=shoulder.position;
        float u=Vector3.Distance(p,lower.position),v=Vector3.Distance(lower.position,wrist.position);
        var line=(goal-p).normalized;
        float d=Mathf.Clamp(Vector3.Distance(goal,p),Mathf.Abs(u-v)+.0001f,.9999f*(u+v));
        float along=(u*u-v*v+d*d)/(2*d);
        Vector3 pole=(hint-line*Vector3.Dot(hint,line)).normalized;
        var joint=p+line*along+pole*Mathf.Sqrt(Mathf.Max(0,u*u-along*along));
        var rot=Quaternion.FromToRotation(lower.position-p,joint-p)*shoulder.rotation;
        Rotate(shoulder,rot);
        rot=Quaternion.FromToRotation(wrist.position-lower.position,p+line*d-joint)*lower.rotation;
        Rotate(lower,rot);
    }
    static float Sin(float t)=>Mathf.Sin(t);
    void Fingers(Transform[] bones,Vector3 direction,Vector3 width,bool holding,float curl=0){
        for(int i=3;i<15;i++){
            var joint=bones[i];
            if(!joint)continue;
            int part=i%3;
            float bend=holding?(part==0?-52:-121):(part==0?9:23)+(i/3-1)*5+curl;
            if(part==2){Offset(joint,width,holding?-37:10+curl*.5f);continue;}
            var tip=bones[i+1];if(!tip)continue;
            Vector3 aim=Quaternion.AngleAxis(bend,width)*direction;
            if(!holding)aim+=width*((2.5f-i/3)*.09f);
            var q=Quaternion.FromToRotation(tip.position-joint.position,aim)*joint.rotation;
            Rotate(joint,q);
        }
    }
    // Wrist path in shoulder space (out, up, forward), one key every two
    // beats. Cubic tangents carry the arm through the phrase without stops.
    static readonly Vector3[] phrase={
        new Vector3(-.075f,-.135f,.145f),new Vector3(.035f,-.20f,.255f),
        new Vector3(.24f,-.095f,.28f),new Vector3(.32f,.075f,.205f),
        new Vector3(.19f,-.08f,.255f),new Vector3(.105f,-.30f,.17f),
        new Vector3(-.045f,-.195f,.205f),new Vector3(-.065f,-.105f,.15f),
        new Vector3(.08f,-.055f,.29f),new Vector3(.235f,.16f,.235f),
        new Vector3(.32f,.09f,.16f),new Vector3(.325f,-.14f,.185f),
        new Vector3(.08f,-.245f,.265f),new Vector3(-.04f,-.12f,.19f),
        new Vector3(.075f,-.085f,.31f),new Vector3(.025f,-.16f,.22f)
    };
    // The softer path has a different length. The same bar can open outward
    // or stay near the chest according to the measured dynamics of the song.
    static readonly Vector3[] quietPhrase={
        new Vector3(-.047f,-.145f,.157f),new Vector3(-.060f,-.133f,.16f),
        new Vector3(.064f,-.172f,.247f),new Vector3(.155f,-.212f,.218f),
        new Vector3(.087f,-.319f,.156f),new Vector3(.036f,-.355f,.119f),
        new Vector3(.049f,-.288f,.191f),new Vector3(-.04f,-.195f,.18f),
        new Vector3(-.062f,-.135f,.171f),new Vector3(.010f,-.12f,.22f),
        new Vector3(.112f,-.105f,.266f),new Vector3(.022f,-.177f,.215f)
    };
    static Vector3 Gesture(Vector3[] path,float beat){
        float key=beat*.5f;
        int i=(int)key,n=path.Length;
        float f=key-i;
        var a=path[(i+n-1)%n];var b=path[i%n];
        var c=path[(i+1)%n];var d=path[(i+2)%n];
        return b+.5f*f*((c-a)+f*((2*a-5*b+4*c-d)+f*(3*(b-c)+d-a)));
    }
    void Balance(Vector3 shift,Vector3 front,Vector3 side){
        if(!thighL||!kneeL||!footL||!thighR||!kneeR||!footR)return;
        var l=footL.position;var r=footR.position;
        var lRot=footL.rotation;var rRot=footR.rotation;
        hips.position+=shift;
        Reach(thighL,kneeL,footL,l,front-side*.14f);
        Reach(thighR,kneeR,footR,r,front+side*.14f);
        footL.rotation=lRot;footR.rotation=rRot;
    }
    static Quaternion Palm(Vector3 dir,Vector3 normal)=>Quaternion.LookRotation(dir,Vector3.Cross(dir,normal));
    static readonly Quaternion closePalm=Palm(new Vector3(.83f,.50f,.10f),Vector3.back);
    static readonly Quaternion downPalm=Palm(new Vector3(.1f,-.85f,.46f),new Vector3(1,0,.3f));
    Quaternion PalmPose(SongMotion song,float open,float lift,float low){
        if(lastMotion==song&&palmFrame==song.frame)return palmPose;
        // Blend frames, not independently normalised axes. This avoids the
        // wrist flipping when the palm and finger vectors nearly coincide.
        var outward=Palm(new Vector3(-.61f,.19f+.57f*lift,.72f),new Vector3(0,1,.22f));
        var target=Quaternion.Slerp(Quaternion.Slerp(closePalm,outward,open),downPalm,low);
        if(lastMotion!=song||song.stage<.06f)palmPose=target;
        else{
            float dot=Mathf.Clamp01(Mathf.Abs(Quaternion.Dot(palmPose,target)));
            float radians=2*(float)System.Math.Acos(dot);
            float step=Mathf.Min(1-Mathf.Exp(-16*song.delta),4.1f*song.delta/Mathf.Max(.001f,radians));
            palmPose=Quaternion.Slerp(palmPose,target,step);
        }
        lastMotion=song;palmFrame=song.frame;
        return palmPose;
    }
    internal void Apply(SongMotion song){
        if(applied)Restore();
        if(!mic||!hand)return;
        float w=song.Weight,e=song.energy,b=song.pulse;
        if(w<=0){Hide();return;}
        BeginPose();
        float beat=song.rhythm.beats,t=beat*1.57079633f;
        // Close the fingers first. Lift the mic from below the face only once
        // the hand has left the previous idle (some poses touch the cheek).
        float prepare=1-Mathf.SmoothStep(0,1,(w-.36f)/.64f);
        float rest=song.rest+(1-song.rest)*prepare;
        float lockIn=song.groove*(1-rest);
        float drive=(.33f+.67f*song.intensity)*(1-.77f*rest);
        float down=(.5f+.5f*Sin(4*t+1.05f))*lockIn;
        float sway=Sin(t-.3f)+.16f*Sin(2*t-.8f);
        float breath=Sin(.5f*t-.45f);
        float expansion=Mathf.SmoothStep(0,1,(song.intensity-.24f)/.58f);
        var gesture=Vector3.Lerp(Gesture(quietPhrase,beat),Gesture(phrase,beat),expansion);
        gesture=Vector3.Lerp(gesture,new Vector3(.017f,-.253f,.198f),rest);
        float open=Mathf.SmoothStep(0,1,(gesture.x+.065f)/.30f);
        float lift=Mathf.Clamp01((gesture.y+.09f)*4);
        float low=Mathf.SmoothStep(0,1,(-gesture.y-.195f)/.155f);
        if(!mic.gameObject.activeSelf)mic.gameObject.SetActive(true);
        Vector3 up=(head.position-hips.position).normalized;
        Vector3 side=(upper.position-leftArm.position).normalized;
        Vector3 front=Vector3.Cross(side,up).normalized;
        side=Vector3.Cross(up,front).normalized;
        float scale=(Vector3.Distance(upper.position,elbow.position)+Vector3.Distance(elbow.position,hand.position))/.46f;
        Balance(scale*(side*(.047f*drive*sway)-up*(.008f+.013f*drive*down+.004f*b)
            -front*(.009f+.005f*breath)),front,side);
        Offset(spine,front,(.7f+4*drive)*sway-1.5f*open);
        if(chest)Rotate(chest,Quaternion.AngleAxis(8*drive*Sin(t*.5f-.5f)-6*open,up)*
            Quaternion.AngleAxis(1.5f*breath+1.9f*down-3.4f*lift+1.6f*rest,side)*chest.rotation);
        Offset(shoulderL,front,-5*lift-1.7f*open+.9f*breath+2*low);
        Offset(shoulderR,front,1.6f*lift-.9f*breath-2*rest);
        Rotate(head,Quaternion.AngleAxis(5*drive*Sin(t*.5f-1)+4*open-3*rest,up)*
            Quaternion.AngleAxis(2*drive*Sin(2*t-.52f)+2.8f*down+1.8f*b-2.5f*e-2*lift+3*rest,side)*
            Quaternion.AngleAxis(4*drive*Sin(t-.9f)-1.8f*open,front)*head.rotation);
        var eyes=eyeL&&eyeR?(eyeL.position+eyeR.position)*.5f:head.position+(up*.068f+front*.042f)*scale;
        var mouth=eyes+scale*(front*.055f-up*.062f);
        float reach=.048f+.021f*e+.019f*lift+.006f*Sin(t*1.5f)+.011f*rest;
        var grille=mouth+scale*(front*reach+side*(.017f+.079f*rest)-up*(.057f+.005f*breath+.135f*rest));
        var axis=(up*(.76f+.06f*Sin(t-.6f)+.12f*rest)-side*(.39f-.17f*rest)-front*.60f).normalized;
        var across=(front*.76f+up*.56f-side*.14f).normalized;
        var inward=Vector3.Cross(across,axis).normalized;
        across=Vector3.Cross(axis,inward).normalized;
        var center=grille-axis*(.088f*scale);
        var wrist=center-scale*(across*.049f+inward*.027f);
        Reach(upper,elbow,hand,wrist,side*(.65f+.22f*lift)-up+front*.15f);
        if(middle&&index&&little){
            var basis=Quaternion.LookRotation(middle.position-hand.position,index.position-little.position);
            var target=Quaternion.LookRotation(across,axis)*Quaternion.Inverse(basis)*hand.rotation;
            Rotate(hand,target);
        }
        var knuckle=middle?(middle.position-hand.position).normalized:across;
        var shaft=index&&little?(index.position-little.position).normalized:axis;
        var normal=Vector3.Cross(knuckle,shaft).normalized;
        shaft=Vector3.Cross(normal,knuckle).normalized;
        // Place the prop from the actual wrist as the elbow rises and lowers.
        mic.position=hand.position+scale*(knuckle*.049f+normal*.027f);
        mic.rotation=Quaternion.LookRotation(knuckle,shaft);
        float s=scale*Mathf.SmoothStep(0,1,(w-.24f)/.32f);
        var parentScale=hand.lossyScale;
        mic.localScale=new Vector3(s/Mathf.Max(.0001f,Mathf.Abs(parentScale.x)),
            s/Mathf.Max(.0001f,Mathf.Abs(parentScale.y)),s/Mathf.Max(.0001f,Mathf.Abs(parentScale.z)));
        Fingers(grip,knuckle,shaft,true);
        Offset(grip[0],knuckle,29);Offset(grip[1],shaft,24);Offset(grip[2],shaft,16);
        var leftGoal=leftArm.position+scale*(front*gesture.z-side*gesture.x+
            up*(gesture.y+.018f*b+.012f*drive*Sin(2*t-1)));
        Reach(leftArm,leftElbow,leftHand,leftGoal,-side*(.64f+.23f*open)-up-front*(.34f+.29f*low));
        if(free[3]&&free[6]&&free[12]){
            var basis=Quaternion.LookRotation(free[6].position-leftHand.position,free[3].position-free[12].position);
            var pose=Quaternion.LookRotation(front,up)*PalmPose(song,open,lift,low);
            var forearm=(leftHand.position-leftElbow.position).normalized;
            var dir=pose*Vector3.forward;
            float bend=(float)System.Math.Acos(Mathf.Clamp(Vector3.Dot(dir,forearm),-1,1));
            if(bend>1.04f){
                pose=Quaternion.FromToRotation(dir,Vector3.Slerp(forearm,dir,1.04f/bend))*pose;
                dir=pose*Vector3.forward;
            }
            var width=pose*Vector3.up;
            var target=pose*Quaternion.Inverse(basis)*leftHand.rotation;
            Rotate(leftHand,target);
            Fingers(free,dir,width,false,6*Sin(t-.65f)-5*open+9*low);
        }
        BlendPose(w);
    }
}
