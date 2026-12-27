using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static DanceSelection;

// Public entry points are shared by the source project and the Mono player.
public static class TianyiDance
{
    const string Key="Tianyi.Dance.Selection.v1";
    static int stored=-2;
    static RuntimeAnimatorController catalog;
    static int available;
    static int Available(AvatarAnimatorController c){
        var controller=c && c.animator?c.animator.runtimeAnimatorController:null;
        if(!controller)return 0;
        if(catalog==controller)return available;
        int bits=0;
        foreach(var clip in controller.animationClips){
            if(!clip)continue;
            string name=clip.name;
            if(!name.StartsWith("PET_DANCING",StringComparison.Ordinal))continue;
            for(int i=0;i<Slots;i++)if(name==Clip(i)){bits|=1<<i;break;}
        }
        catalog=controller;
        available=bits;
        return bits;
    }
    static Picker view;
    internal static bool PlayerOpen=>view!=null&&view.PlayerOpen;
    static int Saved {
        get {
            if(stored==-2)stored=PlayerPrefs.GetInt(Key,-1);
            return stored;
        }
    }
    static int Mask(AvatarAnimatorController c)=>Selected(Saved,Available(c));
    // The animator shares its character-mode floats with idle and reactions.
    // Pin only the built-in Dance state and its cross-fades to the PET branch.
    public static bool UseHusbando(AvatarAnimatorController c){
        if(!c.enableHusbandoMode||c.isDancing)return false;
        var a=c.animator;
        if(!a||!a.runtimeAnimatorController)return true;
        return !a.GetBool("isDancing")&&!a.GetCurrentAnimatorStateInfo(0).IsName("Dance")
            &&!(a.IsInTransition(0)&&a.GetNextAnimatorStateInfo(0).IsName("Dance"));
    }
    static void SetBranch(Animator a,bool other){
        a.SetFloat("isFemale",other?0:1);
        a.SetFloat("isMale",other?1:0);
    }
    public static bool BlockMusic(AvatarAnimatorController c)=>
        TianyiSinging.Enabled || MenuActions.IsMovementBlocked() || Mask(c)==0 || (view!=null && view.Opened);
    public static int PickStart(int min,int count,AvatarAnimatorController c){
        int mask=Mask(c);
        if(mask==0)return -1;
        SetBranch(c.animator,false);
        return Pick(mask,UnityEngine.Random.Range(0,Size(mask)));
    }
    public static int Advance(int start,int count,AvatarAnimatorController c){
        return Next(Mask(c),start);
    }
    public static bool Blend(int next,AvatarAnimatorController c){
        // Interpolating across a gap would briefly play every excluded clip.
        return next>0 && Mathf.Abs(c.animator.GetFloat(Animator.StringToHash("DanceIndex"))-next)<=1.001f;
    }
    public static bool Preview(AvatarAnimatorController c){
        TianyiSkirt.Track(c);
        if(TianyiSinging.Enabled){
            TianyiSinging.Frame(c,PlayerOpen?view.Opened:MenuActions.IsMovementBlocked());
            // Keep the idle timer from starting new transitions during a song.
            if(TianyiSinging.OwnsBody)return true;
        }
        if(view==null || !view.Opened || !view.playing || c.isDancing || c.isDragging)return false;
        return view.Drive(c);
    }
    internal static void Attach(GameObject menu){
        if(view!=null && view.page)return;
        var outer=menu.transform.Find("OuterMenu");
        if(outer)view=new Picker(outer);
    }
    internal static void Tick(){
        if(!PlayerOpen||view.Opened)TianyiSinging.EndDemo();
        if(view==null)return;
        if(!view.page){view.Stop();view=null;return;}
        if(view.PlayerOpen&&!view.Opened)view.TickPlayer();
        if(!view.Opened && view.page.gameObject.activeSelf)view.Close();
    }

