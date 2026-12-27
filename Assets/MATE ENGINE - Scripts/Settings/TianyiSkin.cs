using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Reuse the original canvases and radial actions for the skin, resizing and chat.
public static class TianyiSkin
{
    static readonly Color Ink = new Color32(32,59,112,255);
    static readonly Color Aqua = new Color32(0,121,151,255);
    static readonly Color Muted = new Color32(102,130,163,210);
    static readonly Dictionary<string,Material> materials = new Dictionary<string,Material>();
    static readonly Dictionary<int,Material[]> rings = new Dictionary<int,Material[]>();
    static readonly List<Wheel> wheels = new List<Wheel>();
    static readonly List<GameObject> windows = new List<GameObject>();
    static string Root => Path.Combine(Application.streamingAssetsPath,"TianyiSkin");
    static Texture2D Load(string id)
    {
        var tex = new Texture2D(2,2,TextureFormat.RGBA32,false);
        if(!ImageConversion.LoadImage(tex,File.ReadAllBytes(Path.Combine(Root,id+".png"))))
            throw new InvalidDataException(id);
        tex.wrapMode=TextureWrapMode.Clamp;
        return tex;
    }
    // The prebuilt player has the old texture serialized into its scene.
    public static Texture2D TrayIcon(Texture2D fallback)
    {
        try
        {
            var texture = Load("icons/app");
            Debug.Log("Tianyi tray: app.png " + texture.width + "x" + texture.height);
            return texture;
        }
        catch(Exception e)
        {
            Debug.LogWarning("Tianyi tray: using scene icon. " + e.Message);
            return fallback;
        }
    }
    static Material WithTexture(Texture2D tex)
    {
        return new Material(Graphic.defaultGraphicMaterial) { mainTexture=tex };
    }
    internal static Material Get(string id)
    {
        if(!materials.TryGetValue(id,out var mat) || !mat)
            materials[id]=mat=WithTexture(Load(id));
        return mat;
    }
    static Material Pixels(Color32[] pixels,int size)
    {
        var t=new Texture2D(size,size,TextureFormat.RGBA32,false);
        t.wrapMode=TextureWrapMode.Clamp;
        t.SetPixels32(pixels);t.Apply(false,true);
        return WithTexture(t);
    }
    static Material[] Ring(int count)
    {
        if(rings.TryGetValue(count,out var pair) && pair[0] && pair[1])return pair;
        var rim=((Texture2D)Get("wheel/rim").mainTexture).GetPixels32();
        Material Tile(string name,bool idle){
            var tile=((Texture2D)Get("wheel/"+name).mainTexture).GetPixels32();
            return Pixels(TianyiWheelPixels.Paint(count,tile,idle?rim:null),TianyiWheelPixels.Side);
        }
        return rings[count]=new[]{Tile("chat_idle",true),Tile("chat_hover",false)};
    }

