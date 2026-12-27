using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Kirurobo;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Button = UnityEngine.UI.Button;

// Driven by the existing UGUI canvas. No new native window or input thread.
internal sealed class TianyiSizing
{
    const string Pref="Tianyi.UnityUI.Size.";
    readonly Canvas canvas;
    readonly RectTransform root,outer;
    readonly Transform header,footer;
    readonly Vector3 headOrigin,footOrigin;
    readonly List<RectTransform> pages=new List<RectTransform>();
    readonly List<RectTransform> overlays=new List<RectTransform>();
    readonly List<Image> grips=new List<Image>();
    readonly TMP_FontAsset font;
    readonly Color ink=new Color32(13,39,80,255);
    readonly Color teal=new Color32(0,121,151,255);
    readonly Color gripTint=new Color32(48,183,224,155);
    readonly Color invisible=new Color32(48,183,224,2);
    readonly Vector2 original;
    readonly Button preset;
    RectTransform bar,shade,card;
    TMP_Text windowLabel,feedback,typeLabel;
    TMP_InputField fieldW,fieldH;
    TianyiFrame frame,start,preferred;
    Vector2 down,previousWindow;
    int active,hover,lastFrame=-1,restoreWait=3,settle;
    int side=1;
    bool shown,registered,restoreHit,restoreThrough,recordWindow;
    UniWindowController captured;
    public bool Alive=>root!=null;

