using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
namespace Redraw {
class Slow:Pointer {
    public int clock,press,release,jumps,queued,delayed,sequence,stopAt=-1;
    public bool down,late,forever,escape,focus=true,stuck,obscured;
    public Point position;
    Action waiting;
    int due;
    public List<List<Point>> got=new List<List<Point>>();
    public static IntPtr app=new IntPtr(422);
    public Slow():base(new Rectangle(0,0,1920,1080)){}
    public override bool Key(int key){return key==1?down:key==27?escape:false;}
    public override IntPtr Foreground(){return focus?app:new IntPtr(124);}
    public override IntPtr At(Point p){return obscured?new IntPtr(34):app;}
    public override bool Read(out Point p){p=position;return true;}
    public override int Time{get{return clock;}}
    public override void Wait(int ms){
        clock+=ms;
        if(waiting!=null && clock>=due){
            var task=waiting;waiting=null;task();
        }
    }
    void Queue(Action exec,int ms) {
        if(waiting!=null)throw new Exception("New input before the previous event arrived");
        queued++;
        if(!late){exec();return;}
        waiting=exec;due=clock+ms;
        if(ms>25)delayed++;
    }
    public override void Input(uint f,Point p) {
        ++sequence;
        if((f&1)>0){
            if(!down)jumps++;
            Queue(delegate{
                if(stuck)return;
                position=p;if(down)got.Last().Add(p);
                if(sequence==stopAt)escape=true;
            },down?13:137);
        }else if(f==2){
            if(down || position!=p)throw new Exception("Press in wrong place");
            Queue(delegate{down=true;press++;got.Add(new List<Point>{position});},61);
        }else if(f==4){
            if(!down)throw new Exception("Up without down");
            Queue(delegate{if(!forever){release++;down=false;}},132);
        }else throw new Exception("Invalid mouse input");
    }
    static void Assert(bool ok,string what){if(!ok)throw new Exception(what);Console.WriteLine("PASS "+what);}
    static bool Same(List<List<Point>> a,List<List<Point>> b){return a.Count==b.Count && !a.Where((l,i)=>!l.SequenceEqual(b[i])).Any();}
    public static Sketch Split(Sketch ink,int count){
        while(ink.Count<count) {
            var path=ink.Paths.OrderByDescending(p=>p.Count).First();
            int split=path.Count/2;if(split<1)throw new Exception("Cannot split path");
            ink.Paths.Insert(ink.Paths.IndexOf(path)+1,path.GetRange(split,path.Count-split));
            path.RemoveRange(split+1,path.Count-split-1);
        }
        return ink;
    }
    public static int Main() {
        try{
            var area=new Rectangle(130,220,710,305);
            Sketch original; using(var source=Ink.Sample())original=Ink.Extract(source,55,34,false);
            var plan=Plotter.Plan(Split(original,50),area,540);
            var m=new Slow(){late=true};
            var driver=new MouseDriver(m,area,app);
            driver.Play(plan);
            int travel=1+Enumerable.Range(1,plan.Count-1).Count(i=>plan[i-1].Last()!=plan[i][0]);
            Assert(driver.Completed==50 && m.press==50 && m.release==50 && m.jumps==travel && !m.down && Same(m.got,plan),
                "50/50 complete, "+m.queued+" events, "+m.delayed+" delayed transitions, exact stroke coordinates");
            var s=new Slow(){stopAt=4};
            var cancel=new MouseDriver(s,area,app);
            try{cancel.Play(plan);}catch(OperationCanceledException){}
            Assert(!s.down && s.release==1 && cancel.Completed==0,"cancellation during stroke lifts pen");
            s=new Slow(){late=true,forever=true};var stuck=new MouseDriver(s,area,app);
            try{stuck.Play(plan);}catch(OperationCanceledException){}
            Assert(s.jumps==1 && s.press==1 && stuck.Completed==0,"no jump across a gap if release is never confirmed");
            s=new Slow(){stuck=true};var bad=new MouseDriver(s,area,app);
            try{bad.Play(plan);}catch(OperationCanceledException){}
            Assert(s.press==0 && s.clock<2000,"no click when destination cannot be reached");
            s=new Slow(){obscured=true};
            try{new MouseDriver(s,area,app).Play(plan);}catch(OperationCanceledException){}
            Assert(s.queued==0,"occluded target blocked");
            s=new Slow(){focus=false};
            try{new MouseDriver(s,area,app).Play(plan);}catch(OperationCanceledException){}
            Assert(s.queued==0,"focus change blocked");
            return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
}
