using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public static class ChatSmoke
{
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern void ExitProcess(uint code);
    const string TempKey="Tianyi.Test.FontPercent";
    static readonly BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Static;
    static void Check(bool condition,string tag){
        if(!condition)throw new Exception("Failed "+tag);
        Debug.Log("ChatSmoke: "+tag);
    }
    static GameObject panel,player;
    static void Click(string id){
        var b=panel.transform.Find("Tianyi sizes/"+id).GetComponent<Button>();
        b.onClick.Invoke();Canvas.ForceUpdateCanvases();
    }
    static void Open(GameObject root){
        root.SetActive(false);
        foreach(var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true)){
            if(!behaviour)continue;
            var dll=behaviour.GetType().Assembly.GetName().Name;
            if(dll=="Assembly-CSharp"||dll.Contains("Localization"))behaviour.enabled=false;
        }
        root.transform.SetParent(new GameObject("Test root").transform,false);
        root.SetActive(true);
        root.transform.Find("OuterMenu").gameObject.SetActive(true);
    }
    static void Capture(GameObject root,int w,int h,string file){
        var canvas=root.GetComponent<Canvas>();
        var cam=canvas.worldCamera;
        foreach(var b in cam.GetComponents<MonoBehaviour>())if(b&&b.GetType().Name=="PostProcessLayer")b.enabled=false;
        var rt=RenderTexture.GetTemporary(w,h,24);
        cam.targetTexture=rt;cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.11f,.11f,.11f,1);
        root.GetComponent<CanvasScaler>().enabled=false;
        canvas.scaleFactor=Mathf.Min(w/1536f,h/1024f);
        Canvas.ForceUpdateCanvases();
        if(root==panel){
            var s=typeof(TianyiSkin).GetField("sizing",Hidden).GetValue(null);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            s.GetType().GetMethod("Refit",flags).Invoke(s,null);
        }
        for(int i=0;i<3;i++){Canvas.ForceUpdateCanvases();cam.Render();}
        RenderTexture.active=rt;
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);
        tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply(false,false);
        File.WriteAllBytes(file+".png",ImageConversion.EncodeToPNG(tex));
        RenderTexture.active=null;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
        Debug.Log("ChatSmoke: rendered "+file);
    }
    static void Test(){
        PlayerPrefs.DeleteKey(TempKey);
        PlayerPrefs.DeleteKey("Tianyi.Test.Dance.Selection");
        PlayerPrefs.DeleteKey("Tianyi.Test.Sing.Mode");
        foreach(var owner in Resources.FindObjectsOfTypeAll<MenuActions>()){
            TianyiSkin.Attach(owner);
            foreach(var entry in owner.menuEntries){
                if(!entry.menu)continue;
                if(entry.menu.name=="SettingsMenuCanvas")panel=entry.menu;
                if(entry.menu.name=="DancePlayerMenuCanvas")player=entry.menu;
            }
        }
        Check(panel&&player,"original menu and dance canvases");
        Open(panel);
        panel.transform.Find("Main Menu").gameObject.SetActive(true);
        Capture(panel,640,480,"type-small");
        var content=panel.transform.Find("Main Menu/Viewport/Content");
        var settings=content.Find("MenuPanel/Main Menu");
        var scroll=panel.transform.Find("Main Menu").GetComponent<ScrollRect>();
        var experimental=content.Find("MenuPanel/Experimental");
        var bg=settings.Find("Category Background");
        var debug=settings.Find("= DEBUG");
        var last=bg.Find("Image (15)") as RectTransform;
        var debugImage=bg.Find("Image (11)") as RectTransform;
        var saverImage=bg.Find("Image (9)") as RectTransform;
        void CheckBottom(){
            Canvas.ForceUpdateCanvases();
            foreach(var name in new[]{"= STEAM DLC","= FOOD SYSTEM","= MINECRAFT"}){
                var row=settings.Find(name);
                var buttons=row.GetComponentsInChildren<Button>(true);
                Check(!row.gameObject.activeSelf&&Array.TrueForAll(buttons,b=>!b.gameObject.activeInHierarchy),
                    "no settings promo "+name);
            }
            foreach(int id in new[]{10,12,13,14})
                Check(!bg.Find("Image ("+id+")").gameObject.activeSelf,"no unused card "+id);
            Check(experimental.Find("Walking").gameObject.activeInHierarchy&&debug.Find("GC Collect").gameObject.activeInHierarchy,
                "preserved walking and memory settings");
            float Top(RectTransform r)=>content.InverseTransformPoint(r.TransformPoint(new Vector2(0,r.rect.yMax))).y;
            float Bottom(RectTransform r)=>content.InverseTransformPoint(r.TransformPoint(new Vector2(0,r.rect.yMin))).y;
            Check(Mathf.Abs(Top(bg.Find("Image (2)") as RectTransform)+50)<1,"first card keeps original inset");
            int card=2;
            foreach(string name in new[]{"GENERAL","AUDIO","MOVEMENT","APPEARANCE","DANCING","WINDOW FEATURE","DESIGN","SCREENSAVER"}){
                var title=settings.Find("= "+name);
                var image=bg.Find("Image ("+card+")") as RectTransform;
                var delta=Top(image)-content.InverseTransformPoint(title.position).y;
                Check(Mathf.Abs(delta-40)<1&&title.gameObject.activeInHierarchy,name+" header inset "+delta);
                card++;
            }
            Check(Mathf.Abs(Bottom(saverImage)-Top(debugImage)-10)<1&&Mathf.Abs(Bottom(debugImage)-Top(last)-10)<1,
                "ten unit gap between retained cards");
            Check(Mathf.Abs(content.InverseTransformPoint(experimental.position).y-Top(last)+45)<1
                &&Mathf.Abs(content.InverseTransformPoint(debug.position).y-Top(debugImage)+40)<1,"settings aligned to cards");
            float gap=Bottom(last)+((RectTransform)content).rect.height;
            Check(gap>=15&&gap<=18,"scroll ends below walking "+gap);
        }
        CheckBottom();
        scroll.verticalNormalizedPosition=0;
        Capture(panel,1024,760,"type-scroll-bottom");
        scroll.verticalNormalizedPosition=1;
        var item=panel.transform.Find("Main Menu/Viewport/Content/MenuPanel/Main Menu/= GENERAL/Graphics/Text");
        var sample=item.GetComponent<TMP_Text>();
        Check(sample.fontSizeMax==24,"menu body default enlarged");
        var label=panel.transform.Find("Tianyi sizes/Type scale/Label").GetComponent<TMP_Text>();
        Check(label.text=="字号 120%","default 120");
        for(int i=0;i<5;i++)Click("Larger type");
        Check(label.text=="字号 150%"&&PlayerPrefs.GetInt(TempKey,0)==150,"upper bound saved");
        Check(sample.fontSizeMax==30,"menu follows percentage");
        Capture(panel,1024,760,"type-large");
        scroll.verticalNormalizedPosition=0;
        Capture(panel,640,480,"type-scroll-small");
        CheckBottom();
        scroll.verticalNormalizedPosition=1;
        Click("Window size");
        Click("Type scale");
        for(int n=0;n<3;n++)Click("Larger type");
        Capture(panel,640,480,"type-dialog");
        panel.transform.Find("Transparent window settings").gameObject.SetActive(false);
        panel.SetActive(false);
        Open(player);
        var outer=player.transform.Find("OuterMenu");
        outer.Find("唱歌").GetComponent<Button>().onClick.Invoke();
        var c=Resources.FindObjectsOfTypeAll<AvatarAnimatorController>()[0];
        c.gameObject.SetActive(false);
        foreach(var script in c.GetComponentsInChildren<MonoBehaviour>(true))if(script)script.enabled=false;
        c.transform.SetParent(new GameObject("Demo test").transform,false);
        c.gameObject.SetActive(true);
        var face=c.GetComponent<UniversalBlendshapes>();
        face.enabled=true;c.enableDancing=true;c.isDancing=false;c.isDragging=false;
        c.animator.enabled=true;c.animator.Rebind();c.animator.Update(.03f);
        foreach(var skin in c.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.enabled=false;
        typeof(TianyiSinging).GetMethod("Frame",Hidden).Invoke(null,new object[]{c,false});
        outer.Find("自动").GetComponent<Button>().onClick.Invoke();
        Check(outer.Find("Searchbar/Placeholder").GetComponent<Text>().text=="搜索自定义舞蹈","Chinese search");
        Capture(player,768,512,"type-player");
        var volume=outer.Find("Controlls/VOLUMEN").GetComponent<Slider>();
        var volumeLabel=outer.Find("Dance volume percent").GetComponent<Text>();
        Check(volumeLabel.text==Mathf.RoundToInt(volume.normalizedValue*100)+"%","volume reads as a percentage");
        var original=volume.value;
        var picker=typeof(TianyiDance).GetField("view",Hidden).GetValue(null);
        var internalFlags=BindingFlags.NonPublic|BindingFlags.Instance;
        void TickPlayer(){
            picker.GetType().GetField("nextRefresh",internalFlags).SetValue(picker,0f);
            picker.GetType().GetMethod("TickPlayer",internalFlags).Invoke(picker,null);
        }
        volume.SetValueWithoutNotify(37);TickPlayer();
        Check(volumeLabel.text=="37%","volume value 37");
        volume.SetValueWithoutNotify(original);TickPlayer();
        var list=outer.Find("MMDMenu/Viewport/Content");
        Check(!outer.Find("Controlls").gameObject.activeSelf&&outer.Find("Empty dance list/Import").gameObject.activeSelf,"empty list hides unused controls");
        var handler=Array.Find(Resources.FindObjectsOfTypeAll<CustomDancePlayer.AvatarDanceHandler>(),item=>item.contentObject==list);
        Check(handler&&handler.prefab,"found original custom dance row prefab");
        var rows=new GameObject[3];
        for(int n=0;n<rows.Length;n++){
            var row=rows[n]=UnityEngine.Object.Instantiate(handler.prefab,list);
            row.SetActive(true);
            foreach(var t in row.GetComponentsInChildren<Text>(true)){
                if(t.name=="TitleFallback"||t.name=="AuthorFallback"){
                    t.text=t.name=="TitleFallback"?(n==1?"自定义舞蹈示例 02 · 一段比较长的舞蹈名称":"自定义舞蹈示例 0"+(n+1)):(n==1?"Author: Unknown":"示例作者");
                    t.gameObject.SetActive(true);
                }
            }
            foreach(var t in row.GetComponentsInChildren<TMP_Text>(true))
                if(t.name=="Title"||t.name=="Author")t.gameObject.SetActive(false);
        }
        TickPlayer();
        Check(!outer.Find("Empty dance list").gameObject.activeSelf,"loaded list hides empty hint");
        Check(outer.Find("Controlls").gameObject.activeInHierarchy&&volumeLabel.gameObject.activeInHierarchy,"loaded list restores playback controls");
        Capture(player,1024,760,"type-player-list");
        var firstTitle=rows[0].transform.Find("TitleFallback").GetComponent<Text>();
        Check(firstTitle.color.r<.3f&&firstTitle.resizeTextMaxSize==32,"custom song readable at 150 percent");
        Check(rows[1].transform.Find("AuthorFallback").GetComponent<Text>().text=="未知作者","translated missing author");
        foreach(var row in rows)row.SetActive(false);
        TickPlayer();
        Check(outer.Find("Searchbar").gameObject.activeInHierarchy&&outer.Find("ShowFavorites").gameObject.activeInHierarchy
            &&outer.Find("Empty dance list").gameObject.activeInHierarchy&&!outer.Find("Empty dance list/Import").gameObject.activeSelf,
            "empty search retains filters");
        Capture(player,1024,760,"type-player-filtered");
        foreach(var row in rows)row.transform.SetParent(null,false);
        TickPlayer();
        Check(outer.Find("Empty dance list").gameObject.activeSelf,"empty list restores hint");
        var demo=outer.Find("无声试唱").GetComponent<Button>();
        Check(demo.gameObject.activeInHierarchy,"demo visible");
        demo.onClick.Invoke();
        Check(demo.GetComponentInChildren<Text>(true).text=="停止试唱","preview action label");
        outer.Find("轻柔").GetComponent<Button>().onClick.Invoke();
        Capture(player,640,480,"type-player-small");
        demo.onClick.Invoke();
        outer.Find("自动").GetComponent<Button>().onClick.Invoke();
        outer.Find("跳舞").GetComponent<Button>().onClick.Invoke();
        Check(outer.Find("Rotation").gameObject.activeInHierarchy&&!outer.Find("舒展").gameObject.activeSelf,"dance shows rotation instead of singing controls");
        var library=outer.Find("Dance Picker");
        void Action(Transform parent,string button){
            parent.Find(button).GetComponent<Button>().onClick.Invoke();
            Canvas.ForceUpdateCanvases();
        }
        Action(outer,"舞蹈库");
        Check(library.gameObject.activeInHierarchy,"library opened");
        Check(library.Find("Clip 0/Label").GetComponent<Text>().resizeTextMaxSize==39,"library respects 150 percent");
        Action(library,"清空");
        Capture(player,640,480,"type-library-empty");
        Action(library,"全选");
        Action(library,"Clip 2");Action(library,"移出轮播");
        Action(library,"Clip 6");Action(library,"移出轮播");
        Action(library,"Clip 11");
        Capture(player,768,512,"type-library-preview");
        Action(library,"取消");
        Check(!library.gameObject.activeSelf,"library cancelled");
        player.SetActive(false);panel.SetActive(true);
        for(int i=0;i<8;i++)Click("Smaller type");
        Check(label.text=="字号 100%"&&PlayerPrefs.GetInt(TempKey,0)==100,"lower bound saved");
        Check(sample.fontSizeMax==20,"no cumulative scaling");
        Click("Type scale");
        Check(label.text=="字号 120%"&&PlayerPrefs.GetInt(TempKey,0)==120,"restore default");
        Capture(panel,1024,760,"type-normal");
        CheckBottom();
        panel.SetActive(false);player.SetActive(true);
        Capture(player,1024,760,"type-player-default");
        Action(outer,"舞蹈库");
        Capture(player,1024,760,"type-library");
        Action(library,"Clip 1");Action(library,"移出轮播");
        Action(library,"Clip 5");Action(library,"移出轮播");
        Action(library,"Clip 8");Action(library,"移出轮播");
        Action(library,"Clip 12");
        Capture(player,1024,760,"type-library-active");
        Action(library,"保存筛选");
        Check(outer.Find("Rotation/Label").GetComponent<Text>().text.Contains("10 / 13"),"saved rotation immediately shows ten of thirteen");
        Capture(player,1024,760,"type-player-selected");
        outer.Find("唱歌").GetComponent<Button>().onClick.Invoke();
        typeof(TianyiSinging).GetMethod("Frame",Hidden).Invoke(null,new object[]{c,false});
        TickPlayer();
        Capture(player,1024,760,"type-singer");
        TianyiSinging.Release(c);
    }
    public static void Run(){
        uint code=2;
        try{Test();Debug.Log("ChatSmoke: PASS");code=0;}
        catch(Exception e){Debug.LogError("ChatSmoke: "+e);}
        finally{PlayerPrefs.DeleteKey(TempKey);PlayerPrefs.DeleteKey("Tianyi.Test.Sing.Mode");PlayerPrefs.DeleteKey("Tianyi.Test.Sing.Range");PlayerPrefs.DeleteKey("Tianyi.Test.Dance.Selection");PlayerPrefs.Save();}
        ExitProcess(code);
    }
}
