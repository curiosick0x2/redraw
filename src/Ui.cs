using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Reflection;

[assembly: AssemblyTitle("Redraw")]
[assembly: AssemblyProduct("Redraw")]
[assembly: AssemblyDescription("Trace pen strokes from a photo into a drawing canvas")]
[assembly: AssemblyVersion("1.2.0.0")]
namespace Redraw {
partial class MainWindow:Form {
    const int W=960,H=662;
    float scale=1,ox,oy;
    Bitmap source;
    Rectangle crop,sourceBox;
    Sketch sketch;
    int[] values={55,34,44};
    int Speed {get{return 100+values[2]*10;}}
    bool busy,running,repair,overlay;
    int mode;
    readonly string[] modes={"Dark ink","Blue pen only","Light ink"};
    readonly ContextMenuStrip inkMenu=new ContextMenuStrip();
    int traceWidth,traceHeight;
    bool processing,rerun;
    int revision;
    string name="",status="Open a photo or try the sample to begin.";
    Point pointer=new Point(-1,-1),begin;
    bool cropping;
    int dragging=-1,pressed=-1;
    Rectangle[] buttons={
        new Rectangle(239,36,109,40),new Rectangle(127,36,107,40),new Rectangle(15,36,107,40),
        new Rectangle(371,36,108,40),new Rectangle(484,36,131,40),
        new Rectangle(74,400,176,30),new Rectangle(604,568,144,46),new Rectangle(761,568,183,46),
        new Rectangle(504,400,198,30),new Rectangle(717,400,197,30),
        new Rectangle(4,2,50,24),new Rectangle(54,2,50,24),new Rectangle(104,2,70,24),
        new Rectangle(174,2,63,24),new Rectangle(237,2,58,24)};
    Rectangle left=new Rectangle(23,134,442,254),right=new Rectangle(495,134,442,254);
    System.Windows.Forms.Timer debounce=new System.Windows.Forms.Timer(){Interval=150},
        animate=new System.Windows.Forms.Timer(){Interval=16};
    List<List<Point>> simulation;
    Stopwatch watch=new Stopwatch();
    MouseDriver driver;
    bool registered;
    PlaybackNotice notice;
    Rectangle? previousArea;
    IntPtr previousWindow;
    int completed;
    bool returnQuietly;
    FormWindowState previousState;
    protected override bool ShowWithoutActivation {get{return returnQuietly;}}
    void ClearResume(){
        previousArea=null;previousWindow=IntPtr.Zero;completed=0;
    }
    void DismissNotice(){
        if(notice!=null && !notice.IsDisposed)notice.Close();
        notice=null;
    }
    protected override void OnActivated(EventArgs e){
        base.OnActivated(e);
        if(WindowState!=FormWindowState.Minimized)DismissNotice();
    }
    public MainWindow(){
        AutoScaleMode=AutoScaleMode.None;Text="Redraw 1.2";DoubleBuffered=true;KeyPreview=true;
        inkMenu.RenderMode=ToolStripRenderMode.System;
        for(int i=0;i<modes.Length;i++){
            int selected=i;
            inkMenu.Items.Add(modes[i],null,delegate{
                if(!running && mode!=selected){mode=selected;RefreshInk(true);}
            });
        }
        BackColor=Ui.Paper;StartPosition=FormStartPosition.CenterScreen;
        try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        float dpi;
        using(var g=CreateGraphics()) dpi=g.DpiX/96f;
        float size=Math.Min(dpi,Math.Min((area.Width-40f)/W,(area.Height-68f)/H));
        MinimumSize=new Size(Math.Min(740,area.Width-20),Math.Min(545,area.Height-20));
        ClientSize=new Size((int)(W*size),(int)(H*size));
        AllowDrop=true;
        DragEnter+=(s,e)=>{if(!running && e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
        DragDrop+=(s,e)=>{if(!running)LoadFile(((string[])e.Data.GetData(DataFormats.FileDrop))[0]);};
        debounce.Tick+=(s,e)=>{debounce.Stop();ProcessImage();};
        animate.Tick+=(s,e)=>Invalidate();
        KeyDown+=(s,e)=>{
            if(running){if(e.KeyCode==Keys.Escape && driver!=null)driver.Stop=true;return;}
            if(e.KeyCode==Keys.F1)HelpScreen();
            if(e.Control && e.KeyCode==Keys.O)Act(2);
            if(e.Control && e.KeyCode==Keys.V)Act(1);
            if(e.KeyCode==Keys.Escape){StopTest();cropping=false;dragging=-1;Capture=false;Invalidate();}
        };
        Resize+=(s,e)=>{LayoutCanvas();Invalidate();};LayoutCanvas();
    }
    void LayoutCanvas() {
        scale=Math.Max(.1f,Math.Min(ClientSize.Width/(float)W,ClientSize.Height/(float)H));
        ox=(ClientSize.Width-W*scale)*.5f;oy=(ClientSize.Height-H*scale)*.5f;
    }
    protected override void OnFormClosing(FormClosingEventArgs e) {
        if(running && driver!=null) {driver.Stop=true;e.Cancel=true;}
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing) {
        if(disposing){DismissNotice();inkMenu.Dispose();if(source!=null)source.Dispose();debounce.Dispose();animate.Dispose();}
        base.Dispose(disposing);
    }
    void LoadFile(string path){
        try{SetSource(Ink.Load(path),Path.GetFileName(path));}
        catch(Exception){MessageBox.Show(this,"Choose a readable JPG, PNG, BMP, GIF or TIFF image. For a phone photo, try exporting it as JPG.","Could not open image");}
    }
    internal void SetSource(Bitmap image,string label) {
        if(source!=null)source.Dispose();
        source=image;name=label;crop=source.Client();mode=0;overlay=false;repair=false;RefreshInk(true);
    }
    void RefreshInk(bool now=false) {
        StopTest();ClearResume();revision++;sketch=null;busy=source!=null;rerun=false;
        if(busy){status="Finding pen strokes...";debounce.Stop();if(now)ProcessImage();else debounce.Start();}
        Invalidate();
    }
    void ProcessImage() {
        if(processing){rerun=true;return;}
        int ticket=revision,sens=values[0],noise=values[1],style=mode;
        bool gaps=repair;
        Bitmap copy=Ink.Copy(source,crop,1550);
        traceWidth=copy.Width;traceHeight=copy.Height;processing=true;
        ThreadPool.QueueUserWorkItem(delegate {
            Sketch result;
            try{using(copy)result=Ink.Extract(copy,sens,noise,style==2,style==1,gaps);}
            catch(Exception){result=new Sketch(){Error="Could not trace this image. Try cropping it."};}
            try{BeginInvoke(new Action(delegate {
                processing=false;
                if(ticket!=revision){if(rerun){rerun=false;ProcessImage();}return;}
                sketch=result;busy=false;
                status=result.Error??"Select a canvas area, then click inside it to draw.";
                Invalidate();
            }));}catch(InvalidOperationException){}
        });
    }
    bool Ready {get{return !busy && sketch!=null && sketch.Count>0;}}
    bool EnabledAt(int id) {
        return !running && (id>=10 || id<=2 || ((id<=5 || id>=8) && source!=null) || (id>=6 && Ready));
    }
    void Act(int id){
        if(!EnabledAt(id))return;
        if(id>=10){ShowMenu(id);return;}
        if(id!=6)StopTest();
        switch(id){
            case 0:SetSource(Ink.Sample(),"Pen exercise");break;
            case 1:
                try{
                    using(Image im=Clipboard.GetImage()){
                        if(im==null){status="Copy a photo to the clipboard first.";break;}
                        SetSource(Ink.Copy(im,new Rectangle(0,0,im.Width,im.Height),2600),"Clipboard image");
                    }
                } catch(Exception){status="Could not paste. Try opening the file.";}
                break;
            case 2:
                using(var fd=new OpenFileDialog(){Title="Open a handwriting photo",Filter="Pictures|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff;*.gif;*.jfif|All files|*.*"})
                    if(fd.ShowDialog(this)==DialogResult.OK)LoadFile(fd.FileName);
                break;
            case 3:
                int h=source.Height;
                source.RotateFlip(RotateFlipType.Rotate90FlipNone);
                crop=new Rectangle(h-crop.Bottom,crop.Left,crop.Height,crop.Width);
                RefreshInk(true);break;
            case 4:crop=source.Client();RefreshInk(true);break;
            case 5:
                for(int i=0;i<modes.Length;i++)((ToolStripMenuItem)inkMenu.Items[i]).Checked=mode==i;
                inkMenu.Show(this,new Point((int)(ox+buttons[5].Left*scale),(int)(oy+buttons[5].Bottom*scale)));
                break;
            case 6:
                if(previousArea.HasValue){SelectArea(true);break;}
                if(animate.Enabled)StopTest();
                else{
                    simulation=Plotter.Plan(sketch,right,Speed);
                    status="Testing strokes in the preview. Your mouse stays free.";
                    watch.Restart();animate.Start();
                } break;
            case 7:SelectArea(false);break;
            case 8:overlay=!overlay;break;
            case 9:repair=!repair;RefreshInk(true);break;
        }
        Invalidate();
    }
    void StopTest(){
        if(animate.Enabled){animate.Stop();watch.Stop();simulation=null;status="Select a canvas area, then click inside it to draw.";}
    }
    protected override void WndProc(ref Message m) {
        if(m.Msg==0x0312 && m.WParam.ToInt32()==717 && driver!=null)driver.Stop=true;
        base.WndProc(ref m);
    }
    void FinishDrawing(string message,Rectangle? drawnArea=null) {
        if(registered){Native.UnregisterHotKey(Handle,717);registered=false;}
        running=false;driver=null;status=message;
        if(drawnArea.HasValue && WindowState==FormWindowState.Minimized) {
            notice=new PlaybackNotice(drawnArea.Value,previousArea.HasValue,message,delegate{
                if(!IsDisposed && !running){WindowState=previousState;Show();Activate();}
            });
            notice.Display();
        } else if(!drawnArea.HasValue) {WindowState=previousState;Show();Activate();}
        Invalidate();
    }
    void SelectArea(bool resume) {
        DismissNotice();previousState=WindowState;
        running=true;Hide();
        var delay=new System.Windows.Forms.Timer(){Interval=320};
        delay.Tick+=delegate{
            delay.Stop();delay.Dispose();
            try {
                Rectangle target;
                int offset=resume?completed:0;
                if(resume && !SystemInformation.VirtualScreen.Contains(previousArea.Value)){
                    FinishDrawing("Display changed. Select a new area.");return;
                }
                using(var picker=new AreaPicker(sketch,resume?previousArea:null,offset)) {
                    if(picker.ShowDialog()!=DialogResult.OK){FinishDrawing("Selection canceled.");return;}
                    target=picker.Target;
                }
                var mid=new Point(target.Left+target.Width/2,target.Top+target.Height/2);
                var root=Native.Root(mid);
                if(root==IntPtr.Zero) {FinishDrawing("Choose an area inside a drawing app.");return;}
                if(resume && (root!=previousWindow || target!=previousArea.Value)) {
                    FinishDrawing("Restore the original canvas and try Resume again.");return;
                }
                var plan=Plotter.Plan(sketch,target,Speed).Skip(offset).ToList();
                if(plan.Sum(p=>p.Count*8L+134)>180000){
                    FinishDrawing("Over 3 minutes. Crop, increase cleanup or speed up.");return;
                }
                previousArea=target;previousWindow=root;completed=offset;
                driver=new MouseDriver(SystemInformation.VirtualScreen,target,root);
                registered=Native.RegisterHotKey(Handle,717,0,27);
                // Put the taskbar entry back before giving the drawing surface focus.
                // Restoring it after the last stroke can take focus back from Paint.
                returnQuietly=true;
                try {WindowState=FormWindowState.Minimized;Show();}
                finally {returnQuietly=false;}
                Native.SetForegroundWindow(root);
                ThreadPool.QueueUserWorkItem(delegate{
                    string reason="";
                    try{driver.Play(plan);}catch(Exception ex){reason=ex.Message;}
                    int count=offset+driver.Completed;
                    BeginInvoke(new Action(delegate{
                        completed=count;
                        string message=completed+" of "+sketch.Count+" strokes complete.";
                        if(completed==sketch.Count)ClearResume();
                        else message+=" "+reason;
                        FinishDrawing(message,target);
                    }));
                });
            } catch(Exception ex){FinishDrawing("Could not draw. "+ex.Message);}
        };
        delay.Start();
    }
    Point Local(Point p){return new Point((int)((p.X-ox)/scale),(int)((p.Y-oy)/scale));}
    int Hit(Point p) {
        for(int i=0;i<buttons.Length;i++)if(EnabledAt(i) && buttons[i].Contains(p))return i;
        if(source==null && left.Contains(p))return 2;
        return -1;
    }
    void SetSlider() {
        int v=Math.Max(0,Math.Min(100,(int)Math.Round((pointer.X-42-dragging*306)*100.0/258)));
        if(values[dragging]!=v){values[dragging]=v;if(dragging<2) RefreshInk();else StopTest();}
        Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        if(e.Button!=MouseButtons.Left || running)return;
        pointer=Local(e.Location);Capture=true;pressed=Hit(pointer);
        if(pressed<0 && source!=null && sourceBox.Contains(pointer)) {begin=pointer;cropping=true;}
        for(int i=0;i<3;i++)if(new Rectangle(31+i*306,493,280,42).Contains(pointer)){dragging=i;SetSlider();}
        Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        pointer=Local(e.Location);
        if(dragging>=0)SetSlider();
        bool slider=false;for(int i=0;i<3;i++)slider|=new Rectangle(31+i*306,493,280,42).Contains(pointer);
        Cursor=Hit(pointer)>=0 || slider?Cursors.Hand:(source!=null && sourceBox.Contains(pointer)?Cursors.Cross:Cursors.Default);
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e){if(!Capture){pointer=new Point(-1,-1);Invalidate();}}
    protected override void OnMouseUp(MouseEventArgs e) {
        if(e.Button!=MouseButtons.Left)return;
        pointer=Local(e.Location);Capture=false;
        int action=pressed;pressed=-1;dragging=-1;
        if(cropping){
            cropping=false;
            var r=Rectangle.Intersect(sourceBox,Ui.Rect(begin,pointer));
            if(r.Width>=10 && r.Height>=8){
                double kx=crop.Width/(double)sourceBox.Width,ky=crop.Height/(double)sourceBox.Height;
                var next=new Rectangle(crop.Left+(int)((r.Left-sourceBox.Left)*kx),crop.Top+(int)((r.Top-sourceBox.Top)*ky),Math.Max(1,(int)(r.Width*kx)),Math.Max(1,(int)(r.Height*ky)));
                crop=Rectangle.Intersect(crop,next); RefreshInk(true);
            }
        } else if(action>=0 && action==Hit(pointer)) Act(action);
        Invalidate();
    }
    void DrawSource(Graphics g) {
        if(source==null){
            Ui.Pixels(g,2,212,181,4);
            Ui.Text(g,"Drop a picture here or click to open",left.X,257,left.Width,28,16,Color.Black,true,1);
            Ui.Text(g,"JPG, PNG, BMP, GIF, TIFF",left.X,287,left.Width,24,14,Ui.Gray,false,1);
        }else{
            double k=Math.Min(left.Width/(double)crop.Width,left.Height/(double)crop.Height);
            int w=Math.Max(1,(int)(crop.Width*k)),h=Math.Max(1,(int)(crop.Height*k));
            sourceBox=new Rectangle(left.X+(left.Width-w)/2,left.Y+(left.Height-h)/2,w,h);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(source,sourceBox,crop,GraphicsUnit.Pixel);
            if(cropping){
                var selected=Rectangle.Intersect(sourceBox,Ui.Rect(begin,pointer));
                using(var shade=new SolidBrush(Color.FromArgb(94,Ui.Navy)))using(var region=new Region(sourceBox)){
                    region.Exclude(selected);g.FillRegion(shade,region);
                }
                using(var pen=new Pen(Ui.Teal,2))g.DrawRectangle(pen,selected);
            }
        }
    }
    void Preview(Graphics g) {
        using(var dots=new SolidBrush(Color.FromArgb(213,221,234)))
            for(int x=right.X+12;x<right.Right-8;x+=18)for(int y=right.Y+11;y<right.Bottom-6;y+=18)g.FillRectangle(dots,x,y,1,1);
        if(Ready) {
            if(overlay && !animate.Enabled){
                var area=sourceBox;area.Offset(right.Left-left.Left,0);
                g.DrawImage(source,area,crop,GraphicsUnit.Pixel);
                var state=g.Save();
                g.SetClip(area);
                float kx=area.Width/(float)traceWidth,ky=area.Height/(float)traceHeight;
                var lines=sketch.Paths.Select(path=>path.Select(p=>new PointF(
                    area.Left+(p.X-1.5f)*kx,area.Top+(p.Y-1.5f)*ky)).ToList()).ToList();
                Sketch.Paint(g,lines,Color.FromArgb(235,236,42,69),1.7f);
                g.Restore(state);
            }
            else if(!animate.Enabled) Sketch.Paint(g,sketch.Fit(Plotter.Inset(right)),Ui.Navy,2.3f);
            else {
                long elapsed=watch.ElapsedMilliseconds;
                var part=new List<List<PointF>>();bool complete=true;Point tip=Point.Empty;
                foreach(var seg in simulation) {
                    if(elapsed<0){complete=false;break;}
                    int n=(int)Math.Min(seg.Count,1+elapsed/8);
                    part.Add(seg.Take(n).Select(p=>(PointF)p).ToList());
                    tip=seg[n-1];elapsed-=seg.Count*8+134;
                    if(n<seg.Count){complete=false;break;}
                }
                Sketch.Paint(g,part,Ui.Navy,2.3f);
                if(!tip.IsEmpty)using(var b=new SolidBrush(Ui.Teal))g.FillEllipse(b,tip.X-4,tip.Y-4,8,8);
                if(complete && elapsed>300)StopTest();
            }
        }else Ui.Text(g,busy?"Finding strokes...":source==null?"Your traced handwriting will appear here":"No preview available",right.X,238,right.Width,42,16,Ui.Gray,false,1);
    }
}
class Program {
    [STAThread] public static void Main() {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainWindow());
    }
}
}
