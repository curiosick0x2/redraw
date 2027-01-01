using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
namespace Redraw {
static class Ui {
    public static Color Paper=Color.FromArgb(192,192,192),Navy=Color.FromArgb(0,0,128),
        Gray=Color.FromArgb(74,74,74),Teal=Color.FromArgb(0,128,128);
    public static Rectangle Rect(Point a,Point b){return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));}
    public static void Text(Graphics g,string text,float x,float y,float w,float h,float size,Color color,bool bold=false,int align=0) {
        using(var f=new Font("Tahoma",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(color))using(var sf=new StringFormat()){
            sf.LineAlignment=StringAlignment.Center;sf.Alignment=(StringAlignment)align;
            sf.FormatFlags=StringFormatFlags.NoWrap;sf.Trimming=StringTrimming.EllipsisCharacter;
            g.DrawString(text,f,b,new RectangleF(x,y,w,h),sf);
        }
    }
    public static void Rim(Graphics g,Rectangle r,Brush ul,Brush lr){
        g.FillRectangle(ul,r.Left,r.Top,r.Width,1);
        g.FillRectangle(ul,r.Left,r.Top,1,r.Height);
        g.FillRectangle(lr,r.Left,r.Bottom-1,r.Width,1);
        g.FillRectangle(lr,r.Right-1,r.Top,1,r.Height);
    }
    public static void Bevel(Graphics g,Rectangle r,bool inset=false,Brush inside=null) {
        if(inside!=null)g.FillRectangle(inside,r);
        Rim(g,r,inset?Brushes.Gray:Brushes.White,inset?Brushes.White:Brushes.Black);
        r.Inflate(-1,-1);
        Rim(g,r,inset?Brushes.Black:Brushes.Gainsboro,inset?Brushes.Silver:Brushes.Gray);
    }
    public static void Fill(Graphics g,Rectangle r,Color c,float rad) {
        using(var b=new SolidBrush(c))Bevel(g,r,false,b);
    }
    // Sixteen-pixel tool glyphs, rendered at integer coordinates.
    static readonly string[][] sprites={
        new[]{
        "....kkkkkkkk....","...kwwwwwwwwk...","...kwccwwccwk...","...kwccwwccwk...",
        "...kwwwwwwwwk...","...kwrrrrrrwk...","...kwwwwwwwwk...","...kwwbwwwbwk...",
        "...kwbwbwbwwk...","...kbwwwbwwbk...","...kwwwwwwbwk...","...kwwwwwwwwk...",
        "...kwnnnnnnwk...","...kwwwwwwwwk...","...kkkkkkkkkk...","................"},
        new[]{
        ".....kkkkk......","....kwwwgwk.....","..kkkgkkkgkkk...",".kokgggggggkok..",
        ".kykkkkkkkkkyk..",".kyyyyyyyyyyyk..",".kyykkkkkkkkkkk.",".kyykw ww wwwwek.",
        ".kyykwbbbbbbwek.",".kyykw www wwwwek.",".kyykwbbbbbbwek.",".kyykw www wwwwek.",
        ".kkk kwbbbbbbwek.","....kw www wwwwek.","....keeeeeeeeek.","....kkkkkkkkkkk."},
        new[]{
        "................",".kkkkkk.........","kyyyyyykk.......","kwwwyyyyykkkkkk.",
        "kwyyyyyyyyyyyook","kwyyyyyyyyyyyook","kwyykkkkkkkkkkkk","kwykwwwwwwwwwwyk",
        "kwkwwyyyyyyyyyk.","kwkwyyyyyyyyyok.","kkwwyyyyyyyyok..","kkwyyyyyyyyyok..",
        "kwyyyyyyyyyok...","kkkkkkkkkkkkk...","................","................"},
        new[]{
        "..........n.....","....nnn...nn....","..nncccnnnncn...",".nccnnnnncccnn..",
        ".ncn....nnnnnnn.","ncn.............","ncn..kkkkkkkk...","ncn..kwwwwwwkk..",
        ".nn..kwccccwkek.","..n..kwccccwkkk.",".....kwcccwwewk.",".....kwwwwwwwwk.",
        ".....kwwwwwwwwk.",".....keeeeeeeek.",".....kkkkkkkkkk.","................"},
        new[]{
        "......kkk.......","......kwk.......","..kkkkkwkkkkk...","..kwwwkwkwwwk...",
        "..kwggkwkwwwk...",".kkkkkkwkkkkkkk.",".kwwwwwwwwwwwwk.",".kkkkkkkkkkkkkk.",
        "..kwwwwwwwwwk...","..kwwwwwwwrwr...","..kwwwwwwrrr....","..kwwwwwrrrwr...",
        "..kkkkkrrrkkrr..","......rrr....rr.",".....rrr......rr","................"},
        new[]{
        "................","............kk..","...........krwk.","..........krprrk",
        ".........kgkrrk.","........kywgkk..",".......kyyyok...","......kyyyok....",
        ".....kyyyok.....","....kyyyok......","...kyyyok.......","..kewyok........",
        "..kweok.........",".kkekk.....nnnn.",".kk...nnnnn.....","nnnnnn.........."},
        new[]{
        "................","...kk...........","...ktk..........","...kltk.........",
        "...klltk........","...kllltk.......","...klllltk......","...kllllltk.....",
        "...klllllltk....","...kllllltk.....","...klllltk......","...kllltk.......",
        "...klltk........","...kltk.........","...ktk..........","...kk..........."},
        new[]{
        "................",".kk.kk.kk.kk.kk.",".k............k.","................",
        ".k............k.",".k............k.","......k.........",".k....kk......k.",
        ".k....kwk.....k.","......kwwk......",".k....kwwwk...k.",".kk.kkkwwwwkkkk.",
        "......kwkkkkk...","......kk.kw k....","..........kwk...","...........k...."},
        new[]{
        "................","...kkkkkkkkkk...","...krrrrrrrrk...","...krrrrrrrrk...",
        "...krrrrrrrrk...","...krrrrrrrrk...","...krrrrrrrrk...","...krrrrrrrrk...",
        "...krrrrrrrrk...","...krrrrrrrrk...","...krrrrrrrrk...","...krrrrrrrrk...",
        "...krrrrrrrrk...","...kkkkkkkkkk...","................","................"},
        new[]{
        ".....kkkkk......","...kkwwwwwkk....","..kwbbbbbbbwk...",".kwbbwwwbbbbw k..",
        ".kwbbwwwbbbbw k..","kwbbbbbbbbbbbwk.","kwbbbwwwbbbbbwk.","kwbbbbwwbbbbbwk.",
        "kwbbbbwwbbbbbwk.","kwbbbbwwbbbbbwk.",".kwbbwwwwbbbw k..",".kwbbbbbbbbbw k..",
        "..kwwbbbbbwwk...","...kkwwwwwkk....",".....kkkkk......","................"}
    };
    public static void Pixels(Graphics g,int id,int x,int y,int unit,bool disabled=false){
        string[] art=sprites[id];
        for(int i=0;i<art.Length;i++){
            int j=0;
            foreach(char c in art[i]){
                if(c==' ')continue;
                Brush brush;
                switch(c){
                    case 'k':brush=Brushes.Black;break;case 'w':brush=Brushes.White;break;
                    case 'e':brush=Brushes.Silver;break;case 'g':brush=Brushes.Gray;break;
                    case 'y':brush=Brushes.Yellow;break;case 'o':brush=Brushes.Goldenrod;break;
                    case 'p':brush=Brushes.Pink;break;case 'r':brush=Brushes.Red;break;
                    case 'n':brush=Brushes.Navy;break;case 'b':brush=Brushes.Blue;break;
                    case 'c':brush=Brushes.Cyan;break;case 'l':brush=Brushes.LimeGreen;break;
                    case 't':brush=Brushes.Green;break;default:brush=null;break;
                }
                if(brush!=null)g.FillRectangle(disabled?(c=='k'?Brushes.Gray:Brushes.Gainsboro):brush,x+j*unit,y+i*unit,unit,unit);
                j++;
            }
        }
    }
    public static void Logo(Graphics g,float x,float y,float size) {
        var old=g.Save();g.SmoothingMode=SmoothingMode.None;
        Pixels(g,5,(int)x,(int)y,Math.Max(1,(int)size/16));g.Restore(old);
    }
}
partial class MainWindow {
    static string[] titles={"File","Edit","Image","Trace","Help"};
    void HelpScreen(){
        MessageBox.Show(this,"1. Open or paste a photo. Drag on the photo to crop it.\n\n2. Pick the ink color. Use Blue pen only to ignore gray shadows and black marks. Raise sensitivity for pale lines. Raise cleanup for specks.\n\n3. Overlay shows the detected path in red. Repair gaps joins tiny aligned breaks. Check the preview before drawing.\n\n4. Choose a brush in your drawing app. Click Select area, drag over its canvas and click inside the rectangle.\n\nKeep the mouse still. Esc stops playback. Resume retries the interrupted stroke on the original canvas.","Redraw Help",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    void ShowMenu(int id) {
        var menu=new ContextMenuStrip(){RenderMode=ToolStripRenderMode.System};
        Action<string,int> add=(label,action)=>{
            var item=(ToolStripMenuItem)menu.Items.Add(label,null,delegate{
                BeginInvoke(new Action(delegate{
                    if(action==-1)Close();
                    else if(action==-2)HelpScreen();
                    else if(action==-3)MessageBox.Show(this,"Redraw 1.2\nHandwriting tracer for Windows\n\nPhoto processing runs locally.","About Redraw",MessageBoxButtons.OK,MessageBoxIcon.Information);
                    else Act(action);
                }));
            });
            item.Enabled=action<0 || EnabledAt(action);
            item.Checked=(action==8 && overlay)||(action==9 && repair);
            if(action==2)item.ShortcutKeyDisplayString="Ctrl+O";
            if(action==1)item.ShortcutKeyDisplayString="Ctrl+V";
            if(action==-2)item.ShortcutKeyDisplayString="F1";
        };
        switch(id){
            case 10:add("&Open picture...",2);add("&Sample picture",0);menu.Items.Add(new ToolStripSeparator());add("E&xit",-1);break;
            case 11:add("&Paste picture",1);add("&Reset crop",4);break;
            case 12:add("&Rotate clockwise",3);add("&Ink color...",5);add("Repair &gaps",9);break;
            case 13:add("Show &overlay",8);add(previousArea.HasValue?"&Resume":animate.Enabled?"S&top test":"&Test strokes",6);add("&Select area...",7);break;
            case 14:add("&Quick guide",-2);add("&About Redraw",-3);break;
        }
        menu.Closed+=(s,e)=>BeginInvoke(new Action(()=>menu.Dispose()));
        menu.Show(this,new Point((int)(ox+buttons[id].Left*scale),(int)(oy+buttons[id].Bottom*scale)));
    }
    void Tool(Graphics g,int id,string text,int icon,bool main=false) {
        var r=buttons[id];bool enabled=EnabledAt(id),push=pressed==id && r.Contains(pointer);
        if(main && enabled){Ui.Rim(g,r,Brushes.Black,Brushes.Black);r.Inflate(-1,-1);}
        Ui.Bevel(g,r,push,Brushes.Silver);
        if(push)r.Offset(1,1);
        Ui.Pixels(g,icon,r.X+7,r.Y+(r.Height-32)/2,2,!enabled);
        if(!enabled)Ui.Text(g,text,r.X+40,r.Y+1,r.Width-42,r.Height,15,Color.White,main,1);
        Ui.Text(g,text,r.X+39,r.Y,r.Width-42,r.Height,15,enabled?Color.Black:Color.Gray,main,1);
    }
    void Toggle(Graphics g,int id,string caption,bool check){
        var r=buttons[id];
        bool enabled=EnabledAt(id),push=pressed==id && r.Contains(pointer);
        int x=r.Left,y=r.Top+6;
        Ui.Bevel(g,new Rectangle(x,y,18,18),true,(enabled && !push)?Brushes.White:Brushes.Silver);
        if(check){
            for(int j=0;j<4;j++)g.FillRectangle(Brushes.Black,x+4+j,y+7+j,1,3);
            for(int j=0;j<7;j++)g.FillRectangle(Brushes.Black,x+7+j,y+10-j,1,3);
        }
        Ui.Text(g,caption,x+24,r.Y,r.Width-23,30,15,enabled?Color.Black:Color.Gray);
    }
    void Slider(Graphics g,int i,string label,string val){
        int x=42+306*i,y=510,at=x+(int)Math.Round(values[i]*2.58);
        Ui.Text(g,label,x-3,463,162,30,15,Color.Black);
        Ui.Bevel(g,new Rectangle(x+170,465,94,25),true,Brushes.White);
        Ui.Text(g,val,x+173,465,85,24,15,Color.Black,false,2);
        Ui.Bevel(g,new Rectangle(x-1,y-2,261,5),true,Brushes.Gray);
        for(int j=0;j<=20;j++)g.FillRectangle(Brushes.Black,x+(int)Math.Round(j*12.9),y+14,1,j%5==0?7:4);
        Ui.Bevel(g,new Rectangle(at-6,y-10,13,22),false,dragging==i?Brushes.Gainsboro:Brushes.Silver);
        g.FillRectangle(Brushes.Gray,at-1,y-6,1,13);g.FillRectangle(Brushes.White,at,y-6,1,13);
    }
    void Header(Graphics g,Rectangle area,bool photo) {
        int x=area.X-10;
        Ui.Bevel(g,new Rectangle(x,90,462,351),false,Brushes.Silver);
        var r=new Rectangle(x+4,94,454,30);
        using(var grad=new LinearGradientBrush(r,Ui.Navy,Color.FromArgb(16,105,169),0f))
            g.FillRectangle(grad,r);
        Ui.Pixels(g,photo?0:5,x+11,101,1);
        string title=photo?"Source photo":overlay && !animate.Enabled?"Trace overlay":"Stroke preview";
        Ui.Text(g,title,x+33,94,188,30,15,Color.White,true);
        string detail=photo?name:busy?"Working...":Ready?sketch.Count+(sketch.Count==1?" stroke":" strokes"):"";
        Ui.Text(g,detail,x+220,94,229,30,14,Color.White,false,2);
        Ui.Bevel(g,Rectangle.Inflate(area,2,2),true,photo && source!=null?Brushes.Gray:Brushes.White);
    }
    void Brand(Graphics g) {
        for(int i=0;i<4;i++){
            int x=702+i*4;
            g.FillRectangle(Brushes.White,x+1,48+i*6,54,3);
            g.FillRectangle(i<2?Brushes.Navy:Brushes.Teal,x,47+i*6,54,3);
        }
        Ui.Pixels(g,5,739,34,3);
        using(var f=new Font("Arial",28,FontStyle.Bold|FontStyle.Italic,GraphicsUnit.Pixel)){
            g.DrawString("Redraw",f,Brushes.White,800,41);
            g.DrawString("Redraw",f,Brushes.Navy,799,40);
        }
    }

    void StatusCell(Graphics g,int x,int width,string text){
        var rect=new Rectangle(x,632,width,27);
        Ui.Rim(g,rect,Brushes.Gray,Brushes.White);
        Ui.Text(g,text,x+6,632,width-13,27,14,Color.Black);
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;g.TranslateTransform(ox,oy);g.ScaleTransform(scale,scale);
        g.SmoothingMode=SmoothingMode.None;
        g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
        for(int i=0;i<titles.Length;i++){
            var r=buttons[10+i];bool over=r.Contains(pointer);
            if(over)g.FillRectangle(Brushes.Navy,r);
            Ui.Text(g,titles[i],r.X,r.Y,r.Width,r.Height,15,over?Color.White:Color.Black,false,1);
        }
        Ui.Rim(g,new Rectangle(1,28,W-2,2),Brushes.Gray,Brushes.White);
        Ui.Rim(g,new Rectangle(1,82,W-2,2),Brushes.Gray,Brushes.White);
        Ui.Rim(g,new Rectangle(359,38,2,36),Brushes.Gray,Brushes.White);
        Tool(g,2,"Open...",2);Tool(g,1,"Paste",1);Tool(g,0,"Sample",0);
        Tool(g,3,"Rotate",3);Tool(g,4,"Reset crop",4);
        Brand(g);
        Header(g,left,true);Header(g,right,false);
        DrawSource(g);g.SmoothingMode=SmoothingMode.AntiAlias;Preview(g);
        g.SmoothingMode=SmoothingMode.None;
        Ui.Text(g,"Ink",26,400,43,30,15,Color.Black);
        var c=buttons[5];Ui.Bevel(g,c,true,source==null?Brushes.Silver:Brushes.White);
        Ui.Text(g,modes[mode],c.X+5,c.Y,c.Width-38,c.Height,15,source==null?Color.Gray:Color.Black);
        int ar=c.Right-28;Ui.Bevel(g,new Rectangle(ar,402,26,26),pressed==5,Brushes.Silver);
        for(int a=0;a<5;a++)g.FillRectangle(source==null?Brushes.Gray:Brushes.Black,ar+8+a,413+a,10-2*a,1);
        Ui.Text(g,"Drag on photo to crop",256,400,207,30,14,Color.Black,false,1);
        Toggle(g,8,"Show overlay",overlay);Toggle(g,9,"Repair small gaps",repair);
        Ui.Rim(g,new Rectangle(14,458,932,87),Brushes.White,Brushes.White);
        Ui.Rim(g,new Rectangle(13,457,932,87),Brushes.Gray,Brushes.Gray);
        g.FillRectangle(Brushes.Silver,27,446,120,20);
        Ui.Text(g,"Trace settings",27,445,120,22,15,Color.Black,false,1);
        Slider(g,0,"Sensitivity",values[0].ToString());Slider(g,1,"Cleanup",values[1].ToString());Slider(g,2,"Draw speed",Speed+" px/s");
        Ui.Rim(g,new Rectangle(325,473,2,56),Brushes.Gray,Brushes.White);
        Ui.Rim(g,new Rectangle(631,473,2,56),Brushes.Gray,Brushes.White);
        Ui.Pixels(g,9,17,574,2);
        Ui.Text(g,status,57,562,539,29,15,Color.Black);
        Ui.Text(g,previousArea.HasValue?"Resume retries stroke "+(completed+1)+". Select area starts over.":overlay && Ready?"Red lines show the path on the photo.":"Keep the mouse still while drawing.",57,589,539,27,14,Color.Black);
        Tool(g,6,previousArea.HasValue?"Resume":animate.Enabled?"Stop test":"Test strokes",animate.Enabled?8:6,previousArea.HasValue);
        Tool(g,7,"Select area...",7,!previousArea.HasValue);
        Ui.Rim(g,new Rectangle(1,626,W-2,2),Brushes.Gray,Brushes.White);
        StatusCell(g,3,441,busy?"Processing image...":source==null?"Ready":name);
        StatusCell(g,447,195,source==null?"No image":crop.Width+" x "+crop.Height+" px");
        StatusCell(g,645,138,Ready?sketch.Count+(sketch.Count==1?" stroke":" strokes"):"");
        StatusCell(g,786,171,"Esc to stop");
        for(int i=0;i<3;i++){
            g.DrawLine(Pens.White,937+5*i,656,953,640+5*i);
            g.DrawLine(Pens.Gray,938+5*i,656,953,641+5*i);
            g.DrawLine(Pens.Gray,939+5*i,656,953,642+5*i);
        }
    }
}
}
