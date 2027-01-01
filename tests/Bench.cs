using System;
using System.Drawing;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
namespace Redraw {
class Bench {
    const int W=760,H=290;
    static Bitmap Pattern(){
        var b=new Bitmap(W,H);
        using(var g=Graphics.FromImage(b))using(var p=new Pen(Color.Black,4)){
            g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;
            p.StartCap=p.EndCap=LineCap.Round;
            g.DrawLine(p,54,64,46,205);g.DrawBezier(p,35,73,119,30,160,150,56,142);
            g.DrawLine(p,163,117,155,201);g.FillEllipse(Brushes.Black,160,81,8,8);
            g.DrawBezier(p,197,190,331,24,228,11,224,167);
            g.DrawBezier(p,224,167,225,265,383,81,306,118);
            g.DrawBezier(p,306,118,250,154,282,233,390,152);
            g.DrawEllipse(p,440,114,65,75);
            g.DrawBezier(p,522,158,622,20,508,289,645,135);
            g.DrawLine(p,676,52,635,218);g.DrawLine(p,618,142,718,129);
            g.DrawBezier(p,138,245,343,196,502,229,562,218);
        }
        return b;
    }
    static Bitmap Damage(Bitmap src,int kind) {
        var b=Ink.Copy(src,src.Client(),1000);
        var data=b.LockBits(b.Client(),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        var rgb=new int[W*H];Marshal.Copy(data.Scan0,rgb,0,rgb.Length);
        var rnd=new Random(818);
        for(int y=0;y<H;y++)for(int x=0;x<W;x++){
            int i=y*W+x;
            double paper=225;
            double k=(255-(rgb[i]&255))/255.0;
            if(kind==1) paper=157+70*Math.Cos(2*Math.PI*x/860)+20*Math.Sin(y/67.0);
            if(kind==2) paper=x<325+y/3?105:225;
            if(kind==3) paper=175+36*Math.Sin(x/80.0);
            if(kind==4 && x>183 && x<380)k*=0.067;
            if(kind==5 && x>=551 && x<553)k=0;
            if(kind==6 && y%37<2)paper=161;
            double contrast=kind==3?23:kind==4?178:kind==1?100:156;
            if(kind==7)contrast=45;
            double noise=kind==0||kind==5?0:(kind==7?15:kind==3?4:6);
            double n=(rnd.NextDouble()+rnd.NextDouble()+rnd.NextDouble()-1.5)*noise;
            int a=Math.Max(0,Math.Min(255,(int)Math.Round(paper-k*contrast+n)));
            int blue=kind==6?Math.Min(255,a+(int)(k*64)):a;
            rgb[i]=unchecked((int)0xff000000)+(a<<16)+(a<<8)+blue;
        }
        Marshal.Copy(rgb,0,data.Scan0,rgb.Length);b.UnlockBits(data);
        return b;
    }
    static string[] labels={"clean","gradient","shadow","pencil","fading","break","blue on rules","grain"};
    public static int Main(string[] args){
        try{
            var timer=Stopwatch.StartNew();
            using(var src=Pattern())using(var grid=new Bitmap(2*W,4*H))using(var g=Graphics.FromImage(grid)){
                g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;
                for(int i=0;i<labels.Length;i++){
                    using(var image=Damage(src,i)){
                        var s=Ink.Extract(image,55,34,false,i==6,i==5);
                        int l=(i%2)*W,top=(i/2)*H;
                        g.DrawImageUnscaled(image,l,top);
                        var state=g.Save();
                        g.TranslateTransform(l-2,top-2);
                        Sketch.Paint(g,s.Paths,Color.FromArgb(229,0,51),1.5f);
                        g.Restore(state);
                        int trace=0,bad=0,good=0,total=0;
                        bool[,] ink=new bool[W,H],near=new bool[W,H];
                        using(var actual=new Bitmap(W,H)){
                            using(var ag=Graphics.FromImage(actual)){
                                ag.Clear(Color.White);ag.TranslateTransform(-2,-2);
                                ag.SmoothingMode=SmoothingMode.AntiAlias;Sketch.Paint(ag,s.Paths,Color.Black,1.6f);
                            }
                            for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                                ink[x,y]=src.GetPixel(x,y).R<127;
                                near[x,y]=actual.GetPixel(x,y).R<127;
                            }
                        }
                        for(int y=0;y<H;y++)for(int x=0;x<W;x++){
                            if(!ink[x,y]&&!near[x,y])continue;
                            bool hit=false,paper=true;
                            for(int a=Math.Max(0,x-3);a<=Math.Min(W-1,x+3);a++)
                              for(int c=Math.Max(0,y-3);c<=Math.Min(H-1,y+3);c++){
                                hit|=near[a,c];paper&=!ink[a,c];
                              }
                            if(ink[x,y]){total++;if(hit)good++;}
                            if(near[x,y]){trace++;if(paper)bad++;}
                        }
                        Console.WriteLine("{0,-15} strokes {1,4} reference coverage {2,5:F1}%  extra pixels {3} / {4}",labels[i],s.Count,100.0*good/total,bad,trace);
                        if(good<total*0.968 || bad>30 || s.Count<9 || s.Count>25)Environment.ExitCode=1;
                    }
                }
                Directory.CreateDirectory("build/tests"); grid.Save("build/tests/benchmark.png",ImageFormat.Png);
            }
            using(var sample=Ink.Sample())using(var square=new Bitmap(1550,1550)){
                using(var g=Graphics.FromImage(square)){
                    g.Clear(Color.White);g.DrawImage(sample,new Rectangle(10,200,1530,690));
                }
                var t=Stopwatch.StartNew();var sampleInk=Ink.Extract(square,55,34,false);
                Console.WriteLine("1550x1550 sample: {0} paths, {1} ms",sampleInk.Count,t.ElapsedMilliseconds);
            }
            return Environment.ExitCode;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
}
