using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using System.Linq;
using System.Diagnostics;
using System.Text.RegularExpressions;

class Launcher:Form {
    static string Package="com.illya.unity-together";
    static string Source=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Plugin");
    static string Target(string path){return Path.Combine(path,"Packages",Package);}
    static string Version(string path){
        var file=Path.Combine(path,"ProjectSettings","ProjectVersion.txt");
        if(!Directory.Exists(Path.Combine(path,"Assets"))||!File.Exists(file)||!File.Exists(Path.Combine(path,"Packages","manifest.json")))return "";
        return Regex.Match(File.ReadAllText(file),@"m_EditorVersion:\s*([a-zA-Z0-9.]+)").Groups[1].Value;
    }
    static string Editor(string project){
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Unity","Hub","Editor",Version(project),"Editor","Unity.exe");
    }
    static void Install(string root){
        if(!Version(root).StartsWith("6000.3."))throw new Exception("Select a Unity 6.3 project.");
        if(File.Exists(Path.Combine(root,"Temp","UnityLockfile")))throw new Exception("Close the Unity project before installing.");
        if(!File.Exists(Path.Combine(Source,"package.json")))throw new Exception("Extract the entire archive, including the Plugin folder.");
        string dest=Target(root);
        if(Directory.Exists(dest)||File.ReadAllText(Path.Combine(root,"Packages","manifest.json")).Contains("\""+Package+"\""))
            throw new Exception("The package is already installed.");
        var stage=Path.Combine(root,".together-"+Guid.NewGuid().ToString("N"));
        foreach(string file in Directory.GetFiles(Source,"*",SearchOption.AllDirectories)){
            string to=Path.Combine(stage,file.Substring(Source.Length+1));
            Directory.CreateDirectory(Path.GetDirectoryName(to));File.Copy(file,to);
        }
        Directory.Move(stage,dest);
    }
    sealed class Project {
        public string path, version, title;
        public bool installed, locked;
        public int art;
    }
    readonly System.Collections.Generic.List<Project> projects=new System.Collections.Generic.List<Project>();
    readonly ToolTip tips=new ToolTip();
    readonly Tile[] rows=new Tile[3];
    Tile browse,refresh,help,go,drop,about;
    int selected=-1,offset;
    bool demo;
    string history=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UnityTogether","projects.txt");
    const int W=960,H=540;
    static Color C(int hex){return Color.FromArgb(255,(hex>>16)&255,(hex>>8)&255,hex&255);}
    static readonly Color paper=C(0x141519),canvas=C(0x202228),ink=C(0xf0f2f7),muted=C(0x9ca3b1),
        line=C(0x333640),rail=C(0x191b20),railLine=C(0x333640),railText=C(0xf0f2f7),railMuted=C(0xa8adbb),
        accent=C(0x5269dd),accentDeep=C(0x9baaff),tint=C(0x292e44),success=C(0x79d6aa);
    const string Release="0.3.0";
    static Font Face(int size,bool bold,bool mono){return new Font(mono?"Consolas":bold?"Segoe UI Semibold":"Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel);}
    static void TextAt(Graphics g,string s,int x,int y,int w,int h,int size,Color col,bool bold=false,bool center=false,bool path=false,bool mono=false){
        using(var f=Face(size,bold,mono))
        using(var format=new StringFormat(StringFormat.GenericTypographic))
        using(var brush=new SolidBrush(col)){
            format.FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.LineLimit;
            format.Alignment=center?StringAlignment.Center:StringAlignment.Near;
            format.LineAlignment=StringAlignment.Center;
            format.Trimming=path?StringTrimming.EllipsisPath:StringTrimming.EllipsisCharacter;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.DrawString(s??"",f,brush,new RectangleF(x,y,w,h),format);
        }
    }
    static Color Mix(Color a,Color b,float t){
        return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
    }
    static void Box(Graphics g,int x,int y,int w,int h,Color fill,Color stroke){
        using(var b=new SolidBrush(fill))g.FillRectangle(b,x,y,w,h);
        if(stroke.A!=0)using(var p=new Pen(stroke))g.DrawRectangle(p,x,y,w-1,h-1);
    }
    static void Card(Graphics g,int x,int y,int w,int h,Color fill,Color stroke,int radius=9){
        if(w<2||h<2)return;
        float d=Math.Min(radius*2,Math.Min(w-1,h-1));
        using(var path=new GraphicsPath()){
            path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-1-d,y,d,d,270,90);
            path.AddArc(x+w-1-d,y+h-1-d,d,d,0,90);path.AddArc(x,y+h-1-d,d,d,90,90);path.CloseFigure();
            using(var b=new SolidBrush(fill))g.FillPath(b,path);
            if(stroke.A!=0)using(var p=new Pen(stroke))g.DrawPath(p,path);
        }
    }
    static void Dot(Graphics g,int x,int y,Color col,int size=8){
        using(var b=new SolidBrush(col))g.FillEllipse(b,x,y,size,size);
    }
    static void ProjectGlyph(Graphics g,int x,int y,int size,int art){
        Color[] colors={C(0x667eea),C(0x49ae92),C(0xcf995d)};
        var c=colors[Math.Abs(art%colors.Length)];
        Card(g,x,y,size,size,Mix(canvas,c,.25f),Color.Transparent,8);
        int mx=x+size/2,my=y+size/2;
        using(var p=new Pen(c,1.8f)){
            Point top=new Point(mx,my-10),left=new Point(mx-10,my-4),right=new Point(mx+10,my-4),bottom=new Point(mx,my+10),centre=new Point(mx,my+2);
            g.DrawPolygon(p,new[]{top,right,bottom,left});g.DrawLines(p,new[]{left,centre,right});g.DrawLine(p,centre,bottom);
        }
    }
    static void Rule(Graphics g,int x1,int y1,int x2,int y2,Color c){
        using(var p=new Pen(c))g.DrawLine(p,x1,y1,x2,y2);
    }
    static void Folder(Graphics g,int x,int y,Color c){
        using(var p=new Pen(c,1.4f)){
            p.LineJoin=LineJoin.Round;
            g.DrawPolygon(p,new[]{new Point(x,y+15),new Point(x,y+1),new Point(x+7,y+1),new Point(x+10,y+5),new Point(x+20,y+5),new Point(x+20,y+15)});
        }
    }
    static void Mark(Graphics g,int x,int y,Color c){
        using(var p=new Pen(c,1.5f)){
            g.DrawRectangle(p,x,y,14,14);g.DrawRectangle(p,x+7,y+7,14,14);
        }
    }
    static void Arrow(Graphics g,int x,int y,Color c){
        using(var p=new Pen(c,1.4f)){
            g.DrawLine(p,x,y+7,x+14,y+7);g.DrawLines(p,new[]{new Point(x+8,y+2),new Point(x+14,y+7),new Point(x+8,y+12)});
        }
    }
    static string ProjectStatus(Project p){
        return p.installed?"Installed":p.locked?"Open in Unity":p.version.StartsWith("6000.3.")?"Not installed":"Not supported";
    }
    sealed class Tile:Button {
        public bool hover,down,primary;
        public float hoverAmount;
        readonly Timer motion=new Timer{Interval=15};
        public Action<Graphics,Tile> draw;
        public Tile(){
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=paper;Cursor=Cursors.Hand;
            SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
            motion.Tick+=delegate{
                hoverAmount=hover?Math.Min(1,hoverAmount+.18f):Math.Max(0,hoverAmount-.18f);
                Invalidate();if(hoverAmount==(hover?1f:0f))motion.Stop();
            };
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;motion.Start();Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=down=false;motion.Start();Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
        protected override void Dispose(bool disposing){if(disposing)motion.Dispose();base.Dispose(disposing);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(BackColor);
            draw(g,this);
            if(ShowFocusCues&&Focused)ControlPaint.DrawFocusRectangle(g,new Rectangle(4,4,Width-8,Height-8),accent,paper);
        }
    }
    Tile Make(string title,int x,int y,int w,int h,Action click,Action<Graphics,Tile> paint){
        var t=new Tile{Bounds=new Rectangle(x,y,w,h),AccessibleName=title,Text=title,draw=paint};
        t.Click+=delegate{Try(click);};Controls.Add(t);return t;
    }
    void Try(Action a){try{a();}catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Information);}}
    static void PaintButton(Graphics g,Tile t){
        var fill=t.primary?Mix(accent,C(0x647cf0),t.hoverAmount):Mix(canvas,tint,t.hoverAmount);
        var fg=t.primary?Color.White:ink;
        if(t.down)fill=t.primary?C(0x4053b8):line;
        Card(g,0,0,t.Width,t.Height,fill,t.primary?Color.Transparent:line,7);
        if(!t.primary)Folder(g,13,(t.Height-16)/2,fg);
        TextAt(g,t.Text,t.primary?15:40,0,t.Width-45,t.Height,14,fg,true);
        if(t.primary)Arrow(g,t.Width-26,(t.Height-14)/2,fg);
    }
    void PaintRow(Graphics g,Tile t,int index){
        int i=index+offset;if(i>=projects.Count)return;
        Project p=projects[i];bool active=i==selected;
        Card(g,0,0,t.Width,t.Height,active?tint:Mix(canvas,C(0x292c35),t.hoverAmount),active?accent:line,9);
        ProjectGlyph(g,12,12,42,p.art);
        TextAt(g,p.title,68,7,214,25,17,ink,true);
        TextAt(g,p.path,68,31,214,23,12,muted,false,false,true);
        TextAt(g,p.version,291,4,112,23,12,ink,mono:true);
        Dot(g,294,38,p.installed?success:p.locked?C(0xf0bc75):muted,7);
        TextAt(g,ProjectStatus(p),308,28,112,26,11,p.installed?success:muted,true);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        g.Clear(paper);
        Box(g,0,0,174,H,rail,Color.Transparent);
        Rule(g,173,0,173,H,railLine);
        Mark(g,19,26,accentDeep);
        TextAt(g,"Unity Together",50,14,121,42,16,railText,true);
        TextAt(g,"WORKSPACE",18,81,140,22,11,railMuted,true,mono:true);
        Card(g,12,109,150,38,tint,Color.Transparent,7);
        Folder(g,22,119,accentDeep);
        TextAt(g,"Projects",54,109,90,38,14,ink,true);
        TextAt(g,"GUIDE & CREDITS",18,181,140,24,10,muted,true,mono:true);
        Card(g,12,H-84,150,65,canvas,line,8);
        Dot(g,25,H-66,success,7);
        TextAt(g,"Local workspace",39,H-74,109,24,12,ink,true);
        TextAt(g,"v"+Release,25,H-42,100,20,11,muted,mono:true);
        TextAt(g,"PROJECTS",194,23,260,22,11,accentDeep,true,mono:true);
        TextAt(g,"Your workspace",193,44,400,44,31,ink,true);
        TextAt(g,"Select a project to collaborate.",195,91,248,24,13,muted);
        TextAt(g,"PROJECT",194,137,220,20,11,muted,true,mono:true);
        TextAt(g,"UNITY / STATUS",492,137,151,20,11,muted,true,mono:true);
        if(projects.Count>3){
            int size=Math.Max(16,214*3/projects.Count);
            Box(g,638,167,3,214,line,Color.Transparent);
            Box(g,638,167+(214-size)*offset/(projects.Count-3),3,size,accent,Color.Transparent);
        }
        Card(g,660,126,280,306,rail,line,12);
        TextAt(g,"SELECTED PROJECT",680,143,241,23,11,muted,true,mono:true);
        if(selected>=0){
            var p=projects[selected];ProjectGlyph(g,680,177,46,p.art);
            TextAt(g,p.title,739,174,181,35,20,ink,true);
            TextAt(g,p.path,680,235,240,23,12,muted,false,false,true);
            Rule(g,680,267,920,267,railLine);
            TextAt(g,"UNITY",680,273,85,25,11,railMuted,mono:true);
            TextAt(g,p.version,775,273,140,25,13,ink,mono:true);
            TextAt(g,"STATUS",680,304,85,25,11,railMuted,mono:true);
            Dot(g,777,313,p.installed?success:accentDeep,7);
            TextAt(g,ProjectStatus(p),791,304,130,25,13,p.installed?success:ink,true);
        }else{
            TextAt(g,"No project selected",680,177,240,31,20,ink,true);
            TextAt(g,"Browse for a Unity 6.3 project.",680,218,240,23,12,muted);
        }
        Rule(g,194,455,940,455,line);
        string note="Drop a project folder anywhere in this window.";
        if(selected>=0){
            var p=projects[selected];
            note=p.installed?"In Unity, open Tools → Unity Together.":p.locked?"Close Unity, then refresh the project list.":!p.version.StartsWith("6000.3.")?"Choose a Unity 6.3 project to install.":"The plugin will be installed in the Packages folder.";
        }
        TextAt(g,note,195,469,535,28,13,muted);
        TextAt(g,"Ctrl+O  /  F5",791,469,145,28,12,muted,mono:true);
        TextAt(g,"COLLABORATION FOR UNITY 6.3",195,505,510,24,10,muted,true,mono:true);
    }
    void Empty(Graphics g,Tile t){
        Card(g,0,0,t.Width,t.Height,Mix(canvas,tint,t.hoverAmount),line,12);
        int x=25;Folder(g,x,40,accentDeep);
        TextAt(g,"Choose a Unity project",x,67,t.Width-x*2,34,25,ink,true);
        TextAt(g,"Drop a folder here, or browse your computer.",x,109,t.Width-x*2,24,14,muted);
        Rule(g,x,153,t.Width-x,153,line);
        TextAt(g,"FOLDER WITH ASSETS AND PROJECTSETTINGS",x,164,t.Width-x*2,24,11,accentDeep,true,mono:true);
    }

