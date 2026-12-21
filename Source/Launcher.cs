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
    Tile browse,refresh,help,go,drop;
    int selected=-1,offset;
    bool demo;
    string history=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"UnityTogether","projects.txt");
    const int W=832,H=474;
    static Color C(int hex){return Color.FromArgb(255,(hex>>16)&255,(hex>>8)&255,hex&255);}
    static readonly Color paper=C(0xf4f2eb),canvas=C(0xfbf9f3),ink=C(0x242722),muted=C(0x5c6157),
        line=C(0xd3d4c8),rail=C(0x2a2d27),railLine=C(0x50574a),railText=C(0xf1f1e7),railMuted=C(0xb6bdb0),
        accent=C(0x536349),accentDeep=C(0x3b4b33),tint=C(0xe5ebdd);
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
        var fill=t.primary?Mix(accent,C(0x657759),t.hoverAmount):Mix(canvas,tint,t.hoverAmount);
        var fg=t.primary?Color.White:ink;
        if(t.down)fill=t.primary?accentDeep:line;
        Box(g,0,0,t.Width,t.Height,fill,t.primary?Color.Transparent:line);
        if(!t.primary)Folder(g,13,10,fg);
        TextAt(g,t.Text,t.primary?14:42,0,t.Width-51,t.Height,14,fg,true);
        if(t.primary)Arrow(g,t.Width-27,(t.Height-14)/2,fg);
    }
    void PaintRow(Graphics g,Tile t,int index){
        int i=index+offset;if(i>=projects.Count)return;
        Project p=projects[i];bool active=i==selected;
        Box(g,0,0,t.Width,t.Height,active?tint:Mix(canvas,C(0xeeeee4),t.hoverAmount),Color.Transparent);
        Rule(g,0,t.Height-1,t.Width,t.Height-1,line);
        if(active)Box(g,0,0,3,t.Height-1,accent,Color.Transparent);
        TextAt(g,(i+1).ToString("00"),14,0,30,t.Height,13,active?accentDeep:muted,mono:true);
        TextAt(g,p.title,52,8,226,25,17,ink,true);
        TextAt(g,p.path,52,34,226,20,12,muted,false,false,true);
        TextAt(g,p.version,294,0,95,t.Height,12,ink,mono:true);
        TextAt(g,ProjectStatus(p),398,0,105,t.Height,12,p.installed?accentDeep:muted,true);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        g.Clear(paper);
        Box(g,0,0,W,64,rail,Color.Transparent);
        Mark(g,29,20,railText);
        TextAt(g,"Unity Together",65,0,245,64,22,railText,true);
        TextAt(g,"WINDOWS  /  0.2.1",650,0,145,64,12,railMuted,mono:true);
        TextAt(g,"WORKSPACE",29,79,215,20,11,accentDeep,true,mono:true);
        TextAt(g,"Projects",28,100,250,40,29,ink,true);
        Rule(g,28,148,543,148,line);
        if(projects.Count>0){
            TextAt(g,"#",42,149,30,22,12,muted,mono:true);
            TextAt(g,"PROJECT",80,149,160,22,11,muted,true,mono:true);
            TextAt(g,"UNITY",322,149,105,22,11,muted,true,mono:true);
            TextAt(g,"STATUS",426,149,105,22,11,muted,true,mono:true);
        }
        if(projects.Count>3){
            int size=Math.Max(12,202*3/projects.Count);
            Box(g,549,172,3,202,line,Color.Transparent);
            Box(g,549,172+(202-size)*offset/(projects.Count-3),3,size,accent,Color.Transparent);
        }
        Box(g,566,86,238,318,rail,Color.Transparent);
        TextAt(g,"SELECTED PROJECT",583,106,201,24,11,railMuted,true,mono:true);
        Rule(g,583,140,787,140,railLine);
        if(selected>=0){
            var p=projects[selected];
            TextAt(g,p.title,583,151,201,36,21,railText,true);
            TextAt(g,p.path,583,190,201,22,12,railMuted,false,false,true);
            Rule(g,583,224,787,224,railLine);
            TextAt(g,"UNITY",583,233,68,28,11,railMuted,mono:true);
            TextAt(g,p.version,660,233,124,28,13,railText,mono:true);
            TextAt(g,"STATUS",583,266,68,28,11,railMuted,mono:true);
            TextAt(g,ProjectStatus(p),660,266,126,28,13,railText,true);
        }else{
            TextAt(g,"No project selected",583,151,201,36,20,railText,true);
            TextAt(g,"Unity 6.3 LTS",583,246,201,28,13,railMuted,mono:true);
        }
        Rule(g,28,417,804,417,line);
        string note="Drop a project folder anywhere in this window.";
        if(selected>=0){
            var p=projects[selected];
            note=p.installed?"In Unity, open Tools → Unity Together.":p.locked?"Close Unity, then refresh the project list.":!p.version.StartsWith("6000.3.")?"Choose a Unity 6.3 project to install.":"The plugin will be installed in the Packages folder.";
        }
        TextAt(g,note,29,428,510,31,13,muted);
        TextAt(g,"Ctrl+O  /  F5",666,428,137,31,12,muted,mono:true);
    }
    void Empty(Graphics g,Tile t){
        Box(g,0,0,t.Width,t.Height,Mix(canvas,tint,t.hoverAmount),line);
        int x=23;
        Folder(g,x,35,accentDeep);
        TextAt(g,"Drop a Unity project folder",x,63,t.Width-x*2,34,24,ink,true);
        TextAt(g,"Or click here to browse your computer.",x,105,t.Width-x*2,24,14,muted);
        Rule(g,x,150,t.Width-x,150,line);
        TextAt(g,"FOLDER WITH ASSETS AND PROJECTSETTINGS",x,160,t.Width-x*2,24,11,accentDeep,true,mono:true);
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
        help=Make("Guide",549,15,88,34,()=>Process.Start("https://github.com/illya7685765/Unity-Together#first-room-in-five-minutes"),(g,t)=>{
            Box(g,0,0,t.Width,t.Height,Mix(rail,railLine,t.hoverAmount),Color.Transparent);
            TextAt(g,"Guide",6,0,79,34,13,railText,true,true);
        });
        refresh=Make("Refresh",349,103,36,34,()=>Scan(selected<0?null:projects[selected].path),(g,t)=>{
            Box(g,0,0,36,34,Mix(canvas,tint,t.hoverAmount),line);
            using(var p=new Pen(ink,1.5f)){
                g.DrawArc(p,11,10,14,14,20,298);g.DrawLines(p,new[]{new Point(24,7),new Point(24,13),new Point(18,13)});
            }
        });
        tips.SetToolTip(refresh,"Refresh projects (F5)");tips.SetToolTip(help,"Read the guide on GitHub");
        browse=Make("Browse folder",392,103,151,34,Browse,PaintButton);
        tips.SetToolTip(browse,"Browse folder (Ctrl+O)");
        for(int k=0;k<3;k++){
            int j=k;rows[k]=Make("Project",28,172+k*68,515,67,()=>SelectProject(offset+j),(g,t)=>PaintRow(g,t,j));
        }
        drop=Make("Choose a project",28,160,515,232,Browse,Empty);
        go=Make("Install plugin",583,346,204,42,Proceed,PaintButton);go.primary=true;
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
            foreach(var c in new[]{help,browse,refresh})c.DrawToBitmap(b,c.Bounds);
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
