using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using Object=UnityEngine.Object;

// The radial action and panel stay in their original canvas. The network client
// only runs after an explicit Send or Test click. No background warm-up.
internal sealed class TianyiChat
{
    readonly RectTransform panel;
    readonly Font font;
    readonly Color ink=new Color32(14,38,79,255);
    readonly Color teal=new Color32(7,73,100,255);
    readonly Color warn=new Color32(163,47,47,255);
    readonly DeepSeekSession session=new DeepSeekSession();
    const string Pref="Tianyi.DeepSeek.";
    string model,prompt,pending="",selected;
    bool shown,configured,testing,confirmErase;
    RectTransform chat,config,content;
    InputField message,key,instruction;
    Text title,status,sendText,hint,modelText,keyState,eraseText;
    ScrollRect scroller;
    UnityWebRequest request;
    int scrollFrames;
    Canvas canvas;
    // The original CanvasScaler can render at less than half resolution.
    // Oversample the glyphs so enlarging a small canvas stays sharp.
    const int Detail=3;
    void Fit(){
        var parent=panel.parent as RectTransform;
        if(!parent)return;
        if(!canvas||canvas.transform!=parent)canvas=parent.GetComponent<Canvas>();
        if(!canvas)return;
        var area=parent.rect;
        float px=canvas.scaleFactor;
        if(px<=0||area.width<=0||area.height<=0)return;
        float margin=8/px;
        float fit=Mathf.Min((area.width-2*margin)/550f,(area.height-2*margin)/600f);
        if(fit<=0)return;
        float scale=Mathf.Min(fit,Mathf.Max(.8f,.92f/px)*Mathf.Max(1,TianyiTypography.ChatFactor));
        if(Mathf.Abs(panel.localScale.x-scale)>.0001f)
            panel.localScale=new Vector3(scale,scale,1);
        var offset=panel.anchoredPosition;
        float dx=Mathf.Max(0,(area.width-550*scale)*.5f-margin);
        float dy=Mathf.Max(0,(area.height-600*scale)*.5f-margin);
        var clamped=new Vector2(Mathf.Clamp(offset.x,-dx,dx),Mathf.Clamp(offset.y,-dy,dy));
        if(offset!=clamped)panel.anchoredPosition=clamped;
    }
    public bool Alive=>panel!=null;
    public TianyiChat(GameObject menu){
        panel=menu.transform as RectTransform;
        // The packaged player has two children called Chat. Disable both while
        // inactive so that LLM.Awake and ChatBot.Start are never entered.
        for(int i=0;i<panel.childCount;i++)panel.GetChild(i).gameObject.SetActive(false);
        // The original chat drew its own background on a child, leaving this
        // canvas image disabled. Reuse the skinned panel for the new controls.
        var background=menu.GetComponent<Image>();
        if(background)background.enabled=true;
        var scale=panel.localScale;
        if(scale.z==0)panel.localScale=new Vector3(scale.x,scale.y,1);
        foreach(var component in panel.GetComponents<MonoBehaviour>())
            if(component && component.GetType().Name=="MarkdownTextAutoConverter")component.enabled=false;
        font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        model=PlayerPrefs.GetString(Pref+"Model",DeepSeekSession.Flash);
        if(model!=DeepSeekSession.Pro)model=DeepSeekSession.Flash;
        prompt=PlayerPrefs.GetString(Pref+"Prompt",DeepSeekSession.DefaultPrompt);
        Build();
    }
    static RectTransform Box(Transform parent,string name,float x,float y,float w,float h){
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        r.SetParent(parent,false);
        r.gameObject.layer=parent.gameObject.layer;
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);
        r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,y);
        return r;
    }
    static Image Surface(RectTransform r,string id){
        var image=r.gameObject.AddComponent<Image>();
        if(id!=null)image.material=TianyiSkin.Get(id);
        return image;
    }
    Text Label(RectTransform parent,string value,float x,float y,float w,float h,int size,Color color,TextAnchor align=TextAnchor.MiddleCenter){
        var rect=Box(parent,"Text",x,y,w*Detail,h*Detail);
        rect.localScale=new Vector3(1f/Detail,1f/Detail,1);
        var t=rect.gameObject.AddComponent<Text>();
        t.font=font;t.fontSize=size*Detail;t.supportRichText=false;t.raycastTarget=false;
        if(size>=28)t.fontStyle=FontStyle.Bold;
        t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;
        t.alignment=align;t.color=color;t.text=value;
        return t;
    }
    Text ButtonAt(RectTransform parent,string caption,float x,float y,float width,float height,Action action,bool primary=false){
        var r=Box(parent,"Button",x,y,width,height);
        var target=Surface(r,primary?"controls/pill_aqua":"controls/pill_milk");
        var b=r.gameObject.AddComponent<Button>();b.targetGraphic=target;
        b.onClick.AddListener(()=>action());
        var label=Label(r,caption,0,0,width-6,height-4,23,ink);
        if(primary)label.fontStyle=FontStyle.Bold;
        return label;
    }
    InputField Entry(RectTransform parent,string caption,float x,float y,float width,float height,int limit,bool multi=false,bool password=false){
        var r=Box(parent,"Input",x,y,width,height);
        var img=Surface(r,multi?"controls/pill_milk":"controls/input");
        var text=Label(r,"",0,0,width-36,height-12,multi?23:25,ink,TextAnchor.MiddleLeft);
        var empty=Label(r,caption,0,0,width-36,height-12,23,teal,TextAnchor.MiddleLeft);
        var field=r.gameObject.AddComponent<InputField>();
        field.targetGraphic=img;field.textComponent=text;field.placeholder=empty;field.characterLimit=limit;
        if(password){field.contentType=InputField.ContentType.Password;field.asteriskChar='*';}
        if(multi)field.lineType=InputField.LineType.MultiLineNewline;
        return field;
    }
    void Build(){
        chat=Box(panel,"DeepSeek Chat",0,0,550,600);
        config=Box(panel,"DeepSeek Settings",0,0,550,600);
        title=Label(chat,"DeepSeek", -138,257,226,53,26,ink,TextAnchor.MiddleLeft);
        ButtonAt(chat,"清空",28,257,79,43,ClearChat);
        ButtonAt(chat,"API 设置",133,257,116,43,Configure);
        ButtonAt(chat,"×",227,257,49,45,Close);
        var viewport=Box(chat,"Viewport",0,35,504,360);
        Surface(viewport,null).color=new Color32(244,251,255,84);
        viewport.gameObject.AddComponent<RectMask2D>();
        content=Box(viewport,"Content",0,0,504,360);
        content.anchorMin=content.anchorMax=content.pivot=new Vector2(.5f,1);
        content.anchoredPosition=Vector2.zero;
        scroller=viewport.gameObject.AddComponent<ScrollRect>();
        scroller.content=content;scroller.viewport=viewport;scroller.horizontal=false;
        scroller.vertical=true;scroller.movementType=ScrollRect.MovementType.Clamped;scroller.scrollSensitivity=36;
        status=Label(chat,"",0,-180,503,62,22,teal);
        message=Entry(chat,"输入消息，回车发送",-55,-246,391,65,2000);
        message.onSubmit.AddListener(value=>{if(!message.wasCanceled&&request==null)Send();});
        sendText=ButtonAt(chat,"发送",202,-246,102,65,Send,true);

        Label(config,"DeepSeek 官方接口",-93,259,306,52,29,ink,TextAnchor.MiddleLeft);
        ButtonAt(config,"返回",136,259,98,45,Back);
        ButtonAt(config,"×",221,259,52,45,Close);
        keyState=Label(config,"API Key",-74,207,344,44,24,ink,TextAnchor.MiddleLeft);
        eraseText=ButtonAt(config,"移除密钥",174,207,144,42,Erase);
        key=Entry(config,"粘贴 DeepSeek API Key",0,151,492,56,256,false,true);
        Label(config,"模型",-183,89,126,44,25,ink,TextAnchor.MiddleLeft);
        modelText=ButtonAt(config,"",67,89,358,52,SwitchModel);
        Label(config,"角色设定",-136,36,220,44,25,ink,TextAnchor.MiddleLeft);
        ButtonAt(config,"恢复默认",174,36,144,42,()=>instruction.text=DeepSeekSession.DefaultPrompt);
        instruction=Entry(config,"留空使用默认角色设定",0,-73,492,162,1000,true);
        hint=Label(config,"",0,-190,496,62,21,teal);
        ButtonAt(config,"测试连接",-130,-253,232,55,Test);
        ButtonAt(config,"保存并返回",124,-253,244,55,Save,true);
        config.gameObject.SetActive(false);
    }
    void Note(string text,bool error=false){
        var target=config.gameObject.activeSelf?hint:status;
        target.color=error?warn:teal;target.text=text;
    }
    string Credential(){
        try{return DeepSeekKey.Read();}catch{return "";}
    }
    void Configure(){
        if(request!=null){Note("请先停止当前请求");return;}
        chat.gameObject.SetActive(false);config.gameObject.SetActive(true);
        selected=model;key.text="";instruction.text=prompt;confirmErase=false;
        modelText.text=selected+"    ⇄";
        RefreshKey();
        Note("密钥保存在 Windows 凭据管理器。\n测试连接只查询模型列表。");
    }
    void RefreshKey(){
        configured=DeepSeekSession.ValidKey(Credential());
        keyState.text=configured?"已保存密钥，留空沿用":"API Key 未设置";
        eraseText.text="移除密钥";confirmErase=false;
    }
    void Erase(){
        if(request!=null)return;
        if(!confirmErase){confirmErase=true;eraseText.text="确认移除";return;}
        try{
            if(!DeepSeekKey.Clear()){Note("未能移除密钥",true);return;}
            key.text="";RefreshKey();session.Clear();message.text="";pending="";Render();
            Note("已移除密钥并清空本次会话");
        }catch{Note("无法访问 Windows 凭据管理器",true);}
    }
    void SwitchModel(){
        if(request!=null)return;
        selected=selected==DeepSeekSession.Pro?DeepSeekSession.Flash:DeepSeekSession.Pro;
        modelText.text=selected+"    ⇄";Note("点击模型名可切换 Flash 和 Pro");
    }
    void Save(){
        if(request!=null){Note("正在测试，点返回可取消");return;}
        var entered=key.text.Trim();
        if(entered.Length>0){
            if(!DeepSeekSession.ValidKey(entered)){Note("密钥包含无效字符",true);return;}
            try{if(!DeepSeekKey.Save(entered)){Note("密钥保存失败，请检查 Windows 凭据管理器",true);return;}}
            catch{Note("无法保存密钥，未写入明文文件",true);return;}
        }
        if(!DeepSeekSession.ValidKey(Credential())){Note("请先填写有效的 API Key",true);return;}
        string next=instruction.text.Trim();
        if(next=="")next=DeepSeekSession.DefaultPrompt;
        if(entered.Length>0||selected!=model||prompt!=next)session.Clear();
        prompt=next;model=selected;
        PlayerPrefs.SetString(Pref+"Model",model);PlayerPrefs.SetString(Pref+"Prompt",prompt);PlayerPrefs.Save();
        Back();Note("已保存。发送时将使用 DeepSeek 官方接口");
    }
    void Back(){
        Cancel();key.text="";config.gameObject.SetActive(false);chat.gameObject.SetActive(true);
        configured=DeepSeekSession.ValidKey(Credential());
        title.text=model==DeepSeekSession.Pro?"DeepSeek Pro":"DeepSeek Flash";
        Note(configured?"仅保留本次会话最近 8 轮对话":"请在 API 设置中填写密钥");
        Render();
    }
    void Close(){Cancel();key.text="";panel.gameObject.SetActive(false);}
    void ClearChat(){
        Cancel();session.Clear();pending="";message.text="";Render();Note("本次会话已清空");
    }
    void Test(){
        if(request!=null)return;
        string value=key.text.Trim();
        Start(value==""?Credential():value,true);
    }
    void Send(){
        if(request!=null){Cancel();Render();Note("已停止，消息已放回输入框");return;}
        string value=Credential();
        if(!DeepSeekSession.ValidKey(value)){Configure();Note("请先填写 API Key",true);return;}
        pending=message.text.Trim();
        if(pending.Length==0){Note("请先输入消息");return;}
        message.text="";Start(value,false);
    }
    void Start(string secret,bool probe){
        if(!DeepSeekSession.ValidKey(secret)){Note("请检查 API Key",true);return;}
        testing=probe;
        try{
            var upload=probe?null:new UploadHandlerRaw(Encoding.UTF8.GetBytes(session.Body(model,prompt,pending)));
            request=new UnityWebRequest(DeepSeekSession.Api+(probe?"/models":"/chat/completions"),
                probe?"GET":"POST",new DownloadHandlerBuffer(),upload);
            request.redirectLimit=0;request.timeout=probe?15:70;
            request.SetRequestHeader("Authorization","Bearer "+secret);
            if(!probe)request.SetRequestHeader("Content-Type","application/json");
            request.SendWebRequest();
            if(probe){key.interactable=false;Note("正在查询可用模型…");}
            else {message.interactable=false;sendText.text="停止";Render();Note("正在等待 DeepSeek 回复…");}
        }catch{Cancel();Render();Note("无法发起请求，请检查网络设置",true);}
    }
    void Finish(){
        var done=request;request=null;
        try{
            if(done.responseCode!=200||done.result!=UnityWebRequest.Result.Success){
                Note(DeepSeekSession.Failure(done.responseCode),true);return;
            }
            string body=done.downloadHandler.text;
            if(testing){
                bool found=DeepSeekSession.HasModel(body,selected);
                Note(found?"连接成功，模型可用。点保存生效。":"连接成功，所选模型不在列表中",!found);
                return;
            }
            string response=DeepSeekSession.Answer(body,out bool cut);
            if(string.IsNullOrWhiteSpace(response)){Note("未收到有效回复，请重试",true);return;}
            session.Commit(pending,response);pending="";
            Note(cut?"回复已达到长度限制，可发送“继续”":"已收到回复");
        }catch{Note("无法解析接口返回的内容",true);}
        finally{
            done.Dispose();
            if(testing)key.interactable=true;
            else {RestoreInput();Render();}
        }
    }
    void RestoreInput(){
        message.interactable=true;sendText.text="发送";
        if(pending!=""){message.text=pending;pending="";}
    }
    void Cancel(){
        if(request!=null){request.Abort();request.Dispose();request=null;}
        if(testing)key.interactable=true;
        else RestoreInput();
    }
    void Render(){
        for(int i=content.childCount-1;i>=0;i--){
            var old=content.GetChild(i).gameObject;old.SetActive(false);Object.Destroy(old);
        }
        float height=10;
        void Bubble(string text,bool user){
            var r=Box(content,user?"You":"Assistant",0,0,438,64);
            r.anchorMin=r.anchorMax=new Vector2(.5f,1);
            var bg=Surface(r,null);
            bg.color=user?new Color32(202,242,253,255):new Color32(251,253,255,244);
            var label=Label(r,text,0,0,403,60,Mathf.RoundToInt(25*TianyiTypography.ChatFactor),ink,TextAnchor.MiddleLeft);
            float h=Math.Max(62,label.preferredHeight/Detail+30);
            r.anchoredPosition=new Vector2(user?23:-23,-height-h/2);
            r.sizeDelta=new Vector2(438,h);label.rectTransform.sizeDelta=new Vector2(403*Detail,(h-16)*Detail);
            height+=h+14;
        }
        if(session.History.Count==0&&pending=="")
            Bubble(configured?"你好呀，今天想聊点什么？":"先点右上角的 API 设置，填写 DeepSeek 密钥后就能和我聊天了。",false);
        foreach(var item in session.History)Bubble(item.content,item.role=="user");
        if(pending!="")Bubble(pending,true);
        content.sizeDelta=new Vector2(504,Math.Max(360,height));
        scrollFrames=2;
    }
    public void Dispose(){if(request!=null){request.Abort();request.Dispose();request=null;}}
    public void Tick(){
        if(!panel.gameObject.activeInHierarchy){
            if(shown){Cancel();key.text="";shown=false;}
            return;
        }
        Fit();
        if(!shown){
            shown=true;Back();
            if(!configured)Configure();
        }
        if(request!=null&&request.isDone)Finish();
        if(scrollFrames>0 && chat.gameObject.activeInHierarchy){
            scrollFrames--;scroller.StopMovement();scroller.verticalNormalizedPosition=0;
        }
    }
}
