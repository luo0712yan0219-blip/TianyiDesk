using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using UnityEngine;
namespace UnityEngine {
    [StructLayout(LayoutKind.Sequential,Pack=1)]
    public struct Color32 {
        public byte b,g,r,a;
        public Color32(byte red,byte green,byte blue,byte alpha){b=blue;g=green;r=red;a=alpha;}
    }
}
class Check {
    const int size=TianyiWheelPixels.Side;
    static string root="Mate-Engine-Lite/Assets/StreamingAssets/TianyiSkin/";
    static Color32[] Read(string file){
        using var img=new Bitmap(file);
        img.RotateFlip(RotateFlipType.RotateNoneFlipY);
        var data=img.LockBits(new Rectangle(0,0,img.Width,img.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        var values=new Color32[img.Width*img.Height];
        var pinned=GCHandle.Alloc(values,GCHandleType.Pinned);
        var tmp=new byte[4*values.Length];
        Marshal.Copy(data.Scan0,tmp,0,tmp.Length);Marshal.Copy(tmp,0,pinned.AddrOfPinnedObject(),tmp.Length);
        pinned.Free();img.UnlockBits(data);return values;
    }
    static Bitmap ToBitmap(Color32[] values){
        int w=(int)Math.Sqrt(values.Length);
        var img=new Bitmap(w,w);
        var data=img.LockBits(new Rectangle(0,0,w,w),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
        var pinned=GCHandle.Alloc(values,GCHandleType.Pinned);
        var tmp=new byte[4*values.Length];
        Marshal.Copy(pinned.AddrOfPinnedObject(),tmp,0,tmp.Length);Marshal.Copy(tmp,0,data.Scan0,tmp.Length);
        pinned.Free();img.UnlockBits(data);img.RotateFlip(RotateFlipType.RotateNoneFlipY);return img;
    }
    static int At(double angle,int r=240)=>size/2+(int)(r*Math.Sin(angle))+size*(size/2+(int)(r*Math.Cos(angle)));
    static void Assert(bool valid,string name){if(!valid)throw new Exception(name);}
    static void Main(){
        var bg=Read(root+"wheel/rim.png");
        var sector=Read(root+"wheel/chat_idle.png");
        var highlight=Read(root+"wheel/chat_hover.png");
        for(int n=1;n<=10;n++){
            var image=TianyiWheelPixels.Paint(n,sector,bg);
            var hover=TianyiWheelPixels.Paint(n,highlight,null);
            Assert(image[At(0,0)].a==0&&image[0].a==0,"blocked center");
            for(int i=0;i<n;i++){
                double step=2*Math.PI/n;
                Assert(image[At((i+.5)*step)].a>230,"position "+n);
                Assert(image[At(i*step)].a<5,"gap "+n);
                Assert((hover[At(i*step)].a>230)==(i==0),"selection "+n);
            }
            Console.WriteLine("PASS "+n+" slices");
            if(n!=2&&n!=5&&n!=6)continue;
            using var result=ToBitmap(image);
            using var g=Graphics.FromImage(result);
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.TranslateTransform(300,300);
            int selected=n==2?0:2;
            g.RotateTransform((selected+.5f)*360/n);
            using var over=ToBitmap(hover);g.DrawImage(over,-300,-300,600,600);g.ResetTransform();
            for(int j=0;j<n;j++){
                var demo="Mate-Engine-Lite/Assets/MATE ENGINE - Scripts/Tasty Pie Menu/Demo/Prefabs/";
                string file=n==2?"Mate-Engine-Lite/Assets/MATE ENGINE - Icons/"+(j==0?"Smoothie":"Cake")+".png":
                    new[]{root+"icons/settings_white.png","",root+"icons/music_white.png",demo+"clothes.png",demo+"macaroon.png",""}[n==5&&j>=3?j+1:j];
                int cx=300+(int)Math.Round(240*Math.Sin((j+.5)*2*Math.PI/n)),cy=300-(int)Math.Round(240*Math.Cos((j+.5)*2*Math.PI/n));
                if(file==""){
                    using var pen=new Pen(Color.FromArgb(32,59,112),5);
                    if(j==1)for(int i=-1;i<=1;i++){
                        g.DrawLine(pen,cx-32,cy+i*20,cx+32,cy+i*20);g.FillEllipse(pen.Brush,cx+(i==0?12:-14)-6,cy+i*20-6,12,12);}
                    else foreach(int sx in new[]{-1,1})foreach(int sy in new[]{-1,1}){
                        g.DrawLine(pen,cx+sx*32,cy+sy*28,cx+sx*32,cy+sy*10);
                        g.DrawLine(pen,cx+sx*32,cy+sy*28,cx+sx*14,cy+sy*28);}
                }else{
                    var symbol=Read(file);
                    if(j!=selected)for(int k=0;k<symbol.Length;k++)symbol[k]=new Color32(32,59,112,symbol[k].a);
                    using var icon=ToBitmap(symbol);g.DrawImage(icon,cx-40,cy-40,80,80);
                }
            }
            result.Save("_换肤/wheel-"+n+".png",ImageFormat.Png);
        }
    }
}
