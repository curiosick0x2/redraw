using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.IO;
using System.Diagnostics;
using System.Reflection;
namespace Redraw {
class Check {
    static void Assert(bool ok,string text){if(!ok)throw new Exception(text);Console.WriteLine("PASS "+text);}
    static Sketch Example(){
        using(var b=new Bitmap(840,365)){
            using(var g=Graphics.FromImage(b))using(var p=new Pen(Color.FromArgb(40,44,80),10)){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var brush=new LinearGradientBrush(b.Client(),Color.FromArgb(145,136,121),Color.White,22))g.FillRectangle(brush,b.Client());
                p.StartCap=p.EndCap=LineCap.Round;
                g.DrawLine(p,100,60,85,280);g.DrawLine(p,244,48,214,280);g.DrawLine(p,93,171,229,161);
                g.DrawLine(p,330,155,313,275);g.FillEllipse(Brushes.Black,327,72,16,16);
                g.DrawEllipse(p,500,70,150,194);
                g.DrawBezier(p,702,218,780,155,744,300,795,252);
                for(int i=0;i<28;i++)g.FillRectangle(Brushes.Black,17*i+60,13,2,2);
            }
            b.Save("build/tests/photo.jpg",ImageFormat.Jpeg);
        }
        using(var b=Ink.Load("build/tests/photo.jpg")){
            var s=Ink.Extract(b,55,34,false);
            Console.WriteLine("photo count "+s.Count+" box "+s.Box);
            Assert(s.Count>=6 && s.Count<=9 && s.Box.Y>40,"photo, crossing, loop, dot and noise filtering");
            Assert(s.Paths.Any(line=>line[0].X>320 && line[0].X<349 && line[0].Y<100),"i dot retained");
            Assert(s.Paths.Any(line=>line.Count>8 && line[0]==line.Last()),"closed loop preserved");
            return s;
        }
    }
    static void PaintWindow(){
        using(var form=new MainWindow()){
            form.ClientSize=new Size(960,662);
            var hwnd=form.Handle;
            form.SetSource(Ink.Sample(),"Pen exercise");
            var t=Stopwatch.StartNew();
            while(t.ElapsedMilliseconds<650){Application.DoEvents();Thread.Sleep(15);}
            using(var b=new Bitmap(form.Width,form.Height)){
                form.DrawToBitmap(b,new Rectangle(0,0,form.Width,form.Height));b.Save("build/tests/view.png",ImageFormat.Png);
            }
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            Func<string,object> field=key=>typeof(MainWindow).GetField(key,flags).GetValue(form);
            Action<int,int> click=(x,y)=>{
                var argv=new object[]{new MouseEventArgs(MouseButtons.Left,1,x,y,0)};
                typeof(MainWindow).GetMethod("OnMouseDown",flags).Invoke(form,argv);
                typeof(MainWindow).GetMethod("OnMouseUp",flags).Invoke(form,argv);
            };
            click(532,414);click(743,414);
            Assert((bool)field("repair") && (bool)field("overlay"),"both retro checkboxes respond");
            click(172,512);click(525,512);click(690,512);
            var controls=(int[])field("values");
            Assert(controls[0]==50 && controls[1]==69 && controls[2]==14,"slider coordinates match all three values");
            var menu=(ContextMenuStrip)field("inkMenu");
            menu.Items[1].PerformClick();
            t.Restart();
            while((bool)field("busy") && t.ElapsedMilliseconds<5000){Application.DoEvents();Thread.Sleep(15);}
            var s=(Sketch)field("sketch");
            Assert(s!=null && s.Count>0 && 1==(int)field("mode"),"blue ink selection and latest pending revision");
            form.Size=form.MinimumSize;
            using(var b=new Bitmap(form.Width,form.Height)){
                form.DrawToBitmap(b,new Rectangle(0,0,form.Width,form.Height));b.Save("build/tests/compact.png",ImageFormat.Png);
            }
            form.ClientSize=new Size(1200,828);
            using(var b=new Bitmap(form.Width,form.Height)){
                form.DrawToBitmap(b,new Rectangle(0,0,form.Width,form.Height));b.Save("build/tests/large.png",ImageFormat.Png);
            }
        }
    }
    [STAThread] public static int Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try {
            Directory.CreateDirectory("build/tests");
            Assert(Marshal.SizeOf(typeof(Native.Input))==(IntPtr.Size==8?40:28),"Win32 mouse input layout");
            var sketch=Example();
            using(var sample=Ink.Sample()){
                var sw=Stopwatch.StartNew();var s=Ink.Extract(sample,55,34,false);
                Console.WriteLine("sample strokes "+s.Count+" in "+sw.ElapsedMilliseconds+"ms");
                Assert(s.Count>=4 && s.Count<25,"sample");
            }
            using(var page=new Bitmap(640,220))using(var g=Graphics.FromImage(page)){
                g.Clear(Color.White);
                g.FillRectangle(Brushes.Black,25,100,100,4);
                g.FillRectangle(Brushes.Black,127,100,80,4);
                g.FillRectangle(Brushes.Black,209,100,122,4);
                g.FillRectangle(Brushes.Black,346,100,140,4);
                g.FillRectangle(Brushes.Black,488,107,4,39);
                g.FillRectangle(Brushes.Black,492,90,5,5);
                var keep=Ink.Extract(page,55,34,false,false,false);
                var heal=Ink.Extract(page,55,34,false,false,true);
                Console.WriteLine("Repair test: off "+keep.Count+" on "+heal.Count);
                Assert(keep.Count==6 && heal.Count==4 && heal.Paths.Any(p=>p.Max(a=>a.X)-p.Min(a=>a.X)>280),"two 2px breaks repaired, word space, perpendicular and dot separate");
                g.Clear(Color.FromArgb(170,170,170));
                using(var p=new Pen(Color.FromArgb(125,132,178),3))g.DrawLine(p,75,62,570,160);
                g.FillRectangle(Brushes.Black,23,10,26,56);
                var blue=Ink.Extract(page,55,34,false,true);
                Assert(blue.Count==1 && blue.Box.Left>70 && blue.Box.Width>480,"blue ink with black clutter");
            }
            using(var page=new Bitmap(640,300))using(var g=Graphics.FromImage(page)){
                g.Clear(Color.White);Assert(Ink.Extract(page,55,34,false).Count==0,"blank blocked");
                g.Clear(Color.Black);using(var p=new Pen(Color.White,6)){
                    g.DrawLine(p,50,30,50,210);g.DrawLine(p,200,70,500,210);}
                Assert(Ink.Extract(page,55,34,true).Count==2,"light ink");
                g.Clear(Color.White);
                g.FillRectangle(Brushes.Black,75,50,2,2);
                g.FillRectangle(Brushes.Black,120,45,21,21);
                g.FillRectangle(Brushes.Black,190,40,450,65);
                var thick=Ink.Extract(page,55,0,false);
                Console.WriteLine("dots and thick line: "+thick.Count+" bounds "+thick.Box);
                Assert(thick.Count==3 && thick.Box.Left<90 && thick.Paths.Max(l=>l.Max(p=>p.Y)-l.Min(p=>p.Y))<6,"tiny dot, large dot and thick stroke");
            }
            var area=new Rectangle(-825,115,740,250);
            var plan=Plotter.Plan(sketch,area,550);
            bool down=false;int count=0,ups=0;Point prev=Point.Empty;
            Action<Point> move=p=>{
                if(!area.Contains(p))throw new Exception("bounds");
                if(down && (Math.Abs(p.X-prev.X)>6 || Math.Abs(p.Y-prev.Y)>6))throw new Exception("gap jumped");
                prev=p;};
            Action<bool> click=d=>{if(d==down)throw new Exception("duplicate mouse event");down=d;if(d)count++;else ups++;};
            Plotter.Run(plan,move,click,ms=>{});
            Assert(!down && count==ups && count==sketch.Count,"lift between strokes and stay within negative screen coordinates");
            try{Plotter.Run(plan,move,click,ms=>{if(down)throw new OperationCanceledException();});}catch(OperationCanceledException){}
            Assert(!down && ups==count,"cancel releases button");
            PaintWindow();Console.WriteLine("Rendered UI");
            return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
}
