using System;
using UnityEngine;

// Xamin positions the first action half a sector clockwise from twelve o'clock.
// Remap the actual transparent 60-degree tile to each visible button count.
// Input and output pixels use Unity's bottom-left origin.
public static class TianyiWheelPixels
{
    public const int Side = 600;
    const int Source = 1254;
    public static Color32[] Paint(int count, Color32[] tile, Color32[] rim)
    {
        if (count < 1 || count > 10 || tile.Length != Source * Source ||
            (rim != null && rim.Length != tile.Length)) throw new ArgumentException("Unexpected wheel layout");
        var pixels = new Color32[Side * Side];
        const double tileHalf = 0.5235987755982989; // 30 degrees in radians
        double step = tileHalf * 12 / count;
        for (int y = 0; y < Side; ++y)
        for (int x = 0; x < Side; ++x)
        {
            double dx = (x+.5)*Source/Side-627, dy = (y+.5)*Source/Side-627;
            double r2 = dx*dx+dy*dy;
            // The stock 300-unit wheel has an 85-unit dead zone and glyphs
            // centered at radius 120. Keep both transforms and hit tests intact.
            double radius=Math.Sqrt(r2)*Side/(2*Source);
            if (radius < 83 || radius > 150) continue;
            double r=radius<=145 ? 285+(radius-85)*(307.0/60) : 592+(radius-145)*6;
            double scale=r/Math.Sqrt(r2);
            dx*=scale;dy*=scale;
            double a = Math.Atan2(dx,dy);
            Color32 color=default;
            if (rim != null)
            {
                color = rim[(int)(dy+627)*Source+(int)(dx+627)];
                a -= (Math.Floor(a/step)+.5)*step;
            }
            else if (Math.Abs(a)>step*.5) continue;
            // Preserve the narrow gaps, particularly on the two-item food menu.
            double half = step*.5, gap=Math.Asin(25/r);
            double offset=(tileHalf-gap)*Math.Abs(a)/(half-gap);
            if(Math.Abs(a)>half-gap)offset=tileHalf+Math.Abs(a)-half;
            offset*=Math.Sign(a);
            int tx=(int)(627+r*Math.Sin(offset)), ty=(int)(627+r*Math.Cos(offset));
            var part = tile[ty*Source+tx];
            if(part.a!=0) color=part;
            if(rim!=null && Math.Min(Math.Abs(dx),Math.Abs(dy))/14+
                Math.Abs(Math.Max(Math.Abs(dx),Math.Abs(dy))-585)/23 < 1)
                color = new Color32(255,255,255,255);
            pixels[y*Side+x]=color;
        }
        return pixels;
    }
}
