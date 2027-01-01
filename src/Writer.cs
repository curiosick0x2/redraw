using System;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading;
using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;
using System.Linq;
namespace Redraw {
using Stroke=List<PointF>;
class Native {
    [StructLayout(LayoutKind.Sequential)]
    public struct Input {
        public uint type;
        public Mouse data;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct Mouse {
        public int x,y;
        public uint data,flags,time;
        public UIntPtr extra;
    }
    [DllImport("user32.dll",SetLastError=true)] public static extern uint SendInput(uint n,Input[] inputs,int size);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr window,int kind);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr wnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr wnd,int id);
    public static IntPtr Root(Point p) {return GetAncestor(WindowFromPoint(p),2);}
}
class Plotter {
    public static Rectangle Inset(Rectangle r) {
        int m=Math.Max(3,Math.Min(r.Width,r.Height)/25);r.Inflate(-m,-m);r.Width--;r.Height--;return r;
    }
    public static List<List<Point>> Plan(Sketch ink, Rectangle target,int speed) {
        var result=new List<List<Point>>();
        foreach(var path in ink.Fit(Inset(target))) {
            var points=new List<Point>(){Point.Round(path[0])};
            float step=Math.Max(1,speed*0.008f);
            double left=0;
            for(int i=1;i<path.Count;i++) {
                float dx=path[i].X-path[i-1].X,dy=path[i].Y-path[i-1].Y;
                double length=Math.Sqrt(dx*dx+dy*dy);
                for(double dist=step-left;dist<length;dist+=step) {
                    Point p=Point.Round(new PointF((float)(path[i-1].X+dx*dist/length),(float)(path[i-1].Y+dy*dist/length)));
                    if(p!=points.Last())points.Add(p);
                }
                left=(left+length)%step;
                bool turn=i==path.Count-1;
                if(!turn){
                    float xx=path[i+1].X-path[i].X,yy=path[i+1].Y-path[i].Y;
                    turn=dx*xx+dy*yy<0.9*length*Math.Sqrt(xx*xx+yy*yy);
                }
                if(turn && Point.Round(path[i])!=points.Last())points.Add(Point.Round(path[i]));
            }
            result.Add(points);
        }
        return result;
    }
    public static void Run(List<List<Point>> plan,Action<Point> move,Action<bool> button,Action<int> pause,Action completed=null) {
        foreach(var stroke in plan) {
            move(stroke[0]);pause(38);
            try {
                button(true);pause(28);
                for(int j=1;j<stroke.Count;j++){
                    move(stroke[j]);pause(8);
                }
                pause(20);
            } finally {button(false);}
            if(completed!=null)completed();
            pause(48);
        }
    }
}
class Pointer {
    readonly Rectangle screen;
    public Pointer(Rectangle bounds){screen=bounds;}
    public virtual bool Key(int key){return Native.GetAsyncKeyState(key)<0;}
    public virtual IntPtr Foreground(){return Native.GetForegroundWindow();}
    public virtual IntPtr At(Point p){return Native.Root(p);}
    public virtual bool Read(out Point p){return Native.GetCursorPos(out p);}
    public virtual void Wait(int ms){Thread.Sleep(ms);}
    public virtual int Time {get{return Environment.TickCount;}}
    public virtual void Input(uint flags,Point p) {
        var input=new Native.Input();
        input.data.flags=flags;
        if((flags&1)!=0) {
            input.data.x=(int)(((long)(p.X-screen.Left)*65536+32768)/screen.Width);
            input.data.y=(int)(((long)(p.Y-screen.Top)*65536+32768)/screen.Height);
        }
        if(Native.SendInput(1,new[]{input},Marshal.SizeOf(typeof(Native.Input)))!=1)
            throw new Exception("Windows blocked mouse input.");
    }
}
class MouseDriver {
    readonly Rectangle target;
    readonly IntPtr root;
    readonly Pointer mouse;
    Point last;
    bool placed,down;
    public int Completed {get;private set;}
    public volatile bool Stop;
    public MouseDriver(Rectangle desktop,Rectangle area,IntPtr window):this(new Pointer(desktop),area,window){}
    internal MouseDriver(Pointer pointer,Rectangle area,IntPtr window) {
        mouse=pointer;target=area;root=window;
    }
    void Guard() {
        if(Stop || mouse.Key(27) || mouse.Key(2))
            throw new OperationCanceledException("Stopped by request.");
        if(mouse.Foreground()!=root)
            throw new OperationCanceledException("The active window changed.");
    }
    // SendInput queues events. Wait for Windows to reflect each transition before
    // acting on the next one, especially across a long jump with the pen raised.
    void Await(Func<bool> ready,int timeout,string failure) {
        int start=mouse.Time;
        for(;;) {
            Guard();
            if(ready())return;
            if(unchecked(mouse.Time-start)>=timeout)throw new OperationCanceledException(failure);
            mouse.Wait(5);
        }
    }
    void CheckCanvas(Point p) {
        if(!target.Contains(p))throw new OperationCanceledException("Point outside the selected area.");
        Await(()=>mouse.At(p)==root,down?100:350,"The canvas is covered or has moved.");
    }
    void AtPosition(Point p) {
        Await(delegate {
            Point actual;
            return mouse.Read(out actual) && target.Contains(actual) && actual==p;
        },down?200:550,"Pointer moved or did not reach the target.");
    }
    void CheckLast() {
        Guard();
        if(!placed)return;
        Point actual;
        if(!mouse.Read(out actual) || !target.Contains(actual)
            || Math.Abs(actual.X-last.X)>4 || Math.Abs(actual.Y-last.Y)>4)
            throw new OperationCanceledException("Mouse moved. Keep the pointer still.");
    }
    void WaitUp() {
        Await(()=>!mouse.Key(1),750,"Left button still down. Release it to resume.");
    }
    void Move(Point p) {
        CheckLast();
        if(!down)WaitUp();
        CheckCanvas(p);
        CheckLast();
        if(down!=mouse.Key(1))throw new OperationCanceledException("Left button state changed.");
        // Absolute virtual-desktop coordinates. Keep curved strokes from losing moves.
        Point now;
        if(!mouse.Read(out now) || now!=p)mouse.Input(0xE001,p);
        AtPosition(p);last=p;placed=true;
    }
    void Button(bool press) {
        if(press) {
            WaitUp();
            CheckLast();CheckCanvas(last);AtPosition(last);
            Point actual;
            if(!mouse.Read(out actual) || !target.Contains(actual) || mouse.At(actual)!=root
               || Math.Abs(actual.X-last.X)>1 || Math.Abs(actual.Y-last.Y)>1 || mouse.Key(1))
                throw new OperationCanceledException("The pointer left the start of the stroke.");
            Guard();
            mouse.Input(2,last);down=true;
            Await(()=>mouse.Key(1),550,"Windows did not confirm the mouse press.");
        } else if(down) {
            // Release even when Esc, a window change or an exception interrupts us.
            // If the pointer drifted by a couple of pixels while dwelling at
            // the endpoint, put the tip back there in the same packet as Up.
            uint flags=4;
            Point actual;
            if(!Stop && !mouse.Key(27) && !mouse.Key(2) && mouse.Foreground()==root &&
               mouse.Read(out actual) && actual!=last && target.Contains(actual) &&
               Math.Abs(actual.X-last.X)<=4 && Math.Abs(actual.Y-last.Y)<=4 &&
               mouse.At(last)==root && mouse.At(actual)==root) flags|=0xE001;
            mouse.Input(flags,last);down=false;
            WaitUp();
        }
    }
    void Pause(int ms) {
        while(ms>0) {
            int chunk=Math.Min(16,ms);mouse.Wait(chunk);ms-=chunk;
            Guard();
        }
    }
    public void Play(List<List<Point>> plan) {
        if(root==IntPtr.Zero) throw new Exception("No drawing window found.");
        try {
            Pause(180);
            if(mouse.Key(16) || mouse.Key(17) || mouse.Key(18))
                throw new OperationCanceledException("Release Shift, Ctrl and Alt.");
            Plotter.Run(plan,Move,Button,Pause,()=>Completed++);
        } finally {if(down)mouse.Input(4,last);}
    }
}
class AreaPicker:Form {
    Bitmap desktop;
    Point start;
    bool selecting,confirming;
    Rectangle box;
    Sketch ink;
    bool resume;
    int skip;
    public Rectangle Target;
    public AreaPicker(Sketch sketch,Rectangle? previous=null,int completed=0) {
        ink=sketch;Text="Redraw   /   Choose drawing area";
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;Bounds=SystemInformation.VirtualScreen;
        TopMost=true;DoubleBuffered=true;KeyPreview=true;Cursor=Cursors.Cross;
        desktop=new Bitmap(Width,Height);
        using(var g=Graphics.FromImage(desktop))g.CopyFromScreen(Left,Top,0,0,Size);
        if(previous.HasValue){
            resume=true;skip=completed;box=previous.Value;box.Offset(-Left,-Top);
        }
    }
    protected override void Dispose(bool disposing) {
        if(disposing && desktop!=null){desktop.Dispose();desktop=null;}
        base.Dispose(disposing);
    }
    protected override void OnShown(EventArgs e) {base.OnShown(e);Activate();}
    protected override void OnDeactivate(EventArgs e) {base.OnDeactivate(e);if(Visible && DialogResult==DialogResult.None)DialogResult=DialogResult.Cancel;}
    protected override void OnKeyDown(KeyEventArgs e) {
        if(e.KeyCode==Keys.Escape) DialogResult=DialogResult.Cancel;
        base.OnKeyDown(e);
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        if(e.Button==MouseButtons.Right){DialogResult=DialogResult.Cancel;return;}
        if(e.Button!=MouseButtons.Left)return;
        if(!selecting && box.Contains(e.Location)){confirming=true;Capture=true;return;}
        if(resume)return;
        selecting=true;box=Rectangle.Empty;start=e.Location;Capture=true;Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if(!selecting){Cursor=box.Contains(e.Location)?Cursors.Hand:Cursors.Cross;return;}
        box=Rectangle.Intersect(ClientRectangle,Ui.Rect(start,e.Location));Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        if(e.Button!=MouseButtons.Left)return;
        Capture=false;
        if(confirming) {
            confirming=false;
            if(box.Contains(e.Location)) {
                Target=RectangleToScreen(box);
                DialogResult=DialogResult.OK;
            }
        } else if(selecting) {
            selecting=false;
            box=Rectangle.Intersect(ClientRectangle,Ui.Rect(start,e.Location));
            if(box.Width<36 || box.Height<24) box=Rectangle.Empty;
            Invalidate();
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        g.DrawImageUnscaled(desktop,0,0);
        using(var b=new SolidBrush(Color.FromArgb(105,8,22,39)))g.FillRectangle(b,ClientRectangle);
        if(box.Width>0 && box.Height>0){
            g.DrawImage(desktop,box,box,GraphicsUnit.Pixel);
            using(var pen=new Pen(Color.Turquoise,3))g.DrawRectangle(pen,box);
            if(!selecting) {
                var lines=ink.Fit(Plotter.Inset(box)).Skip(skip).ToList();
                Sketch.Paint(g,lines,Color.FromArgb(190,255,255,255),4);
                Sketch.Paint(g,lines,Color.FromArgb(210,2,135,120),2);
            }
        }
        string text=box.IsEmpty||selecting?"Drag over the drawing canvas     /     Esc cancels":"Click inside to draw     /     Drag outside to reselect     /     Esc stops";
        if(resume)text="Check placement and click inside to resume at stroke "+(skip+1)+"     /     Esc cancels";
        var mon=Screen.FromPoint(box.IsEmpty?Cursor.Position:PointToScreen(new Point(box.Left,box.Top))).Bounds;
        mon.Offset(-Left,-Top);
        using(var f=new Font("Segoe UI",12,FontStyle.Bold)){
            Size size=TextRenderer.MeasureText(text,f);
            int w=size.Width+44,h=size.Height+24;
            int y=mon.Top+24;
            if(box.Top<y+h && box.Bottom>y) y=mon.Bottom-h-24;
            var r=new Rectangle(mon.Left+(mon.Width-w)/2,y,w,h);
            Ui.Fill(g,r,Ui.Navy,12);
            TextRenderer.DrawText(g,text,f,r,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
    }
}
// A short, non-activating result notice keeps the canvas in the foreground.
class PlaybackNotice:Form {
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr wnd,IntPtr after,int x,int y,int width,int height,uint flags);
    readonly string title,detail;
    readonly bool interrupted;
    readonly Action open;
    readonly System.Windows.Forms.Timer expiry=new System.Windows.Forms.Timer();
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        get {var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}
    }
    public PlaybackNotice(Rectangle area,bool stopped,string message,Action restore) {
        interrupted=stopped;open=restore;
        title=stopped?"Redraw    /    Click to review and resume":"Redraw    /    Click to open";
        detail=message;AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;DoubleBuffered=true;Cursor=Cursors.Hand;
        BackColor=Ui.Navy;
        var bounds=Screen.FromRectangle(area).WorkingArea;
        float dpi;using(var g=CreateGraphics())dpi=g.DpiX/96f;
        ClientSize=new Size(Math.Min(bounds.Width-32,(int)(465*dpi)),(int)(86*dpi));
        var corner=new Rectangle(bounds.Right-Width-14,bounds.Bottom-Height-14,Width,Height);
        if(corner.IntersectsWith(area))corner.Y=bounds.Top+14;
        if(corner.IntersectsWith(area))corner.X=bounds.Left+14;
        Location=corner.Location;
        expiry.Interval=stopped?8000:3500;expiry.Tick+=(s,e)=>Close();
    }
    public void Display() {
        // SWP_NOACTIVATE | SWP_SHOWWINDOW. Do not disrupt the current paint tool.
        SetWindowPos(Handle,new IntPtr(-1),Left,Top,Width,Height,0x0050);
        expiry.Start();
    }
    protected override void OnMouseClick(MouseEventArgs e){Close();if(e.Button==MouseButtons.Left)open();}
    protected override void Dispose(bool disposing){if(disposing)expiry.Dispose();base.Dispose(disposing);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;float k=Height/86f;g.ScaleTransform(k,k);
        Ui.Text(g,title,15,8,Width/k-27,26,15,interrupted?Color.FromArgb(255,201,119):Color.FromArgb(141,237,207),true);
        using(var f=new Font("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel))
            g.DrawString(detail,f,Brushes.White,new RectangleF(15,37,Width/k-27,47));
    }
}
}
