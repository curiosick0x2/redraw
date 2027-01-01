using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Linq;

namespace Redraw {
using Stroke = List<PointF>;
class Sketch {
    public List<Stroke> Paths = new List<Stroke>();
    public RectangleF Box;
    public string Error;
    public int Count { get {return Paths.Count;} }
    public void Measure() {
        if(Count==0) return;
        float l=float.MaxValue,t=l,r=float.MinValue,b=r;
        foreach(var line in Paths) foreach(var p in line) {
            l=Math.Min(l,p.X); r=Math.Max(r,p.X);
            t=Math.Min(t,p.Y); b=Math.Max(b,p.Y);
        }
        Box=RectangleF.FromLTRB(l,t,r,b);
    }
    public List<Stroke> Fit(RectangleF dest) {
        float k=Math.Min(dest.Width/Math.Max(1,Box.Width),dest.Height/Math.Max(1,Box.Height));
        float x=dest.X+(dest.Width-Box.Width*k)/2, y=dest.Y+(dest.Height-Box.Height*k)/2;
        var result=new List<Stroke>();
        foreach(var line in Paths) {
            var copy=new Stroke();
            foreach(PointF p in line) copy.Add(new PointF(x+(p.X-Box.Left)*k,y+(p.Y-Box.Top)*k));
            result.Add(copy);
        }
        return result;
    }
    public static void Paint(Graphics g,List<Stroke> lines, Color color,float weight) {
        using(var pen=new Pen(color,weight)) using(var brush=new SolidBrush(color)) {
            pen.LineJoin=LineJoin.Round; pen.StartCap=pen.EndCap=LineCap.Round;
            foreach(var line in lines) {
                if(line.Count>1) g.DrawLines(pen,line.ToArray());
                else g.FillEllipse(brush,line[0].X-weight/2,line[0].Y-weight/2,weight,weight);
            }
        }
    }
}
partial class Ink {
    public static Bitmap Load(string path) {
        using(var fs=File.OpenRead(path)) using(var im=Image.FromStream(fs,false,false)) {
            if((long)im.Width*im.Height>90000000) throw new Exception("Photo is too large. Try a smaller copy.");
            try {
                if(im.PropertyIdList.Contains(274)) {
                    int v=im.GetPropertyItem(274).Value[0];
                    int[] rotations={0,0,4,2,6,5,1,7,3};
                    if(v<9) im.RotateFlip((RotateFlipType)rotations[v]);
                }
            } catch(ArgumentException) {}
            return Copy(im,new Rectangle(0,0,im.Width,im.Height),2600);
        }
    }
    public static Bitmap Copy(Image im,Rectangle area,int limit) {
        double k=Math.Min(1.0,limit/(double)Math.Max(area.Width,area.Height));
        var result=new Bitmap(Math.Max(1,(int)Math.Round(area.Width*k)),Math.Max(1,(int)Math.Round(area.Height*k)),PixelFormat.Format32bppArgb);
        using(Graphics g=Graphics.FromImage(result)) using(var attr=new ImageAttributes()){
            attr.SetWrapMode(WrapMode.TileFlipXY);
            g.Clear(Color.White); g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(im,new Rectangle(0,0,result.Width,result.Height),area.X,area.Y,area.Width,area.Height,GraphicsUnit.Pixel,attr);
        }
        return result;
    }
    public static Bitmap Sample() {
        var b=new Bitmap(980,440);
        using(Graphics g=Graphics.FromImage(b)) using(var p=new Pen(Color.FromArgb(31,51,88),11)) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var brush=new LinearGradientBrush(b.Client(),Color.FromArgb(221,218,210),Color.FromArgb(255,254,249),33)) g.FillRectangle(brush,b.Client());
            p.StartCap=p.EndCap=LineCap.Round; p.LineJoin=LineJoin.Round;
            // Original looping pen exercise.
            g.DrawBeziers(p,new PointF[]{new PointF(72,264),new PointF(139,219),new PointF(302,54),new PointF(262,82),
                new PointF(231,98),new PointF(73,367),new PointF(176,306),
                new PointF(230,276),new PointF(308,153),new PointF(324,172),
                new PointF(348,199),new PointF(204,344),new PointF(333,275),
                new PointF(432,222),new PointF(471,64),new PointF(423,83),
                new PointF(383,97),new PointF(308,303),new PointF(396,282),
                new PointF(464,267),new PointF(513,186),new PointF(485,195),
                new PointF(428,214),new PointF(390,355),new PointF(530,249)});
            g.DrawBeziers(p,new PointF[]{new PointF(576,262),new PointF(649,211),new PointF(737,80),new PointF(708,79),
                new PointF(684,78),new PointF(557,341),new PointF(642,286),
                new PointF(722,234),new PointF(738,184),new PointF(744,198),
                new PointF(748,211),new PointF(655,316),new PointF(769,262),
                new PointF(795,251),new PointF(808,207),new PointF(827,208),
                new PointF(859,212),new PointF(735,310),new PointF(905,247)});
            g.DrawLine(p,845,151,852,143);
            g.DrawBezier(p,227,362,411,318,647,311,816,349);
        }
        return b;
    }
    // Parallel two-pass Zhang-Suen thinning. The mask has an empty outer margin.
    static void Thin(byte[] a,List<int> all,int[] d) {
        bool[,] erase=new bool[2,256];
        for(int v=0;v<256;v++) {
            int count=0,trans=0;
            for(int j=0;j<8;j++) if((v&(1<<j))!=0) {
                count++; if((v&(1<<((j+1)%8)))==0) trans++;
            }
            if(count>=2 && count<=6 && trans==1){
                erase[0,v]=(v&21)!=21 && (v&84)!=84;
                erase[1,v]=(v&69)!=69 && (v&81)!=81;
            }
        }
        var kill=new List<int>();
        bool changed;
        do {
            changed=false;
            for(int pass=0;pass<2;pass++) {
                kill.Clear();
                foreach(int i in all) if(a[i]!=0) {
                    int code=0;
                    for(int j=0;j<8;j++) code|=a[i+d[j]]<<j;
                    if(erase[pass,code]) kill.Add(i);
                }
                if(kill.Count>0) {
                    changed=true; foreach(int i in kill) a[i]=0;
                    all.RemoveAll(i=>a[i]==0);
                }
            }
        } while(changed);
    }
    static int Degree(int bits) {
        int n=0; while(bits!=0){bits&=bits-1;n++;} return n;
    }
    // Follow each remaining graph edge once. At a crossing prefer the smallest turn.
    static Stroke Walk(int start,int[] edges,int[] d,int w) {
        var path=new Stroke();
        int pos=start;
        for(;;) {
            PointF p=new PointF(pos%w,pos/w); path.Add(p);
            int bits=edges[pos]; if(bits==0) break;
            PointF last=path[Math.Max(0,path.Count-6)];
            int best=-1; double score=-1e9;
            for(int j=0;j<8;j++) if((bits&(1<<j))!=0) {
                int next=pos+d[j];
                double dot=((next%w-p.X)*(p.X-last.X)+(next/w-p.Y)*(p.Y-last.Y))*((j&1)==1?0.70710678:1);
                if(dot>score){best=j;score=dot;}
            }
            edges[pos]&=~(1<<best);
            pos+=d[best]; edges[pos]&=~(1<<((best+4)%8));
        }
        return path;
    }
    static Stroke Smooth(Stroke line) {
        if(line.Count<4) return line;
        var pts=new Stroke(){line[0]};
        for(int i=1;i<line.Count-1;i++) {
            var a=line[i-1];var b=line[i];var c=line[i+1];
            pts.Add(new PointF((a.X+2*b.X+c.X)/4,(a.Y+2*b.Y+c.Y)/4));
        }
        pts.Add(line.Last());
        var keep=new bool[pts.Count];keep[0]=keep[pts.Count-1]=true;
        var ranges=new Stack<Point>(); ranges.Push(new Point(0,pts.Count-1));
        while(ranges.Count>0) {
            var range=ranges.Pop();int s=range.X,e=range.Y;
            var a=pts[s];var b=pts[e]; float dx=b.X-a.X,dy=b.Y-a.Y;
            float len=Math.Max(0.0001f,dx*dx+dy*dy),max=0.48f;
            int at=-1;
            for(int i=s+1;i<e;i++){
                float x=pts[i].X-a.X,y=pts[i].Y-a.Y,t=Math.Max(0,Math.Min(1,(x*dx+y*dy)/len));
                x-=t*dx;y-=t*dy;float dist=x*x+y*y;
                if(dist>max){max=dist; at=i;}
            }
            if(at>=0){keep[at]=true;ranges.Push(new Point(s,at));ranges.Push(new Point(at,e));}
        }
        return pts.Where((p,i)=>keep[i]).ToList();
    }
    public static Sketch Extract(Bitmap b,int sensitivity,int clean,bool invert,bool blue=false,bool repair=false) {
        int w=b.Width+4,h=b.Height+4;
        int[] d={-w,-w+1,1,w+1,w,w-1,-1,-w-1};
        var a=Separate(b,sensitivity,invert,blue,w,h);
        int minArea=1+(int)Math.Round(Math.Pow(clean*0.1,2.3)*Math.Max(.25,Math.Max(w,h)/1200.0));
        var all=KeepInk(a,d,minArea);
        var result=new Sketch();
        if(all.Count>w*h*0.41) {result.Error="Too much ink. Crop tighter or reduce sensitivity.";return result;}
        var thickness=Thickness(a,w);
        Thin(a,all,d);
        RefineJunctions(all,a,d,thickness);
        var edges=new int[w*h];
        foreach(int i in all) for(int j=0;j<8;j++){
            if(a[i+d[j]]==0) continue;
            if((j&1)!=0 && (a[i+d[j-1]]!=0 || a[i+d[(j+1)%8]]!=0)) continue;
            edges[i]|=1<<j;
        }
        all.Sort((s,t)=>s%w==t%w?s.CompareTo(t):(s%w).CompareTo(t%w));
        foreach(int i in all) if(edges[i]==0) {
            result.Paths.Add(new Stroke(){new PointF(i%w,i/w)});
            if(result.Count>1800) break;
        }
        Prune(all,edges,d,thickness,clean);
        int[] degree=repair?Array.ConvertAll(edges,Degree):null;
        for(int pass=0;pass<3;pass++) foreach(int i in all) {
            if(result.Count>1800) break;
            int n=Degree(edges[i]);
            if(n==0 || (pass==0 && n!=1) || (pass==1 && n%2==0)) continue;
            while(edges[i]!=0) {
                var path=Walk(i,edges,d,w);
                if(path.Count>2 || clean<15 || (pass==0 && edges[(int)path.Last().Y*w+(int)path.Last().X]==0)) result.Paths.Add(Smooth(path));
                if(pass!=2) break;
            }
        }
        if(result.Count>1800) {result.Paths.Clear();result.Error="Too many marks. Crop or increase cleanup.";}
        if(result.Count==0 && result.Error==null) result.Error="No strokes found. Adjust sensitivity or ink color.";
        if(repair)JoinBreaks(result,thickness,degree,w);
        result.Paths.Sort((p,q)=>p.Min(v=>v.X).CompareTo(q.Min(v=>v.X)));
        result.Measure();return result;
    }
}
static class ImageArea {public static Rectangle Client(this Bitmap b){return new Rectangle(0,0,b.Width,b.Height);}}
}
