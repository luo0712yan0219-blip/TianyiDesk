// Only compiled into the isolated batch-mode test copy.
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

public static class ChatSmoke
{
#if CHECK_TEXT
    static void Capture(GameObject panel,object client,MethodInfo tick,int w,int h,string name){
        var canvas=panel.transform.parent.GetComponent<Canvas>();
        var cam=canvas.worldCamera;
        Check(cam,"canvas camera");
        // The test runs before the normal camera post-processing stack starts.
        foreach(var behaviour in cam.GetComponents<MonoBehaviour>())
            if(behaviour&&behaviour.GetType().Name=="PostProcessLayer")behaviour.enabled=false;
        var rt=RenderTexture.GetTemporary(w,h,24);
        cam.targetTexture=rt;cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.11f,.11f,.11f,1);
        var scaler=canvas.GetComponent<CanvasScaler>();
        if(scaler)scaler.enabled=false;
        canvas.scaleFactor=Mathf.Min(w/1536f,h/1024f);
        var root=canvas.transform as RectTransform;
        var rect=panel.transform as RectTransform;
        rect.anchoredPosition=new Vector2(-368,-70);
        for(int i=0;i<3;i++){
            Canvas.ForceUpdateCanvases();
            tick.Invoke(client,null);
            cam.Render();
        }
        var factor=canvas.scaleFactor;
        var size=rect.rect.size*rect.localScale.x*factor;
        var center=rect.anchoredPosition*factor;
        Check(Mathf.Abs(center.x)+size.x*.5f<=w*.5f-7 && Mathf.Abs(center.y)+size.y*.5f<=h*.5f-7,"panel stays inside");
        Debug.Log("ChatSmoke: "+name+" rect "+root.rect.size+" factor "+factor+" size "+
            rect.rect.size*rect.localScale.x*factor+" at "+rect.anchoredPosition*factor);
        foreach(var t in panel.GetComponentsInChildren<Text>(false)){
            if(!t.gameObject.activeInHierarchy||t.text.Length==0)continue;
            if(t.preferredHeight>t.rectTransform.rect.height+2)
                throw new Exception("overflow "+t.name+" needed "+t.preferredHeight+" available "+t.rectTransform.rect.height);
        }
        RenderTexture.active=rt;
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);
        tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply(false,false);
        System.IO.File.WriteAllBytes(name+".png",ImageConversion.EncodeToPNG(tex));
        RenderTexture.active=null;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
    }
