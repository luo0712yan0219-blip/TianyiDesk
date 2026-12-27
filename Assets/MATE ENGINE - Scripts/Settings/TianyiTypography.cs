using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Keep the original metrics. Reopening a menu must not compound the multiplier.
internal static class TianyiTypography
{
    const string Pref="Tianyi.UnityUI.FontPercent";
    internal const int Default=120;
    static int percent;
    internal static int Percent {
        get {
            if(percent==0)percent=Mathf.Clamp(PlayerPrefs.GetInt(Pref,Default),100,150);
            return percent;
        }
    }
    static float Factor=>Percent*.01f;
    internal static float ChatFactor=>Percent/(float)Default;
    static readonly Dictionary<Graphic,float> sizes=new Dictionary<Graphic,float>();
    static readonly Dictionary<MonoBehaviour,int> bubbles=new Dictionary<MonoBehaviour,int>();
    static readonly List<TMP_Text> tmp=new List<TMP_Text>();
    static readonly List<Text> legacy=new List<Text>();
    static readonly List<UiTooltip> tips=new List<UiTooltip>();
    static readonly List<Graphic> stale=new List<Graphic>();
    static readonly List<MonoBehaviour> staleTips=new List<MonoBehaviour>();
    static readonly List<GameObject> visible=new List<GameObject>();
    static readonly Dictionary<GameObject,RectTransform> boxes=new Dictionary<GameObject,RectTransform>();
    static float nextScan;
    static bool dirty=true;
    // A pooled list row can be discovered by the normal scan before its
    // prefab's fractional transform scale is removed.
    internal static void SetBaseSize(Graphic label,int size){
        sizes[label]=size;dirty=true;
    }
    internal static bool Set(int next){
        next=Mathf.Clamp(next,100,150);
        try{PlayerPrefs.SetInt(Pref,next);PlayerPrefs.Save();}
        catch(Exception){return false;}
        percent=next;dirty=true;return true;
    }
    internal static void Style(Transform panel){
        // Leave hidden templates untouched so clones do not scale twice.
        panel.GetComponentsInChildren(false,tmp);
        foreach(var t in tmp){
            if(!t)continue;
            if(!sizes.TryGetValue(t,out var original)){
                original=t.enableAutoSizing?t.fontSizeMax:t.fontSize;
                if(original<=0)continue;
                sizes.Add(t,original);
                var r=t.rectTransform;
                // Stock setting rows are 40 units apart but give the text
                // only 25. Let it use the empty area around the baseline.
                if(r.sizeDelta.x==500 && r.sizeDelta.y==25 && original==20){
                    // Some stock labels have pivot.y = 350. Keep the geometric
                    // center fixed instead of moving the label off its row.
                    var center=r.anchoredPosition+new Vector2(0,(.5f-r.pivot.y)*25);
                    r.pivot=new Vector2(r.pivot.x,.5f);
                    r.sizeDelta=new Vector2(500,36);
                    r.anchoredPosition=center;
                }
                if(r.parent&&r.parent.name=="Model Info"&&(r.name=="Polys"||r.name=="Bone"))
                    r.sizeDelta=new Vector2(114,r.sizeDelta.y);
            }
            float target=Mathf.RoundToInt(original*Factor);
            if(!t.enableAutoSizing){
                t.fontSizeMin=original*.85f;
                t.fontSizeMax=target;
                t.enableAutoSizing=true;
            }
            if(t.fontSizeMax!=target)t.fontSizeMax=target;
        }
        panel.GetComponentsInChildren(false,legacy);
        foreach(var t in legacy){
            if(!t)continue;
            if(!sizes.TryGetValue(t,out var original)){
                original=t.resizeTextForBestFit?t.resizeTextMaxSize:t.fontSize;
                if(original<=0)continue;
                sizes.Add(t,original);
            }
            int target=Mathf.RoundToInt(original*Factor);
            if(t.fontSize!=target)t.fontSize=target;
            if(!t.resizeTextForBestFit){
                t.resizeTextMinSize=Mathf.Max(9,(int)(original*.88f));
                t.resizeTextForBestFit=true;
            }
            if(t.resizeTextMaxSize!=target)t.resizeTextMaxSize=target;
        }
        panel.GetComponentsInChildren(false,tips);
        foreach(var t in tips){
            if(!bubbles.TryGetValue(t,out var original))bubbles[t]=original=t.fontSize;
            t.fontSize=Mathf.RoundToInt(original*Factor);
        }
        tmp.Clear();legacy.Clear();tips.Clear();
    }
    static RectTransform Box(GameObject g){
        if(boxes.TryGetValue(g,out var box))return box;
        string child=g.name=="Clothes"?"Menu":g.name=="AlarmMenuCanvas"?"OuterMenuAlarm":
            g.name=="DancePlayerMenuCanvas"||g.name=="BlendshapeMenuCanvas"?"OuterMenu":null;
        var r=child!=null?g.transform.Find(child) as RectTransform:
            g.name=="Tutorial"||g.name=="TalkPanel"?g.transform as RectTransform:null;
        boxes[g]=r;return r;
    }
    static void Fit(RectTransform r){
        if(!r||!r.gameObject.activeInHierarchy)return;
        var parent=r.parent as RectTransform;
        if(!parent)return;
        var canvas=parent.GetComponent<Canvas>();
        if(!canvas||canvas.scaleFactor<=0)return;
        var area=parent.rect.size;var dims=r.rect.size;
        if(dims.x<=0||dims.y<=0||area.x<32||area.y<32)return;
        float gutter=8/canvas.scaleFactor;
        float k=Mathf.Min(Mathf.Max(.8f,.84f/canvas.scaleFactor),
            Mathf.Min((area.x-2*gutter)/dims.x,(area.y-2*gutter)/dims.y));
        if(k<=0)return;
        if(Mathf.Abs(r.localScale.x-k)>.0001f)r.localScale=Vector3.one*k;
        if(r.anchorMin!=r.anchorMax||r.anchorMin!=new Vector2(.5f,.5f))return;
        var p=r.anchoredPosition;
        float dx=Mathf.Max(0,(area.x-dims.x*k)/2-gutter);
        float dy=Mathf.Max(0,(area.y-dims.y*k)/2-gutter);
        var q=new Vector2(Mathf.Clamp(p.x,-dx,dx),Mathf.Clamp(p.y,-dy,dy));
        if(p!=q)r.anchoredPosition=q;
    }
    internal static void Tick(List<GameObject> panels){
        bool scan=dirty||Time.unscaledTime>=nextScan;
        bool changed=dirty;dirty=false;
        if(scan)nextScan=Time.unscaledTime+.45f;
        foreach(var panel in panels){
            if(!panel||panel.name=="ChatMenuPanel")continue;
            bool active=panel.activeInHierarchy;
            bool opened=active&&!visible.Contains(panel);
            if(opened)visible.Add(panel);
            if(!active)visible.Remove(panel);
            if(changed||opened||(scan&&active))Style(panel.transform);
            if(active)Fit(Box(panel));
        }
        if(!scan)return;
        foreach(var item in sizes)if(!item.Key)stale.Add(item.Key);
        foreach(var item in stale)sizes.Remove(item);
        stale.Clear();
        foreach(var item in bubbles)if(!item.Key)staleTips.Add(item.Key);
        foreach(var item in staleTips)bubbles.Remove(item);
        staleTips.Clear();
        visible.RemoveAll(p=>!p);
    }
}