    bool Add(string path){
        try{
            path=Path.GetFullPath(path.Trim().Trim('"')).TrimEnd('\\','/');
            if(projects.Any(q=>string.Equals(q.path,path,StringComparison.OrdinalIgnoreCase)))return true;
            string v=Version(path);if(v=="")return false;
            string name=Path.GetFileName(path);
            int kind=name.IndexOf("winter",StringComparison.OrdinalIgnoreCase)>=0?0:name.IndexOf("ring",StringComparison.OrdinalIgnoreCase)>=0?1:projects.Count%3;
            projects.Add(new Project{path=path,title=name,version=v,art=kind,
                locked=File.Exists(Path.Combine(path,"Temp","UnityLockfile")),
                installed=Directory.Exists(Target(path))||File.ReadAllText(Path.Combine(path,"Packages","manifest.json")).Contains("\""+Package+"\"")});
            return true;
        }catch{return false;}
    }
    void Scan(string first){
        projects.Clear();
        if(first!=null)Add(first);
        try{if(File.Exists(history))foreach(string path in File.ReadLines(history).Take(40))Add(path);}catch(IOException){}
        string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string hub=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"UnityHub","projectDir.json");
        var roots=new[]{home,Path.Combine(home,"Unity"),Path.Combine(home,"Unity Projects"),Path.Combine(home,"Documents","Unity Projects")}.ToList();
        try{
            if(File.Exists(hub)){
                var m=Regex.Match(File.ReadAllText(hub),"\"directoryPath\"\\s*:\\s*\"([^\"]+)\"");
                if(m.Success)roots.Insert(0,Regex.Unescape(m.Groups[1].Value));
            }
        }catch{}
        foreach(string path in roots.Distinct(StringComparer.OrdinalIgnoreCase)){
            try{
                if(!Path.IsPathRooted(path)||path.StartsWith(@"\\")||!Directory.Exists(path))continue;
                foreach(string dir in Directory.EnumerateDirectories(path).Take(250))
                    if(File.Exists(Path.Combine(dir,"ProjectSettings","ProjectVersion.txt")))Add(dir);
            }catch{}
        }
        if(first==null)projects.Sort((a,b)=>string.Compare(a.title,b.title,StringComparison.CurrentCultureIgnoreCase));
        offset=0;SelectProject(0);
    }
    void Pick(string path){
        path=Path.GetFullPath(path.Trim().Trim('"')).TrimEnd('\\','/');
        if(!Add(path))throw new Exception("Choose a folder containing Assets, Packages and ProjectSettings.");
        Scan(path);
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(history));
            var old=File.Exists(history)?File.ReadAllLines(history):new string[0];
            File.WriteAllLines(history,new[]{path}.Concat(old).Distinct(StringComparer.OrdinalIgnoreCase).Take(40));
        }catch{}
    }
    void Browse(){
        using(var d=new FolderBrowserDialog{Description="Unity project folder",ShowNewFolderButton=false,SelectedPath=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)}){
            if(d.ShowDialog(this)==DialogResult.OK)Pick(d.SelectedPath);
        }
    }
    void SelectProject(int n){
        selected=Math.Min(Math.Max(0,n),projects.Count-1);
        if(selected>=0)offset=Math.Max(0,Math.Max(selected-2,Math.Min(offset,selected)));
        Redraw();
    }
    void Redraw(){
        for(int j=0;j<3;j++){
            int i=offset+j;var t=rows[j];t.Visible=i<projects.Count;
            if(i<projects.Count){t.AccessibleName=projects[i].title;tips.SetToolTip(t,projects[i].path);t.Invalidate();}
        }
        drop.Visible=projects.Count==0;
        go.Visible=selected>=0;
        if(selected>=0){
            var p=projects[selected];bool unavailable=p.locked||!p.version.StartsWith("6000.3.");
            go.AccessibleName=go.Text=p.installed?"Open Unity":unavailable?"Refresh":"Install plugin";
            go.Invalidate();
        }
        Invalidate();
    }
    void Proceed(){
        if(selected<0){Browse();return;}
        string path=projects[selected].path;
        if(demo)return;
        if(projects[selected].installed){
            string exe=Editor(path);
            if(!File.Exists(exe))throw new Exception("Open the project in Unity Hub. The editor was not found in the default folder.");
            Process.Start(exe,"-projectPath \""+path+"\"");return;
        }
        if(!projects[selected].locked&&projects[selected].version.StartsWith("6000.3."))Install(path);
        Scan(path);
    }
    protected override bool ProcessCmdKey(ref Message m,Keys key){
        if(key==Keys.Up||key==Keys.Down){SelectProject(selected+(key==Keys.Up?-1:1));return true;}
        if(key==Keys.F5){Try(()=>Scan(selected<0?null:projects[selected].path));return true;}
        if(key==(Keys.Control|Keys.O)){Try(Browse);return true;}
        if(key==Keys.Enter&&rows.Any(r=>r.Focused)){Try(Proceed);return true;}
        return base.ProcessCmdKey(ref m,key);
    }
    Launcher(bool preview){
        demo=preview;
        Text="Unity Together";BackColor=paper;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;ClientSize=new Size(W,H);
        StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;FormBorderStyle=FormBorderStyle.FixedSingle;
        ShowIcon=false;AllowDrop=true;
        help=Make("Guide",12,212,150,36,()=>Process.Start("https://github.com/illya7685765/Unity-Together#first-room-in-five-minutes"),(g,t)=>{
            Card(g,0,0,t.Width,t.Height,Mix(rail,canvas,t.hoverAmount),Color.Transparent,7);
            TextAt(g,"Guide  ↗",15,0,130,36,13,railText,true);
        });
        about=Make("Contributors",12,252,150,36,()=>MessageBox.Show(this,"Unity Together "+Release+"\n\nProject maintainer: illya7685765\nAI-assisted development and design: ChatGPT\n\nIndependent community project.","Contributors",MessageBoxButtons.OK,MessageBoxIcon.Information),(g,t)=>{
            Card(g,0,0,t.Width,t.Height,Mix(rail,canvas,t.hoverAmount),Color.Transparent,7);
            TextAt(g,"Contributors",15,0,130,36,13,railText,true);
        });
        refresh=Make("Refresh",450,81,36,34,()=>Scan(selected<0?null:projects[selected].path),(g,t)=>{
            Card(g,0,0,36,34,Mix(canvas,tint,t.hoverAmount),line,7);
            using(var p=new Pen(ink,1.5f)){
                g.DrawArc(p,11,10,14,14,20,298);g.DrawLines(p,new[]{new Point(24,7),new Point(24,13),new Point(18,13)});
            }
        });
        tips.SetToolTip(refresh,"Refresh projects (F5)");tips.SetToolTip(help,"Read the guide on GitHub");
        browse=Make("Browse folder",493,81,150,34,Browse,PaintButton);
        tips.SetToolTip(browse,"Browse folder (Ctrl+O)");
        for(int k=0;k<3;k++){
            int j=k;rows[k]=Make("Project",194,163+k*76,437,66,()=>SelectProject(offset+j),(g,t)=>PaintRow(g,t,j));
        }
        drop=Make("Choose a project",194,163,437,238,Browse,Empty);
        go=Make("Install plugin",680,366,240,43,Proceed,PaintButton);go.primary=true;
        MouseWheel+=delegate(object sender,MouseEventArgs e){
            int n=Math.Max(0,Math.Min(projects.Count-3,offset-Math.Sign(e.Delta)));
            if(n!=offset){offset=n;SelectProject(Math.Min(offset+2,Math.Max(offset,selected)));}
        };
        DragEnter+=delegate(object o,DragEventArgs e){if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
        DragDrop+=delegate(object o,DragEventArgs e){
            var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(paths!=null&&paths.Length==1)Try(()=>Pick(paths[0]));
        };
        if(!demo)Scan(null);
    }
    void Preview(string file,bool empty){
        if(!empty){
            string[] samples={"Alpine Drift","Sunset Arena","Forest Camp"};
            for(int i=0;i<3;i++)projects.Add(new Project{title=samples[i],path=@"D:\Unity\"+samples[i],art=i,version=i==2?"6000.3.18f1":"6000.3.20f1",installed=i==1});
        }
        SelectProject(0);
        using(var b=new Bitmap(W,H)){
            using(var g=Graphics.FromImage(b))OnPaint(new PaintEventArgs(g,ClientRectangle));
            foreach(var c in new[]{help,about,browse,refresh})c.DrawToBitmap(b,c.Bounds);
            if(empty)drop.DrawToBitmap(b,drop.Bounds);
            else{foreach(var t in rows)t.DrawToBitmap(b,t.Bounds);go.DrawToBitmap(b,go.Bounds);}
            b.Save(file,System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();
        if(args.Length==2&&args[0]=="--check"){
            try{Install(args[1]);if(!File.Exists(Path.Combine(Target(args[1]),"Editor","Room.cs")))Environment.Exit(2);}
            catch{Environment.Exit(3);}return;
        }
        bool preview=args.Length==2&&(args[0]=="--preview"||args[0]=="--empty");
        using(var w=new Launcher(preview)){
            if(preview)w.Preview(args[1],args[0]=="--empty");
            else if(args.Length==2&&args[0]=="--verify"){
                w.PickForTest(args[1]);
            }else Application.Run(w);
        }
    }
    void PickForTest(string path){
        Scan(path);
        if(selected<0||projects[selected].path!=path||projects[selected].installed)Environment.Exit(4);
        Proceed();
        if(!projects[selected].installed||go.Text!="Open Unity")Environment.Exit(5);
    }
}