    public TianyiSizing(GameObject panel)
    {
        canvas=panel.GetComponent<Canvas>();
        root=panel.transform as RectTransform;
        outer=root.Find("OuterMenu") as RectTransform;
        header=outer.Find("HeaderToggles");
        footer=outer.Find("FooterToggles");
        headOrigin=header.localPosition;footOrigin=footer.localPosition;
        original=outer.anchoredPosition;
        foreach(string name in new[]{"Main Menu","Debugging","Color Menu"})
            if(root.Find(name) is RectTransform rt)pages.Add(rt);
        foreach(string name in new[]{"AllowedSoundApps","VRMMenu","ModList"})
            if(outer.Find(name) is RectTransform rt)overlays.Add(rt);
        preset=header.Find("Resize Window/Resizer")?.GetComponent<Button>();
        // Reuse the VRM button font, which includes the original Chinese fallbacks.
        var source=footer.Find("LoadModel/Text (TMP)")?.GetComponent<TMP_Text>();
        font=source?source.font:outer.GetComponentInChildren<TMP_Text>(true).font;
        preferred=new TianyiFrame(Read("X",(int)original.x),Read("Y",(int)original.y),Read("W",520),Read("H",760));
        Build();
    }
    static int Read(string key,int fallback)=>PlayerPrefs.GetInt(Pref+key,fallback);
    static void Put(string key,float v)=>PlayerPrefs.SetInt(Pref+key,Mathf.RoundToInt(v));
    void CommitPanel()
    {
        preferred=frame;preferred.x*=side;
        Put("X",preferred.x);Put("Y",preferred.y);Put("W",frame.w);Put("H",frame.h);
        PlayerPrefs.Save();
    }
    static RectTransform Box(Transform parent,string name,float x,float y,float width,float height)
    {
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);
        Place(r,x,y,width,height);return r;
    }
    static void Place(RectTransform r,float x,float y,float width,float height)
    {
        r.sizeDelta=new Vector2(width,height);r.anchoredPosition=new Vector2(x,y);
    }
    static Image Picture(RectTransform r,string material)
    {
        var img=r.gameObject.AddComponent<Image>();
        if(material!=null)img.material=TianyiSkin.Get(material);
        return img;
    }
    TMP_Text Label(RectTransform r,string text,float size,Color color)
    {
        var rt=Box(r,"Label",0,0,r.sizeDelta.x-8,r.sizeDelta.y-2);
        var t=rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.font=font;t.fontSize=size;t.alignment=TextAlignmentOptions.Center;
        t.color=color;t.raycastTarget=false;t.text=text;
        return t;
    }
    TMP_Text ActionButton(RectTransform parent,string name,string text,float x,float y,float width,float height,
        Action action,bool primary=false,float size=22)
    {
        var r=Box(parent,name,x,y,width,height);
        var img=Picture(r,primary?"controls/pill_aqua":"controls/pill_milk");
        var b=r.gameObject.AddComponent<Button>();b.targetGraphic=img;
        var colors=b.colors;
        colors.highlightedColor=new Color32(200,246,255,255);
        colors.pressedColor=new Color32(142,215,245,255);
        b.colors=colors;b.onClick.AddListener(()=>action());
        return Label(r,text,size,ink);
    }
    TMP_InputField Number(RectTransform parent,string name,float x,float y)
    {
        var r=Box(parent,name,x,y,219,63);
        var img=Picture(r,"controls/input");
        var viewport=Box(r,"Viewport",0,0,193,58);
        var value=Label(viewport,"",30,ink);
        var field=r.gameObject.AddComponent<TMP_InputField>();
        field.targetGraphic=img;field.textViewport=viewport;field.textComponent=value;
        field.contentType=TMP_InputField.ContentType.IntegerNumber;
        field.characterLimit=4;field.richText=false;
        return field;
    }
    void Build()
    {
        // The row lives below the scroll view, above the original footer.
        bar=Box(root,"Tianyi sizes",0,0,650,62);
        windowLabel=ActionButton(bar,"Window size","透明窗口",-226,0,142,54,OpenWindow);
        ActionButton(bar,"Reset panel","重置大小",-76,0,140,54,ResetPanel);
        ActionButton(bar,"Smaller type","-",38,0,60,54,()=>SetType(TianyiTypography.Percent-10),false,32);
        typeLabel=ActionButton(bar,"Type scale","字号 "+TianyiTypography.Percent+"%",151,0,154,54,
            ()=>SetType(TianyiTypography.Default),false,23);
        ActionButton(bar,"Larger type","+",264,0,60,54,()=>SetType(TianyiTypography.Percent+10),false,30);
        for(int i=0;i<8;i++){
            var img=Picture(Box(root,"Resize "+i,0,0,1,1),null);
            img.color=invisible;grips.Add(img);
        }
        shade=Box(root,"Transparent window settings",0,0,1,1);
        shade.gameObject.SetActive(false);
        Picture(shade,null).color=new Color32(17,47,86,105);
        card=Box(shade,"Window size",0,0,586,535);
        Picture(card,"background/chat");
        Label(Box(card,"Title",0,207,515,58),"透明窗口大小",32,ink);
        Label(Box(card,"Width",-128,144,226,38),"Width (px)",22,teal);
        Label(Box(card,"Height",128,144,226,38),"Height (px)",22,teal);
        fieldW=Number(card,"Width input",-128,87);
        fieldH=Number(card,"Height input",128,87);
        Label(Box(card,"Multiply",0,87,39,58),"×",26,ink);
        ActionButton(card,"Small","768 × 512",-171,-4,163,53,()=>Pick(768,512),false,20);
        ActionButton(card,"Normal","1536 × 1024",0,-4,163,53,()=>Pick(1536,1024),false,20);
        ActionButton(card,"Large","2048 × 1536",171,-4,163,53,()=>Pick(2048,1536),false,20);
        feedback=Label(Box(card,"Hint",0,-92,548,86),"",20,teal);
        ActionButton(card,"Cancel","取消",-121,-194,215,61,Cancel);
        ActionButton(card,"Apply","应用",121,-194,215,61,ApplyWindow,true);
    }
    void SetType(int value){
        typeLabel.text=TianyiTypography.Set(value)?"字号 "+TianyiTypography.Percent+"%":"保存失败";
    }
    void Pick(int w,int h)
    {
        fieldW.text=w.ToString();fieldH.text=h.ToString();
        feedback.color=teal;feedback.text="W  640–7680      H  480–4320\n只调整透明窗口，模型缩放保持不变";
    }
    void OpenWindow(){
        var s=WindowSize();
        Pick(Mathf.RoundToInt(s.x),Mathf.RoundToInt(s.y));
        shade.gameObject.SetActive(true);Highlight(0);
    }
    void Cancel(){shade.gameObject.SetActive(false);}
    static Vector2 WindowSize(){
        var c=UniWindowController.current;
        var v=c?c.windowSize:Vector2.zero;
        return v.x>0&&v.y>0?v:new Vector2(Screen.width,Screen.height);
    }
    void ApplyWindow(){
        if(!int.TryParse(fieldW.text,out int w)||!int.TryParse(fieldH.text,out int h)||!TianyiFrame.ValidWindow(w,h)){
            feedback.color=new Color32(173,44,54,255);
            feedback.text="请输入有效范围内的整数\nW  640–7680      H  480–4320";return;
        }
        if(!Resize(w,h)){feedback.text="当前无法调整，请切回窗口模式后重试";return;}
        // Keep the legacy three-size shortcut in sync with a matching preset.
        var save=SaveLoadHandler.Instance;
        if(save && save.data!=null){
            if(w==768&&h==512)save.data.windowSizeState=SaveLoadHandler.SettingsData.WindowSizeState.Small;
            if(w==1536&&h==1024)save.data.windowSizeState=SaveLoadHandler.SettingsData.WindowSizeState.Normal;
            if(w==2048&&h==1536)save.data.windowSizeState=SaveLoadHandler.SettingsData.WindowSizeState.Big;
        }
        Cancel();
    }
    static Rect Monitor(Vector2 pos,Vector2 size)
    {
        Rect best=new Rect(pos,size);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        float area=0;
        int n=UniWindowController.GetMonitorCount();
        for(int i=0;i<n;i++){
            var r=UniWindowController.GetMonitorRect(i);
            float a=Math.Max(0,Math.Min(pos.x+size.x,r.xMax)-Math.Max(pos.x,r.xMin))*
                Math.Max(0,Math.Min(pos.y+size.y,r.yMax)-Math.Max(pos.y,r.yMin));
            if(a>area){best=r;area=a;}
        }
#endif
        return best;
    }
    bool Resize(int w,int h)
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        var c=UniWindowController.current;
        if(!c||c.isZoomed||c.shouldFitMonitor||c.windowSize.x<=0)return false;
        var pos=c.windowPosition;var sz=c.windowSize;
        Rect monitor=Monitor(pos,sz);
        c.windowSize=new Vector2(w,h);
        c.windowPosition=new Vector2(TianyiFrame.NewOrigin(pos.x,sz.x,w,monitor.xMin,monitor.width),
            TianyiFrame.NewOrigin(pos.y,sz.y,h,monitor.yMin,monitor.height));
        RecordAfterResize();
        return true;