    sealed class Picker
    {
        internal readonly RectTransform page;
        internal bool Opened=>page && page.gameObject.activeInHierarchy;
        internal bool PlayerOpen=>page&&page.parent.gameObject.activeInHierarchy;
        readonly Text danceMode,singMode,modeStatus,trial;
        readonly Text[] rangeButtons=new Text[3];
        readonly Text rangeLabel,rotationCount;
        readonly Image[] markers=new Image[Slots];
        readonly Transform[] customWidgets;
        readonly RectTransform empty,folder;
        readonly Image emptyIcon;
        bool? hadFiles;
        int styledRows;
        AvatarAnimatorController source;
        int lastMask=-1,lastAvailable=-1;
        readonly Transform songs,scrollTrack;
        readonly Text emptyTitle,emptyHint;
        readonly Text songTitle;
        readonly TMP_Text songTitleTMP;
        readonly Slider volume;
        readonly Text volumeValue;
        float nextRefresh;
        bool saveFailed;
        void ChangeMode(bool sing){
            saveFailed=!TianyiSinging.SetMode(sing);
            RefreshMode();
        }
        void ChangeRange(int value){
            saveFailed=!TianyiSinging.SetRange(value);
            RefreshMode();
        }
        // The stock loader spawns these after the initial menu skin pass.
        // Preserve the prefab's title strings, favorite toggles and play events.
        void StyleSong(Transform row){
            foreach(Transform child in row){
                string name=child.name;
                if(name=="Disc Icon"||name=="Button"){
                    var img=child.GetComponent<Image>();
                    if(img){img.material=null;img.color=teal;}
                    continue;
                }
                bool title=name=="Title"||name=="TitleFallback";
                if(!title&&name!="Author"&&name!="AuthorFallback")continue;
                var g=child.GetComponent<Graphic>();
                if(!g)continue;
                var rect=g.rectTransform;
                rect.localScale=Vector3.one;
                rect.anchoredPosition=new Vector2(-9,title?-30:-62);
                rect.sizeDelta=new Vector2(342,title?35:29);
                g.color=title?navy:dim;
                if(g is Text text){
                    text.material=null;
                    text.alignment=TextAnchor.MiddleLeft;
                    text.resizeTextForBestFit=true;
                    text.resizeTextMinSize=15;
                    text.horizontalOverflow=HorizontalWrapMode.Wrap;
                    text.verticalOverflow=VerticalWrapMode.Truncate;
                    if(!title&&text.text=="Author: Unknown")text.text="未知作者";
                }else if(g is TMP_Text tmp){
                    tmp.alignment=TextAlignmentOptions.MidlineLeft;
                    tmp.enableAutoSizing=true;
                    tmp.fontSizeMin=15;
                    tmp.overflowMode=TextOverflowModes.Ellipsis;
                    if(!title&&tmp.text=="Author: Unknown")tmp.text="未知作者";
                }
                TianyiTypography.SetBaseSize(g,title?21:17);
            }
        }
        internal void TickPlayer(){
            if(Time.unscaledTime<nextRefresh)return;
            nextRefresh=Time.unscaledTime+.2f;
            RefreshMode();
            int count=songs?songs.childCount:0;
            for(int i=styledRows;i<count;i++)StyleSong(songs.GetChild(i));
            styledRows=count;
            bool listed=false;
            for(int i=0;i<count;i++){
                if(songs.GetChild(i).gameObject.activeSelf){listed=true;break;}
            }
            // Filtering hides pooled rows. Only a genuinely empty pool should
            // collapse the custom player, otherwise users can't clear search.
            bool hasFiles=count>0;
            if(hadFiles!=hasFiles){
                hadFiles=hasFiles;
                foreach(var widget in customWidgets)if(widget)widget.gameObject.SetActive(hasFiles);
                empty.anchoredPosition=new Vector2(0,hasFiles?-60:-174);
                emptyIcon.gameObject.SetActive(!hasFiles);
                folder.gameObject.SetActive(!hasFiles);
                emptyTitle.text=hasFiles?"没有匹配的舞蹈":"还没有自定义舞蹈";
                emptyHint.text=hasFiles?"换个关键词或取消收藏筛选":"内置动作可以直接在舞蹈库里试跳";
                emptyTitle.rectTransform.anchoredPosition=new Vector2(0,hasFiles?28:37);
                emptyHint.rectTransform.anchoredPosition=new Vector2(0,hasFiles?-28:-23);
            }
            if(empty.gameObject.activeSelf==listed)empty.gameObject.SetActive(!listed);
            if(scrollTrack&&scrollTrack.gameObject.activeSelf!=listed)scrollTrack.gameObject.SetActive(listed);
            if(volume&&volumeValue)volumeValue.text=Mathf.RoundToInt(volume.normalizedValue*100)+"%";
            const string fallback="Play a Custom Dance File!";
            if(songTitle&&songTitle.text==fallback)songTitle.text="自定义舞蹈  ·  未播放";
            if(songTitleTMP&&songTitleTMP.text==fallback)songTitleTMP.text="自定义舞蹈  ·  未播放";
        }
        AvatarAnimatorController Source(){
            if(!source||!source.gameObject.activeInHierarchy)
                source=UnityEngine.Object.FindFirstObjectByType<AvatarAnimatorController>();
            return source;
        }
        string RotationStatus(){
            var c=Source();
            int total=Available(c),mask=Selected(Saved,total);
            if(lastMask!=mask||lastAvailable!=total){
                lastMask=mask;lastAvailable=total;
                int count=Size(total),index=0;
                rotationCount.text="轮播动作    "+Size(mask)+" / "+count;
                for(int i=0;i<markers.Length;i++){
                    var m=markers[i];
                    bool show=(total&(1<<i))!=0;
                    m.gameObject.SetActive(show);
                    if(!show)continue;
                    float pitch=278f/count;
                    m.rectTransform.sizeDelta=Vector2.one*Mathf.Min(17,pitch-4);
                    m.rectTransform.anchoredPosition=new Vector2((index+.5f)*pitch-139,0);
                    index++;
                    m.color=(mask&(1<<i))!=0?teal:new Color32(145,173,200,170);
                }
            }
            if(total==0)return "等待角色载入";
            if(mask==0)return "轮播已暂停，请在舞蹈库中选择动作";
            if(!c.enableDancing)return "请先在托盘开启随音乐表演";
            if(c.isDancing)return "正在随音乐跳舞";
            return c.enableDanceSwitch&&Size(mask)>1?"播放音乐后，桌宠会轮换已选动作":"播放音乐后，桌宠会跳已选动作";
        }
        internal void RefreshMode(){
            bool sing=TianyiSinging.Enabled;
            if(rangeLabel.gameObject.activeSelf!=sing||rotationCount.transform.parent.gameObject.activeSelf==sing){
                rangeLabel.gameObject.SetActive(sing);
                foreach(var b in rangeButtons)b.transform.parent.gameObject.SetActive(sing);
                rotationCount.transform.parent.gameObject.SetActive(!sing);
            }
            var status=sing?TianyiSinging.Status:RotationStatus();
            modeStatus.text=saveFailed?"无法保存表演设置，请检查写入权限":status;
            bool canTry=TianyiSinging.MayTry;
            var toggle=trial.transform.parent.gameObject;
            if(toggle.activeSelf!=canTry)toggle.SetActive(canTry);
            trial.text=TianyiSinging.Trying?"停止试唱":"无声试唱";
            modeStatus.rectTransform.sizeDelta=new Vector2(canTry?373:573,56);
            modeStatus.rectTransform.anchoredPosition=new Vector2(canTry?-97:0,153);
            void Mark(Text text,bool selected){
                var img=text.transform.parent.GetComponent<Image>();
                var material=TianyiSkin.Get(selected?"controls/pill_aqua":"controls/pill_milk");
                if(img.material!=material)img.material=material;
                text.color=selected?new Color32(7,50,79,255):navy;
            }
            Mark(singMode,sing);Mark(danceMode,!sing);
            for(int i=0;i<rangeButtons.Length;i++)Mark(rangeButtons[i],i==TianyiSinging.Range);
        }
        internal bool playing;
        readonly Font font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        readonly Color navy=new Color32(32,59,112,255), teal=new Color32(0,111,138,255);
        readonly Color dim=new Color32(58,83,121,255);
        readonly Text[] tiles=new Text[Slots];
        readonly Image[] beds=new Image[Slots],checks=new Image[Slots];
        readonly Text summary,current,play,keep,info,selection;
        int draft,choice,visible;
        bool restart;
        AvatarAnimatorController actor;
        float oldIndex;
        bool Included(int i)=>(draft&(1<<i))!=0;

