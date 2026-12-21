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
        if(!Version(root).StartsWith("6000.3."))throw new Exception("Вибери проєкт Unity 6.3.");
        if(File.Exists(Path.Combine(root,"Temp","UnityLockfile")))throw new Exception("Закрий проєкт Unity перед встановленням.");
        if(!File.Exists(Path.Combine(Source,"package.json")))throw new Exception("Розпакуй увесь архів разом із папкою Plugin.");
        string dest=Target(root);
        if(Directory.Exists(dest)||File.ReadAllText(Path.Combine(root,"Packages","manifest.json")).Contains("\""+Package+"\""))
            throw new Exception("Пакет уже є в проєкті.");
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
    const int W=764,H=460;
    static Color C(int hex){return Color.FromArgb(255,(hex>>16)&255,(hex>>8)&255,hex&255);}
    static readonly Color bg=C(0x191a1d),panel=C(0x222327),white=C(0xf3f4f6),muted=C(0xa6abb4),line=C(0x36383e),blue=C(0x3870ea);
    static Font Face(int size,bool bold){return new Font(bold?"Segoe UI Semibold":"Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel);}
    static void TextAt(Graphics g,string s,int x,int y,int w,int h,int size,Color col,bool bold=false,bool center=false,bool path=false){
        using(var f=Face(size,bold)){
            var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|
                (center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left)|(path?TextFormatFlags.PathEllipsis:TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g,s,f,new Rectangle(x,y,w,h),col,flags);
        }
    }
    static GraphicsPath Shape(float x,float y,float w,float h,float r){
        var p=new GraphicsPath();float d=r*2;
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
    }
    static void Box(Graphics g,int x,int y,int w,int h,int radius,Color color,Color border){
        using(var path=Shape(x+.5f,y+.5f,w-1,h-1,radius))
        using(var b=new SolidBrush(color))
        using(var p=new Pen(border)){g.FillPath(b,path);if(border.A!=0)g.DrawPath(p,path);}
    }
    static void Poly(Graphics g,int color,params int[] xy){
        var points=new Point[xy.Length/2];for(int i=0;i<points.Length;i++)points[i]=new Point(xy[2*i],xy[2*i+1]);
        using(var b=new SolidBrush(C(color)))g.FillPolygon(b,points);
    }
    static void Dot(Graphics g,float x,float y,float d,Color color){
        using(var b=new SolidBrush(color))g.FillEllipse(b,x,y,d,d);
    }
    static void Logo(Graphics g,int x,int y){
        var state=g.Save();g.TranslateTransform(x,y);
        Poly(g,0x80b1ff,0,8,14,0,28,8,21,12,14,8,7,12);
        Poly(g,0x4078fa,0,8,7,12,7,20,14,24,14,32,0,24);
        Poly(g,0xe2eeff,14,24,21,20,21,12,28,8,28,24,14,32);
        Poly(g,0x80b1ff,9,15,14,12,19,15,14,18);
        Poly(g,0x4078fa,9,15,14,18,14,23,9,20);
        Poly(g,0xe2eeff,14,18,19,15,19,20,14,23);
        g.Restore(state);
    }
    static void Art(Graphics g,int kind,int x,int y){
        var state=g.Save();g.TranslateTransform(x,y);
        using(var clip=Shape(0,0,76,48,5))g.SetClip(clip);
        int[] a={0x537add,0x9b5399,0x238c98},b={0xc6edff,0xffb96e,0xe8e6ae};
        using(var brush=new LinearGradientBrush(new Rectangle(0,0,76,48),C(a[kind]),C(b[kind]),90f))g.FillRectangle(brush,0,0,76,48);
        if(kind==0){
            Dot(g,48,7,12,C(0xfff4d6));
            Poly(g,0x7499d6,0,29,13,17,26,27,45,14,56,23,65,13,76,22,76,48,0,48);
            Poly(g,0xe4f6ff,-2,39,28,7,56,35,76,36,76,48,0,48);
            Poly(g,0x9ac7ed,28,7,40,19,57,35,45,32,35,23,31,24);
            Poly(g,0x4369b5,0,39,19,19,16,26,26,20,14,38,45,31,76,26,76,48,0,48);
            Poly(g,0xc4eaff,0,36,20,38,47,29,76,30,76,48,0,48);
            Poly(g,0x23477f,0,35,36,48,0,48);Poly(g,0x183667,31,48,76,30,76,48);
            foreach(int t in new[]{6,13,55,67,74}){
                int top=t==67?14:t==13?23:28;
                for(int j=0;j<3;j++)Poly(g,0x172f59,t,top+j*5,t-3-j,top+10+j*5,t+3+j,top+10+j*5);
            }
        }else if(kind==1){
            Dot(g,22,9,22,C(0xffde91));
            Poly(g,0xa95770,0,29,9,21,22,31,28,29,36,33,51,20,60,26,76,15,76,48,0,48);
            Poly(g,0x5a3767,0,19,12,24,18,36,32,38,49,29,54,30,76,20,76,48,0,48);
            Poly(g,0x272340,0,26,21,39,42,41,76,24,76,48,0,48);
            for(int i=0;i<3;i++){
                int left=18-i*5,top=31-i*6,right=55+i*5;
                Poly(g,0x251e37,left,top,left+3,top,left+3,48,left,48);
                Poly(g,0x251e37,right,top,right+3,top,right+3,48,right,48);
                Poly(g,0x241e36,left-3,top,left+19,top-3,right+6,top,right+2,top+3,left,top+3);
            }
            Poly(g,0xf18558,7,18,30,15,68,18,38,17);
        }else{
            Dot(g,13,7,15,C(0xffefb8));
            Poly(g,0x579688,0,26,16,21,22,25,38,15,56,22,76,7,76,48,0,48);
            Poly(g,0x2d746c,0,34,21,30,38,22,51,28,76,14,76,48,0,48);
            Poly(g,0xb7d8ad,0,33,76,30,76,48,0,48);
            Poly(g,0x1a5051,0,29,18,35,35,48,0,48);Poly(g,0x163f45,38,48,76,27,76,48);
            foreach(int t in new[]{2,9,18,53,61,70,75}){
                int top=10+t%7*3;
                for(int j=0;j<3;j++)Poly(g,0x143d42,t,top+j*6,t-4-j,top+11+j*6,t+4+j,top+11+j*6);
            }
        }
        g.Restore(state);
    }
    sealed class Tile:Button {
        public bool hover,down,primary;
        public Action<Graphics,Tile> draw;
        public Tile(){
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=bg;Cursor=Cursors.Hand;
            SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=down=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(BackColor);
            draw(g,this);
            if(ShowFocusCues&&Focused)ControlPaint.DrawFocusRectangle(g,new Rectangle(4,4,Width-8,Height-8),white,bg);
        }
    }
    Tile Make(string title,int x,int y,int w,int h,Action click,Action<Graphics,Tile> paint){
        var t=new Tile{Bounds=new Rectangle(x,y,w,h),AccessibleName=title,Text=title,draw=paint};
        t.Click+=delegate{Try(click);};Controls.Add(t);return t;
    }
    void Try(Action a){try{a();}catch(Exception ex){MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Information);}}
    static void PaintButton(Graphics g,Tile t){
        Color fill=t.primary?(t.down?C(0x2758c0):t.hover?C(0x4a80ff):blue):(t.down?C(0x27282d):t.hover?C(0x393b41):C(0x2b2c31));
        Box(g,0,0,t.Width,t.Height,6,fill,t.primary?Color.Transparent:C(0x46484e));
        int start=0;
        if(!t.primary){
            using(var pen=new Pen(white,1.5f)){
                pen.LineJoin=LineJoin.Round;pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawLines(pen,new[]{new Point(15,23),new Point(15,11),new Point(21,11),new Point(24,14),new Point(31,14),new Point(31,23),new Point(15,23)});
            }start=24;
        }
        TextAt(g,t.Text,start,0,t.Width-start,t.Height,14,white,true,true);
    }
    void PaintRow(Graphics g,Tile t,int index){
        int i=index+offset;if(i>=projects.Count)return;
        Project p=projects[i];bool active=i==selected;
        Box(g,0,0,t.Width,t.Height,8,active?C(0x202e48):t.hover?C(0x2c2e33):panel,active?C(0x528bff):C(0x33353a));
        Art(g,p.art,14,12);
        TextAt(g,p.title,105,11,276,25,16,white,true);
        TextAt(g,p.path,105,37,274,20,13,active?C(0xbac9e4):muted,false,false,true);
        TextAt(g,p.version,394,0,118,72,14,active?white:C(0xd2d4da));
        string s=p.installed?"Встановлено":p.locked?"Відкрито":p.version.StartsWith("6000.3.")?"Без плагіна":"Інша версія";
        Color c=p.installed?C(0x5fd3a0):p.locked||!p.version.StartsWith("6000.3.")?C(0xffc374):muted;
        Dot(g,524,33,6,c);TextAt(g,s,539,0,122,72,14,p.installed?c:C(0xd1d5df));
        if(active){
            Dot(g,667,26,20,C(0x5188ff));
            using(var pen=new Pen(Color.White,2)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLines(pen,new[]{new Point(673,36),new Point(676,39),new Point(682,33)});}
        }else using(var pen=new Pen(C(0x565963),1.3f))g.DrawEllipse(pen,668,27,18,18);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        g.Clear(bg);Logo(g,29,15);
        TextAt(g,"Unity Together",69,0,215,62,19,white,true);
        TextAt(g,"v0.2.0-preview.1",208,2,70,62,13,muted);
        using(var p=new Pen(line)){g.DrawLine(p,0,62,W,62);g.DrawLine(p,0,387,W,387);}
        TextAt(g,"Проєкти",28,79,131,38,24,white,true);
        if(projects.Count>0){
            TextAt(g,"Назва",43,123,200,23,13,muted);
            TextAt(g,"Версія Unity",422,123,140,23,13,muted);
            TextAt(g,"Стан",552,123,120,23,13,muted);
        }
        if(projects.Count>3){
            int size=Math.Max(12,232*3/projects.Count);
            Box(g,745,151,5,232,2,C(0x2b2d33),Color.Transparent);
            Box(g,745,151+(232-size)*offset/(projects.Count-3),5,size,2,C(0x727680),Color.Transparent);
        }
        string note="Можна перетягнути папку проєкту у вікно.";
        if(selected>=0){
            var p=projects[selected];
            note=p.installed?"У редакторі відкрий Tools → Unity Together":p.locked?"Закрий Unity, потім онови список.":!p.version.StartsWith("6000.3.")?"Вибери проєкт Unity 6.3 для встановлення.":"Плагін буде додано до папки Packages.";
        }
        using(var pen=new Pen(muted,1.4f)){g.DrawEllipse(pen,30,415,16,16);g.DrawLine(pen,38,422,38,428);}
        Dot(g,37,418,2,muted);
        TextAt(g,note,56,401,472,44,14,muted);
    }
    void Empty(Graphics g,Tile t){
        Box(g,0,0,t.Width,t.Height,10,t.hover?C(0x222a39):panel,t.hover?blue:line);
        var state=g.Save();g.TranslateTransform(320,38);
        Poly(g,0x416ec9,0,6,26,6,33,13,68,13,68,54,0,54);
        Poly(g,0xadcaff,7,17,62,17,62,44,7,44);
        Poly(g,0x689cff,0,54,9,24,77,24,68,54);g.Restore(state);
        TextAt(g,"Перетягни сюди папку проєкту",0,113,t.Width,28,19,white,true,true);
        TextAt(g,"Або натисни, щоб знайти її на диску",0,145,t.Width,24,14,muted,false,true);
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
        if(!Add(path))throw new Exception("Вибери папку з Assets, Packages і ProjectSettings.");
        Scan(path);
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(history));
            var old=File.Exists(history)?File.ReadAllLines(history):new string[0];
            File.WriteAllLines(history,new[]{path}.Concat(old).Distinct(StringComparer.OrdinalIgnoreCase).Take(40));
        }catch{}
    }
    void Browse(){
        using(var d=new FolderBrowserDialog{Description="Папка проєкту Unity",ShowNewFolderButton=false,SelectedPath=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)}){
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
            go.AccessibleName=go.Text=p.installed?"Відкрити Unity":unavailable?"Оновити список":"Встановити плагін";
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
            if(!File.Exists(exe))throw new Exception("Відкрий проєкт через Unity Hub. Редактор не знайдено у стандартній папці.");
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
        Text="Unity Together";BackColor=bg;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;ClientSize=new Size(W,H);
        StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;FormBorderStyle=FormBorderStyle.FixedSingle;
        ShowIcon=false;AllowDrop=true;
        help=Make("Довідка",637,14,99,34,()=>Process.Start("https://github.com/illya7685765/Unity-Together/blob/main/docs/UA.md"),(g,t)=>{
            var c=t.hover?white:muted;
            using(var pen=new Pen(c,1.4f))g.DrawEllipse(pen,12,9,16,16);
            TextAt(g,"?",12,8,17,17,13,c,true,true);TextAt(g,"Довідка",36,0,63,34,14,c);
        });
        refresh=Make("Оновити список",526,81,36,34,()=>Scan(selected<0?null:projects[selected].path),(g,t)=>{
            if(t.hover)Box(g,0,0,36,34,5,panel,Color.Transparent);
            using(var p=new Pen(t.hover?white:muted,1.6f)){
                g.DrawArc(p,11,10,14,14,20,298);g.DrawLines(p,new[]{new Point(24,7),new Point(24,13),new Point(18,13)});
            }
        });
        tips.SetToolTip(refresh,"Оновити список (F5)");tips.SetToolTip(help,"Українська інструкція на GitHub");
        browse=Make("Обрати папку",572,81,164,34,Browse,PaintButton);
        tips.SetToolTip(browse,"Обрати папку (Ctrl+O)");
        for(int k=0;k<3;k++){
            int j=k;rows[k]=Make("Проєкт",28,150+k*79,708,72,()=>SelectProject(offset+j),(g,t)=>PaintRow(g,t,j));
        }
        drop=Make("Обрати проєкт",28,141,708,226,Browse,Empty);
        go=Make("Встановити плагін",544,403,192,40,Proceed,PaintButton);go.primary=true;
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
        if(!projects[selected].installed||go.Text!="Відкрити Unity")Environment.Exit(5);
    }
}