#endif
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern void ExitProcess(uint code);
    static void Check(bool ok,string label){
        if(!ok)throw new Exception("Failed "+label);
        Debug.Log("ChatSmoke: "+label);
    }
    static void Click(GameObject panel,string caption){
        foreach(var b in panel.GetComponentsInChildren<Button>(true)){
            if(!b.gameObject.activeInHierarchy)continue;
            Text text=b.GetComponentInChildren<Text>(true);
            if(text && text.text==caption){b.onClick.Invoke();return;}
        }
        throw new Exception("Button not found "+caption);
    }
    public static void Run(){
        int code=2;
        try{
            var owners=Resources.FindObjectsOfTypeAll<MenuActions>();
            Check(owners.Length>0,"menu owners "+owners.Length);
            GameObject panel=null;
            foreach(var owner in owners){
                TianyiSkin.Attach(owner);
                foreach(var e in owner.menuEntries)
                    if(e.menu && e.menu.name=="ChatMenuPanel")panel=e.menu;
            }
            Check(panel!=null,"chat panel");
            var chat=panel.transform.Find("DeepSeek Chat");
            var settings=panel.transform.Find("DeepSeek Settings");
            Check(chat && settings && panel.GetComponent<Image>().enabled,"native controls and backdrop");
            int old=0;
            for(int i=0;i<panel.transform.childCount;i++){
                GameObject g=panel.transform.GetChild(i).gameObject;
                if(g.name=="Chat"){Check(!g.activeSelf,"local Chat disabled");old++;}
            }
            Check(old>0,"legacy nodes "+old);
            var client=typeof(TianyiSkin).GetField("chat",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            var tick=client.GetType().GetMethod("Tick");
            // BeforeSceneLoad leaves the original canvas hierarchy inactive.
            // Run the actual panel on a temporary active canvas for this test.
            for(var tr=panel.transform;tr;tr=tr.parent)
                Debug.Log("ChatSmoke: "+tr.gameObject.name+" self="+tr.gameObject.activeSelf+" hierarchy="+tr.gameObject.activeInHierarchy);
            if(!panel.transform.parent.gameObject.activeInHierarchy){
#if CHECK_TEXT
                var parent=panel.transform.parent;
                parent.SetParent(new GameObject("Test").transform,false);
                parent.gameObject.SetActive(true);
#else
                var root=new GameObject("SmokeCanvas",typeof(RectTransform),typeof(Canvas));
                panel.transform.SetParent(root.transform,false);
#endif
            }
            panel.SetActive(true);
            Check(panel.activeInHierarchy,"panel open");
            tick.Invoke(client,null);
            Check(settings.gameObject.activeInHierarchy,"first use settings");
            InputField key=null;
            foreach(var f in settings.GetComponentsInChildren<InputField>(true))
                if(f.contentType==InputField.ContentType.Password)key=f;
            Check(key && key.text=="","empty password field");
            Check(key.textComponent.font.HasCharacter('洛') && key.textComponent.font.HasCharacter('你'),"Chinese font");
#if CHECK_TEXT
            Click(panel,"恢复默认");
            Capture(panel,client,tick,433,497,"config-small");
            Capture(panel,client,tick,640,480,"config-640");
            Capture(panel,client,tick,1280,800,"config-large");
#endif
            Click(panel,"deepseek-flash    ⇄");
            Click(panel,"deepseek-v4-pro    ⇄");
            Click(panel,"测试连接");
            Click(panel,"返回");tick.Invoke(client,null);
            Check(chat.gameObject.activeInHierarchy && !settings.gameObject.activeInHierarchy,"chat view");
            var field=chat.GetComponentInChildren<InputField>(true);
            field.text="离线测试";
            Check(field.text=="离线测试","Chinese input");
#if CHECK_TEXT
            Capture(panel,client,tick,640,480,"chat-640");
#endif
            Click(panel,"发送");
            Check(settings.gameObject.activeInHierarchy,"no key redirects to settings");
            Click(panel,"返回");Click(panel,"清空");
            Check(field.text=="","clear");
            Click(panel,"API 设置");Click(panel,"×");tick.Invoke(client,null);
            Check(!panel.activeSelf,"close");
            var asm=typeof(TianyiSkin).Assembly;
            var session=asm.GetType("DeepSeekSession");
            var instance=Activator.CreateInstance(session,true);
            var body=(string)session.GetMethod("Body",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(instance,new object[]{"deepseek-flash","","你好"});
            Check(body.Contains("deepseek-flash") && body.Contains("你好"),"Mono request serialization");
#if !CHECK_TEXT
            var vault=asm.GetType("DeepSeekKey");
            const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
            var read=vault.GetMethod("Read",flags);
            Check((string)read.Invoke(null,null)=="","isolated test credential empty");
            try{
                Check((bool)vault.GetMethod("Save",flags).Invoke(null,new object[]{"offline-test"}),"test credential save");
                Check((string)read.Invoke(null,null)=="offline-test","test credential read");
            }finally{
                Check((bool)vault.GetMethod("Clear",flags).Invoke(null,null),"test credential remove");
            }
#endif
            Debug.Log("ChatSmoke: PASS");
            code=0;
        }catch(Exception e){Debug.LogError("ChatSmoke: "+e);}
        ExitProcess((uint)code);
    }
}
