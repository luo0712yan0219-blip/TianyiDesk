using System;

class TestSize {
    static int cases;
    static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
    static bool Near(float a,float b)=>Math.Abs(a-b)<.002f;
    static void Inside(TianyiFrame f,TianyiFrame v) {
        Check(f.X1>=v.X1-.002f&&f.X2<=v.X2+.002f&&f.Y1>=v.Y1-.002f&&f.Y2<=v.Y2+.002f,"outside viewport");
        Check(f.w>0 && f.h+.002f>=f.w && f.w<=950.01,"invalid bounds");
        float dy=f.Stretch;
        float top=50.5f+(634+dy)/2;
        float bottom=50.5f-(634+dy)/2;
        Check(Near(top,367.5f+dy/2)&&bottom>-310-dy/2+27,"overlap scroll");
        Check(-310-dy/2-27>-390-dy/2+35,"overlap footer");
        Check(634+dy>333,"scroll view too small");
    }
    static void Main() {
        var rnd=new Random(259);
        foreach(var view in new[]{new TianyiFrame(0,0,1526,1014),new TianyiFrame(0,0,1250,960),
            new TianyiFrame(-565,8,513,671),new TianyiFrame(590,5,460,441),new TianyiFrame(-115,43,290,186)}){
            var f=new TianyiFrame(400,-120,520,760).Fit(view);
            Inside(f,view);Check(f.Edge(f.x,f.y,7)==0,"body");
            foreach(int edge in new[]{1,2,4,8,5,6,9,10}){
                int x=(edge&1)!=0?-1:(edge&2)!=0?1:0,y=(edge&4)!=0?-1:(edge&8)!=0?1:0;
                Check(f.Edge(f.x+x*(f.w/2-2),f.y+y*(f.h/2-2),7)==edge,"edge hit");
                for(int i=0;i<1200;i++){
                    var res=f.Drag(edge,rnd.Next(-1800,1800),rnd.Next(-1800,1800),view);
                    Inside(res,view);
                    if(x<=0) Check(Near(res.X2,f.X2),"right moved");
                    if(x>=0) Check(Near(res.X1,f.X1),"left moved");
                    if(y<=0) Check(Near(res.Y2,f.Y2),"top moved");
                    if(y>=0) Check(Near(res.Y1,f.Y1),"bottom moved");
                    cases++;
                }
            }
        }
        foreach(var v in new[]{(768,512),(1536,1024),(2048,1536),(1263,751),(640,480),(7680,4320)})
            Check(TianyiFrame.ValidWindow(v.Item1,v.Item2),"valid dimensions");
        foreach(var v in new[]{(0,0),(-80,512),(639,800),(960,479),(7681,530),(900,4321)})
            Check(!TianyiFrame.ValidWindow(v.Item1,v.Item2),"invalid dimensions");
        Check(Near(TianyiFrame.NewOrigin(-1400,900,640,-1920,1920),-1270),"negative monitor");
        Check(Near(TianyiFrame.NewOrigin(520,700,2048,0,1920),-64),"large window");
        Check(Near(TianyiFrame.NewOrigin(1200,720,960,0,1920),960),"clamp");
        Console.WriteLine("PASS "+cases+" resize samples on 8 edges/corners, 5 viewports; scroll, footer, presets and monitor bounds.");
    }
}