#else
        return false;
#endif
    }
    void RecordAfterResize(){settle=3;recordWindow=true;}
    void WindowTick()
    {
        if(!registered){
            // All original Start methods have completed before the first render.
            if(preset)preset.onClick.AddListener(RecordAfterResize);
            registered=true;
        }
        if(restoreWait>0 && --restoreWait==0){
            int w=Read("WindowW",0),h=Read("WindowH",0);
            if(!recordWindow&&TianyiFrame.ValidWindow(w,h)&&!Resize(w,h))restoreWait=-1;
        }
        if(recordWindow&&--settle<=0){
            var v=WindowSize();
            if(TianyiFrame.ValidWindow(Mathf.RoundToInt(v.x),Mathf.RoundToInt(v.y))){
                Put("WindowW",v.x);Put("WindowH",v.y);PlayerPrefs.Save();
            }
            recordWindow=false;
        }
    }
    TianyiFrame View()
    {
        float w=root.rect.width,h=root.rect.height;
        float left=-w/2,right=w/2,bottom=-h/2,top=h/2;
        var win=UniWindowController.current;
        if(win && win.windowSize.x>0 && win.windowSize.y>0){
            var s=win.windowSize;var p=win.windowPosition;var screen=Monitor(p,s);
            float x1=Math.Max(0,(screen.xMin-p.x)/s.x),x2=Math.Min(1,(screen.xMax-p.x)/s.x);
            float y1=Math.Max(0,(screen.yMin-p.y)/s.y),y2=Math.Min(1,(screen.yMax-p.y)/s.y);
            if((x2-x1)*w>=150&&(y2-y1)*h>=150){
                left=(x1-.5f)*w;right=(x2-.5f)*w;bottom=(y1-.5f)*h;top=(y2-.5f)*h;
            }
        }
        return new TianyiFrame((left+right)/2,(bottom+top)/2,right-left-10,top-bottom-10);
    }
    void ResetPanel(){
        preferred=new TianyiFrame(original.x,original.y,520,760);
        Put("X",original.x);Put("Y",original.y);Put("W",520);Put("H",760);PlayerPrefs.Save();
        Refit();
    }
    void Refit(){
        var f=preferred;f.x*=side;
        // At small canvas scales give the default panel enough room to read.
        // Preserve manually dragged dimensions, even if they are smaller.
        if(f.w==520 && f.h==760 && canvas.scaleFactor>0){
            float boost=Mathf.Clamp(435f/(520*canvas.scaleFactor),1,950f/520);
            f.w*=boost;f.h*=boost;
        }
        Arrange(f.Fit(View()));
    }
    float Strip=>Math.Max(7,Math.Min(15,7/Math.Max(.01f,canvas.scaleFactor)));
    void Arrange(TianyiFrame next){
        frame=next;
        float k=frame.Scale,x=frame.x,y=frame.y,delta=frame.Stretch;
        var scale=new Vector3(k,k,k);
        outer.localScale=scale;
        Place(outer,x,y,650,950+delta);
        header.localPosition=headOrigin+new Vector3(0,delta/2,0);
        footer.localPosition=footOrigin-new Vector3(0,delta/2,0);
        foreach(var overlay in overlays)overlay.sizeDelta=new Vector2(650,812+delta);
        foreach(var page in pages){
            page.localScale=scale;
            Place(page,x,y+50.5f*k,650,634+delta);
        }
        bar.localScale=scale;
        bar.anchoredPosition=new Vector2(x,y-(310+delta/2)*k);
        float w=frame.w,h=frame.h,b=Strip,a=b*2.25f;
        // Keep the scrollbar usable. Only the slim outer edge catches a drag.
        Place(grips[0].rectTransform,x-w/2+b/2,y,b,h-a*2);
        Place(grips[1].rectTransform,x+w/2-b/2,y,b,h-a*2);
        Place(grips[2].rectTransform,x,y-h/2+b/2,w-a*2,b);
        Place(grips[3].rectTransform,x,y+h/2-b/2,w-a*2,b);
        for(int i=0;i<4;i++){
            Place(grips[4+i].rectTransform,x+((i&1)==0?-1:1)*(w-a)/2,
                y+((i&2)==0?-1:1)*(h-a)/2,a,a);
            grips[i+4].color=new Color32(51,187,219,62);
        }
        Place(shade,x,y,w,h);
        card.localScale=Vector3.one*Math.Min(k,(h-16)/535);
    }
    void Highlight(int edge)
    {
        if(hover==edge)return;
        hover=edge;
        for(int i=0;i<8;i++){
            int e=i<4?1<<i:((i&1)==0?1:2)|((i&2)==0?4:8);
            grips[i].color=e==edge?gripTint:i<4?invisible:new Color32(51,187,219,62);
        }
    }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    [DllImport("user32.dll",EntryPoint="LoadCursorW")] static extern IntPtr LoadCursor(IntPtr instance,IntPtr id);
    [DllImport("user32.dll")] static extern IntPtr SetCursor(IntPtr cursor);
