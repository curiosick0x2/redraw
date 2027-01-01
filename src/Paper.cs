using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;
namespace Redraw {
partial class Ink {
    // A one-dimensional sliding extremum. Clipped windows keep strokes near
    // the image edges usable. Each pixel enters and leaves the deque once.
    static void Filter(byte[] src,byte[] dest,int width,int height,int radius,bool vertical,bool max) {
        int n=vertical?height:width,rows=vertical?width:height,step=vertical?width:1;
        int[] q=new int[n];
        for(int i=0;i<rows;i++){
            int start=vertical?i:i*width,head=0,tail=0,next=0;
            for(int j=0;j<n;j++){
                while(tail>head && q[head]<j-radius)head++;
                while(next<n && next<=j+radius){
                    byte c=src[start+next*step];
                    while(tail>head){
                        byte prev=src[start+q[tail-1]*step];
                        if(max?prev>c:prev<c)break;
                        tail--;
                    }
                    q[tail++]=next++;
                }
                dest[start+j*step]=src[start+q[head]*step];
            }
        }
    }
    // Grayscale closing estimates the paper behind each stroke. A lighting step
    // or gradual gradient remains in the estimate instead of forming an outline.
    static byte[] PaperLevel(byte[] signal,int w,int h,int radius,byte[] scratch) {
        var level=new byte[signal.Length];
        Filter(signal,scratch,w,h,radius,false,true);
        Filter(scratch,level,w,h,radius,true,true);
        Filter(level,scratch,w,h,radius,false,false);
        Filter(scratch,level,w,h,radius,true,false);
        return level;
    }
    static bool Across(byte[] a,int x,int y,int w,int h,int reach,int val) {
        int p=y*w+x;
        for(int r=2;r<=reach;r+=Math.Max(1,r/3)){
            if(x>=r && x+r<w && a[p-r]>val && a[p+r]>val)return true;
            if(y>=r && y+r<h && a[p-r*w]>val && a[p+r*w]>val)return true;
            if(x>=r && x+r<w && y>=r && y+r<h) {
                if(a[p-r*(w+1)]>val && a[p+r*(w+1)]>val)return true;
                if(a[p-r*(w-1)]>val && a[p+r*(w-1)]>val)return true;
            }
        }
        return false;
    }
    static byte[] Separate(Bitmap image,int sensitivity,bool light,bool blue,int stride,int height) {
        int w=image.Width,h=image.Height,n=w*h;
        var values=new byte[n];
        var data=image.LockBits(image.Client(),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try {
            var row=new int[w];
            for(int y=0;y<h;y++){
                Marshal.Copy(IntPtr.Add(data.Scan0,data.Stride*y),row,0,w);
                for(int x=0;x<w;x++){
                    int b=row[x]&255,g=(row[x]>>8)&255,r=(row[x]>>16)&255;
                    int y0=(r*77+g*150+b*29+128)>>8;
                    int spread=Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b));
                    // Blue mode requires excess blue over both other channels.
                    if(blue)y0=255-Math.Min(255,Math.Max(0,b-Math.Max(r,g))*2);
                    else if(light)y0=255-y0;
                    else y0=Math.Max(0,y0-spread/3);
                    values[y*w+x]=(byte)y0;
                }
            }
        } finally{image.UnlockBits(data);}
        var smooth=new byte[n];
        var hist=new int[256];
        for(int y=0;y<h;y++){
            int prev=y==0?0:-w,next=y==h-1?0:w;
            for(int x=0;x<w;x++){
                int i=y*w+x,l=x==0?0:-1,r=x==w-1?0:1;
                int sum=values[i+l+prev]+values[i+r+prev]+values[i+l+next]+values[i+r+next]
                    +2*(values[i+l]+values[i+r]+values[i+prev]+values[i+next])+8*values[i];
                int mid=(sum+10)/20;
                smooth[i]=(byte)mid;
                hist[Math.Abs(mid-values[i])]++;
            }
        }
        // Estimate the camera noise floor from high-frequency residuals.
        int count=0,noise=0;
        while(noise<12 && (count+=hist[noise])<n*0.77)noise++;
        int side=Math.Max(w,h);
        var scratch=new byte[n];
        var near=PaperLevel(smooth,w,h,Math.Max(5,side/66),scratch);
        var wide=PaperLevel(smooth,w,h,Math.Max(38,side/15),scratch);
        double control=1-sensitivity*.01;
        double high=Math.Max(3+37*control*control,2.5+noise*(2.2+control*1.5));
        double low=Math.Max(high*.56,noise*2.1+2);
        var result=new byte[stride*height];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            int k=x+y*w;
            // Cap the confidence of isolated dark pixels and avoid expanding
            // ink into adjacent paper just because it was blurred.
            double ink=Math.Max(values[k]-Math.Min(2,noise),smooth[k]);
            double dark=near[k]-ink-1.65*noise;
            double broad=wide[k]-ink-2.2*noise;
            if(broad>Math.Max(32,high*1.5) && dark<high &&
               (ink<60 || Across(smooth,x,y,w,h,Math.Max(90,side/6),(int)(ink+broad*.48))))dark=Math.Max(dark,broad*.74);
            if(noise>0 && dark<high*1.7 && x>0 && x<w-1 && y>0 && y<h-1){
                // A weak ridge supported by neighboring samples may be faded pen.
                int avg=(smooth[k-w]+smooth[k+w]+smooth[k-1]+smooth[k+1]+4*smooth[k]+4)/8;
                double ridge=near[k]-avg-noise*1.35;
                if(ridge>=low && dark>low*.38 && avg>=ink-6)dark=Math.Max(dark,ridge+1.2);
            }
            if(dark>low*.75 && dark<35 && x>1 && y>1 && x<w-2 && y<h-2){
                // Reject JPEG halos next to a much stronger stroke.
                int floor=Math.Min(Math.Min(smooth[k-2],smooth[k+2]),Math.Min(smooth[k-2*w],smooth[k+2*w]));
                if(near[k]-floor>Math.Max(54,4*dark) && (noise<=1 || dark<high))continue;
            }
            if(!blue)dark*=Math.Min(1.26,255.0/(139+.455*near[k]));
            if(dark>=low)result[(y+2)*stride+x+2]=(byte)(dark>=high?3:1);
        }
        return result;
    }
    // Ink with a weak signal survives only when connected to convincing ink.
    static List<int> KeepInk(byte[] a,int[] d,int minArea) {
        var group=new List<int>();var all=new List<int>();
        for(int i=0;i<a.Length;i++)if(a[i]==1 || a[i]==3){
            int seeds=a[i]==3?1:0;
            group.Clear();group.Add(i);a[i]=2;
            for(int k=0;k<group.Count;k++){
                int pos=group[k];
                foreach(int step in d){
                    int j=pos+step;
                    if(a[j]==1 || a[j]==3){
                        if(a[j]==3)seeds++;
                        group.Add(j);a[j]=2;
                    }
                }
            }
            if(group.Count<minArea || seeds==0 || (seeds<2 && minArea>2)) {
                foreach(int j in group)a[j]=0;
            }else if(group.Count==4 && a[i+1]==2 && a[i+d[4]]==2 && a[i+d[3]]==2) {
                foreach(int j in group)a[j]=0;
                a[i]=2;all.Add(i);
            }else all.AddRange(group);
        }
        foreach(int i in all)a[i]=1;
        return all;
    }
    // Distance from background, in thirds of a pixel. Estimate the local
    // nib size without assuming the same stroke width throughout the photo.
    static byte[] Thickness(byte[] a,int w) {
        byte[] t=new byte[a.Length];
        for(int i=w+1;i<a.Length-w-1;i++)if(a[i]!=0){
            int near=3+Math.Min(t[i-1],t[i-w]);
            int diag=4+Math.Min(t[i-w-1],t[i-w+1]);
            t[i]=(byte)Math.Min(250,Math.Min(near,diag));
        }
        for(int i=a.Length-w-2;i>w;i--)if(a[i]!=0){
            int near=3+Math.Min(t[i+1],t[i+w]);
            int diag=4+Math.Min(t[i+w-1],t[i+w+1]);
            t[i]=(byte)Math.Min(t[i],Math.Min(near,diag));
        }
        return t;
    }
    static int Only(int bits){int j=0;while((bits&(1<<j))==0)j++;return j;}
    // Zhang-Suen can leave two-pixel squares where strokes meet. A square
    // becomes a spurious closed loop in the graph. Remove a corner only if
    // the other pixels in its immediate neighborhood stay connected.
    static void RefineJunctions(List<int> all,byte[] a,int[] d,byte[] t){
        int[] corners={0,d[2],d[4],d[3]};
        int[] touch=new int[8];
        for(int n=0;n<8;n++)for(int k=0;k<8;k++){
            int dist=d[n]-d[k];
            if(Array.IndexOf(d,dist)>=0)touch[n]|=1<<k;
        }
        foreach(int p in all){
            if(a[p]*a[p+d[2]]*a[p+d[4]]*a[p+d[3]]==0)continue;
            int pick=-1,best=int.MaxValue;
            foreach(int c in corners){
                int at=p+c,bits=0;
                for(int j=0;j<8;j++)if(a[at+d[j]]!=0)bits|=1<<j;
                int found=bits&(-bits),prev=0;
                while(found!=prev){
                    prev=found;
                    for(int k=0;k<8;k++)if((found&(1<<k))!=0)found|=bits&touch[k];
                }
                int cost=4*t[at]+Degree(bits);
                if(found==bits && cost<best){pick=at;best=cost;}
            }
            if(pick>=0)a[pick]=0;
        }
        all.RemoveAll(i=>a[i]==0);
    }
    static void Prune(List<int> all,int[] graph,int[] d,byte[] t,int clean) {
        if(clean<10)return;
        var ends=all.Where(i=>Degree(graph[i])==1).ToList();
        foreach(int i in ends){
            if(Degree(graph[i])!=1)continue;
            int p=i,exclude=0,length=0;
            do {
                int step=Only(graph[p]&~exclude);
                length+=(step%2==0?3:4);
                p+=d[step];exclude=1<<((step+4)%8);
            }while(Degree(graph[p])==2 && length<54);
            // Never prune a standalone mark or a short stroke without a fork.
            if(Degree(graph[p])<3 || length>Math.Min(50,Math.Max(Math.Min(12,clean/3),t[p]*(.66+clean*.021))))continue;
            p=i;
            while(Degree(graph[p])==1){
                int step=Only(graph[p]);
                graph[p]=0;p+=d[step];graph[p]&=~(1<<((step+4)%8));
            }
        }
        all.RemoveAll(i=>graph[i]==0);
    }
    class Tip {
        public int Path,Pixel;
        public bool Start;
        public PointF Pos;
        public float Dx,Dy;
    }
    // Match only mutually compatible, free pen ends. Reject side branches,
    // dots and turns. The unthinned mask distinguishes nib width from a gap.
    static void JoinBreaks(Sketch s,byte[] width,int[] degree,int stride) {
        if(s.Count>900)return;
        var tips=new List<Tip>();
        for(int i=0;i<s.Count;i++){
            var path=s.Paths[i];if(path.Count<2)continue;
            for(int e=0;e<2;e++){
                int start=e==0?0:path.Count-1,dir=e==0?1:-1;
                PointF p=path[start];
                int idx=(int)p.Y*stride+(int)p.X;
                if(degree[idx]!=1)continue;
                for(int j=start+dir;j>=0 && j<path.Count;j+=dir){
                    float dx=p.X-path[j].X,dy=p.Y-path[j].Y;
                    float mag=(float)Math.Sqrt(dx*dx+dy*dy);
                    if(mag<4)continue;
                    tips.Add(new Tip(){Path=i,Pixel=idx,Start=e==0,Pos=p,Dx=dx/mag,Dy=dy/mag});
                    break;
                }
            }
        }
        int limit=Math.Max(2,Math.Max(stride,width.Length/stride)/450);
        var matches=new List<Tuple<double,Tip,Tip>>();
        for(int a=0;a<tips.Count;a++)for(int b=a+1;b<tips.Count;b++){
            Tip u=tips[a],v=tips[b];
            if(u.Path==v.Path)continue;
            float x=v.Pos.X-u.Pos.X,y=v.Pos.Y-u.Pos.Y;
            double d=Math.Sqrt(x*x+y*y);
            if(d<1.5 || d>limit+1+(width[u.Pixel]+width[v.Pixel])/3.0 || d>22)continue;
            double dot1=(x*u.Dx+y*u.Dy)/d,dot2=-(x*v.Dx+y*v.Dy)/d;
            if(dot1<.92 || dot2<.92 || u.Dx*v.Dx+u.Dy*v.Dy>-.88)continue;
            int blank=0,steps=(int)Math.Max(Math.Abs(x),Math.Abs(y));
            bool entered=false,conflict=false;
            for(int j=1;j<steps;j++){
                int k=(int)Math.Round(u.Pos.Y+y*j/steps)*stride+(int)Math.Round(u.Pos.X+x*j/steps);
                if(width[k]==0){blank++;if(entered)conflict=true;}
                else if(blank>0)entered=true;
            }
            if(!conflict && blank>0 && blank<=limit)matches.Add(Tuple.Create(d+4*(2-dot1-dot2),u,v));
        }
        var links=new Dictionary<int,Tip>();
        foreach(var match in matches.OrderBy(v=>v.Item1)){
            var u=match.Item2;var v=match.Item3;
            if(links.ContainsKey(u.Pixel)||links.ContainsKey(v.Pixel))continue;
            links[u.Pixel]=v;links[v.Pixel]=u;
        }
        if(links.Count==0)return;
        var done=new bool[s.Count];var output=new List<List<PointF>>();
        Func<PointF,int> key=p=>(int)p.Y*stride+(int)p.X;
        for(int pass=0;pass<2;pass++)for(int i=0;i<s.Count;i++){
            if(done[i])continue;
            var line=s.Paths[i];
            bool first=links.ContainsKey(key(line[0])),last=links.ContainsKey(key(line.Last()));
            if(first && last && pass==0)continue;
            if(first)line.Reverse();
            done[i]=true;Tip next;
            while(links.TryGetValue(key(line.Last()),out next)){
                if(done[next.Path]){
                    if(next.Path==i && line.Last()!=line[0])line.Add(line[0]);
                    break;
                }
                var append=s.Paths[next.Path];if(!next.Start)append.Reverse();
                line.AddRange(append);done[next.Path]=true;
            }
            output.Add(line);
        }
        s.Paths=output;
    }
}
}