    // Unity UI Image falls back to material.mainTexture with no active sprite.
    // This works in the existing stripped Windows player without Sprite.Create.
    static void Surface(Image image,Material mat)
    {
        if(image.material==mat && image.sprite==null && image.overrideSprite==null)return;
        image.sprite=null; image.overrideSprite=null;
        image.material=mat;
    }
    static void Paint(Image image,string id)
    {
        Surface(image,Get(id));image.color=Color.white;
    }
    static Material Symbol(string id)
    {
        switch(id){
            case "settings":return Get("icons/settings_white");
            case "dances":return Get("icons/music_white");
            case "chat":return Get("icons/chat_white");
            case "alarm":return Get("icons/alarm_white");
            case "chibi":return Get("icons/diamond_white");
            case "bigscreen":
            case "blendshapes":
                // Screen corners and adjustment sliders replace face-shaped icons.
                if(materials.TryGetValue(id,out var mat)&&mat)return mat;
                var mark=new Color32[128*128];
                for(int y=0;y<128;y++)for(int x=0;x<128;x++){
                    int a=Math.Abs(x-64), b=Math.Abs(y-64);
                    bool on=id=="bigscreen" ? (a<=51&&b<=44&&((a>=43&&b>=16)||(b>=36&&a>=23))) :
                        (a<51&&(b<=3||Math.Abs(b-32)<=3))||
                        (x-24)*(x-24)+(y-32)*(y-32)<105 ||
                        (x-83)*(x-83)+(y-64)*(y-64)<105 ||
                        (x-46)*(x-46)+(y-96)*(y-96)<105;
                    if(on)mark[y*128+x]=new Color32(255,255,255,255);
                }
                return materials[id]=Pixels(mark,128);
            default:return null; // Keep original clothing, food and unsnap glyphs.
        }
    }
    sealed class Wheel
    {
        public Xamin.CircleSelector selector;
        public Transform buttons,separators;
        public Image background,cursor;
        public void Refresh(){
            if(!selector.isActiveAndEnabled || selector.transform.localScale.x<.001f)return;
            int n=buttons.childCount;
            if(n==0||n>10)return;
            var art=Ring(n);
            Surface(background,art[0]);Surface(cursor,art[1]);
            background.color=Color.white;
            if(separators && separators.gameObject.activeSelf)separators.gameObject.SetActive(false);
            var current=cursor.enabled ? selector.SelectedSegment : null;
            for(int i=0;i<n;i++){
                Transform tr=buttons.GetChild(i);
                var button=tr.GetComponent<Xamin.Button>();
                var img=tr.GetComponent<Image>();
                if(!button||!img)continue;
                var icon=Symbol(button.id);
                if(icon!=null)Surface(img,icon);
                bool selected=tr.gameObject==current;
                img.color=!button.unlocked?Muted:selected?Color.white:Ink;
                if(selected){
                    var p=tr.localPosition;
                    cursor.rectTransform.localRotation=Quaternion.Euler(0,0,-Mathf.Atan2(p.x,p.y)*57.2957795f);
                    cursor.color=button.unlocked?Color.white:Muted;
                }
            }
        }
    }

