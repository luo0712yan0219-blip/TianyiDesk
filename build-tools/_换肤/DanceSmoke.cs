// Runs only in the isolated batch player prepared with -Dance.
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
public static class ChatSmoke
{
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern void ExitProcess(uint code);
    const string TestKey="Tianyi.Test.Dance.Selection";
    const BindingFlags Priv=BindingFlags.Instance|BindingFlags.NonPublic;
    const BindingFlags StaticPriv=BindingFlags.Static|BindingFlags.NonPublic;
    const int Slots=13, All=(1<<Slots)-1, Selected=(1<<1)|(1<<12), LegacyMale=15<<17;
    static void Check(bool ok,string msg){
        if(!ok)throw new Exception("Failed: "+msg);
        Debug.Log("DanceSmoke: "+msg);
    }
    static void Click(Transform root,string label){
        foreach(var b in root.GetComponentsInChildren<Button>(true)){
            if(!b.gameObject.activeInHierarchy)continue;
            var t=b.GetComponentInChildren<Text>(true);
            if(b.name==label || (t && t.text==label)){b.onClick.Invoke();return;}
        }
        throw new Exception("Missing button "+label);
    }
    static void LoadPreference(int bits){
        if(bits<0)PlayerPrefs.DeleteKey(TestKey);
        else PlayerPrefs.SetInt(TestKey,bits);
        typeof(TianyiDance).GetField("stored",StaticPriv).SetValue(null,-2);
    }
    static void CheckSelection(Transform page,int expected,string tag){
        int mask=0,count=0;
        foreach(var t in page.GetComponentsInChildren<Text>(true))
            if(t.text.Contains("男性")||t.text.Contains("HUS_DANCE"))
                throw new Exception("Unexpected male dance label "+t.text);
        foreach(var b in page.GetComponentsInChildren<Button>(true)){
            if(!b.name.StartsWith("Clip ")||!b.gameObject.activeInHierarchy)continue;
            int i=int.Parse(b.name.Substring(5));
            if(i<0||i>=Slots)throw new Exception("Unexpected slot "+b.name);
            var number=b.transform.Find("Label");
            var included=b.transform.Find("Included");
            if(!number||number.GetComponent<Text>().text!=(i+1).ToString("00")||!included)
                throw new Exception("Missing number or selection marker on "+b.name);
            count++;
            if(included.gameObject.activeSelf)mask|=1<<i;
        }
        Check(count==Slots&&mask==expected,tag+" ("+count+" slots, mask "+mask+")");
    }
    static string Clip(int i)=>i==0?"PET_DANCING":"PET_DANCING_"+(i+1);
    static void CheckFrames(Animator a,int frames,int expected=-1,AvatarAnimatorController actor=null,MethodInfo update=null){
        string names="";
        for(int n=0;n<frames;n++){
            if(update!=null)update.Invoke(actor,null);
            a.Update(.02f);
            names="";
            foreach(var info in a.GetCurrentAnimatorClipInfo(0)){
                string name=info.clip.name;
                if(name.StartsWith("HUS_DANCE"))throw new Exception("Male dance during transition: "+name);
                names+=name+" ";
            }
        }
        if(expected>=0)Check(names.Trim()==Clip(expected),"played "+Clip(expected)+" got "+names);
    }
    static void RunTests(){
        var canvas=new GameObject("SmokeCanvas",typeof(RectTransform),typeof(Canvas));
        Transform outer=null;
        foreach(var owner in Resources.FindObjectsOfTypeAll<MenuActions>()){
            TianyiSkin.Attach(owner);
            foreach(var e in owner.menuEntries)
                if(e.menu && e.menu.name=="DancePlayerMenuCanvas")outer=e.menu.transform.Find("OuterMenu");
        }
        Check(outer,"found original dance player");
        var page=outer.Find("Dance Picker");
        Check(page,"picker attached");
        var c=Resources.FindObjectsOfTypeAll<AvatarAnimatorController>()[0];
        var a=c.animator;
        Check(a && a.runtimeAnimatorController,"found scene animator "+a.runtimeAnimatorController.name);
        foreach(var clip in a.runtimeAnimatorController.animationClips)
            if(clip.name.Contains("DANC"))Debug.Log("DanceSmoke: asset "+clip.name);
        // Keep app startup and the audio monitor inactive. Exercise the actual
        // animator and invoke the same avatar Update methods as the player.
        c.gameObject.SetActive(false);
        foreach(var script in c.GetComponentsInChildren<MonoBehaviour>(true))if(script)script.enabled=false;
        c.transform.SetParent(new GameObject("Test").transform,false);
        c.gameObject.SetActive(true);
        a.enabled=true;a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        a.Rebind();a.Update(.03f);
        for(int n=0;n<250;n++)a.Update(.04f);
        Check(a.gameObject.activeInHierarchy,"avatar active");
        var update=c.GetType().GetMethod("Update",Priv);
        outer.SetParent(canvas.transform,false);outer.gameObject.SetActive(true);
#if CHECK_SING
        Click(outer,"唱歌");
        Check(TianyiSinging.Enabled&&TianyiDance.BlockMusic(c),"sing mode blocks dance");
        Click(outer,"轻柔");
        Check(PlayerPrefs.GetInt("Tianyi.Test.Sing.Range",-1)==0,"soft range saved");
        Click(outer,"舒展");
        Check(PlayerPrefs.GetInt("Tianyi.Test.Sing.Range",-1)==2&&TianyiSinging.Enabled,"wide range saved; mode unchanged");
        Click(outer,"自动");
        Check(PlayerPrefs.GetInt("Tianyi.Test.Sing.Range",-1)==1,"automatic range restored");
        var face=c.GetComponent<UniversalBlendshapes>();face.enabled=true;
        c.enableDancing=true;c.isDragging=false;c.isDancing=false;
        var singer=typeof(TianyiSinging);
        var flags=BindingFlags.NonPublic|BindingFlags.Static;
        var trial=singer.GetProperty("Trying",flags);
        var advance=singer.GetMethod("Advance",flags);
        var model=singer.GetField("song",flags);
        var updateSinger=singer.GetMethod("Frame",flags);
        var tick=typeof(TianyiDance).GetMethod("Tick",flags);
        updateSinger.Invoke(null,new object[]{c,false});
        Click(outer,"唱歌");
        Click(outer,"无声试唱");
        Check((bool)trial.GetValue(null),"silent demo button starts preview");
        var live=model.GetValue(null);
        for(int i=0;i<60;i++)advance.Invoke(null,new object[]{0f,.02f,.02f});
        Click(outer,"舒展");advance.Invoke(null,new object[]{0f,.02f,.02f});
        Check(live==model.GetValue(null)&&(int)live.GetType().GetField("range",Priv).GetValue(live)==2&&
            (float)live.GetType().GetField("stage",Priv).GetValue(live)==1,"range updated without restarting demo");
        Click(outer,"停止试唱");
        Check(!(bool)trial.GetValue(null),"stop button ends demo");
        for(int i=0;i<60;i++)advance.Invoke(null,new object[]{0f,.02f,.02f});
        Click(outer,"自动");Click(outer,"无声试唱");
        outer.gameObject.SetActive(false);tick.Invoke(null,null);
        Check(!(bool)trial.GetValue(null),"closing player cancels demo");
        outer.gameObject.SetActive(true);
        Click(outer,"自动");Click(outer,"无声试唱");
        Click(outer,"舞蹈库");tick.Invoke(null,null);
        Check(!(bool)trial.GetValue(null),"dance picker cancels demo");
        Click(page,"取消");TianyiSinging.Release(c);
        face.enabled=false;
        SingSmoke.Test(c);
        Click(outer,"跳舞");
        Check(!TianyiSinging.Enabled,"switch back to dance");
#endif
        LoadPreference(-1);
        Click(outer,"舞蹈库");
        Check(page.gameObject.activeInHierarchy,"opened picker");
        CheckSelection(page,All,"default library");
        c.GetType().GetMethod("CheckForSound",Priv).Invoke(c,null);
        int index=Animator.StringToHash("DanceIndex"),male=Animator.StringToHash("isMale"),female=Animator.StringToHash("isFemale");
        c.enableHusbandoMode=true;
        a.SetFloat(male,1f);a.SetFloat(female,0f);
        for(int i=0;i<Slots;i++){
            Click(page,"Clip "+i);
            update.Invoke(c,null);
            CheckFrames(a,15,i);
        }
        Click(page,"下一个");update.Invoke(c,null);CheckFrames(a,15,0);
        Click(page,"上一个");update.Invoke(c,null);CheckFrames(a,15,12);
        Click(page,"移出轮播");CheckSelection(page,All&~(1<<12),"remove last slot");
        Click(page,"反选");CheckSelection(page,1<<12,"invert visible slots only");
        Click(page,"全选");CheckSelection(page,All,"select all available slots");
        Click(page,"停止试跳");
        Check(!a.GetBool("isDancing"),"preview stopped");
        CheckFrames(a,80,-1,c,update);
        Check(c.enableHusbandoMode&&a.GetFloat(male)==1&&a.GetFloat(female)==0,"restored previous idle mode after preview");
        Click(page,"清空");CheckSelection(page,0,"clear all");Click(page,"取消");
        Check(!page.gameObject.activeSelf && PlayerPrefs.GetInt(TestKey,-1)==-1,"discard changes");
        Check(TianyiDance.Advance(13,14,c)==0,"default skips unavailable slot 14");
        LoadPreference(LegacyMale|Selected);
        Click(outer,"舞蹈库");
        CheckSelection(page,Selected,"legacy female choices preserved");
        Click(page,"保存筛选");
        Check(PlayerPrefs.GetInt(TestKey,-1)==Selected,"saving drops legacy male bits");
        LoadPreference(LegacyMale);
        Check(TianyiDance.BlockMusic(c),"legacy male-only selection mutes automatic dance");
        Click(outer,"舞蹈库");CheckSelection(page,0,"no male-only slots restored");
        Click(page,"全选");Click(page,"清空");Click(page,"保存筛选");
        Check(PlayerPrefs.GetInt(TestKey,-1)==0&&TianyiDance.BlockMusic(c),"saved empty library disables automatic dance");
        Click(outer,"舞蹈库");
        Click(page,"Clip 1");update.Invoke(c,null);CheckFrames(a,15,1);
        Click(page,"加入轮播");
        Click(page,"Clip 12");Click(page,"加入轮播");
        Click(page,"保存筛选");
        Check(PlayerPrefs.GetInt(TestKey,-1)==Selected,"saved 02 and 13 only");
        CheckFrames(a,80,-1,c,update);
        Check(!TianyiDance.BlockMusic(c)&&c.enableHusbandoMode,"saved library also available in alternate character mode");
        Check(TianyiDance.Advance(2,14,c)==12&&TianyiDance.Advance(13,14,c)==1,"skip disabled slots and wrap");
        var start=c.GetType().GetMethod("StartDancing",Priv);
        var stop=c.GetType().GetMethod("SetDancing",Priv);
        c.enableDanceSwitch=false;
        for(int i=0;i<32;i++){
            start.Invoke(c,null);
            float f=a.GetFloat(index);
            if(f!=1&&f!=12)throw new Exception("Selection mismatch "+f);
            if(i==0){
                Check(a.GetFloat(male)==0&&a.GetFloat(female)==1,"automatic dance starts in female group immediately");
                CheckFrames(a,65,(int)f,c,update);
            }
        }
        Check(true,"32 filtered starts");
        c.enableDanceSwitch=true;c.DANCE_SWITCH_TIME=-1;
        for(int i=0;i<5;i++){
            float before=a.GetFloat(index);
            update.Invoke(c,null);
            int next=before==1?12:1;
            Check(a.GetFloat(index)==next,"in-game advance skips disabled clips");
            CheckFrames(a,4,next);
        }
        stop.Invoke(c,new object[]{false});
        CheckFrames(a,80,-1,c,update);
        Check(c.enableHusbandoMode&&a.GetFloat(male)==1&&a.GetFloat(female)==0,"automatic dance restored idle mode");
        c.enableHusbandoMode=false;
        Click(outer,"舞蹈库");
        CheckSelection(page,Selected,"reopened selection");
        Click(page,"Clip 0");update.Invoke(c,null);CheckFrames(a,15,0);
        Click(page,"加入轮播");
        page.parent.gameObject.SetActive(false);
        typeof(TianyiDance).GetMethod("Tick",StaticPriv).Invoke(null,null);
        Check(!a.GetBool("isDancing")&&!page.gameObject.activeSelf&&PlayerPrefs.GetInt(TestKey,-1)==Selected,"external close stops preview and discards draft");
    }
    public static void Run(){
        uint code=2;
        try{
            PlayerPrefs.DeleteKey(TestKey);
            RunTests();
            Debug.Log("DanceSmoke: PASS");code=0;
        }catch(Exception ex){Debug.LogError("DanceSmoke: "+ex);}
        finally{PlayerPrefs.DeleteKey(TestKey);PlayerPrefs.DeleteKey("Tianyi.Test.Sing.Mode");PlayerPrefs.DeleteKey("Tianyi.Test.Sing.Range");PlayerPrefs.Save();}
        ExitProcess(code);
    }
}