        static RectTransform Box(Transform parent,string name,float x,float y,float w,float h){
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);r.gameObject.layer=parent.gameObject.layer;
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);
            r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,y);
            return r;
        }
        Text Label(Transform parent,string text,float x,float y,float width,float height,int size,Color color,TextAnchor align=TextAnchor.MiddleCenter){
            var t=Box(parent,"Label",x,y,width,height).gameObject.AddComponent<Text>();
            t.font=font;t.fontSize=size;t.alignment=align;t.color=color;
            t.supportRichText=false;t.raycastTarget=false;t.text=text;
            return t;
        }
        Text ButtonAt(Transform parent,string caption,float x,float y,float w,float h,Action action,bool primary=false,int size=22){
            var r=Box(parent,caption,x,y,w,h);
            var img=r.gameObject.AddComponent<Image>();
            img.material=TianyiSkin.Get(primary?"controls/pill_aqua":"controls/pill_milk");
            var b=r.gameObject.AddComponent<Button>();b.targetGraphic=img;
            b.onClick.AddListener(()=>action());
            return Label(r,caption,0,0,w-6,h-4,size,primary?Color.white:navy);
        }
        // Controlls is a plain Transform in the shipped scene. Its RectTransform
        // children can lose their anchored offsets and render at the same point.
        // Keep the existing buttons, toggles, listeners and list in their parents.
        static RectTransform Place(Transform parent,string name,float x,float y,float width,float height){
            var r=parent.Find(name) as RectTransform;
            if(!r)return null;
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);
            r.sizeDelta=new Vector2(width,height);
            if(parent is RectTransform)r.anchoredPosition=new Vector2(x,y);
            else r.localPosition=new Vector3(x,y,0)-parent.localPosition;
            return r;
        }
        void Check(Transform parent,string name,string caption,float x,float y){
            var t=Place(parent,name,x,y,44,44);
            if(!t)return;
            var bg=Place(t,"Background",0,0,39,39);
            if(bg)Place(bg,"Checkmark",0,0,36,36);
            var label=Label(t,caption,69,0,87,43,20,navy,TextAnchor.MiddleLeft);
            label.raycastTarget=true;
        }
        void Transport(Transform parent,string name,string caption,float x){
            var r=Place(parent,name,x,-281,126,54);
            if(!r)return;
            var image=r.GetComponent<Image>();
            bool primary=name=="PLAY";
            if(image){
                image.sprite=null;image.overrideSprite=null;
                image.material=TianyiSkin.Get(primary?"controls/pill_aqua":"controls/pill_milk");
                image.color=Color.white;
            }
            Label(r,caption,0,0,118,49,21,navy);
        }
        void OpenFolder(){
            var path=System.IO.Path.Combine(Application.streamingAssetsPath,"CustomDances");
            try{
                if(!System.IO.Directory.Exists(path))System.IO.Directory.CreateDirectory(path);
                System.Diagnostics.Process.Start("explorer.exe","\""+System.IO.Path.GetFullPath(path)+"\"");
            }catch(Exception){
                emptyHint.text="请手动打开 StreamingAssets/CustomDances";
            }
        }
        internal Picker(Transform outer){
            Icon(outer,"Performance","icons/music_white",-252,410,53,teal);
            Label(outer,"随乐表演",-62,410,300,68,33,navy,TextAnchor.MiddleLeft);
            ButtonAt(outer,"舞蹈库",188,410,184,61,Open,false,24);
            singMode=ButtonAt(outer,"唱歌",-144,314,270,74,()=>ChangeMode(true),false,27);
            danceMode=ButtonAt(outer,"跳舞",144,314,270,74,()=>ChangeMode(false),false,27);
            rangeLabel=Label(outer,"演唱幅度",-191,225,177,54,22,navy,TextAnchor.MiddleLeft);
            rangeButtons[0]=ButtonAt(outer,"轻柔",-55,225,122,57,()=>ChangeRange(0),false,21);
            rangeButtons[1]=ButtonAt(outer,"自动",81,225,122,57,()=>ChangeRange(1),false,21);
            rangeButtons[2]=ButtonAt(outer,"舒展",217,225,122,57,()=>ChangeRange(2),false,21);
            var rotation=Box(outer,"Rotation",0,225,560,56);
            rotationCount=Label(rotation,"",-143,0,274,56,23,navy,TextAnchor.MiddleLeft);
            var track=Box(rotation,"Selection",141,0,278,24);
            for(int i=0;i<markers.Length;i++){
                var m=Box(track,"Slot "+i,0,0,16,16).gameObject.AddComponent<Image>();
                m.material=TianyiSkin.Get("controls/knob");
                m.raycastTarget=false;
                markers[i]=m;
            }
            modeStatus=Label(outer,"",0,153,573,56,21,teal);
            trial=ButtonAt(outer,"无声试唱",190,153,176,54,()=>{
                TianyiSinging.ToggleDemo();RefreshMode();
            },false,21);
            Line(outer,105);
            var search=Place(outer,"Searchbar",-65,63,425,54);
            if(search){
                var field=search.Find("Placeholder");
                var prompt=field?field.GetComponent<Text>():null;
                if(prompt)prompt.text="搜索自定义舞蹈";
            }
            Check(outer,"ShowFavorites","收藏",188,63);
            var list=Place(outer,"MMDMenu",0,-60,608,170);
            songs=list?list.Find("Viewport/Content"):null;
            scrollTrack=list?list.Find("Scrollbar Vertical"):null;
            empty=Box(outer,"Empty dance list",0,-174,560,520);
            emptyIcon=Icon(empty,"Music","icons/music_white",0,147,91,teal);
            emptyTitle=Label(empty,"",0,37,552,58,27,navy);
            emptyHint=Label(empty,"",0,-23,558,51,20,dim);
            folder=Box(empty,"Import",0,-136,560,176);
            ButtonAt(folder,"打开舞蹈文件夹",0,21,346,69,OpenFolder,false,23);
            Label(folder,"放入 .unity3d 或 .me 舞蹈包后，重启桌宠即可加载",0,-60,565,50,19,dim);
            var controls=outer.Find("Controlls");
            Text volumeCaption=null;
            if(controls){
                var legacy=Place(controls,"SONG NAME FALLBACK",0,-174,550,48);
                var tmp=Place(controls,"SONG NAME",0,-174,550,48);
                if(legacy){songTitle=legacy.GetComponent<Text>();if(songTitle){songTitle.fontSize=23;songTitle.raycastTarget=false;}}
                if(tmp)songTitleTMP=tmp.GetComponent<TMP_Text>();
                Place(controls,"PLAY TIME",-232,-224,113,38);
                Place(controls,"MAX PLAY TIME",232,-224,113,38);
                Place(controls,"PROGRESS",0,-224,332,25);
                Transport(controls,"PREVIOUS","上一首",-213);
                Transport(controls,"PLAY","播放",-71);
                Transport(controls,"STOP","停止",71);
                Transport(controls,"NEXT","下一首",213);
                var vol=Place(controls,"VOLUMEN TEXT",-233,-346,90,39);
                if(vol)vol.gameObject.SetActive(false);
                volumeCaption=Label(outer,"音量",-235,-346,90,41,20,navy);
                var slider=Place(controls,"VOLUMEN",-13,-346,332,24);
                if(slider)volume=slider.GetComponent<Slider>();
                var speed=Place(controls,"PLAY SPEED",229,-346,108,39);
                if(volume&&speed){
                    speed.gameObject.SetActive(false);
                    volumeValue=Label(outer,"",229,-346,106,39,20,navy);
                    volumeValue.name="Dance volume percent";
                }
                Check(controls,"LOOP MODE","循环",-252,-405);
                Check(controls,"SHUFFLE MODE","随机",-115,-405);
                Check(controls,"SYNC MODE","同步",22,-405);
                Check(controls,"LOCK MODE","防出界",158,-405);
            }
            customWidgets=new Transform[]{search,outer.Find("ShowFavorites"),list,controls,
                volumeCaption?volumeCaption.transform:null,volumeValue?volumeValue.transform:null};
            TickPlayer();
            page=Box(outer,"Dance Picker",0,0,650,950);
            page.gameObject.SetActive(false);
            page.gameObject.AddComponent<Image>().material=TianyiSkin.Get("background/notes");
            // Keep the rounded outline but prevent the player text bleeding through.
            var backing=Box(page,"Backing",0,0,650,950).gameObject.AddComponent<Image>();
            backing.material=TianyiSkin.Get("background/notes");backing.raycastTarget=false;
            Icon(page,"Music","icons/music_white",-251,406,52,teal);
            Label(page,"舞蹈库",-95,406,226,68,34,navy,TextAnchor.MiddleLeft);
            ButtonAt(page,"取消",219,406,124,54,Close,false,21);
            Line(page,353);
            summary=Label(page,"",-168,299,224,58,23,navy,TextAnchor.MiddleLeft);
            ButtonAt(page,"全选",0,299,101,54,()=>Choose(visible),false,20);
            ButtonAt(page,"反选",115,299,101,54,()=>Choose(visible^draft),false,20);
            ButtonAt(page,"清空",230,299,101,54,()=>Choose(0),false,20);
            for(int i=0;i<tiles.Length;i++){
                int k=i;
                var t=ButtonAt(page,"Clip "+i,0,0,102,77,()=>Select(k),false,26);
                t.text=(i+1).ToString("00");
                tiles[i]=t;
                beds[i]=t.transform.parent.GetComponent<Image>();
                checks[i]=Icon(t.transform.parent,"Included","icons/check_white",29,0,28,teal);
            }
            info=Label(page,"",0,-66,566,58,20,dim);
            Line(page,-113);
            current=Label(page,"",-134,-172,295,61,28,navy,TextAnchor.MiddleLeft);
            selection=Label(page,"",155,-172,255,54,22,teal,TextAnchor.MiddleRight);
            ButtonAt(page,"上一个",-201,-253,161,64,()=>Select(choice-1));
            play=ButtonAt(page,"试跳",0,-253,203,64,()=>{if(playing){Stop();Refresh();}else Select(choice);});
            ButtonAt(page,"下一个",201,-253,161,64,()=>Select(choice+1));
            keep=ButtonAt(page,"移出轮播",-146,-381,269,78,()=>Choose(draft^(1<<choice)),false,24);
            ButtonAt(page,"保存筛选",146,-381,269,78,Save,true,24).color=navy;
        }
        static Image Icon(Transform parent,string name,string id,float x,float y,float size,Color color){
            var icon=Box(parent,name,x,y,size,size).gameObject.AddComponent<Image>();
            icon.material=TianyiSkin.Get(id);icon.color=color;icon.raycastTarget=false;
            return icon;
        }
        static void Line(Transform parent,float y){
            var line=Box(parent,"Divider",0,y,560,2).gameObject.AddComponent<Image>();
            line.color=new Color32(67,123,166,63);line.raycastTarget=false;
        }
        void Open(){
            var a=Source();
            visible=Available(a);
            if(visible==0){modeStatus.text="请先载入支持舞蹈的角色";return;}
            TianyiSinging.EndDemo();
            draft=Selected(Saved,visible);
            choice=Pick(draft==0?visible:draft,0);
            int count=Size(visible),order=0;
            int rows=(count+4)/5;
            // Distribute the last few numbers evenly, without empty placeholders.
            for(int i=0;i<tiles.Length;i++){
                bool show=(visible&(1<<i))!=0;
                beds[i].gameObject.SetActive(show);
                if(!show)continue;
                int row=0,pos=order++,cols=0;
                for(;row<rows;row++){
                    cols=count/rows+(row<count%rows?1:0);
                    if(pos<cols)break;
                    pos-=cols;
                }
                float step=rows==4?69:92;
                var rect=beds[i].rectTransform;
                rect.sizeDelta=new Vector2(102,rows==4?58:77);
                rect.anchoredPosition=new Vector2((pos-(cols-1)*.5f)*115,107+((rows-1)*.5f-row)*step);
            }
            page.gameObject.SetActive(true);
            Refresh();
            TianyiTypography.Style(page);
        }
        void Choose(int bits){
            draft=bits&visible;
            Refresh();
        }
        void Select(int i){
            int step=i<choice?-1:1;
            choice=(i+Slots)%Slots;
            while((visible&(1<<choice))==0)choice=(choice+step+Slots)%Slots;
            playing=true;restart=true;Refresh();
            if(!Source()){
                Stop();Refresh();info.text="请先载入角色，再试跳。";
            }
        }
        void Refresh(){
            summary.text="已选  "+Size(draft)+" / "+Size(visible);
            for(int i=0;i<tiles.Length;i++){
                if((visible&(1<<i))==0)continue;
                bool on=Included(i),selected=i==choice;
                var t=tiles[i];
                t.rectTransform.sizeDelta=new Vector2(on?61:86,58);
                t.rectTransform.anchoredPosition=new Vector2(on?-14:0,0);
                t.color=selected||on?navy:dim;
                checks[i].gameObject.SetActive(on);
                checks[i].color=selected?navy:teal;
                beds[i].material=TianyiSkin.Get(selected?"controls/pill_aqua":"controls/pill_milk");
                beds[i].color=selected||on?Color.white:new Color32(182,205,230,142);
            }
            current.text=(playing?"正在试跳  ":"动作  ")+(choice+1).ToString("00");
            selection.text=Included(choice)?"已加入轮播":"仅试跳";
            selection.color=Included(choice)?teal:dim;
            play.text=playing?"停止试跳":"试跳";
            keep.text=Included(choice)?"移出轮播":"加入轮播";
            info.text=draft==0?"保存后将暂停随音乐跳舞":"点编号试跳，打勾的动作会参与轮播";
        }
        internal bool Drive(AvatarAnimatorController c){
            var a=c.animator;
            if(!a || !a.runtimeAnimatorController)return false;
            if(actor && actor!=c)return false;
            if(a.GetBool("isCustomDancing")||a.GetBool("isWaitingForDancing")||
               a.GetBool("isSitting")||a.GetBool("isWindowSit")){
                Stop();Refresh();info.text="请先停止自定义舞蹈或让角色站起来。";return false;
            }
            if(!actor){
                actor=c;oldIndex=a.GetFloat(Animator.StringToHash("DanceIndex"));restart=true;
            }
            SetBranch(a,false);
            a.SetFloat("DanceIndex",choice);
            a.SetBool("isDancing",true);
            if(restart){
                restart=false;
                a.CrossFadeInFixedTime("Base Layer.Dance",.16f,0);
            }
            return true;
        }
        internal void Stop(){
            playing=false;
            if(actor && actor.animator){
                var a=actor.animator;
                a.SetBool("isDancing",false);
                a.SetFloat("DanceIndex",oldIndex);
                SetBranch(a,UseHusbando(actor));
            }
            actor=null;
        }
        void Save(){
            try{PlayerPrefs.SetInt(Key,draft);PlayerPrefs.Save();stored=draft;}
            catch(Exception){info.text="无法保存，请检查本机用户设置的写入权限。";return;}
            Close();
        }
        internal void Close(){
            Stop();
            page.gameObject.SetActive(false);
            if(PlayerOpen)RefreshMode();
        }
    }
}
