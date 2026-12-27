using System;

// Coordinates are canvas units with the origin at the center, positive Y up.
// The frame is shared by the background and its sibling scroll views.
internal struct TianyiFrame
{
    public const int Left=1, Right=2, Bottom=4, Top=8;
    public float x,y,w,h;
    public float X1=>x-w*.5f;
    public float X2=>x+w*.5f;
    public float Y1=>y-h*.5f;
    public float Y2=>y+h*.5f;
    public float Scale=>w/650;
    public float Stretch=>h/Scale-950;
    public TianyiFrame(float x,float y,float w,float h)
    {this.x=x;this.y=y;this.w=w;this.h=h;}
    public static float Limit(float v,float lo,float hi)=>Math.Max(lo,Math.Min(hi,v));
    public TianyiFrame Fit(TianyiFrame view)
    {
        float maxWidth=Math.Min(view.w,Math.Min(950,view.h));
        float width=Limit(w,Math.Min(400,maxWidth),maxWidth);
        float height=Limit(h,Math.Min(view.h,Math.Max(440,width)),view.h);
        return new TianyiFrame(Limit(x,view.X1+width/2,view.X2-width/2),
            Limit(y,view.Y1+height/2,view.Y2-height/2),width,height);
    }
    public int Edge(float px,float py,float strip)
    {
        if(px<X1||px>X2||py<Y1||py>Y2)return 0;
        float dx=Math.Min(px-X1,X2-px),dy=Math.Min(py-Y1,Y2-py);
        float corner=strip*2.25f;
        if(dx>strip&&dy>strip&&(dx>corner||dy>corner))return 0;
        return (dx<=corner ? px<x?Left:Right : 0) | (dy<=corner ? py<y?Bottom:Top : 0);
    }
    public TianyiFrame Drag(int edge,float dx,float dy,TianyiFrame view)
    {
        int sx=(edge&Left)!=0?-1:(edge&Right)!=0?1:0;
        int sy=(edge&Bottom)!=0?-1:(edge&Top)!=0?1:0;
        float roomY=sy>0?view.Y2-Y1:sy<0?Y2-view.Y1:h;
        float roomX=sx>0?view.X2-X1:X2-view.X1;
        float width=sx==0?w:Limit(w+sx*dx,Math.Min(400,w),Math.Min(950,Math.Min(roomX,roomY)));
        float height=sy==0?h:Limit(h+sy*dy,Math.Max(Math.Min(h,440),width),roomY);
        return new TianyiFrame(x+sx*(width-w)/2,y+sy*(height-h)/2,width,height);
    }
    public static bool ValidWindow(int width,int height) =>
        width>=640 && height>=480 && width<=7680 && height<=4320;
    public static float NewOrigin(float old,float length,float next,float screen,float span)
    {
        if(next>=span)return screen+(span-next)/2;
        return Limit(old+(length-next)/2,screen,screen+span-next);
    }
}
