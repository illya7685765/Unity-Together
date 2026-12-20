using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Linq;
using System.Diagnostics;
using System.Text.RegularExpressions;

class Launcher:Form {
    readonly Color mint=Color.FromArgb(85,237,199),ink=Color.FromArgb(15,22,36),slate=Color.FromArgb(35,47,67);
    TextBox folder;
    Label note;
    Button install,open;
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
    Label Line(string value,int y,int size,Color color,bool bold){
        var label=new Label{Text=value,Location=new Point(32,y),Size=new Size(574,size+21),ForeColor=color,
            Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel)};
        Controls.Add(label);return label;
    }
    Button ActionButton(string title,int x,int y,int w,bool primary,Action action){
        var b=new Button{Text=title,Location=new Point(x,y),Size=new Size(w,42),BackColor=primary?mint:slate,
            ForeColor=primary?ink:Color.White,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,Font=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel)};
        b.FlatAppearance.BorderSize=0;
        b.Click+=delegate{try{action();}catch(Exception ex){MessageBox.Show(ex.Message,"Unity Together");}};
        Controls.Add(b);return b;
    }
    void RefreshPath(){
        var root=folder.Text.Trim().Trim('"');
        string v="";
        try{v=Version(root);}catch{}
        bool ready=v!=""&&Directory.Exists(Target(root));
        note.Text=v==""?"Вибери корінь проєкту з Assets, Packages і ProjectSettings.":"Unity "+v+(ready?"    /    Плагін встановлено":"    /    Перед встановленням закрий редактор.");
        open.Enabled=v!=""&&File.Exists(Editor(root));
        install.Enabled=!ready&&v.StartsWith("6000.3.");
    }
    Launcher(){
        Text="Unity Together   /   Setup";BackColor=ink;ClientSize=new Size(640,404);
        StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;FormBorderStyle=FormBorderStyle.FixedSingle;
        Line("TOGETHER    /    EDITOR TOOLS                                      0.1   ALPHA",23,13,mint,true);
        Line("Unity Together",58,36,Color.White,true);
        Line("Спільна робота над сценою в Unity 6.3",116,17,Color.LightSteelBlue,false);
        Line("ПРОЄКТ UNITY",174,12,mint,true);
        folder=new TextBox{Location=new Point(34,214),Width=438,BackColor=slate,ForeColor=Color.White,Font=new Font("Segoe UI",16,GraphicsUnit.Pixel)};
        Controls.Add(folder);
        ActionButton("Обрати…",484,207,124,false,delegate{
            using(var d=new FolderBrowserDialog{Description="Папка проєкту Unity",ShowNewFolderButton=false}){
                if(d.ShowDialog()==DialogResult.OK)folder.Text=d.SelectedPath;
            }
        });
        note=Line("",258,14,Color.LightSteelBlue,false);
        install=ActionButton("Встановити плагін",32,303,284,true,delegate{Install(folder.Text.Trim().Trim('"'));RefreshPath();});
        open=ActionButton("Відкрити Unity",328,303,280,false,delegate{
            string p=folder.Text.Trim().Trim('"');Process.Start(Editor(p),"-projectPath \""+p+"\"");
        });
        Line("Після запуску вибери Tools   →   Unity Together",360,14,Color.LightSteelBlue,false);
        folder.TextChanged+=delegate{RefreshPath();};RefreshPath();
    }
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();
        if(args.Length==2&&args[0]=="--check"){
            try{Install(args[1]);if(!File.Exists(Path.Combine(Target(args[1]),"Editor","Room.cs")))Environment.Exit(2);}
            catch{Environment.Exit(3);}return;
        }
        using(var w=new Launcher()){
            if(args.Length==2&&args[0]=="--preview"){
                using(var b=new Bitmap(640,404)){
                    using(var g=Graphics.FromImage(b))g.Clear(w.BackColor);
                    foreach(Control c in w.Controls)c.DrawToBitmap(b,c.Bounds);
                    b.Save(args[1],System.Drawing.Imaging.ImageFormat.Png);
                }return;
            }
            Application.Run(w);
        }
    }
}