    static void Restyle(Image img)
    {
        var tr=img.transform;
        string name=img.gameObject.name, parent=tr.parent?tr.parent.gameObject.name:"";
        if(name=="Viewport" || name=="BLUR" || img.color.a<=0.001f)return;
        if(name=="OuterMenuAlarm"){Paint(img,"background/alarm");return;}
        if(name=="ChatMenuPanel"||name=="TalkPanel"){Paint(img,"background/chat");return;}
        if(name=="OuterMenu"||name=="Tutorial"||name=="Menu"&&parent=="Clothes"){
            Paint(img,name=="Tutorial"?"background/music":"background/notes");return;
        }
        if(parent=="Category Background"||name=="MMDMenu"||name=="AllowedSoundApps"||name=="Allowed Apps"){
            Paint(img,"background/notes_body");return;
        }
        if(name=="Searchbar"||name=="RunningAppsDropdown"||name=="Graphics"||name=="Dance Trail"||
            name=="Hours"||name=="Minutes"||name=="AlarmText"||img.GetComponent<TMP_Dropdown>()){
            Paint(img,"controls/input");return;
        }
        if(name=="Checkmark"||name=="Item Checkmark"){
            Paint(img,"icons/check_white");img.color=Aqua;return;
        }
        if(name=="Background"){
            if(tr.parent && tr.parent.GetComponent<Toggle>())Paint(img,"controls/checkbox");
            else if(img.GetComponentInParent<Slider>(true))Paint(img,"controls/rail");
            return;
        }
        if(name=="Handle"){
            Paint(img,img.GetComponentInParent<Scrollbar>(true)?"controls/tab_track":"controls/knob");return;
        }
        if(name=="Fill"){Paint(img,"controls/fill");return;}
        if(name=="Scrollbar Vertical"||name=="Scrollbar"){Paint(img,"controls/rail");return;}
        if(name=="MenuPanel"||name.StartsWith("Color Section")||name=="Item Background"){
            Paint(img,"controls/alarm_row");return;
        }
        if(name=="PLAY"||name=="PREVIOUS"||name=="NEXT"||name=="STOP"){
            if(name!="STOP")Paint(img,"icons/"+(name=="PLAY"?"play":name=="PREVIOUS"?"prev":"next")+"_white");
            else img.material=null;
            img.color=Aqua;return;
        }
        if(name=="Resizer"&&parent=="Settings"){Paint(img,"icons/settings_white");img.color=Ink;return;}
        if(name=="Button"&&parent=="Close App"){Paint(img,"icons/close_white");img.color=Ink;return;}
        if(img.GetComponent<UnityEngine.UI.Button>()){
            if(name=="Button"&&parent!="AppItemPrefab"||name=="Resizer"||name=="Refresh Button"||name=="DanceSettings"){
                img.material=null;img.color=Ink;return;
            }
            Paint(img,Primary(name)?"controls/pill_aqua":"controls/pill_milk");
        }
    }
    static bool Primary(string name)=>name=="LoadModel"||name=="Finish"||name=="Next"||name=="Apply";
    static void Panel(GameObject panel)
    {
        if(windows.Contains(panel))return;
        windows.Add(panel);
        foreach(var img in panel.GetComponentsInChildren<Image>(true))Restyle(img);
        foreach(var text in panel.GetComponentsInChildren<TMP_Text>(true)){
            if(text.color.a<.001f)continue;
            var parent=text.transform.parent;
            var tint=parent && Primary(parent.gameObject.name)?Color.white:Ink;
            tint.a=text.color.a;text.color=tint;
        }
        foreach(var text in panel.GetComponentsInChildren<Text>(true)){
            var color=Ink;color.a=text.color.a;text.color=color;
        }
        foreach(var tip in panel.GetComponentsInChildren<UiTooltip>(true)){
            tip.bubbleSprite=null;tip.bubbleMaterial=Get("controls/bubble_in");
            tip.bubbleColor=Color.white;tip.fontColor=Ink;
        }
        foreach(var control in panel.GetComponentsInChildren<Selectable>(true)){
            if(control.transition!=Selectable.Transition.ColorTint)continue;
            var colors=control.colors;
            colors.normalColor=Color.white;
            colors.highlightedColor=new Color32(187,244,255,255);
            colors.pressedColor=new Color32(120,201,238,255);
            colors.selectedColor=new Color32(209,242,255,255);
            colors.disabledColor=new Color32(183,199,220,170);
            control.colors=colors;
        }
    }
    static TianyiSizing sizing;
    static TianyiChat chat;
    static void BeforeDraw()
    {
        TianyiTypography.Tick(windows);
        TianyiDance.Tick();
        if(chat!=null){
            try{
                if(chat.Alive)chat.Tick();
                else {chat.Dispose();chat=null;}
            }catch(Exception ex){
                Debug.LogWarning("Tianyi chat: "+ex.GetType().Name);
                chat.Dispose();chat=null;
            }
        }
        if(sizing!=null){
            try{
                if(sizing.Alive)sizing.Tick();
                else {sizing.Release();sizing=null;}
            }catch(Exception ex){
                Debug.LogWarning("Tianyi sizing: "+ex);
                sizing?.Release();sizing=null;
            }
        }
        for(int i=wheels.Count-1;i>=0;i--){
            if(!wheels[i].selector){wheels.RemoveAt(i);continue;}
            try{wheels[i].Refresh();}
            catch(Exception e){Debug.LogWarning("Tianyi wheel: "+e.Message);wheels.RemoveAt(i);}
        }
        if(wheels.Count==0&&sizing==null&&chat==null)Canvas.preWillRenderCanvases-=BeforeDraw;
    }
    // These panels are manually positioned. Their background images are
    // siblings, and Experimental belongs to MenuPanel rather than Main Menu.
    static void CompactSettings(Transform options)
    {
        if(!options)return;
        foreach(var name in new[]{"= AI","= DEBUG/Delete AI History","= STEAM DLC","= FOOD SYSTEM","= MINECRAFT"})
            options.Find(name)?.gameObject.SetActive(false);

        var backgrounds=options.Find("Category Background") as RectTransform;
        if(!backgrounds)return;
        // Image 10 belonged to the previously removed local chat settings.
        foreach(var id in new[]{10,12,13,14})
            backgrounds.Find("Image ("+id+")")?.gameObject.SetActive(false);

        var panel=options.parent as RectTransform;
        var content=panel?panel.parent as RectTransform:null;
        var layout=content?content.GetComponent<VerticalLayoutGroup>():null;
        var last=backgrounds.Find("Image (9)") as RectTransform;
        if(!last||!layout)return;
        // Main Menu is a plain Transform. On the first layout its RectTransform
        // children still have zero local positions until their anchors resolve.
        // Preserve the authored offsets across the early content resize.
        var offsets=new List<(RectTransform row,Vector2 position)>();
        foreach(Transform child in options)
            if(child is RectTransform r)offsets.Add((r,r.anchoredPosition));
        void Append(RectTransform section,RectTransform image){
            if(!section||!image)return;
            float y=last.anchoredPosition.y+last.rect.yMin-10f-image.rect.yMax;
            var shift=Vector2.up*(y-image.anchoredPosition.y);
            image.anchoredPosition+=shift;
            section.anchoredPosition+=shift;
            last=image;
        }
        Append(options.Find("= DEBUG") as RectTransform,backgrounds.Find("Image (11)") as RectTransform);
        Append(panel.Find("Experimental") as RectTransform,backgrounds.Find("Image (15)") as RectTransform);

        // The player exposes the old bottom padding as read-only. Keep the
        // horizontal layout, but size the scroll area to the final visible card.
        float end=backgrounds.anchoredPosition.y+last.anchoredPosition.y+last.rect.yMin;
        var fitter=content.GetComponent<ContentSizeFitter>();
        if(fitter)fitter.verticalFit=ContentSizeFitter.FitMode.Unconstrained;
        // Retain the serialized MenuPanel height and its half-height inset.
        layout.childControlHeight=false;
        float height=layout.padding.top+panel.rect.height*.5f-end+16f;
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
        foreach(var item in offsets)
            if(item.row.name!="= DEBUG")item.row.anchoredPosition=item.position;
        LayoutRebuilder.MarkLayoutForRebuild(content);
    }
    public static void Attach(MenuActions owner)
    {
        try{
            if(!Directory.Exists(Root))return;
            var root=owner.radialMenuObject;
            if(root){
                var tr=root.transform;
                var wheel=new Wheel{
                    selector=root.GetComponent<Xamin.CircleSelector>(),
                    buttons=tr.Find("Buttons"),separators=tr.Find("Separators"),
                    cursor=tr.Find("Cursor")?.GetComponent<Image>(),
                    background=tr.Find("Background")?.GetComponent<Image>()
                };
                if(wheel.selector&&wheel.buttons&&wheel.cursor&&wheel.background){
                    wheels.Add(wheel);
                    Canvas.preWillRenderCanvases-=BeforeDraw;
                    Canvas.preWillRenderCanvases+=BeforeDraw;
                }
            }
            windows.RemoveAll(p=>!p);
            foreach(var entry in owner.menuEntries){
                if(!entry.menu)continue;
                switch(entry.menu.name){
                    case "SettingsMenuCanvas":
                        var options=entry.menu.transform.Find("Main Menu/Viewport/Content/MenuPanel/Main Menu");
                        CompactSettings(options);
                        Panel(entry.menu);
                        if(sizing==null||!sizing.Alive){
                            sizing=new TianyiSizing(entry.menu);
                            Canvas.preWillRenderCanvases-=BeforeDraw;
                            Canvas.preWillRenderCanvases+=BeforeDraw;
                        }
                        break;
                    case "ChatMenuPanel":
                        if(chat==null||!chat.Alive){
                            Panel(entry.menu);
                            chat=new TianyiChat(entry.menu);
                            Canvas.preWillRenderCanvases-=BeforeDraw;
                            Canvas.preWillRenderCanvases+=BeforeDraw;
                        }
                        break;
                    case "Clothes":case "BlendshapeMenuCanvas":
                    case "Tutorial":case "TalkPanel":
                    case "AlarmMenuCanvas":
                        Panel(entry.menu);break;
                    case "DancePlayerMenuCanvas":
                        Panel(entry.menu);
                        TianyiDance.Attach(entry.menu);
                        Canvas.preWillRenderCanvases-=BeforeDraw;
                        Canvas.preWillRenderCanvases+=BeforeDraw;
                        break;
                }
            }
        }catch(Exception e){Debug.LogWarning("Tianyi skin: "+e.Message);}
    }
}