#endif
    void Pointer(int edge){
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        if(edge!=0||hover!=0){
            int id=edge==0?32512:edge<=2?32644:edge==4||edge==8?32645:edge==6||edge==9?32642:32643;
            SetCursor(LoadCursor(IntPtr.Zero,new IntPtr(id)));
        }
#endif
        Highlight(edge);
    }
    void Begin(int edge,Vector2 p){
        down=p;active=edge;start=frame;
        captured=UniWindowController.current;
        if(captured){
            restoreHit=captured.isHitTestEnabled;restoreThrough=captured.isClickThrough;
            captured.isHitTestEnabled=false;captured.isClickThrough=false;
        }
    }
    public void Release(){
        var dragging=active!=0;active=0;
        if(captured){captured.isHitTestEnabled=restoreHit;captured.isClickThrough=restoreThrough;}
        captured=null;
        Pointer(0);
        if(dragging)CommitPanel();
    }
    Vector2 seenSize,seenPos;
    TianyiFrame limits;
    public void Tick()
    {
        if(Time.frameCount==lastFrame)return;
        lastFrame=Time.frameCount;
        WindowTick();
        if(!root.gameObject.activeInHierarchy||!outer.gameObject.activeInHierarchy){
            if(shown){Release();Cancel();shown=false;}
            return;
        }
        if(root.rect.width<1||root.rect.height<1)return;
        var size=WindowSize();
        var win=UniWindowController.current;
        var pos=win?win.windowPosition:Vector2.zero;
        var cs=root.rect.size;
        bool flipped=shown&&(outer.anchoredPosition-new Vector2(frame.x,frame.y)).sqrMagnitude>1;
        if(!shown||flipped||size!=previousWindow||pos!=seenPos||cs!=seenSize){
            if(active!=0)Release();
            if(frame.w==0||flipped||Math.Abs(outer.anchoredPosition.x-frame.x)>1)
                side=outer.anchoredPosition.x<0?-1:1;
            shown=true;previousWindow=size;seenPos=pos;seenSize=cs;
            windowLabel.text="透明窗口";
            Refit();
        }
        if(!Application.isFocused||shade.gameObject.activeSelf){
            if(active!=0||hover!=0)Release();
            if(shade.gameObject.activeSelf&&Input.GetKeyDown(KeyCode.Escape))Cancel();
            return;
        }
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(root,Input.mousePosition,canvas.worldCamera,out var p)){
            if(active!=0&&!Input.GetMouseButton(0))Release();
            return;
        }
        p-=root.rect.center;
        if(active!=0){
            Arrange(start.Drag(active,p.x-down.x,p.y-down.y,limits));
            if(!Input.GetMouseButton(0)){Release();return;}
            Pointer(active);return;
        }
        int edge=frame.Edge(p.x,p.y,Strip);
        Pointer(edge);
        if(edge!=0&&Input.GetMouseButtonDown(0)){limits=View();Begin(edge,p);}
    }
}
